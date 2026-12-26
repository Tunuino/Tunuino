using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // WU01 uses the same page header as FG01 and IG01. The first 82 signed
    // words are native to the firmware. ASE starts at the lowest CLT, not the top row.
    private const int WarmBytes=164, WarmAxisLimit=65536;
    private static readonly string[] WarmTables=["wu4","wu8","ase"];
    private static IEnumerable<(string key,int scale)> WarmFields(){
        yield return ("wuTime5",1000);
        yield return ("wuTime6",1000);
        foreach(string table in new[]{"wu4","wu8","wu10"}){
            int count=table=="wu10"?6:8;
            for(int i=0;i<count;i++)yield return (table+"x"+i,1);
            if(table=="wu10")for(int i=0;i<count;i++)yield return (table+"y"+i,1);
            for(int i=0;i<(table=="wu10"?36:8);i++)yield return (table+"v"+i,10);
        }
    }

    private static void CheckWarmup(Dictionary<string,decimal> v){
        void Check(string key,decimal min,decimal max){
            if(!v.TryGetValue(key,out var n)||n<min||n>max)throw new InvalidDataException("Invalid "+key);
        }
        void Axis(string key,int count,int min,int max){
            for(int i=0;i<count;i++){
                Check(key+i,min,max);
                if(i>0&&v[key+i]<=v[key+(i-1)])throw new InvalidDataException("Check axis order · "+key);
            }
        }
        Check("wuTime5",0,10);Check("wuTime6",0,10);
        Axis("wu4x",8,-40,200);Axis("wu8x",8,-40,200);
        Axis("wu10x",6,0,300);Axis("wu10y",6,-40,200);
        for(int i=0;i<8;i++){
            Check("wu4v"+i,-40,3200);
            Check("wu8v"+i,i==7?0:-40,i==7?0:300);
        }
        for(int i=0;i<36;i++)Check("wu10v"+i,i%6==5?0:-50,i%6==5?0:400);
    }

    private static string WarmAxisPath(string preferences,string key)=>
        Path.ChangeExtension(preferences,"axes-"+key+".json");
    private static byte[] PackWarmup(Dictionary<string,decimal> v,string? preferences){
        CheckWarmup(v);
        byte[] page=new byte[2031];
        "WU01"u8.CopyTo(page);
        int pos=10;
        foreach(var (key,scale) in WarmFields()){
            decimal n=v[key]*scale;
            if(decimal.Truncate(n)!=n)throw new InvalidDataException("Precision · "+key);
            BinaryPrimitives.WriteInt16BigEndian(page.AsSpan(pos),(short)n);pos+=2;
        }
        // AxisEditor stores custom channels, grids, locks and 4D layers separately.
        var axes=new Dictionary<string,AxisMap>();
        if(preferences!=null)foreach(string key in WarmTables){
            string path=WarmAxisPath(preferences,key);
            if(!File.Exists(path))continue;
            if(new FileInfo(path).Length>WarmAxisLimit)throw new InvalidDataException("Axis file too large");
            var map=JsonSerializer.Deserialize<AxisMap>(File.ReadAllText(path));
            if(map==null||!map.Valid())throw new InvalidDataException("Invalid axis · "+key);
            axes.Add(key,map);
        }
        if(axes.Count>0){
            var raw=JsonSerializer.SerializeToUtf8Bytes(axes);
            if(raw.Length>WarmAxisLimit)throw new InvalidDataException("Axes too large");
            using var buffer=new MemoryStream();
            using(var z=new DeflateStream(buffer,CompressionLevel.Optimal,true))z.Write(raw,0,raw.Length);
            if(buffer.Length>page.Length-pos)throw new InvalidDataException("Custom axes exceed ECU capacity");
            buffer.ToArray().CopyTo(page,pos);pos+=(int)buffer.Length;
        }
        BinaryPrimitives.WriteUInt16BigEndian(page.AsSpan(4),(ushort)(pos-10));
        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(6),ProteusUsb.Crc(page.AsSpan(10,pos-10)));
        return page;
    }

    internal static Dictionary<string,decimal> UnpackWarmup(byte[] page)=>ReadWarmup(page,out _);
    private static Dictionary<string,decimal> ReadWarmup(byte[] page,out Dictionary<string,AxisMap> axes){
        if(page.Length!=2031||!page.AsSpan(0,4).SequenceEqual("WU01"u8))
            throw new InvalidDataException("Wrong warmup page");
        int size=BinaryPrimitives.ReadUInt16BigEndian(page.AsSpan(4));
        if(size<WarmBytes||size>page.Length-10||page.Skip(size+10).Any(b=>b!=0)||
           ProteusUsb.Crc(page.AsSpan(10,size))!=BinaryPrimitives.ReadUInt32LittleEndian(page.AsSpan(6)))
            throw new InvalidDataException("Warmup size or CRC");
        int pos=10;
        var v=new Dictionary<string,decimal>();
        foreach(var (key,scale) in WarmFields()){
            v.Add(key,(decimal)BinaryPrimitives.ReadInt16BigEndian(page.AsSpan(pos))/scale);
            pos+=2;
        }
        CheckWarmup(v);
        axes=new();
        if(size>WarmBytes){
            using var buffer=new MemoryStream(page,pos,size-WarmBytes,false);
            using var stream=new DeflateStream(buffer,CompressionMode.Decompress);
            byte[] raw=new byte[WarmAxisLimit+1];int used=0,n;
            while(used<raw.Length&&(n=stream.Read(raw,used,raw.Length-used))>0)used+=n;
            if(used>WarmAxisLimit)throw new InvalidDataException("Axes too large");
            axes=JsonSerializer.Deserialize<Dictionary<string,AxisMap>>(raw.AsSpan(0,used))??throw new InvalidDataException();
            if(axes.Count==0||axes.Any(x=>!WarmTables.Contains(x.Key)||x.Value==null||!x.Value.Valid()))
                throw new InvalidDataException("Invalid custom axes");
        }
        return v;
    }

    private static void ImportWarmup(string preferences,string file,Dictionary<string,decimal> local,byte[] page){
        var values=ReadWarmup(page,out var axes);
        // Keep legacy priming data local, even on an explicit ECU → PC transfer.
        if(local.TryGetValue("wuTime2",out var prime))values["wuTime2"]=prime;
        var files=new Dictionary<string,string?>{{file,JsonSerializer.Serialize(values)}};
        foreach(string key in WarmTables)
            files.Add(WarmAxisPath(preferences,key),axes.TryGetValue(key,out var map)?JsonSerializer.Serialize(map):null);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        string suffix="."+Guid.NewGuid().ToString("N");
        var done=new Stack<string>();
        try{
            foreach(var pair in files)
                if(pair.Value!=null)File.WriteAllText(pair.Key+suffix+".tmp",pair.Value);
            foreach(var pair in files){
                string path=pair.Key,backup=path+suffix+".bak",tmp=path+suffix+".tmp";
                if(File.Exists(path)){
                    if(pair.Value==null)File.Move(path,backup);
                    else File.Replace(tmp,path,backup);
                }else if(pair.Value!=null)File.Move(tmp,path);
                else continue;
                done.Push(path);
            }
        }catch{
            foreach(string path in done){
                string backup=path+suffix+".bak";
                if(File.Exists(backup))FrameworkApi.Move(backup,path,true);
                else File.Delete(path);
            }
            throw;
        }finally{
            foreach(string path in files.Keys)Clean(path+suffix+".tmp");
        }
        foreach(string path in done)Clean(path+suffix+".bak");
        void Clean(string path){
            try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    private static void VerifyWarmupSync(){
        // Same payload as the firmware host test, including negative values.
        short[] words=[1234,10000,-30,-10,5,20,40,55,75,90,3200,2833,2558,2283,1917,1642,1275,1000,
            -30,-15,0,15,30,45,60,75,540,444,348,252,156,60,0,0,
            0,5,10,20,40,60,0,20,40,60,80,100,
            ..Enumerable.Repeat(new short[]{-500,352,225,0,0,0},6).SelectMany(a=>a)];
        var v=WarmFields().Select((f,i)=>(f.key,value:(decimal)words[i]/f.scale)).ToDictionary(x=>x.key,x=>x.value);
        var page=PackWarmup(v,null);
        var check=ProteusUsb.UnpackSettings(8,page);
        if(check.Count!=82||check["wuTime5"]!=1.234m||check["wu10v0"]!=-50||check["wu10v31"]!=35.2m||
           !v.All(x=>check[x.Key]==x.Value)||BinaryPrimitives.ReadUInt32LittleEndian(page.AsSpan(6))!=0x0cece65bu)
            throw new Exception("Warmup wire format");
        foreach(var pair in new Dictionary<string,decimal>{{"wuTime5",11},{"wu4x1",-30},{"wu8v7",1},{"wu10v5",1},{"wu8v0",1.01m}}){
            var invalid=new Dictionary<string,decimal>(v){[pair.Key]=pair.Value};
            try{PackWarmup(invalid,null);throw new Exception("Invalid warmup value");}catch(InvalidDataException){}
        }
        page[57]^=1;
        try{UnpackWarmup(page);throw new Exception("Warmup CRC");}catch(InvalidDataException){}
        page[57]^=1;
        var folder=FrameworkApi.Temp("Tunuino-WU-");
        try{
            string prefs=Path.Combine(folder.FullName,"prefs.json"),file=Path.ChangeExtension(prefs,"warmup.json");
            var axis=new AxisMap{X="RPM",Columns=[1000,2000],Rows=[0],Locked=[false,true],Values=[[1,2]],Min=0,Max=10};
            string axisFile=WarmAxisPath(prefs,"wu4");
            File.WriteAllText(axisFile,JsonSerializer.Serialize(axis));
            var custom=PackWarmup(v,prefs);
            v["wuTime2"]=3.1m;
            ImportWarmup(prefs,file,v,page);
            if(File.Exists(axisFile)||JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(file))!["wuTime2"]!=3.1m)
                throw new Exception("Warmup transfer isolation");
            ImportWarmup(prefs,file,v,custom);
            if(!PackWarmup(v,prefs).SequenceEqual(custom))throw new Exception("Warmup axis restore");
        }finally{folder.Delete(true);}
    }
}
