using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record AlternatorRecord(uint Revision,byte[] Data);
    internal const int AltSize=1915;
    internal static AlternatorRecord ParseAlternator(Identity board,byte[] packet){
        if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException();
        var body=packet.AsSpan(2,BodySize);
        if(!body.StartsWith("TNALLIN1"u8)||FrameworkApi.ToHexString(body.Slice(8,12))!=board.Serial||
           Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2))||
           body[(24+AltSize)..].ContainsAnyExcept((byte)0))throw new InvalidDataException("Alternator USB");
        return new(BinaryPrimitives.ReadUInt32LittleEndian(body[20..]),body.Slice(24,AltSize).ToArray());
    }
    internal AlternatorRecord ExchangeAlternator(Identity board,AlternatorRecord? edit=null){
        lock(gate){
            var state=Poll();
            if(state.Board!=board||port==null||!Version.TryParse(board.Firmware,out var version)||
               version<new Version(0,1,44))throw new IOException("Proteus 0.1.44+");
            byte[] body=new byte[BodySize];
            FrameworkApi.FromHexString(board.Serial).CopyTo(body,8);
            "TNALGET1"u8.CopyTo(body);
            if(edit==null)return ParseAlternator(board,Query(port,body,BodySize+6,6000));
            if(edit.Data.Length!=AltSize)throw new InvalidDataException();
            byte[] put=(byte[])body.Clone();
            "TNALPUT1"u8.CopyTo(put);
            BinaryPrimitives.WriteUInt32LittleEndian(put.AsSpan(20),edit.Revision);
            edit.Data.CopyTo(put,24);
            var ack=ParseAlternator(board,Query(port,put,BodySize+6,8000));
            var check=ParseAlternator(board,Query(port,body,BodySize+6,6000));
            if(!check.Revision.Equals(ack.Revision)||!ack.Data.SequenceEqual(edit.Data)||
                !check.Data.SequenceEqual(edit.Data))throw new InvalidDataException("Alternator readback");
            return check;
        }
    }
}

internal sealed partial class StartWindow
{
    private sealed class AltMapBinding {
        internal Func<AxisMap> Get=null!;
        internal Action<AxisMap> Set=null!;
    }
    private static readonly string[] AltFlags=["altEnabled","altPolarity","altVoltageMode","altDutyMode"];
    private static readonly (string Key,int Scale,int Limit)[] AltNumbers=[
        ("altVoltageFixed",100,65535),("altFrequency",1,65535),("altP",10,65535),
        ("altI",10,65535),("altMin",10,1000),("altDutyFixed",10,1000)];
    private static readonly UTF8Encoding AltUtf8=new(false,true);
    private static byte[] PackAlt(Dictionary<string,decimal> values,AxisMap voltage,AxisMap duty){
        using var buffer=new MemoryStream();
        using var writer=new BinaryWriter(buffer);
        writer.Write(Encoding.ASCII.GetBytes("AL01"));
        int flags=0;
        for(int i=0;i<4;i++){
            decimal v=values[AltFlags[i]];
            if(v!=0&&v!=1)throw new InvalidDataException();
            flags|=(int)v<<i;
        }
        writer.Write((byte)flags);
        void Number(decimal v,int scale,int max){
            decimal raw=v*scale;
            if(raw<0||raw>max||raw!=decimal.Truncate(raw))throw new InvalidDataException("Alternator precision");
            writer.Write((ushort)raw);
        }
        foreach(var f in AltNumbers)Number(values[f.Key],f.Scale,f.Limit);
        if(values["altFrequency"]<1||!voltage.Valid()||!duty.Valid())throw new InvalidDataException();
        if(values["altMin"]>((flags&8)==0?values["altDutyFixed"]:duty.Values.SelectMany(x=>x).Min()))
            throw new InvalidDataException("Min control duty > Max control duty");
        void Map(AxisMap m,int scale,int max){
            writer.Write((byte)m.Columns.Length);writer.Write((byte)m.Rows.Length);
            writer.Write((byte)m.Layers.Length);writer.Write(m.Freeze);
            void Axis(string name,decimal[] points){
                var bytes=AltUtf8.GetBytes(name);
                if(bytes.Length>255||name.Contains('\0'))throw new InvalidDataException("Axis name");
                writer.Write((byte)bytes.Length);writer.Write(bytes);
                foreach(var x in points){
                    var raw=x*1000000m;
                    if(decimal.Truncate(raw)!=raw)throw new InvalidDataException("Axis precision");
                    writer.Write((long)raw);
                }
            }
            Axis(m.X,m.Columns);Axis(m.Y,m.Rows);Axis(m.Z,m.Layers);
            byte[] bits=new byte[(m.Locked.Length+7)/8];
            for(int i=0;i<m.Locked.Length;i++)if(m.Locked[i])bits[i/8]|=(byte)(1<<(i%8));
            writer.Write(bits);
            foreach(var layer in m.Values)foreach(var v in layer)Number(v,scale,max);
        }
        Map(voltage,100,65535);Map(duty,10,1000);
        if(buffer.Length>ProteusUsb.AltSize)throw new InvalidDataException($"Alternator tables · {buffer.Length} / {ProteusUsb.AltSize} bytes");
        buffer.SetLength(ProteusUsb.AltSize);
        return buffer.ToArray();
    }
    private static (Dictionary<string,decimal> Values,AxisMap Voltage,AxisMap Duty) UnpackAlt(byte[] bytes){
        using var reader=new BinaryReader(new MemoryStream(bytes));
        if(bytes.Length!=ProteusUsb.AltSize||reader.ReadUInt32()!=0x31304c41)throw new InvalidDataException("AL01");
        var values=new Dictionary<string,decimal>();
        int flags=reader.ReadByte();
        for(int i=0;i<4;i++)values[AltFlags[i]]=(flags>>i)&1;
        foreach(var f in AltNumbers)values[f.Key]=(decimal)reader.ReadUInt16()/f.Scale;
        AxisMap Map(int scale,int digits,decimal max,string unit){
            int x=reader.ReadByte(),y=reader.ReadByte(),z=reader.ReadByte();
            if(x*y*z==0||x>64||y>64||z>64||x*y*z>bytes.Length/2)throw new InvalidDataException();
            var m=new AxisMap{Unit=unit,Digits=digits,Min=0,Max=max,Freeze=reader.ReadBoolean()};
            string Name()=>AltUtf8.GetString(reader.ReadBytes(reader.ReadByte()));
            decimal[] Axis(int n)=>Enumerable.Range(0,n).Select(_=>reader.ReadInt64()/1000000m).ToArray();
            m.X=Name();m.Columns=Axis(x);m.Y=Name();m.Rows=Axis(y);m.Z=Name();m.Layers=Axis(z);
            byte[] bits=reader.ReadBytes((x*y+7)/8);
            m.Locked=Enumerable.Range(0,x*y).Select(i=>(bits[i/8]&(1<<(i%8)))!=0).ToArray();
            m.Values=Enumerable.Range(0,z).Select(k=>Enumerable.Range(0,x*y).Select(i=>(decimal)reader.ReadUInt16()/scale).ToArray()).ToArray();
            return m;
        }
        var voltage=Map(100,2,655.35m,"(V)");
        var duty=Map(10,1,100,"(max duty %)");
        if(!PackAlt(values,voltage,duty).SequenceEqual(bytes))throw new InvalidDataException("AL01");
        return(values,voltage,duty);
    }
    private void BindAlternator(Panel page,Panel scroll,string lang,string heading,string? file,OpenBoostData model,
        AltMapBinding voltage,AltMapBinding duty,Action reload){
        bool running=false;
        string T(string en,string pt,string de,string fr)=>lang switch{"pt"=>pt,"de"=>de,"fr"=>fr,_=>en};
        void Store(Dictionary<string,decimal> values,AxisMap a,AxisMap b){
            if(file==null||preferenceFile==null)return;
            var next=new OpenBoostData{Values=new Dictionary<string,decimal>(model.Values),Labels=model.Labels};
            foreach(var pair in values)next.Values[pair.Key]=pair.Value;
            string[] paths=[file,Path.ChangeExtension(preferenceFile,"axes-altVoltage.json"),Path.ChangeExtension(preferenceFile,"axes-altDuty.json")];
            string[] content=[JsonSerializer.Serialize(next),JsonSerializer.Serialize(a),JsonSerializer.Serialize(b)];
            string[] temps=paths.Select(p=>p+"."+Guid.NewGuid().ToString("N")+".tmp").ToArray();
            var old=paths.Select(p=>File.Exists(p)?File.ReadAllBytes(p):null).ToArray();
            int moved=0;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                for(int i=0;i<3;i++)File.WriteAllText(temps[i],content[i]);
                for(;moved<3;moved++)FrameworkApi.Move(temps[moved],paths[moved],true);
            }catch{
                for(int i=0;i<moved;i++){
                    if(old[i]==null)File.Delete(paths[i]);else File.WriteAllBytes(paths[i],old[i]!);
                }
                throw;
            }finally{
                foreach(var temp in temps)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        async void Transfer(object? sender,KeyEventArgs e){
            if(!page.Visible||!page.Enabled||!scroll.Enabled||!e.Control||e.Alt||e.Shift||e.KeyCode is not (Keys.S or Keys.R))return;
            e.SuppressKeyPress=true;
            if(running||Flashing)return;
            bool save=e.KeyCode==Keys.S;
            var board=target;
            if(board==null||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,44)){
                MessageBox.Show(this,"Proteus v0.7 · Firmware 0.1.44+ USB",heading);return;
            }
            bool Current()=>!IsDisposed&&!page.IsDisposed&&page.Visible&&target==board&&!Flashing;
            running=true;
            try{
                if(voltage.Get==null||duty.Get==null)throw new InvalidDataException("Alternator tables");
                var record=await Task.Run(()=>Usb.ExchangeAlternator(board));
                if(!Current())return;
                if(!save&&record.Data.All(x=>x==0)){
                    MessageBox.Show(this,T("No settings stored.","Sem configuração gravada.","Keine Einstellungen gespeichert.","Aucun réglage enregistré."),heading);return;
                }
                byte[] bytes=save?PackAlt(model.Values,voltage.Get(),duty.Get()):record.Data;
                var decoded=UnpackAlt(bytes);
                string question=save?T("Engine stopped on bench. Replace alternator settings and both maps?",
                    "Motor parado em bancada. Substituir a configuração do alternador e as duas tabelas na ECU?",
                    "Motor aus, Prüfstand. Generatoreinstellungen und beide Tabellen im Steuergerät ersetzen?",
                    "Moteur arrêté au banc. Remplacer les réglages et les deux tables dans le calculateur ?"):
                    T("Replace local settings and both maps?","Substituir as definições locais e as duas tabelas?",
                    "Lokale Einstellungen und beide Tabellen ersetzen?","Remplacer les réglages locaux et les deux tables ?");
                if(MessageBox.Show(this,board.Serial+" · "+record.Revision+"\n"+question,heading,MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||!Current())return;
                if(save){
                    var check=await Task.Run(()=>Usb.ExchangeAlternator(board,new(record.Revision,bytes)));
                    if(!IsDisposed)MessageBox.Show(this,T("Saved and verified","Gravado e verificado","Gespeichert und geprüft","Enregistré et vérifié")+" · "+check.Revision,heading);
                }else{
                    Store(decoded.Values,decoded.Voltage,decoded.Duty);
                    foreach(var pair in decoded.Values)model.Values[pair.Key]=pair.Value;
                    voltage.Set(decoded.Voltage);duty.Set(decoded.Duty);reload();
                }
            }catch(Exception ex){
                if(Current())MessageBox.Show(this,T("Operation not confirmed","Operação não confirmada","Vorgang nicht bestätigt","Opération non confirmée")+"\n"+ex.Message,heading);
            }finally{running=false;}
        }
        KeyDown+=Transfer;
        page.Disposed+=(_,_)=>KeyDown-=Transfer;
    }
    internal static void VerifyAlternatorStorage(){
        AxisMap Map(decimal value)=>new(){X="RPM",Columns=[0,2000],Rows=[0],Locked=[true,false],Values=[[value,value+.01m]],Max=655.35m};
        var a=Map(14.20m);var b=Map(90);b.Values[0][1]=90.1m;
        var d=AltFlags.ToDictionary(k=>k,k=>1m);
        foreach(var f in AltNumbers)d[f.Key]=20;
        d["altFrequency"]=1000;d["altVoltageFixed"]=14.2m;d["altMin"]=10;d["altDutyFixed"]=90;
        var bytes=PackAlt(d,a,b);
        var body=new byte[2056];"TNALLIN1"u8.CopyTo(body);body[20]=1;bytes.CopyTo(body,24);
        var board=new ProteusUsb.Identity("0.1.44",new string('0',24));
        var packet=ProteusUsb.Frame(body);
        var decoded=UnpackAlt(ProteusUsb.ParseAlternator(board,packet).Data);
        if(decoded.Voltage.Values[0][1]!=14.21m||decoded.Duty.Values[0][1]!=90.1m||
           !decoded.Voltage.Locked[0]||decoded.Values["altPolarity"]!=1)throw new InvalidDataException("Alternator");
        packet[30]^=1;
        try{ProteusUsb.ParseAlternator(board,packet);throw new Exception("Invalid CRC");}catch(InvalidDataException){}
        d["altMin"]=91;
        try{PackAlt(d,a,b);throw new Exception("Invalid duty");}catch(InvalidDataException){}
    }
}
