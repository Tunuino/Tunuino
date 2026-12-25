using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record Tdc(uint Revision, byte[] Payload);
    internal static Tdc ParseTdc(Identity board,byte[] packet)
    {
        if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException("TDC · USB frame length");
        var body=packet.AsSpan(2,BodySize);
        if(Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2)))
            throw new InvalidDataException("TDC · USB CRC");
        if(FrameworkApi.ToHexString(body[8..20])!=board.Serial)throw new InvalidDataException("TDC · ECU ID");
        if(body.StartsWith("TNERROR1"u8))throw new InvalidDataException("ECU · TNERROR1 · FW "+board.Firmware);
        if(!body.StartsWith("TNNOTE01"u8))throw new InvalidDataException("TDC · USB command");
        if(body[36..].ContainsAnyExcept((byte)0))throw new InvalidDataException("TDC · Unexpected trailing data");
        uint revision=BinaryPrimitives.ReadUInt32LittleEndian(body[20..]);
        // Output Config may be the first record committed to the shared journal.
        if(revision!=0 && Version.TryParse(board.Firmware,out var fw) && fw>=new Version(0,1,42) &&
           !body[24..36].ContainsAnyExcept((byte)0))return new(revision,new byte[12]);
        if(revision==0 ? body[24..36].ContainsAnyExcept((byte)0) :
           body[35]!=1 || body[34]>1 || BinaryPrimitives.ReadUInt16BigEndian(body[32..])>=7200)
            throw new InvalidDataException();
        return new(revision,body[24..36].ToArray());
    }
    internal static byte[] CylinderPlan(int type,int[] order,decimal[]? manual)
    {
        int n=order.Length;
        if(type is <0 or >1 || n is <1 or >12 || order[0]!=1 ||
           !order.OrderBy(i=>i).SequenceEqual(Enumerable.Range(1,n)) ||
           (manual!=null && (manual.Length!=n || manual[0]!=0 || manual[n-1]>=(type==0?720:360) ||
           manual.Zip(manual.Skip(1),(x,y)=>x>=y).Any(b=>b))))return Array.Empty<byte>();
        var plan=new byte[63];
        plan[0]=(byte)type;plan[1]=(byte)n;plan[2]=(byte)(manual==null?0:1);
        for(int i=0;i<n;i++){
            plan[3+i]=(byte)order[i];
            if(manual!=null)BinaryPrimitives.WriteUInt32BigEndian(plan.AsSpan(15+4*i),(uint)(100*manual[i]));
        }
        return plan;
    }
    internal byte[] CylinderRead(Identity board,Tdc record,byte[] plan){
        lock(gate){
            var state=Poll();
            if(state.Board!=board || port==null)throw new IOException("USB · "+state.Status+" · "+board.Serial);
            if(RequiresUnlock(state.Access))throw new IOException("Configuration → ECU Lock");
            var request=new byte[BodySize];
            "TNCYGET1"u8.CopyTo(request);
            FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);
            record.Payload.CopyTo(request,24);
            plan.CopyTo(request,36);
            var packet=Query(port,request,BodySize+6,6000);
            if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize ||
               Crc(packet.AsSpan(2,BodySize))!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2)) ||
               !packet.AsSpan(10,12).SequenceEqual(request.AsSpan(8,12)))throw new InvalidDataException();
            if(packet.AsSpan(2,8).SequenceEqual("TNERROR1"u8))return Array.Empty<byte>();
            if(!packet.AsSpan(2,8).SequenceEqual("TNCYLIN1"u8) ||
               !packet.AsSpan(26,12).SequenceEqual(record.Payload) || packet[38]>2)throw new InvalidDataException();
            if(packet[38]==2){
                int i=Array.IndexOf(plan,packet[39],3,plan[1]);
                if(i<3 || plan[3+(i-2)%plan[1]]!=packet[40])throw new InvalidDataException();
            }
            return packet.AsSpan(38,20).ToArray();
        }
    }
    internal Tdc TransferTdc(Identity board,byte[] key,Tdc? edit=null)
    {
        lock(gate){
            var state=Poll();
            if(state.Board!=board || port==null)throw new IOException("USB · "+state.Status+" · "+board.Serial);
            if(RequiresUnlock(state.Access))throw new IOException("Configuration → ECU Lock");
            var connection=port;
            Tdc Exchange(Tdc? write){
                byte[] request=new byte[BodySize];
                (write==null?"TNTDGET1"u8:"TNTDPUT1"u8).CopyTo(request);
                FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);
                if(write!=null){
                    BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(20),write.Revision);
                    write.Payload.CopyTo(request,24);
                }
                try{return ParseTdc(board,Query(connection,request,BodySize+6,6000));}
                catch(Exception ex)when(ex is IOException or InvalidDataException or TimeoutException){
                    string step=write!=null?"TNTDPUT1":edit==null?"TNTDGET1":"TNTDGET1 · Verify";
                    throw new IOException(step+" · "+ex.Message,ex);
                }
            }
            if(edit==null) return Exchange(null);
            if(!edit.Payload.AsSpan(0,8).SequenceEqual(key)) throw new InvalidDataException();
            byte[] Check(byte[] cmd){
                var reply=Query(connection,cmd);
                if(BinaryPrimitives.ReadUInt16BigEndian(reply)!=32 ||
                   Crc(reply.AsSpan(2,32))!=BinaryPrimitives.ReadUInt32BigEndian(reply.AsSpan(34)) ||
                   !reply.AsSpan(2,8).SequenceEqual(cmd)) throw new InvalidDataException();
                return reply;
            }
            var rpm="TNRPM001"u8.ToArray();
            var before=Check(rpm);
            if((before[10]&6)!=0 || BinaryPrimitives.ReadUInt32BigEndian(before.AsSpan(14))!=0)
                throw new IOException("RPM");
            if(Check(key)[10]!=1) throw new IOException("Trigger/Home");
            Thread.Sleep(550);
            var after=Check(rpm);
            if(after[10]!=1 || after[11]!=0 || after.AsSpan(26,8).ContainsAnyExcept((byte)0))
                throw new IOException("Trigger/Home signal");
            var result=Exchange(edit);
            var check=Exchange(null);
            if(result.Revision==0 || result.Revision!=check.Revision ||
               !result.Payload.SequenceEqual(edit.Payload) || !check.Payload.SequenceEqual(edit.Payload))
                throw new InvalidDataException();
            return check;
        }
    }
}

internal sealed partial class StartWindow
{
    static void CheckMultiFirmware(int multi,Version version)
    {
        if(MultiIndex(multi)<0)throw new InvalidOperationException("Multitooth · Home signal");
        if(multi is 1 or 2 or 3 or 7 && version<new Version(0,1,17))
            throw new InvalidOperationException(Trigger_multi[MultiIndex(multi)]+" · Proteus ≥ 0.1.17");
        if(multi==5 && version<new Version(0,1,15))
            throw new InvalidOperationException("CBR1000RR · 0.1.15");
    }

    static void CheckPhaseFirmware(byte[] key,Version version){
        if(key[2]==84 && key[7]==255 && key[6]==186 && version<new Version(0,1,31))
            throw new InvalidOperationException("CAM/HOME · Proteus ≥ 0.1.31");
        if(key[2]==84 && key[7]==255 && key[6] is >=183 and <=185 && version<new Version(0,1,30))
            throw new InvalidOperationException("CAM/HOME · Proteus ≥ 0.1.30");
        if(key[2]==84 && key[7]==255 && key[6] is >=178 and <=182 && version<new Version(0,1,29))
            throw new InvalidOperationException("CAM/HOME · Proteus ≥ 0.1.29");
        if(key[2]==84 && key[7]==255 && key[6] is >=174 and <=177 && version<new Version(0,1,28))
            throw new InvalidOperationException("CAM/HOME · Proteus ≥ 0.1.28");
    }
    static bool PassiveWheel(int system)=>system is 6 or 56 or 66 or 91 or 92 or 8 or 14 or 15 or 61 or 85 or 10 or 16 or 30 or 90 or 21 or 22 or 23 or 88 or 52 or 53 or 54 or 64 or 35 or 45 or 62 or 65 or 42 or 71 or 73 or 82 or 11 or 12 or 55 or 69 or 20 or 39 or 95 or 96 or 2 or 33 or 44 or 51 or 28 or 29 or 32 or 43 or 50 or 70 or 93;
    static void CheckWheelFirmware(int system,Version version){
        if(system is 6 or 56 or 66 or 91 or 92 && version<new Version(0,1,33))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.33");
        if(system is 8 or 14 or 15 or 61 or 85 && version<new Version(0,1,27))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.27");
        if(system is 10 or 16 or 30 or 90 && version<new Version(0,1,26))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.26");
        if(system is 21 or 22 or 23 or 88 && version<new Version(0,1,25))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.25");
        if(system is 52 or 53 or 54 or 64 && version<new Version(0,1,24))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.24");
        if(system is 35 or 45 or 62 or 65 && version<new Version(0,1,23))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.23");
        if(system is 42 or 71 or 73 or 82 && version<new Version(0,1,22))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.22");
        if(system is 11 or 12 or 55 or 69 && version<new Version(0,1,21))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.21");
        if(system is 20 or 39 or 95 or 96 && version<new Version(0,1,20))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.20");
        if(system is 2 or 33 or 44 or 51 && version<new Version(0,1,19))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.19");
        if(PassiveWheel(system) && version<new Version(0,1,18))
            throw new InvalidOperationException(Trigger_decs[system]+" · Proteus ≥ 0.1.18");
    }

    internal static byte[] TdcKey(int system,int home,int multi,int count,int missing,int cylinders,string[] pins)
    {
        if(DecoderIndex(system)<0)throw new InvalidOperationException("F11 · Trigger system");
        return EncodeTrigger(system,home,multi,count,missing,cylinders,pins);
    }
    // Wire-format regression tests also cover historical identifiers.
    static byte[] EncodeTrigger(int system,int home,int multi,int count,int missing,int cylinders,string[] pins)
    {
        int Pin(string name){
            var ids=Enumerable.Range(0,pins.Length).Where(i=>pins[i]==name).ToArray();
            if(ids.Length>1) throw new InvalidOperationException(name);
            return ids.Length==0?0:ids[0]+1;
        }
        int p=Pin("Trigger, TRIGGER sensor"),h=Pin("Trigger, CAM/HOME sensor"),
            cam=Pin("Trigger, CAM+HOME dual sensor, cam sensor");
        if(p==0 && string.IsNullOrEmpty(pins[0])) p=1;
        if(p==0 || p==h || (cam!=0 && system!=5 && !(system==3 && multi==7))) throw new InvalidOperationException("Pulse Inputs");
        byte[] Request(int primary,int secondary,int teeth,int gaps) =>
            [(byte)'T',(byte)'N',(byte)'T',(byte)'R',(byte)primary,(byte)secondary,(byte)teeth,(byte)gaps];
        if(system==5 && (p,h) is (7,8) or (8,7) && cam is >=1 and <=6)
            return [84,78,65,68,(byte)p,(byte)h,(byte)cam,0];
        if(system==3 && multi!=0){
            if(h==0)throw new InvalidOperationException("Pulse Inputs · Trigger, CAM/HOME sensor");
            byte[] Extended(byte profile,byte channel=0)=>
                [84,78,69,88,(byte)(p|(h<<4)),profile,channel,(byte)count];
            switch(multi){
                case 1:
                    if(count is <2 or >180)throw new InvalidOperationException("On Cam · Teethcount 2–180 / 720°");
                    return Extended(129);
                case 2:
                    if(count!=2)throw new InvalidOperationException("Mitsubishi EVO 4G63 · Teethcount 2 / 360°");
                    return Request(p,h,130,255);
                case 3:
                    if(count!=12)throw new InvalidOperationException("Honda F20C AP1 · Teethcount 12 / 360°");
                    return Request(p,h,131,255);
                case 5:
                    if(count is <6 or >180)throw new InvalidOperationException("CBR1000RR · Teethcount 6–180");
                    return Extended(125);
                case 7:
                    if((p,h) is not ((7,8) or (8,7)) || cam is <1 or >6)
                        throw new InvalidOperationException("BMW S14 · VR1 + VR2 · Trigger, CAM+HOME dual sensor, cam sensor (D1–D6)");
                    if(count is <6 or >180)throw new InvalidOperationException("BMW S14 · Teethcount 6–180 / 360°");
                    return Extended(134,(byte)cam);
                default:throw new InvalidOperationException("Trigger/Home · Multitooth");
            }
        }
        if(system is 0 or 1 or 3){
            if(count is <6 or >180 || (system==3 ? multi!=0 || h==0 :
                missing is <1 or >3 || count-missing<5 || (system==0 && (home>1 || (home==1)!=(h!=0))) ||
                (system==1 && h!=0))) throw new InvalidOperationException("Trigger/Home");
            return Request(p|(system==1?64:0),h,count,system==3?0:missing);
        }
        if(PassiveWheel(system)){
            if(system is 6 or 56 or 66 or 91 or 92){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                if(system==6 && p is not (7 or 8))throw new InvalidOperationException("Catalyst · VR1/VR2");
                if(system==91 && p>6)throw new InvalidOperationException("K12B · D1–D6");
                return Request(p,0,system switch {6=>187,56=>188,66=>189,91=>190,_=>191},255);
            }
            if(system==39 && (home is <0 or >1 || (home==1)!=(h!=0)))
                throw new InvalidOperationException("Lotus · Home signal / CAM/HOME");
            if(h!=0 && system==14){
                if(h>6)throw new InvalidOperationException("Viper Gen 1 · HOME D1–D6");
                return Request(p,h,186,255);
            }
            if(h!=0 && system is 51 or 55 or 62)
                return Request(p,h,system switch {51=>183,55=>184,_=>185},255);
            if(h!=0 && system is 35 or 45 or 52 or 53 or 54){
                if(system==35 && (p is not (7 or 8) || h>6))
                    throw new InvalidOperationException("Jeep YJ · VR1/VR2 + CAM/HOME D1–D6");
                return Request(p,h,system switch {35=>178,45=>179,52=>180,53=>181,_=>182},255);
            }
            if(h!=0 && system is 39 or 88 or 64 or 65)
                return Request(p,h,system switch {39=>174,88=>175,64=>176,_=>177},255);
            if(system==2){
                if(count is <6 or >180 || missing is <1 or >3 || count-missing<5 ||
                   home is <0 or >1 || (home==1)!=(h!=0))
                    throw new InvalidOperationException("High compression · Teethcount / Missing teeth / Home");
                return [84,78,69,88,(byte)(p|(h<<4)),140,(byte)missing,(byte)count];
            }
            if(system is 35 or 45 or 62 or 65){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                if(system==35 && p is not (7 or 8))throw new InvalidOperationException("Jeep YJ · VR1/VR2");
                return Request(p,0,system switch {35=>154,45=>155,62=>156,_=>157},255);
            }
            if(system is 52 or 53 or 54 or 64){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                return Request(p,0,system switch {52=>158,53=>159,54=>160,_=>161},255);
            }
            if(system is 22 or 23 or 88){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                return Request(p,0,system==22?163:system==23?164:165,255);
            }
            if(system is 16 or 90){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                return Request(p,0,system==16?167:169,255);
            }
            if(system is 8 or 14 or 15 or 61 or 85){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                return Request(p,0,system switch {8=>170,61=>172,85=>173,_=>171},255);
            }
            if(system==73){
                if(h!=0)throw new InvalidOperationException("Rover V8 · TRIGGER only");
                return Request(p,0,153,255);
            }
            if(system==69){
                if(p is not (7 or 8) || h==0)throw new InvalidOperationException("Renix · VR1/VR2 + CAM/HOME");
                return Request(p,h,149,255);
            }
            if(system is 11 or 12 or 55){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                return Request(p,0,system==11?6:system==12?148:142,255);
            }
            if(system is 20 or 39 or 95 or 96){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                return Request(p,0,system switch {20=>144,39=>145,95=>146,_=>147},255);
            }
            if(system is 44 or 51){
                if(h!=0)throw new InvalidOperationException(Trigger_decs[system]+" · TRIGGER only");
                return Request(p,0,system==44?141:142,255);
            }
            if(system==28){
                if(h!=0)return Request(p,h,139,255);
                return Request(p,0,46,255);
            }
            if(h==0)throw new InvalidOperationException("Pulse Inputs · Trigger, CAM/HOME sensor");
            // Jeep 18-2-2-2 stores the 720° marker on track zero.
            if(system==32)return Request(h,p,37,255);
            int profile=system switch {10=>166,30=>168,21=>162,42=>150,71=>151,82=>152,33=>143,29=>139,43=>138,50=>136,70=>135,93=>137,
                _=>throw new InvalidOperationException("Trigger/Home")};
            return Request(p,h,profile,255);
        }
        // rusEFI-derived combined profiles store the cam track first.
        // Keep the user's TRIGGER on the crank and CAM/HOME on the cam.
        if(system is 4 or 41 or 81){
            if(h==0) throw new InvalidOperationException("Pulse Inputs · Trigger, CAM/HOME sensor");
            return system==4 ? Request(p,h,128,255) : Request(h,p,system==41?3:36,255);
        }
        int id=system switch {
            19 when h==0 && cylinders==6=>39,19 when h==0 && cylinders==8=>65,
            27 when h==0=>46, 48=>121, 68=>112, 74=>26, 76 when h==0=>111,
            77=>110,83=>12,84=>23,86 when h==0=>95,
            94 when h!=0 && cylinders==4=>122,94 when h!=0 && cylinders==6=>123,
            _=>throw new InvalidOperationException("Trigger/Home")
        };
        return Request(p,h,id,255);
    }

    internal static void VerifyTdc(){
        var oddPlan=ProteusUsb.CylinderPlan(0,new[]{1,2},new decimal[]{0,270});
        if(oddPlan.Length!=63 || BinaryPrimitives.ReadUInt32BigEndian(oddPlan.AsSpan(19))!=27000 ||
           ProteusUsb.CylinderPlan(1,new[]{1,2},new decimal[]{0,360}).Length!=0 ||
           ProteusUsb.CylinderPlan(0,new[]{1,1},null).Length!=0 ||
           ProteusUsb.CylinderPlan(0,new[]{2,1},null).Length!=0)
            throw new InvalidDataException("Cylinder PMS");
        string[] pins=new string[8];
        if(!EncodeTrigger(0,0,0,60,2,4,pins).SequenceEqual(new byte[]{84,78,84,82,1,0,60,2}))throw new InvalidDataException();
        pins[1]="Trigger, CAM/HOME sensor";
        foreach(var (system,id) in new[]{(4,128),(41,3),(81,36)}){
            foreach(var pair in new[]{(1,2),(8,7),(3,6)}){
                string[] inputs=new string[8];
                inputs[pair.Item1-1]="Trigger, TRIGGER sensor";
                void Reject(){
                    try{EncodeTrigger(system,0,0,60,2,4,inputs);}
                    catch(InvalidOperationException){return;}
                    throw new InvalidDataException("Trigger/Home routing");
                }
                Reject();
                inputs[pair.Item2-1]="Trigger, CAM/HOME sensor";
                var (a,b)=system==4?pair:(pair.Item2,pair.Item1);
                if(!EncodeTrigger(system,0,0,60,2,4,inputs).SequenceEqual(new byte[]{84,78,84,82,(byte)a,(byte)b,(byte)id,255}))
                    throw new InvalidDataException("Trigger/Home packet");
                inputs[3]="Trigger, CAM/HOME sensor";
                Reject();
            }
        }
        VerifyMultitooth(pins);
        var key=EncodeTrigger(3,0,5,12,0,4,pins);
        if(!key.SequenceEqual(new byte[]{84,78,69,88,33,125,0,12}))throw new InvalidDataException();
        byte[] body=new byte[2056];
        "TNNOTE01"u8.CopyTo(body);
        body[20]=1;key.CopyTo(body,24);body[32]=3;body[33]=132;body[35]=1;
        var board=new ProteusUsb.Identity("0.1.15",new string('0',24));
        var packet=ProteusUsb.Frame(body);
        if(ProteusUsb.ParseTdc(board,packet).Payload[9]!=132)throw new InvalidDataException();
        Array.Clear(body,24,12);
        var shared=ProteusUsb.ParseTdc(new ProteusUsb.Identity("0.1.42",board.Serial),ProteusUsb.Frame(body));
        if(shared.Revision!=1 || shared.Payload.Any(b=>b!=0))throw new InvalidDataException("Output-only revision");
        "TNERROR1"u8.CopyTo(body);
        try{ProteusUsb.ParseTdc(board,ProteusUsb.Frame(body));throw new Exception("TDC error accepted");}
        catch(InvalidDataException ex)when(ex.Message.Contains("TNERROR1")){}
        packet[32]^=1;
        try{ProteusUsb.ParseTdc(board,packet);}catch(InvalidDataException){return;}
        throw new InvalidDataException("TDC CRC");
    }

    static void VerifyMultitooth(string[] pins)
    {
        void Reject(Action action){
            try{action();}catch(InvalidOperationException){return;}
            throw new InvalidDataException("Invalid Multitooth accepted");
        }
        byte[] Key(int m,int n,string[] input)=>EncodeTrigger(3,0,m,n,0,4,input);
        void Packet(int m,int n,string[] input,params byte[] expected){
            var bytes=Key(m,n,input);
            if(!bytes.SequenceEqual(expected))throw new InvalidDataException("Multitooth packet "+m);
            var body=new byte[2056];
            "TNNOTE01"u8.CopyTo(body);
            body[20]=1;bytes.CopyTo(body,24);body[32]=28;body[33]=31;body[34]=1;body[35]=1;
            var board=new ProteusUsb.Identity("0.1.17",new string('0',24));
            if(!ProteusUsb.ParseTdc(board,ProteusUsb.Frame(body)).Payload.SequenceEqual(body.Skip(24).Take(12)))
                throw new InvalidDataException("Multitooth TDC readback");
        }
        foreach(int mode in new[]{1,2,3,7}){
            Reject(()=>CheckMultiFirmware(mode,new Version(0,1,16)));
            CheckMultiFirmware(mode,new Version(0,1,17));
            Reject(()=>Key(mode,mode==2?2:12,new string[8]));
        }
        foreach(int id in new[]{0,1,2,3,5,7})
            if(MultiId(MultiIndex(id))!=id)throw new InvalidDataException("Multitooth storage");
        foreach(int id in new[]{4,6}){
            if(MultiIndex(id)!=-1)throw new InvalidDataException("Retired Multitooth");
            Reject(()=>CheckMultiFirmware(id,new Version(0,1,17)));
        }
        foreach(var (count,profile) in new[]{(6,39),(8,65)}){
            var ford=EncodeTrigger(19,0,-1,0,0,count,new string[8]);
            if(!ford.SequenceEqual(new byte[]{84,78,84,82,1,0,(byte)profile,255}))throw new InvalidDataException("Ford PIP");
            Reject(()=>EncodeTrigger(19,0,-1,0,0,count,pins));
        }
        Reject(()=>EncodeTrigger(19,0,-1,0,0,4,new string[8]));
        foreach(var (system,profile) in new[]{(28,46),(29,139),(32,37),(43,138),(50,136),(70,135),(93,137)}){
            Reject(()=>CheckWheelFirmware(system,new Version(0,1,17)));
            CheckWheelFirmware(system,new Version(0,1,18));
            var signals=new string[8];signals[6]="Trigger, TRIGGER sensor";
            if(system!=28)Reject(()=>EncodeTrigger(system,0,0,0,0,4,signals));
            signals[2]="Trigger, CAM/HOME sensor";
            if(system==28){
                if(!EncodeTrigger(system,0,0,0,0,4,signals).SequenceEqual(new byte[]{84,78,84,82,7,3,139,255}))
                    throw new InvalidDataException("K20 12+1 / 4+1");
                signals[2]="";
            }
            var wire=EncodeTrigger(system,0,0,0,0,4,signals);
            if(!wire.SequenceEqual(new byte[]{84,78,84,82,(byte)(system==32?3:7),
                (byte)(system==28?0:system==32?7:3),(byte)profile,255}))
                throw new InvalidDataException("Trigger profile "+system);
        }
        foreach(int s in new[]{2,33,44,51}){
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,18)));
            CheckWheelFirmware(s,new Version(0,1,19));
        }
        var crankOnly=new string[8];
        foreach(var (system,id) in new[]{(6,187),(56,188),(66,189),(91,190),(92,191)}){
            var routePins=new string[8];
            int primary=system==6?7:1;
            routePins[primary-1]="Trigger, TRIGGER sensor";
            Reject(()=>CheckWheelFirmware(system,new Version(0,1,32)));
            CheckWheelFirmware(system,new Version(0,1,33));
            if(!TdcKey(system,0,0,0,0,4,routePins).SequenceEqual(new byte[]{84,78,84,82,(byte)primary,0,(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.33");
            routePins[1]="Trigger, CAM/HOME sensor";
            Reject(()=>TdcKey(system,0,0,0,0,4,routePins));
        }
        foreach(int retired in new[]{7,8,9,12,13,15,16,17,18,22,23,24,25,26,31,34,36,37,38,40,44,46,47,49,57,58,59,60,61,63,67,72,73,75,78,79,80,85,87,89,90,95,96,97,98,99,100,101,102,103,104,105,106,107,108,109})
            Reject(()=>TdcKey(retired,0,0,0,0,4,crankOnly));
        if(TdcKey(28,0,0,0,0,4,pins)[6]!=139)throw new InvalidDataException("K20 CAM");
        var viper=EncodeTrigger(14,0,0,0,0,4,pins);
        Reject(()=>CheckPhaseFirmware(viper,new Version(0,1,30)));
        CheckPhaseFirmware(viper,new Version(0,1,31));
        if(!viper.SequenceEqual(new byte[]{84,78,84,82,1,2,186,255}))
            throw new InvalidDataException("Trigger 0.1.31");
        foreach(var (s,id) in new[]{(51,183),(55,184),(62,185)}){
            CheckPhaseFirmware(EncodeTrigger(s,0,0,0,0,4,crankOnly),new Version(0,1,29));
            var route=EncodeTrigger(s,0,0,0,0,4,pins);
            Reject(()=>CheckPhaseFirmware(route,new Version(0,1,29)));
            CheckPhaseFirmware(route,new Version(0,1,30));
            if(!route.SequenceEqual(new byte[]{84,78,84,82,1,2,(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.30");
        }
        foreach(var (s,id) in new[]{(35,178),(45,179),(52,180),(53,181),(54,182)}){
            var signals=new string[8];
            if(s==35){
                Reject(()=>EncodeTrigger(s,0,0,0,0,4,pins));
                signals[6]="Trigger, TRIGGER sensor";
                signals[7]="Trigger, CAM/HOME sensor";
                Reject(()=>EncodeTrigger(s,0,0,0,0,4,signals));
                signals[7]="";
            }
            CheckPhaseFirmware(EncodeTrigger(s,0,0,0,0,4,signals),new Version(0,1,28));
            signals[1]="Trigger, CAM/HOME sensor";
            var route=EncodeTrigger(s,0,0,0,0,4,signals);
            Reject(()=>CheckPhaseFirmware(route,new Version(0,1,28)));
            CheckPhaseFirmware(route,new Version(0,1,29));
            if(!route.SequenceEqual(new byte[]{84,78,84,82,(byte)(s==35?7:1),2,(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.29");
        }
        Reject(()=>EncodeTrigger(39,1,0,0,0,4,crankOnly));
        foreach(var (s,id) in new[]{(39,174),(88,175),(64,176),(65,177)}){
            var route=EncodeTrigger(s,s==39?1:0,0,0,0,4,pins);
            Reject(()=>CheckPhaseFirmware(route,new Version(0,1,27)));
            CheckPhaseFirmware(route,new Version(0,1,28));
            CheckPhaseFirmware(EncodeTrigger(s,0,0,0,0,4,crankOnly),new Version(0,1,27));
            if(!route.SequenceEqual(new byte[]{84,78,84,82,1,2,(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.28");
        }
        foreach(var (s,id) in new[]{(8,170),(14,171),(15,171),(61,172),(85,173)}){
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,26)));
            CheckWheelFirmware(s,new Version(0,1,27));
            if(s!=14)Reject(()=>EncodeTrigger(s,0,0,0,0,4,pins));
            if(!EncodeTrigger(s,0,0,0,0,4,crankOnly).SequenceEqual(new byte[]{84,78,84,82,1,0,(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.27");
        }
        foreach(var (s,id) in new[]{(10,166),(16,167),(30,168),(90,169)}){
            bool paired=s is 10 or 30;
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,25)));
            CheckWheelFirmware(s,new Version(0,1,26));
            Reject(()=>EncodeTrigger(s,0,0,0,0,4,paired?crankOnly:pins));
            if(!EncodeTrigger(s,0,0,0,0,4,paired?pins:crankOnly).SequenceEqual(new byte[]{84,78,84,82,1,(byte)(paired?2:0),(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.26");
        }
        foreach(var (s,id) in new[]{(21,162),(22,163),(23,164),(88,165)}){
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,24)));
            CheckWheelFirmware(s,new Version(0,1,25));
            if(s!=88)Reject(()=>EncodeTrigger(s,0,0,0,0,4,s==21?crankOnly:pins));
            if(!EncodeTrigger(s,0,0,0,0,4,s==21?pins:crankOnly).SequenceEqual(new byte[]{84,78,84,82,1,(byte)(s==21?2:0),(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.25");
        }
        foreach(var (s,id) in new[]{(52,158),(53,159),(54,160),(64,161)}){
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,23)));
            CheckWheelFirmware(s,new Version(0,1,24));
            if(!EncodeTrigger(s,0,0,0,0,4,crankOnly).SequenceEqual(new byte[]{84,78,84,82,1,0,(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.24");
        }
        foreach(var (s,id) in new[]{(35,154),(45,155),(62,156),(65,157)}){
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,22)));
            CheckWheelFirmware(s,new Version(0,1,23));
            var signals=new string[8];
            if(s==35){
                Reject(()=>EncodeTrigger(s,0,0,0,0,4,signals));
                signals[6]="Trigger, TRIGGER sensor";
            }
            if(!EncodeTrigger(s,0,0,0,0,4,signals).SequenceEqual(new byte[]{84,78,84,82,(byte)(s==35?7:1),0,(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.23");
            signals[1]="Trigger, CAM/HOME sensor";
        }
        foreach(var (s,id) in new[]{(42,150),(71,151),(82,152),(73,153)}){
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,21)));
            CheckWheelFirmware(s,new Version(0,1,22));
            Reject(()=>EncodeTrigger(s,0,0,0,0,4,s==73?pins:crankOnly));
            if(!EncodeTrigger(s,0,0,0,0,4,s==73?crankOnly:pins).SequenceEqual(new byte[]{84,78,84,82,1,(byte)(s==73?0:2),(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.22");
        }
        foreach(var (s,id) in new[]{(11,6),(12,148),(55,142),(69,149)}){
            Reject(()=>CheckWheelFirmware(s,new Version(0,1,20)));
            CheckWheelFirmware(s,new Version(0,1,21));
            if(s is not (51 or 55))Reject(()=>EncodeTrigger(s,0,0,0,0,4,pins));
            var signals=new string[8];
            if(s==69){
                signals[6]="Trigger, TRIGGER sensor";
                Reject(()=>EncodeTrigger(s,0,0,0,0,4,signals));
                signals[1]="Trigger, CAM/HOME sensor";
            }
            if(!EncodeTrigger(s,0,0,0,0,4,signals).SequenceEqual(new byte[]{84,78,84,82,(byte)(s==69?7:1),(byte)(s==69?2:0),(byte)id,255}))
                throw new InvalidDataException("Trigger 0.1.21");
        }
        if(!EncodeTrigger(2,1,0,60,2,4,pins).SequenceEqual(new byte[]{84,78,69,88,33,140,2,60}) ||
           !EncodeTrigger(2,0,0,36,1,4,crankOnly).SequenceEqual(new byte[]{84,78,69,88,1,140,1,36}) ||
           !EncodeTrigger(33,0,0,0,0,6,pins).SequenceEqual(new byte[]{84,78,84,82,1,2,143,255}))
            throw new InvalidDataException("Trigger 0.1.19");
        Reject(()=>EncodeTrigger(2,1,0,60,2,4,crankOnly));
        Reject(()=>EncodeTrigger(2,0,0,60,2,4,pins));
        Reject(()=>EncodeTrigger(2,2,0,60,2,4,pins));
        Reject(()=>EncodeTrigger(2,1,0,6,3,4,pins));
        Reject(()=>EncodeTrigger(33,0,0,0,0,6,crankOnly));
        foreach(var (s,id) in new[]{(44,141),(51,142),(20,144),(39,145),(95,146),(96,147)}){
            if(id>=144){
                Reject(()=>CheckWheelFirmware(s,new Version(0,1,19)));
                CheckWheelFirmware(s,new Version(0,1,20));
            }
            if(s is not (51 or 55))Reject(()=>EncodeTrigger(s,0,0,0,0,4,pins));
            if(!EncodeTrigger(s,0,0,0,0,4,crankOnly).SequenceEqual(new byte[]{84,78,84,82,1,0,(byte)id,255}))
                throw new InvalidDataException("Crank only");
        }
        Packet(0,12,pins,84,78,84,82,1,2,12,0);
        Packet(1,2,pins,84,78,69,88,33,129,0,2);
        Packet(1,180,pins,84,78,69,88,33,129,0,180);
        Packet(2,2,pins,84,78,84,82,1,2,130,255);
        Packet(3,12,pins,84,78,84,82,1,2,131,255);
        foreach(var (m,n) in new[]{(1,1),(1,181),(2,12),(3,2),(4,12),(6,12),(7,100)})
            Reject(()=>Key(m,n,pins));
        var bmw=new string[8];
        bmw[6]="Trigger, TRIGGER sensor";bmw[7]="Trigger, CAM/HOME sensor";
        Reject(()=>Key(7,100,bmw));
        bmw[0]="Trigger, CAM+HOME dual sensor, cam sensor";
        Packet(7,100,bmw,84,78,69,88,135,134,1,100);
        Reject(()=>Key(7,181,bmw));Reject(()=>Key(7,5,bmw));Reject(()=>Key(3,12,bmw));
        (bmw[6],bmw[7])=(bmw[7],bmw[6]);
        bmw[5]=bmw[0];Reject(()=>Key(7,100,bmw));bmw[0]="";
        Packet(7,180,bmw,84,78,69,88,120,134,6,180);
    }

    void BindTdc(Panel page,string[] pins,Control engine,string lang){
        bool busy=false;
        string T(string en,string pt,string de)=>lang switch{"pt"=>pt,"de"=>de,_=>en};
        var tip=new ToolTip();
        page.Disposed+=(_,_)=>tip.Dispose();
        Control Field(string name)=>page.Controls.Find(name,true).Single();
        var angle=(NumericUpDown)Field("trFirst");
        var position=(ComboBox)Field("trPosition");
        string help=T("Ctrl+S save TDC to ECU · Ctrl+R read TDC","Ctrl+S gravar PMS na ECU · Ctrl+R ler PMS","Strg+S OT speichern · Strg+R OT lesen");
        tip.SetToolTip(angle,help);
        foreach(Control child in angle.Controls)tip.SetToolTip(child,help);
        KeyDown+=async (_,e)=>{
            if(!page.Visible || !page.Enabled || !e.Control || e.Alt || e.Shift || e.KeyCode is not (Keys.S or Keys.R)) return;
            e.SuppressKeyPress=true;
            if(busy || Flashing)return;
            bool save=e.KeyCode==Keys.S;
            var board=target;
            if(board==null || !Version.TryParse(board.Firmware,out var version) || version<new Version(0,1,14)){
                MessageBox.Show(this,T("Connect Proteus 0.1.14 or later.","Liga a Proteus com firmware 0.1.14 ou superior.","Proteus ab Firmware 0.1.14 verbinden."));return;
            }
            busy=true;
            try{
                int Pick(string n){
                    int index=((ComboBox)Field(n)).SelectedIndex;
                    if(n!="trDecoder")return index;
                    int id=DecoderId(index);
                    if(id<0)throw new InvalidOperationException("F11 · Trigger system");
                    return id;
                }
                int Number(string n)=>(int)((NumericUpDown)Field(n)).Value;
                int system=Pick("trDecoder");
                if(system==4 && version<new Version(0,1,16))throw new InvalidOperationException("Alternating Trig/Home · 0.1.16");
                CheckWheelFirmware(system,version);
                if(system==19 && version<new Version(0,1,15))throw new InvalidOperationException("Ford TFI Signature PIP · Proteus ≥ 0.1.15");
                if(system==3)CheckMultiFirmware(MultiId(Pick("trMulti")),version);
                byte[] Key()=>TdcKey(Pick("trDecoder"),Pick(system==39?"trLotusHome":"trHome"),MultiId(Pick("trMulti")),Number("trCount"),Number("trMissing"),
                    ((ComboBox)engine.Controls.Find("count",true).Single()).SelectedIndex+1,pins);
                var key=Key();
                CheckPhaseFirmware(key,version);
                int value=(int)(angle.Value*10),flip=system<=3?position.SelectedIndex:0;
                if(save && value is <0 or >=7200)throw new InvalidOperationException("0.0 – 719.9°");
                bool Current()=>!IsDisposed && !Flashing && page.Visible && board==target && system==Pick("trDecoder") &&
                    value==(int)(angle.Value*10) && flip==(system<=3?position.SelectedIndex:0) && key.SequenceEqual(Key());
                var record=await Task.Run(()=>Usb.TransferTdc(board,key));
                if(!Current())return;
                if(!save && (record.Revision==0 || !record.Payload.AsSpan(0,8).SequenceEqual(key) ||
                    (system>3 && record.Payload[10]!=0)))throw new InvalidOperationException(T("No matching TDC","Sem PMS compatível","Kein passender OT"));
                int offset=save?value:BinaryPrimitives.ReadUInt16BigEndian(record.Payload.AsSpan(8));
                int phase=save?flip:record.Payload[10];
                string diagnostic="";
                if(!save && version>=new Version(0,1,35)){
                    byte[] Plan(){
                        int Choice(string name)=>((ComboBox)engine.Controls.Find(name,true).Single()).SelectedIndex;
                        var rows=Enumerable.Range(0,Choice("count")+1);
                        return ProteusUsb.CylinderPlan(Choice("engineType"),rows.Select(i=>Choice("fire"+i)+1).ToArray(),
                            Choice("angleMode")==1?rows.Select(i=>((NumericUpDown)engine.Controls.Find("angle"+i,true).Single()).Value).ToArray():null);
                    }
                    var plan=Plan();
                    var sample=plan.Length==0?Array.Empty<byte>():await Task.Run(()=>Usb.CylinderRead(board,record,plan));
                    if(!Current() || !plan.SequenceEqual(Plan()))return;
                    diagnostic=sample.Length==0?T("Cylinder reference unavailable","Referência de cilindro indisponível","Zylinderreferenz fehlt"):
                        sample[0]==0?T("No sync","Sem sincronismo","Nicht synchron"):
                        sample[0]==1?T("720° phase required","Falta fase de 720°","720° Phase fehlt"):
                        T("Calculated TDC at last edge","PMS calculado no último impulso","Berechneter OT bei letzter Flanke")+
                        $" · #{sample[1]} +{BinaryPrimitives.ReadUInt32BigEndian(sample.AsSpan(8))/100m:F2}° → #{sample[2]} −{BinaryPrimitives.ReadUInt32BigEndian(sample.AsSpan(12))/100m:F2}°";
                }
                string question=save?T("Stopped bench only. Select inputs and replace ECU calibration?","Só em bancada, com o motor parado. Selecionar entradas e substituir a calibração na ECU?","Nur am Prüfstand bei Motorstillstand. Eingänge auswählen und Kalibrierung ersetzen?"):
                    T("Load into local settings?","Carregar nas definições locais?","Lokal übernehmen?");
                string inputs=string.Join(", ",pins.Select((s,i)=>(s,i)).Where(x=>x.s?.StartsWith("Trigger,")==true).Select(x=>PulsePins[x.i].Kind+" "+x.s));
                if(!pins.Contains("Trigger, TRIGGER sensor")) inputs="D1 Trigger "+inputs;
                string pattern=Trigger_decs[system];
                if(PassiveWheel(system)){
                    pattern+=" · "+T("Passive diagnostics","Diagnóstico passivo","Passive Diagnose");
                    if(system==2)pattern+=" · "+Number("trCount")+"-"+Number("trMissing")+" · "+Trigger_homes[Pick("trHome")];
                    if(system is 8 or 14 or 15 or 61 or 85)pattern+=" · "+T("Experimental","Experimental","Experimentell");
                    if(system==61)pattern+=" · "+T("GM LT1 low-resolution track only","Só pista de baixa resolução GM LT1","Nur GM LT1 mit niedriger Auflösung");
                    if(system is 85 or 90 or 11 or 12)pattern+=" · "+T("Cam on TRIGGER","Cames em TRIGGER","Nockenwelle an TRIGGER");
                    if(system==62)pattern+=key[6]==185?" · Tiida (16 × 2)":" · QR25 (16 × 2)";
                    if(system==66)pattern+=" · "+T("RPM only","Só RPM","Nur Drehzahl");
                    else if(system is 6 or 56 or 91 or 92)pattern+=" · "+T("Crank only","Só cambota","Nur Kurbelwelle")+(system==91?" ↓":" ↑");
                    else if(system==28 && key[6]==139)pattern+=" · 12+1 / CAM 4+1";
                    else if(key[6] is >=174 and <=186 && key[7]==255)
                        pattern+=" · "+T("Experimental relative phase","Fase relativa experimental","Experimentelle relative Phase")+" · CAM/HOME";
                    else if(system is 14 or 15 or 52 or 53 or 54 or 35 or 62 or 65)pattern+=" · "+T("RPM only","Só RPM","Nur Drehzahl");
                    else if(system is 8 or 16 or 22 or 23 or 88 or 64 or 45 or 73 or 55 or 20 or 39 or 95 or 96 or 28 or 44 or 51)pattern+=" · "+T("Crank only","Só cambota","Nur Kurbelwelle");
                    if(system is 71 or 82 or 50 or 69 or 70 or 93)pattern+=" · "+T("Symmetric + 1 cam pulse","Simétrico + 1 impulso de cames","Symmetrisch + 1 Nockenwellenimpuls");
                }
                if(system==19)pattern+=" · TFI Signature PIP · "+(key[6]==39?"6":"8")+" cyl";
                if(system==3)pattern+=" · "+Trigger_multi[Pick("trMulti")]+" · Teethcount "+Number("trCount");
                if(diagnostic.Length>0)question=diagnostic+"\n"+question;
                if(MessageBox.Show(this,$"{board.Serial}\n{pattern} · {inputs}\n{offset/10m:F1}° BTDC · +{phase*360}°\n{question}",
                    "Trigger/Home",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes || !Current())return;
                if(save){
                    byte[] payload=[..key,(byte)(offset>>8),(byte)offset,(byte)phase,1];
                    var verified=await Task.Run(()=>Usb.TransferTdc(board,key,new(record.Revision,payload)));
                    if(!IsDisposed)MessageBox.Show(this,T("TDC record saved","Registo de PMS gravado","OT-Daten gespeichert")+" · "+board.Serial+" · "+verified.Revision);
                }else{
                    angle.Value=offset/10m;
                    if(system<=3)position.SelectedIndex=phase;
                }
            }catch(Exception ex){
                if(!IsDisposed)MessageBox.Show(this,T("TDC operation not confirmed","Operação de PMS não confirmada","OT-Vorgang nicht bestätigt")+"\n"+ex.Message,"Trigger/Home");
            }finally{busy=false;}
        };
    }
}
