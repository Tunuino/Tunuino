using System.Buffers.Binary;
namespace Tunuino;
internal sealed partial class ProteusUsb
{
    internal static bool SyncReply(Identity board,int id,byte[] reply,byte[] data){
        if(reply.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(reply)!=BodySize)
            throw new InvalidDataException("Map sync frame");
        var b=reply.AsSpan(2,BodySize);
        bool ram=b.StartsWith("TNRMLIN1"u8);
        if((!ram&&!b.StartsWith("TNTMLIN1"u8))||FrameworkApi.ToHexString(b.Slice(8,12))!=board.Serial||
           Crc(b)!=BinaryPrimitives.ReadUInt32BigEndian(reply.AsSpan(BodySize+2))||b[24]!=id||
           !b[25..].SequenceEqual(data))throw new IOException("Map sync · USB / ECU");
        return !ram;
    }
    internal TuneRecord SyncRead(Identity board,int id){
        if(id<3)return TuneTransfer(board,id);
        lock(gate){
            var state=Poll();
            if(state.Board!=board||port==null||RequiresUnlock(state.Access)||!Version.TryParse(board.Firmware,out var v)||v<new Version(0,1,55)||id>8||(id==8&&v<new Version(0,1,69))||(id>=5&&v<new Version(0,1,61))||(id>=6&&v<new Version(0,1,68)))
                throw new IOException("USB · Proteus 0.1.55+");
            byte[] request=new byte[BodySize];
            "TNESGET1"u8.CopyTo(request);
            FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);request[24]=(byte)id;
            var packet=Query(port,request,BodySize+6,6000);
            if(id<6)return DecodeTune(board,id,packet);
            var b=CheckFrame(board,packet,"TNTMLIN1");
            if(b[24]!=id)throw new IOException("Wrong settings page");
            var data=b.AsSpan(25).ToArray();
            if(data.Any(x=>x!=0))UnpackSettings(id,data);
            return new TuneRecord(BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(20)),data);
        }
    }
    internal bool SyncMap(Identity board,int id,byte[] baseline,byte[] data,bool commit){
        lock(gate){
            var record=SyncRead(board,id);
            // Revision is common to all maps. Check this map before adopting
            // a new revision caused by another table or companion setting.
            if(port==null||paused||!record.Data.SequenceEqual(baseline)||data.Length!=BodySize-25)
                throw new IOException("Map conflict · Ctrl+R / Ctrl+S");
            byte[] request=new byte[BodySize];
            if(id>=3){
                if(commit)"TNESSAV1"u8.CopyTo(request);else "TNESSET1"u8.CopyTo(request);
            }else if(commit)"TNSMSAV1"u8.CopyTo(request);else "TNSMSET1"u8.CopyTo(request);
            FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);
            BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(20),record.Revision);
            request[24]=(byte)id;data.CopyTo(request,25);
            var reply=Query(port,request,BodySize+6,8000);
            if(!SyncReply(board,id,reply,data))return false;
            var verify=SyncRead(board,id);
            if(verify.Revision!=BinaryPrimitives.ReadUInt32LittleEndian(reply.AsSpan(22))||!verify.Data.SequenceEqual(data))
                throw new IOException("Flash readback");
            return true;
        }
    }
}

internal sealed partial class StartWindow
{
    private sealed class MapSession {
        internal byte[]? Baseline,Pending,Staged;
        internal bool Busy,Checking,Conflict,InvalidLocal;
        internal long Changed,Retry;
        internal Action? Notify;
    }
    private MapSession[] syncMaps=[new(),new(),new(),new(),new(),new(),new(),new(),new()];
    private ProteusUsb.Identity? syncBoard;
    private readonly System.Diagnostics.Stopwatch syncClock=System.Diagnostics.Stopwatch.StartNew();
    private System.Windows.Forms.Timer? syncTimer;
    private void MapConnection(ProteusUsb.Identity? board){
        if(Flashing||board==null||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,53))board=null;
        if(syncBoard==board)return;
        syncBoard=board;
        menuCalibrationStatus="";
        foreach(var m in syncMaps){
            m.Baseline=m.Pending=m.Staged=null;
            m.Conflict=m.Checking=m.Busy=false;m.Retry=0;
            m.Notify?.Invoke();
        }
        int epoch=++syncEpoch;
        if(board==null){syncTimer?.Stop();return;}
        if(syncTimer==null){
            syncTimer=new System.Windows.Forms.Timer{Interval=100};
            syncTimer.Tick+=(_,_)=>FlushMaps();
            Disposed+=(_,_)=>syncTimer.Dispose();
            FormClosing+=(_,e)=>{
                if(!e.Cancel&&syncMaps.Any(m=>m.Pending!=null||m.Busy||m.Staged!=null))
                    e.Cancel=MessageBox.Show(this,"ECU · Flash not confirmed. Close anyway?","Tunuino",MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes;
            };
        }
        syncTimer.Start();
        _=CompareMaps(board,epoch);
    }
    private int syncEpoch;
    private async Task CompareMaps(ProteusUsb.Identity board,int epoch){
        var v=Version.Parse(board.Firmware);
        int size=v>=new Version(0,1,69)?9:v>=new Version(0,1,68)?8:v>=new Version(0,1,55)?5:3;
        for(int i=0;i<size;i++){
            if(epoch!=syncEpoch||IsDisposed||Flashing)return;
            var m=syncMaps[i];
            m.Checking=true;
            try{
                var record=await Task.Run(()=>Usb.SyncRead(board,i));
                if(epoch!=syncEpoch||IsDisposed)return;
                m.Baseline=record.Data;
            }catch(Exception){if(epoch==syncEpoch)m.Conflict=true;}
            finally{if(epoch==syncEpoch&&!IsDisposed){m.Checking=false;m.Notify?.Invoke();}}
        }
    }
    private async void FlushMaps(){
        var board=syncBoard;
        if(board==null||Flashing||target!=board||IsDisposed||syncMaps.Any(m=>m.Busy))return;
        int epoch=syncEpoch;
        for(int id=0;id<syncMaps.Length;id++){
            var m=syncMaps[id];
            var data=m.Pending;var baseline=m.Baseline;
            long now=syncClock.ElapsedMilliseconds;
            if(data==null||baseline==null||m.Checking||m.Conflict||m.InvalidLocal||now-m.Changed<180||now<m.Retry)continue;
            bool commit=m.Staged==data;
            if(commit&&now-m.Changed<1500)continue;
            m.Busy=true;
            try{
                bool saved=await Task.Run(()=>Usb.SyncMap(board,id,baseline,data,commit));
                if(epoch!=syncEpoch||IsDisposed)return;
                if(saved){
                    m.Baseline=data;m.Staged=null;
                    if(m.Pending==data)m.Pending=null;
                    if((id==6||id==7) && m.Pending==null)QueueDerivedCalibration();
                    if(id==5)menuCalibrationStatus="IC02 verified · Engine Settings to pair";
                }else{
                    m.Staged=data;
                    if(commit)m.Retry=syncClock.ElapsedMilliseconds+1200;
                }
            }catch(Exception){if(epoch==syncEpoch)m.Conflict=true;}
            finally{if(epoch==syncEpoch&&!IsDisposed){
                m.Busy=false;m.Notify?.Invoke();
                if(id>=5&&id<=7)syncMaps[id==6?7:6].Notify?.Invoke();
                if(id==5)syncMaps[7].Notify?.Invoke();
            }}
            return;
        }
    }
}
