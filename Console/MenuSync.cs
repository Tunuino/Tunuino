using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
namespace Tunuino;
internal sealed partial class ProteusUsb
{
    internal static byte[] PackSettings(int id,Dictionary<string,decimal> values){
        if(id is not (6 or 7)||values.Count==0)throw new InvalidDataException("Invalid menu");
        byte[] raw=JsonSerializer.SerializeToUtf8Bytes(new SortedDictionary<string,decimal>(values,StringComparer.Ordinal));
        if(raw.Length>32768)throw new InvalidDataException("Menu too large");
        using var buffer=new MemoryStream();
        using(var z=new DeflateStream(buffer,CompressionLevel.Optimal,true))z.Write(raw,0,raw.Length);
        var bytes=buffer.ToArray();
        if(bytes.Length>BodySize-35)throw new InvalidDataException("Menu exceeds ECU capacity");
        var data=new byte[BodySize-25];
        (id==6?"FG01"u8:"IG01"u8).CopyTo(data);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(4),(ushort)bytes.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(6),Crc(bytes));
        bytes.CopyTo(data,10);
        return data;
    }
    internal static Dictionary<string,decimal> UnpackSettings(int id,byte[] data){
        if(id==8)return StartWindow.UnpackWarmup(data);
        if(id is not (6 or 7)||data.Length!=BodySize-25||!data.AsSpan(0,4).SequenceEqual(id==6?"FG01"u8:"IG01"u8))
            throw new InvalidDataException("Invalid settings page");
        int size=BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        if(size<1||size>data.Length-10||data.Skip(10+size).Any(x=>x!=0)||
           Crc(data.AsSpan(10,size))!=BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(6)))
            throw new InvalidDataException("Settings CRC");
        using var buffer=new MemoryStream(data,10,size,false);
        using var z=new DeflateStream(buffer,CompressionMode.Decompress);
        var raw=new byte[32769];int used=0,n;
        while(used<raw.Length&&(n=z.Read(raw,used,raw.Length-used))>0)used+=n;
        if(used==raw.Length)throw new InvalidDataException("Settings size");
        var values=JsonSerializer.Deserialize<Dictionary<string,decimal>>(raw.AsSpan(0,used))??throw new InvalidDataException();
        if(!values.ContainsKey(id==6?"inj3":"igType")||values.Keys.Any(k=>k.Length==0||k.Length>512))
            throw new InvalidDataException("Settings schema");
        return values;
    }
}
internal sealed partial class StartWindow
{
    private string menuCalibrationStatus="";
    static void VerifyMenuSync(){
        VerifyWarmupSync();
        foreach(int id in new[]{6,7}){
            var v=new Dictionary<string,decimal>{{id==6?"inj3":"igType",3},{"test",-1.2345m}};
            var p=ProteusUsb.PackSettings(id,v);
            if(ProteusUsb.UnpackSettings(id,p)["test"]!=-1.2345m)throw new Exception("Settings round trip");
            try{ProteusUsb.UnpackSettings(13-id,p);throw new Exception("Page mixup");}catch(InvalidDataException){}
            p[11]^=1;
            try{ProteusUsb.UnpackSettings(id,p);throw new Exception("Settings corruption");}catch(InvalidDataException){}
        }
    }
    private void QueueDerivedCalibration(){
        var m=syncMaps[5];var f=syncMaps[6];var i=syncMaps[7];
        var fuel=f.Baseline;var ignition=i.Baseline;
        menuCalibrationStatus="Settings only · pair via Engine Settings";
        if(fuel==null||ignition==null||fuel[0]==0||ignition[0]==0||f.Conflict||i.Conflict||
            f.Pending!=null||i.Pending!=null||m.Baseline==null||m.Conflict)return;
        try{
            var payload=MenuCalibration(ProteusUsb.UnpackSettings(6,fuel),ProteusUsb.UnpackSettings(7,ignition));
            var next=new byte[2031];payload.CopyTo(next,0);
            if(!next.SequenceEqual(m.Baseline)||m.Staged!=null){
                m.Pending=next;m.Changed=syncClock.ElapsedMilliseconds;m.Retry=0;
            }
        }catch(Exception ex){menuCalibrationStatus="Settings only · "+ex.Message;}
    }
    private Action BindSettingsSync(int id,Panel page,Panel scroll,Label status,string file,Dictionary<string,decimal> values){
        var m=syncMaps[id];
        bool reload=false;
        byte[]? local=null;
        string error="";
        var minimum=new Version(0,1,id==8?69:68);
        bool Supported()=>syncBoard!=null&&Version.TryParse(syncBoard.Firmware,out var v)&&v>=minimum;
        var bar=new Panel{Dock=DockStyle.Bottom,Height=29,Visible=false};
        var read=new Button{Text="ECU → PC",Width=108,Dock=DockStyle.Left,FlatStyle=FlatStyle.Flat};
        var write=new Button{Text="PC → ECU",Width=108,Dock=DockStyle.Left,FlatStyle=FlatStyle.Flat};
        var hint=Caption("Auto sync · engine stopped · changes require re-pairing before running",0,0,460,26);
        hint.Dock=DockStyle.Fill;
        bar.Controls.AddRange([hint,write,read]);page.Controls.Add(bar);bar.BringToFront();
        void Capture(){
            try{
                local=id==8?PackWarmup(values,preferenceFile):ProteusUsb.PackSettings(id,values);
                m.InvalidLocal=false;error="";
            }
            catch(Exception ex){local=null;m.InvalidLocal=true;error=ex.Message;}
        }
        bool Matches(byte[]? packed){
            if(packed==null||m.Baseline==null||m.Baseline[0]==0)return false;
            if(m.Baseline.SequenceEqual(packed))return true;
            if(id==8)return false;
            var a=ProteusUsb.UnpackSettings(id,m.Baseline);
            var b=ProteusUsb.UnpackSettings(id,packed);
            return a.Count==b.Count&&a.All(x=>b.TryGetValue(x.Key,out var value)&&value==x.Value);
        }
        void ShowStatus(){
            if(page.IsDisposed)return;
            bar.Visible=Supported();
            bool can=Supported()&&!reload&&!m.Checking&&!m.Busy&&m.Baseline!=null&&!Flashing;
            read.Enabled=can&&m.Baseline![0]!=0&&m.Staged==null&&m.Pending==null;
            write.Enabled=can&&local!=null&&!m.InvalidLocal;
            status.Text=reload?"ECU → PC saved · restart Tunuino to reload":
                error!=""?"PC only · "+error:
                m.InvalidLocal?"PC save failed · sync paused":
                !Supported()?"PC only · requires Proteus "+minimum+"+":
                m.Conflict?"Sync paused · check link, ECU lock and engine stopped · reconnect or retry":
                m.Baseline==null||m.Checking?"USB · Reading ECU…":
                m.Pending!=null?(m.Staged==m.Pending?"ECU RAM · flash pending":"PC → ECU pending"):
                m.Baseline[0]==0?(syncMaps[5].Baseline?[0]==0?"ECU empty · edit to sync or use PC → ECU":"ECU empty · use PC → ECU to confirm first save"):
                !Matches(local)?"PC ≠ ECU · select transfer direction":
                id==8?"Flash verified · Start/warmup/ase · Auto sync":
                syncMaps[5].Conflict?"Menu verified · calibration not confirmed":
                syncMaps[5].Pending!=null?"Menu verified · calibration pending":
                "Flash verified · "+(menuCalibrationStatus==""?"Auto sync":menuCalibrationStatus);
        }
        void Queue(){
            if(local==null||m.InvalidLocal||m.Baseline==null||reload)return;
            m.Pending=local;m.Changed=syncClock.ElapsedMilliseconds;m.Retry=0;
            m.Conflict=false;ShowStatus();
        }
        write.Click+=(_,_)=>{
            var board=syncBoard;var baseline=m.Baseline;
            if(board==null||!write.Enabled||baseline==null)return;
            if(MessageBox.Show(this,board.Serial+" · Replace this ECU page and require engine re-pairing?","PC → ECU",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes&&
                board==syncBoard&&baseline==m.Baseline&&!m.Busy)Queue();
        };
        read.Click+=async (_,_)=>{
            var board=syncBoard;var baseline=m.Baseline;
            if(board==null||!read.Enabled||baseline==null)return;
            if(MessageBox.Show(this,"Replace this menu on the PC? Restart Tunuino afterwards.","ECU → PC",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||
                board!=syncBoard||baseline!=m.Baseline||!read.Enabled)return;
            m.Busy=true;scroll.Enabled=false;ShowStatus();int epoch=syncEpoch;
            try{
                var result=await Task.Run(()=>Usb.SyncRead(board,id));
                if(epoch!=syncEpoch||page.IsDisposed)return;
                if(!result.Data.SequenceEqual(baseline))throw new IOException("ECU changed · reconnect");
                if(id==8){
                    ImportWarmup(preferenceFile!,file,values,result.Data);
                    reload=true;
                    return;
                }
                var menu=ProteusUsb.UnpackSettings(id,result.Data);
                string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                    File.WriteAllText(tmp,JsonSerializer.Serialize(menu));
                    FrameworkApi.Move(tmp,file,true);reload=true;
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }catch(Exception ex){if(!page.IsDisposed)MessageBox.Show(this,ex.Message,"ECU → PC");}
            finally{if(epoch==syncEpoch)m.Busy=false;if(!page.IsDisposed){scroll.Enabled=!reload;ShowStatus();}}
        };
        m.Notify+=ShowStatus;
        page.Disposed+=(_,_)=>m.Notify-=ShowStatus;
        page.VisibleChanged+=(_,_)=>{if(page.Visible){Capture();ShowStatus();}};
        if(page.Visible){Capture();ShowStatus();}
        byte[]? beforeInvalid=null;
        return ()=>{
            var previous=local??beforeInvalid;Capture();
            beforeInvalid=local==null?previous:null;
            if(local!=null&&!reload&&page.Visible&&Supported()&&!Flashing&&!m.Conflict&&!m.Checking&&m.Baseline!=null&&
                (m.Pending!=null||Matches(previous)||(m.Baseline[0]==0&&syncMaps[5].Baseline?[0]==0)))Queue();
            else ShowStatus();
        };
    }
}