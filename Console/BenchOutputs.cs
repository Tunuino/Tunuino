using System.Buffers.Binary;
namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal static byte[] IoPacket(Identity board,int op,int mode,int count,int hz,uint mask,int width,int dwell){
        if(op==1 && (mode<0||mode>5||count<1||count>12||hz<1||hz>50||
           width<1||width>15000||dwell<1||dwell>15000||mask>>(2*count)!=0||
           (mode<2&&mask==0)||(mode==1&&(mask&(mask-1))!=0)))
            throw new InvalidDataException("Select outputs · 1–12 cylinders · 1–50 Hz · 0.001–15 ms");
        var p=new byte[BodySize];
        "TNIOSIM1"u8.CopyTo(p);
        FrameworkApi.FromHexString(board.Serial).CopyTo(p,8);
        p[20]=(byte)op;p[21]=(byte)mode;p[22]=(byte)count;p[23]=(byte)hz;
        BinaryPrimitives.WriteUInt32BigEndian(p.AsSpan(24),mask);
        BinaryPrimitives.WriteUInt16BigEndian(p.AsSpan(28),(ushort)width);
        BinaryPrimitives.WriteUInt16BigEndian(p.AsSpan(30),(ushort)dwell);
        return p;
    }
    internal byte[] IoSimulation(Identity board,byte[] request){
        lock(gate){
            if(paused||port==null||!port.IsOpen)throw new IOException("USB offline");
            var reply=Query(port,request,BodySize+6,700);
            var b=reply.AsSpan(2,BodySize);
            if(BinaryPrimitives.ReadUInt16BigEndian(reply)!=BodySize||
               FrameworkApi.ToHexString(b.Slice(8,12))!=board.Serial||
               Crc(b)!=BinaryPrimitives.ReadUInt32BigEndian(reply.AsSpan(BodySize+2)))
                throw new InvalidDataException("USB · UID / CRC");
            if(!b.StartsWith("TNIORAM1"u8))throw new InvalidDataException("ECU rejected · check saved Engine Settings, lock and stopped engine");
            return b.Slice(20,3).ToArray();
        }
    }
}

internal sealed partial class StartWindow
{
    internal static void VerifyIoSimulation(){
        var board=new ProteusUsb.Identity("0.1.56",new string('0',24));
        for(int i=0;i<6;i++){
            var p=ProteusUsb.IoPacket(board,1,i,4,10,2,5000,3000);
            if(p[21]!=i||p[27]!=2||BinaryPrimitives.ReadUInt32BigEndian(p.AsSpan(28))!=0x13880bb8)
                throw new InvalidOperationException("Diagnostic payload");
        }
        try{ProteusUsb.IoPacket(board,1,1,4,10,3,5000,3000);}
        catch(InvalidDataException){return;}
        throw new InvalidOperationException("Single pulse mask");
    }
    void BindIoSimulation(Panel page,Control info,ComboBox mode,NumericUpDown hz,NumericUpDown width,NumericUpDown dwell,int count,Button start,List<(CheckBox box,Button button,int bit)> rows,Button observe){
        var timer=new System.Windows.Forms.Timer{Interval=200};
        bool running=false,busy=false;
        string message="";
        ProteusUsb.Identity? session=null;
        bool Ready()=>!Flashing && target!=null && Version.TryParse(target.Firmware,out var v)&&v>=new Version(0,1,56);
        void RefreshIo(){
            if(page.IsDisposed)return;
            bool ready=Ready()&&count>=1&&count<=12;
            observe.Enabled=!busy&&!running;
            start.Enabled=ready&&!busy&&(running||mode.SelectedIndex>=2||rows.Any(r=>r.box.Enabled&&r.box.Checked));
            start.Text=running?"Stop simulation":"Simulate burst";
            foreach(var r in rows)r.button.Enabled=ready&&!busy&&!running&&r.box.Enabled;
            mode.Enabled=hz.Enabled=width.Enabled=dwell.Enabled=!busy&&!running;
            info.Text="Simulation only · No physical outputs · "+(target==null?"USB offline":!Ready()?"Requires Proteus 0.1.56+":count>12?"Maximum 12 cylinders":message);
        }
        async Task Send(int op,uint mask=0){
            if(busy)return;
            var board=op==1?target:session;
            if(board==null||target!=board||!Ready()){running=false;RefreshIo();return;}
            busy=true;
            try{
                var request=ProteusUsb.IoPacket(board,op,mode.SelectedIndex,count,mode.SelectedIndex==1?1:(int)hz.Value,mask,(int)(width.Value*1000),(int)(dwell.Value*1000));
                session=board;
                RefreshIo();
                var result=await Task.Run(()=>Usb.IoSimulation(board,request));
                running=result[0]==1;
                message=result[0] switch{0=>"Stopped",1=>"Running",2=>"Complete",3=>"Cancelled",4=>"Timing overrun",_=>"Fault"};
                if(result[1]>0)message+=" · "+result[1]+" pulses · "+(result[2]%2==0?"INJ":"IGN")+(1+result[2]/2);
            }catch(Exception e){running=false;message=e.Message;}
            finally{busy=false;RefreshIo();}
            if(running&&(page.IsDisposed||!page.Visible))await Send(2);
        }
        observe.Click+=(_,_)=>ShowOutputCheck();
        start.Click+=async (_,_)=>{
            uint mask=0;
            if(mode.SelectedIndex==0)foreach(var r in rows)if(r.box.Checked&&r.box.Enabled)mask|=1u<<r.bit;
            await Send(running?2:1,mask);
        };
        foreach(var r in rows){
            r.box.CheckedChanged+=(_,_)=>RefreshIo();
            r.button.Click+=async (_,_)=>await Send(1,1u<<r.bit);
        }
        mode.SelectedIndexChanged+=(_,_)=>RefreshIo();
        timer.Tick+=async (_,_)=>{if(running)await Send(0);else RefreshIo();};
        page.VisibleChanged+=async (_,_)=>{
            timer.Enabled=page.Visible;
            if(!page.Visible&&running)await Send(2);
            RefreshIo();
        };
        page.Disposed+=(_,_)=>timer.Dispose();
        RefreshIo();
    }
}
