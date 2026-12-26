using System.Threading;
namespace Tunuino;

internal sealed partial class StartWindow
{
    static int[] PhysicalOrder(int mode,int count,int[] chosen,byte[]? engine){
        if(count<1||count>12||mode<0||mode>5)throw new InvalidDataException("Invalid output configuration");
        if(mode<2){
            if(chosen.Length==0||(mode==1&&chosen.Length!=1)||chosen.Any(k=>k<0||k>=2*count)||chosen.Distinct().Count()!=chosen.Length)
                throw new InvalidDataException("Select valid channels");
            return chosen;
        }
        var order=Enumerable.Range(1,count).ToArray();
        if(mode==3||mode==5){
            if(engine==null||engine.Length<7+count||!engine.AsSpan(0,4).SequenceEqual("ES01"u8)||engine[5]!=count)
                throw new InvalidDataException("Check Engine Settings on ECU");
            var actual=engine.Skip(7).Take(count).Select(x=>(int)x).ToArray();
            if(!actual.OrderBy(x=>x).SequenceEqual(order))throw new InvalidDataException("Invalid firing order");
            order=actual;
        }
        return order.Select(n=>2*(n-1)+(mode<4?1:0)).ToArray();
    }
    internal static void VerifyPhysicalOutputs(){
        byte[] e={69,83,48,49,0,4,0,1,3,4,2};
        int[][] expected={new[]{0,3},new[]{2},new[]{1,3,5,7},new[]{1,5,7,3},new[]{0,2,4,6},new[]{0,4,6,2}};
        for(int i=0;i<6;i++)if(!PhysicalOrder(i,4,expected[i],e).SequenceEqual(expected[i]))
            throw new InvalidOperationException("Physical sequence");
        e[8]=1;
        try{PhysicalOrder(3,4,Array.Empty<int>(),e);}
        catch(InvalidDataException){return;}
        throw new InvalidOperationException("Duplicate cylinder");
    }
    void BindPhysicalOutputs(Panel page,Control info,ComboBox mode,NumericUpDown pause,NumericUpDown width,NumericUpDown dwell,int count,Button start,List<(CheckBox box,Button button,int bit)> rows,Button observe,CheckBox cyclic){
        var timer=new System.Windows.Forms.Timer{Interval=200};
        CancellationTokenSource? active=null;
        ProteusUsb.Identity? session=null;
        string message="Unloaded bench only · Physical pins · 100 µs";
        bool Ready()=>!Flashing&&target!=null&&Version.TryParse(target.Firmware,out var v)&&v>=new Version(0,1,58);
        width.Enabled=dwell.Enabled=false;
        var allowed=rows.Where(r=>r.box.Enabled&&r.bit<24).Select(r=>r.bit).ToArray();
        void RefreshIo(){
            if(page.IsDisposed)return;
            bool running=active!=null;
            bool ready=Ready()&&count>=1&&count<=12;
            if(running&&(!ready||session!=target||!page.Visible))active?.Cancel();
            bool supported=ready&&Version.TryParse(target?.Firmware,out var fw)&&fw>=new Version(0,1,59);
            cyclic.Enabled=!running&&supported&&mode.SelectedIndex!=1;
            if(!running&&!cyclic.Enabled)cyclic.Checked=false;
            observe.Enabled=!running;
            mode.Enabled=pause.Enabled=!running;
            foreach(var r in rows){
                r.box.Enabled=!running&&allowed.Contains(r.bit);
                r.button.Enabled=!running&&ready&&allowed.Contains(r.bit);
            }
            start.Enabled=running||ready&&(mode.SelectedIndex>=2||rows.Any(r=>r.box.Enabled&&r.box.Checked));
            start.Text=running?"Stop sequence":"Start physical test";
            info.Text=target==null?"USB offline":!Ready()?"Physical tests require Proteus 0.1.58+":count>12?"Maximum 12 cylinders":message;
        }
        async Task RunPhysical(int single=-1){
            if(active!=null){active.Cancel();return;}
            var board=target;
            if(board==null||!Ready()||!page.Visible)return;
            int m=mode.SelectedIndex;
            bool repeat=cyclic.Checked&&m!=1;
            byte[]? ticket=null;
            int[] chosen=single>=0?new[]{single}:rows.Where(r=>r.box.Checked&&r.box.Enabled).Select(r=>r.bit).ToArray();
            int gap=(int)(pause.Value*1000);
            using var cancel=new CancellationTokenSource();
            var token=cancel.Token;
            session=board;active=cancel;
            int completed=0;
            bool requested=false;
            void Check(){
                token.ThrowIfCancellationRequested();
                if(page.IsDisposed||!page.Visible||target!=board||!Ready())throw new OperationCanceledException();
            }
            try{
                message="Checking physical outputs…";RefreshIo();
                byte[]? engine=null;
                if(m==3||m==5)engine=await Task.Run(()=>Usb.SyncRead(board,3).Data);
                Check();
                var order=PhysicalOrder(m,count,chosen,engine);
                if(order.Any(k=>!allowed.Contains(k)))throw new InvalidDataException("Check INJ / IGN assignments in Output Config");
                var x=await Task.Run(()=>Usb.ReadPads(board));
                Check();
                foreach(int k in order)if(!ProteusUsb.FixtureAllowed(x,k))
                    throw new InvalidDataException(x.Rows[k][0]+" unavailable · Check outputs, supply and trigger");
                var pins=string.Join(", ",order.Select(k=>x.Rows[k][0]+" (J102/"+x.Rows[k][2]+")"));
                var prompt=(repeat?"REPEATING REAL OUTPUTS until Stop · ":"REAL OUTPUTS · ")+"100 µs per pin, in this order:\r\n"+pins+
                    "\r\n\r\nConfirm that ALL loads, injectors, coils, ignition modules, pump and vehicle wiring are disconnected. Isolated bench and measuring equipment only.\r\n\r\n"+(repeat?"Repeat until Stop?":"Start this single pass?");
                if(MessageBox.Show(this,prompt,"Physical output test",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                    message="Cancelled before first pulse";return;
                }
                Check();
                if(repeat)ticket=await Task.Run(()=>Usb.FixtureSequence(board,order,x,token));
                do{
                foreach(int k in order){
                    if(completed>0)await Task.Delay(gap,token);
                    Check();
                    if(engine!=null){
                        var current=await Task.Run(()=>Usb.SyncRead(board,3).Data);
                        Check();
                        if(!PhysicalOrder(m,count,chosen,current).SequenceEqual(order))throw new InvalidDataException("Firing order changed");
                    }
                    if(repeat&&Form.ActiveForm!=this)throw new OperationCanceledException();
                    message=$"Physical pulse · {x.Rows[k][0]} · {completed+1}";RefreshIo();
                    requested=true;
                    if(ticket is byte[] previous)ticket=await Task.Run(()=>Usb.FixtureNext(board,k,previous,token));
                    else await Task.Run(()=>Usb.FixtureOnce(board,k,x.Rows[k],token));
                    requested=false;completed++;
                    message=$"MCU confirmed {completed} · {x.Rows[k][0]}";
                }
                }while(repeat);
            }catch(OperationCanceledException){message=$"Stopped · {completed} confirmed";}
            catch(Exception e){message=(requested?"Pulse unconfirmed · No retry · ":"")+e.Message;}
            finally{
                if(ticket!=null){
                    try{await Task.Run(()=>Usb.FixtureEnd(board));}
                    catch(Exception){message+=" · USB stop not confirmed";}
                }
                cyclic.Checked=false;active=null;session=null;RefreshIo();
            }
        }
        observe.Click+=(_,_)=>ShowOutputCheck();
        start.Click+=async (_,_)=>await RunPhysical();
        foreach(var r in rows){
            r.box.CheckedChanged+=(_,_)=>RefreshIo();
            r.button.Click+=async (_,_)=>await RunPhysical(r.bit);
        }
        mode.SelectedIndexChanged+=(_,_)=>RefreshIo();
        timer.Tick+=(_,_)=>RefreshIo();
        page.VisibleChanged+=(_,_)=>{timer.Enabled=page.Visible;if(!page.Visible)active?.Cancel();RefreshIo();};
        page.Disposed+=(_,_)=>{active?.Cancel();timer.Dispose();};
        RefreshIo();
    }
}
