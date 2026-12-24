using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record Tdc(uint Revision, byte[] Payload);
    internal static Tdc ParseTdc(Identity board,byte[] packet)
    {
        if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException();
        var body=packet.AsSpan(2,BodySize);
        if(!body.StartsWith("TNNOTE01"u8) || FrameworkApi.ToHexString(body[8..20])!=board.Serial ||
           Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2)) ||
           body[36..].ContainsAnyExcept((byte)0)) throw new InvalidDataException("TDC response rejected");
        uint revision=BinaryPrimitives.ReadUInt32LittleEndian(body[20..]);
        if(revision==0 ? body[24..36].ContainsAnyExcept((byte)0) :
           body[35]!=1 || body[34]>1 || BinaryPrimitives.ReadUInt16BigEndian(body[32..])>=7200)
            throw new InvalidDataException();
        return new(revision,body[24..36].ToArray());
    }
    internal Tdc TransferTdc(Identity board,byte[] key,Tdc? edit=null)
    {
        lock(gate){
            var state=Poll();
            if(state.Board!=board || port==null || state.Access is {Open:false})
                throw new IOException("USB / ECU lock");
            var connection=port;
            Tdc Exchange(Tdc? write){
                byte[] request=new byte[BodySize];
                (write==null?"TNTDGET1"u8:"TNTDPUT1"u8).CopyTo(request);
                FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);
                if(write!=null){
                    BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(20),write.Revision);
                    write.Payload.CopyTo(request,24);
                }
                return ParseTdc(board,Query(connection,request,BodySize+6,6000));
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
    internal static byte[] TdcKey(int system,int home,int multi,int count,int missing,int cylinders,string[] pins)
    {
        int Pin(string name){
            var ids=Enumerable.Range(0,pins.Length).Where(i=>pins[i]==name).ToArray();
            if(ids.Length>1) throw new InvalidOperationException(name);
            return ids.Length==0?0:ids[0]+1;
        }
        int p=Pin("Trigger, TRIGGER sensor"),h=Pin("Trigger, CAM/HOME sensor"),
            cam=Pin("Trigger, CAM+HOME dual sensor, cam sensor");
        if(p==0 && string.IsNullOrEmpty(pins[0])) p=1;
        if(p==0 || p==h || (cam!=0 && system!=5)) throw new InvalidOperationException("Pulse Inputs");
        byte[] Request(int primary,int secondary,int teeth,int gaps) =>
            [(byte)'T',(byte)'N',(byte)'T',(byte)'R',(byte)primary,(byte)secondary,(byte)teeth,(byte)gaps];
        if(system==5 && (p,h) is (7,8) or (8,7) && cam is >=1 and <=6)
            return [84,78,65,68,(byte)p,(byte)h,(byte)cam,0];
        if(system==3 && multi==5 && h!=0 && count is >=6 and <=180)
            return [84,78,69,88,(byte)(p|(h<<4)),125,0,(byte)count];
        if(system is 0 or 1 or 3){
            if(count is <6 or >180 || (system==3 ? multi!=0 || h==0 :
                missing is <1 or >3 || count-missing<5 || (system==0 && (home>1 || (home==1)!=(h!=0))) ||
                (system==1 && h!=0))) throw new InvalidOperationException("Trigger/Home");
            return Request(p|(system==1?64:0),h,count,system==3?0:missing);
        }
        // rusEFI-derived combined profiles store the cam track first.
        // Keep the user's TRIGGER on the crank and CAM/HOME on the cam.
        if(system is 4 or 41 or 81){
            if(h==0) throw new InvalidOperationException("Pulse Inputs · Trigger, CAM/HOME sensor");
            return system==4 ? Request(p,h,128,255) : Request(h,p,system==41?3:36,255);
        }
        int id=system switch {
            27 when h==0=>46, 48=>121, 68=>112, 74=>26, 76 when h==0=>111,
            77=>110,83=>12,84=>23,86 when h==0=>95,
            94 when h!=0 && cylinders==4=>122,94 when h!=0 && cylinders==6=>123,
            _=>throw new InvalidOperationException("Trigger/Home")
        };
        return Request(p,h,id,255);
    }

    internal static void VerifyTdc(){
        string[] pins=new string[8];
        if(!TdcKey(0,0,0,60,2,4,pins).SequenceEqual(new byte[]{84,78,84,82,1,0,60,2}))throw new InvalidDataException();
        pins[1]="Trigger, CAM/HOME sensor";
        foreach(var (system,id) in new[]{(4,128),(41,3),(81,36)}){
            foreach(var pair in new[]{(1,2),(8,7),(3,6)}){
                string[] inputs=new string[8];
                inputs[pair.Item1-1]="Trigger, TRIGGER sensor";
                void Reject(){
                    try{TdcKey(system,0,0,60,2,4,inputs);}
                    catch(InvalidOperationException){return;}
                    throw new InvalidDataException("Trigger/Home routing");
                }
                Reject();
                inputs[pair.Item2-1]="Trigger, CAM/HOME sensor";
                var (a,b)=system==4?pair:(pair.Item2,pair.Item1);
                if(!TdcKey(system,0,0,60,2,4,inputs).SequenceEqual(new byte[]{84,78,84,82,(byte)a,(byte)b,(byte)id,255}))
                    throw new InvalidDataException("Trigger/Home packet");
                inputs[3]="Trigger, CAM/HOME sensor";
                Reject();
            }
        }
        var key=TdcKey(3,0,5,12,0,4,pins);
        if(!key.SequenceEqual(new byte[]{84,78,69,88,33,125,0,12}))throw new InvalidDataException();
        byte[] body=new byte[2056];
        "TNNOTE01"u8.CopyTo(body);
        body[20]=1;key.CopyTo(body,24);body[32]=3;body[33]=132;body[35]=1;
        var board=new ProteusUsb.Identity("0.1.15",new string('0',24));
        var packet=ProteusUsb.Frame(body);
        if(ProteusUsb.ParseTdc(board,packet).Payload[9]!=132)throw new InvalidDataException();
        packet[32]^=1;
        try{ProteusUsb.ParseTdc(board,packet);}catch(InvalidDataException){return;}
        throw new InvalidDataException("TDC CRC");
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
                int Pick(string n)=>((ComboBox)Field(n)).SelectedIndex;
                int Number(string n)=>(int)((NumericUpDown)Field(n)).Value;
                int system=Pick("trDecoder");
                if(system==4 && version<new Version(0,1,16))throw new InvalidOperationException("Alternating Trig/Home · 0.1.16");
                if(system==3 && Pick("trMulti")==5 && version<new Version(0,1,15))throw new InvalidOperationException("CBR1000RR · 0.1.15");
                byte[] Key()=>TdcKey(Pick("trDecoder"),Pick("trHome"),Pick("trMulti"),Number("trCount"),Number("trMissing"),
                    ((ComboBox)engine.Controls.Find("count",true).Single()).SelectedIndex+1,pins);
                var key=Key();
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
                string question=save?T("Stopped bench only. Select inputs and replace ECU calibration?","Só em bancada, com o motor parado. Selecionar entradas e substituir a calibração na ECU?","Nur am Prüfstand bei Motorstillstand. Eingänge auswählen und Kalibrierung ersetzen?"):
                    T("Load into local settings?","Carregar nas definições locais?","Lokal übernehmen?");
                string inputs=string.Join(", ",pins.Select((s,i)=>(s,i)).Where(x=>x.s?.StartsWith("Trigger,")==true).Select(x=>PulsePins[x.i].Kind+" "+x.s));
                if(!pins.Contains("Trigger, TRIGGER sensor")) inputs="D1 Trigger "+inputs;
                if(MessageBox.Show(this,$"{board.Serial}\n{Trigger_decs[system]} · {inputs}\n{offset/10m:F1}° BTDC · +{phase*360}°\n{question}",
                    "Trigger/Home",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes || !Current())return;
                if(save){
                    byte[] payload=[..key,(byte)(offset>>8),(byte)offset,(byte)phase,1];
                    var verified=await Task.Run(()=>Usb.TransferTdc(board,key,new(record.Revision,payload)));
                    if(!IsDisposed)MessageBox.Show(this,T("TDC verified","PMS verificado","OT geprüft")+" · "+board.Serial+" · "+verified.Revision);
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
