using System.Buffers.Binary;
using System.Text.Json;
namespace Tunuino;
internal sealed partial class StartWindow
{
    byte[] MenuCalibration(Dictionary<string,decimal>? currentFuel=null,Dictionary<string,decimal>? currentIgnition=null){
        if(preferenceFile==null)throw new InvalidDataException("Save settings first");
        Dictionary<string,decimal> Menu(string name){
            var file=Path.ChangeExtension(preferenceFile,name+".json");
            if(!File.Exists(file))throw new InvalidDataException("Save "+name+" first");
            return JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(file))??throw new InvalidDataException(name);
        }
        int[] Limit(string name,string magic){
            var file=Path.ChangeExtension(preferenceFile,name+"-table-v2.bin");
            if(!File.Exists(file))throw new InvalidDataException("Save Limits / "+name+" first");
            var b=File.ReadAllBytes(file);
            if(b.Length<32||b.Length%4!=0||System.Text.Encoding.ASCII.GetString(b,0,8)!=magic)throw new InvalidDataException(name);
            return Enumerable.Range(0,(b.Length-8)/4).Select(i=>BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(8+4*i))).ToArray();
        }
        var fuel=currentFuel??Menu("injection");var ignition=currentIgnition??Menu("ignition-settings");
        var rev=Limit("rev","TNREV002");var boost=Limit("boost","TNBC0002");
        if(rev[0]!=0||rev[5]!=0||rev[1] is <1 or >30000||boost.Length!=38||boost[0] is <1 or >2||boost[1]!=0||boost[2] is <1 or >10000)
            throw new InvalidDataException("Requires single fixed RPM and enabled fixed Boost cut");
        return PackMenus(fuel,ignition,rev[1],boost[2]);
    }
    static byte[] PackMenus(Dictionary<string,decimal> fuel,Dictionary<string,decimal> ignition,int rpm,int map){
        decimal Read(Dictionary<string,decimal> d,string key)=>d.TryGetValue(key,out var v)?v:throw new InvalidDataException("Missing "+key);
        decimal F(string key)=>Read(fuel,key);
        decimal I(string key)=>Read(ignition,key);
        if(fuel.Keys.Any(k=>k.StartsWith("injector:",StringComparison.Ordinal))||
           F("inj2")!=0||F("inj3")!=6||F("inj4")!=1||F("inj5")!=1||F("inj6")!=0||
           F("inj12")!=0||F("inj18")!=1||F("inj19")!=1||F("inj21")!=0||F("inj26")!=0||
           F("inj32")!=0||F("inj36")!=0||F("inj37")!=0||F("inj39") is not (0 or 1)||F("inj40") is not (0 or 1))
            throw new InvalidDataException("Fuel general · requires manual, sequential 720°, VE, MAP, Lambda, fixed flow, voltage list, no staging or adders");
        if(I("igType")!=3||I("igMode")!=0||I("igPolarity")!=0||I("igBank")!=0||I("igLock")!=0||I("igCrankMode")!=0)
            throw new InvalidDataException("Ignition · requires sequential, normal polarity, time dwell, fixed cranking angle, no lock or dual bank");
        if(F("fuelDensity")<=0||F("injMaxPulse")<=0||F("injOff")<=0||I("coilMax")<=0||I("coilOff")<=0)
            throw new InvalidDataException("Set fuel density, pulse, dwell and minimum off times");
        var p=new byte[256];
        int Exact(decimal v)=>v==decimal.Truncate(v)?checked((int)v):throw new InvalidDataException("Unsupported precision in fuel or ignition settings");
        void U(int a,decimal v)=>BinaryPrimitives.WriteUInt16BigEndian(p.AsSpan(a),checked((ushort)Exact(v)));
        void W(int a,decimal v)=>BinaryPrimitives.WriteInt32BigEndian(p.AsSpan(a),Exact(v));
        "IC02"u8.CopyTo(p);p[4]=p[5]=1;p[6]=6;p[7]=(byte)F("inj40");
        W(8,F("inj25"));W(12,F("inj30"));W(16,F("injMaxPulse")*1000);W(20,I("coilMax")*1000);
        W(24,6);W(124,6);W(176,6);
        for(int j=0;j<6;j++){
            W(28+8*j,F("deadV"+j)*1000);W(32+8*j,F("deadMs"+j)*1000);
            W(128+8*j,I("igVoltageX"+j)*1000);
            W(132+8*j,decimal.Round(I("igTime")*I("igVoltageValue"+j)*10));
            W(180+8*j,I("igMapX"+j)*1000);W(184+8*j,I("igMapValue"+j)*10);
        }
        int previous=-1;
        for(int j=0;j<8;j++){
            U(76+j*4,F("angleR"+j));
            int a=(Exact(F("angleY"+j)*(F("inj39")==0?10:-10))%7200+7200)%7200;
            if(previous>=0&&Math.Abs(a-previous)>3600)throw new InvalidDataException("Injection curve crosses angle wrap");
            U(78+j*4,a);previous=a;
        }
        U(108,F("inj8") switch{0=>14700,1=>9000,2=>9700,3=>10200,4=>6400,_=>throw new InvalidDataException("Select fixed AFR fuel")});
        U(110,F("fuelDensity"));U(112,rpm);U(114,F("injOff")*1000);U(116,I("coilOff")*1000);U(118,map);
        U(120,I("igMax")*10);U(122,I("igDelay"));W(228,I("igFixed")*100);"PC65"u8.CopyTo(p.AsSpan(232));
        return p;
    }
    internal static void VerifyActuators(){
        VerifyMenuSync();
        var f=new Dictionary<string,decimal>{{"fuelDensity",750},{"injMaxPulse",20},{"injOff",1}};
        var i=new Dictionary<string,decimal>{{"coilMax",5},{"coilOff",2},{"igType",3},{"igTime",2},{"igMax",180}};
        foreach(var k in new[]{2,6,8,12,21,26,32,36,37,39,40})f["inj"+k]=0;
        foreach(var k in new[]{4,5,18,19})f["inj"+k]=1;
        f["inj3"]=6;f["inj25"]=400;f["inj30"]=300;
        foreach(var k in new[]{"Mode","Polarity","Bank","Lock","CrankMode","Delay","Fixed"})i["ig"+k]=0;
        for(int j=0;j<8;j++){
            f["angleR"+j]=1000+j*500;f["angleY"+j]=j;
            f["deadV"+j]=8+j;f["deadMs"+j]=1;
            i["igVoltageX"+j]=8+j;i["igMapX"+j]=20+j;
            i["igVoltageValue"+j]=110;i["igMapValue"+j]=100;
        }
        var p=PackMenus(f,i,6000,2000);
        if(ProfileInt(p,8)!=400||ProfileInt(p,132)!=2200||p[107]!=70||BinaryPrimitives.ReadUInt16BigEndian(p.AsSpan(112))!=6000)
            throw new InvalidDataException("Menu transfer");
        i["igPolarity"]=1;
        try{PackMenus(f,i,6000,2000);}catch(InvalidDataException){return;}
        throw new Exception("Inverted polarity accepted");
    }
}
internal sealed partial class ProteusUsb
{
    internal string[] CheckEngineTransfer(Identity board,byte[] next,bool includeStored){
        lock(gate){
            var errors=new List<string>();
            var engine=SyncRead(board,3);
            byte[] Read(string tag,string reply){
                var p=new byte[BodySize];
                System.Text.Encoding.ASCII.GetBytes(tag).CopyTo(p,0);
                FrameworkApi.FromHexString(board.Serial).CopyTo(p,8);
                if(port==null||paused)throw new IOException("USB offline");
                var b=CheckFrame(board,Query(port,p,BodySize+6,5000),reply);
                if(BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(20))!=engine.Revision)
                    throw new IOException("ECU changed · retry");
                return b;
            }
            if(next[4]!=0)errors.Add("Engine settings · requires four-stroke piston engine");
            if(next[136]==0)errors.Add("Engine settings · select and calibrate IAT");
            if(includeStored&&!engine.Data.SequenceEqual(next))errors.Add("Engine settings · PC and ECU differ");
            if(includeStored&&!SyncRead(board,5).Data.AsSpan(0,4).SequenceEqual("IC02"u8))
                errors.Add("Fuel / Ignition · no paired settings stored");
            var wb=SyncRead(board,4).Data;
            if(!wb.AsSpan(0,4).SequenceEqual("WB01"u8)||wb[6]==0)
                errors.Add("MAP / Lambda · missing calibration or supply selection");
            else if(next[196]!=0&&(next[196]==wb[4]+1||next[196]==wb[5]+1))
                errors.Add("TPS input conflicts with MAP / Lambda");
            var t=Read("TNTDGET1","TNNOTE01");
            if(!t.AsSpan(24,4).SequenceEqual("TNTR"u8)||t[35]!=1||(t[28]&64)!=0||
               !(t[30]==60&&t[31]==2||t[30]==36&&t[31]==1))
                errors.Add("F11 · requires saved 60-2 or 36-1 and TDC");
            if((t[29]&127)==0||(t[28]&63)==0||(t[29]&127)==(t[28]&63))
                errors.Add("F11 · select distinct Trigger and Home inputs");
            var oc=Read("TNOCGET1","TNOCLIN1");
            if(!oc.AsSpan(24,4).SequenceEqual("OC01"u8)||oc.Skip(60).Take(44).Any(x=>x!=0))
                errors.Add("Output Config · requires automatic GP / INJ / IGN assignments");
            var modes=Read("TNOMGET1","TNOMLIN1");
            if(!modes.AsSpan(24,12).SequenceEqual(new byte[]{79,77,48,49,7,5,12,1,2,2,16,3}))
                errors.Add("Output Modes · incompatible with Proteus v0.7");
            for(int j=0;j<3;j++){
                var map=SyncRead(board,j);
                if(map.Revision!=engine.Revision)throw new IOException("ECU changed · retry");
                if(map.Data.All(x=>x==0))errors.Add("Missing map · "+new[]{"VE","Lambda","Ignition"}[j]);
            }
            return errors.ToArray();
        }
    }
    internal void SaveEngineTune(Identity board,byte[] baseline,byte[] next,byte[] ic){
        lock(gate){
            var problems=CheckEngineTransfer(board,next,false);
            if(problems.Length!=0)throw new InvalidDataException(string.Join("\n",problems));
            var before=SyncRead(board,3);
            if(!before.Data.SequenceEqual(baseline)||port==null||paused)throw new IOException("USB · Engine changed · read again");
            var p=new byte[BodySize];
            "TNECTPUT"u8.CopyTo(p);FrameworkApi.FromHexString(board.Serial).CopyTo(p,8);
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(20),before.Revision);
            Array.Copy(next,0,p,24,256);Array.Copy(ic,0,p,280,256);
            var ack=CheckFrame(board,Query(port,p,BodySize+6,8000),"TNECTACK");
            var es=SyncRead(board,3);var saved=SyncRead(board,5);
            if(!ack.AsSpan(24,512).SequenceEqual(p.AsSpan(24,512))||es.Revision!=before.Revision+1||
               saved.Revision!=es.Revision||BinaryPrimitives.ReadUInt32LittleEndian(ack.AsSpan(20))!=es.Revision||
               !es.Data.SequenceEqual(next)||!saved.Data.AsSpan(0,256).SequenceEqual(ic))
                throw new IOException("Engine / fuel / ignition · flash verification failed");
        }
    }
}