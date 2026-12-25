using System.Buffers.Binary;
namespace Tunuino;
internal sealed partial class ProteusUsb
{
    internal record TuneSample(uint Time,int Status,int Rpm,int Pa,int Lambda,int Target,int Trim,int Row,int Column,int BaseVe,uint Fingerprint){
        internal int Valid,Clt,Iat,Tps;
        internal int Invalid {get;init;}=7;
        internal int LivePa {get;init;}
        internal int LiveLambda {get;init;}
        internal void Display(Dictionary<string,double> data){
            if((Valid&1)!=0)data["Coolant temp (°C)"]=Clt/10d;
            if((Valid&2)!=0)data["Intake air temp (°C)"]=Iat/10d;
            if((Valid&4)!=0)data["Throttle position (%)"]=Tps/10d;
            if((Invalid&5)==0)data["MAP (kPa)"]=LivePa/1000d;
            if((Invalid&6)==0)data["Lambda"]=LiveLambda/1000d;
        }
    }
    private static bool SupportsFeedback(Identity board)=>Version.TryParse(board.Firmware,out var version)&&version>=new Version(0,1,51);
    internal static TuneSample ReadTuneSample(Identity board,byte[] reply){
        if(reply.Length!=BodySize+6||BinaryPrimitives.ReadUInt16BigEndian(reply)!=BodySize)throw new IOException("AutoTune frame");
        var b=reply.AsSpan(2,BodySize);
        if(!b.StartsWith("TNATLIN1"u8)||FrameworkApi.ToHexString(b.Slice(8,12))!=board.Serial||
           Crc(b)!=BinaryPrimitives.ReadUInt32BigEndian(reply.AsSpan(BodySize+2)))throw new IOException("AutoTune CRC / ECU");
        int I(int pos)=>BinaryPrimitives.ReadInt32BigEndian(reply.AsSpan(pos+2));
        var p=new TuneSample((uint)I(20),I(24),I(28),I(32),I(36),I(40),I(44),I(48),I(52),I(56),(uint)I(60));
        if(!SupportsFeedback(board))return p;
        int flags=I(72),pa=I(76),lambda=I(80);
        if(!b.Slice(64,4).SequenceEqual("WBL1"u8)||I(68)!=I(20)||flags is <0 or >7||
           ((flags&5)==0 && (pa<1||pa>2000000))||((flags&6)==0 && (lambda<100||lambda>5000))||
           (p.Status==0&&(flags!=0||pa!=p.Pa||lambda!=p.Lambda)))
            throw new InvalidDataException("AutoTune · WB01 sample mismatch");
        if(Version.Parse(board.Firmware)>=new Version(0,1,55)){
            if(!b.Slice(100,4).SequenceEqual("ES01"u8)||I(104) is <0 or >7||
               I(108) is < -1000 or >3000||I(112) is < -1000 or >3000||I(116) is <0 or >1000)
                throw new InvalidDataException("ES01 live");
            p.Valid=I(104);p.Clt=I(108);p.Iat=I(112);p.Tps=I(116);
        }
        return p with{Invalid=flags,LivePa=pa,LiveLambda=lambda};
    }
    internal TuneSample? AutoSample(Identity board){
        if(!System.Threading.Monitor.TryEnter(gate))return null;
        try{
            if(paused||port==null||!port.IsOpen)throw new IOException("USB");
            byte[] request=new byte[BodySize];
            "TNATGET1"u8.CopyTo(request);FrameworkApi.FromHexString(board.Serial).CopyTo(request,8);
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var point=ReadTuneSample(board,Query(port,request,BodySize+6,500));
            if(watch.ElapsedMilliseconds>200)throw new IOException("AutoTune · USB latency");
            return point;
        }finally{System.Threading.Monitor.Exit(gate);}
    }
    internal static uint TuneFingerprint(byte[] bytes,int count)=>Crc(bytes.AsSpan(0,count));
}
internal sealed partial class StartWindow
{
    private sealed class VeWindow {
        int previous=-1,count,rpm,pa;
        uint time,begin;
        decimal total;
        public void Reset(){previous=-1;count=0;total=0;}
        public decimal? Step(ProteusUsb.TuneSample p,int index,decimal original,bool locked,int speed,int limit){
            if(locked||index<0||p.Status!=0||p.Rpm<600||p.Rpm>30000||p.Pa<=0||p.Pa>2000000||p.Lambda is <500 or >1500||
               p.Target is <500 or >1500||p.Trim is <700 or >1300||original*10!=p.BaseVe||original<=0){
                Reset();return null;
            }
            if(previous==index&&time==p.Time)return null;
            if(index!=previous||unchecked(p.Time-time)>400||Math.Abs(p.Rpm-rpm)>100||Math.Abs(p.Pa-pa)>2500){
                Reset();previous=index;rpm=p.Rpm;pa=p.Pa;begin=p.Time;
            }
            time=p.Time;
            total+=(decimal)p.Lambda*p.Trim/(1000m*p.Target);
            count++;
            int delay=(speed==0?600:speed==1?1200:2400)*(p.Rpm<=1500?2:1);
            if(count<4||unchecked(time-begin)<delay)return null;
            decimal error=total/count-1m;
            Reset();
            if(Math.Abs(error)>.15m||Math.Abs(error)<.005m)return null;
            decimal cap=limit==0?.01m:limit==1?.02m:.04m;
            decimal corrected=original*(1+Math.Max(-cap,Math.Min(cap,error)));
            var rounded=decimal.Round(corrected,1);
            return rounded<=0||rounded>500||rounded==original||Math.Abs(rounded-original)>original*cap?null:rounded;
        }
    }
    internal static void VerifyAutoTune(){
        var w=new VeWindow();
        var p=new ProteusUsb.TuneSample(1,0,2000,80000,1050,1000,1000,0,0,1000,1);
        decimal? Run(ProteusUsb.TuneSample s,bool locked=false){
            w.Reset();decimal? result=null;
            for(uint i=0;i<=12;i++)result=w.Step(s with {Time=100*i},0,100,locked,1,1);
            return result;
        }
        if(Run(p)!=102||Run(p with {Trim=930})!=98||Run(p with {Rpm=600})!=null||Run(p with {Rpm=599})!=null||
            Run(p,true)!=null||Run(p with {Status=1})!=null||Run(p with {Lambda=0})!=null||Run(p with {Target=0})!=null)
            throw new InvalidDataException("VE learning");
        for(int i=0;i<30;i++)if(w.Step(p,i%2,100,false,0,0)!=null)throw new InvalidDataException("Unstable cell");
    }

    private void BindAutoTune(Panel graph,ContextMenuStrip menu,ToolStripMenuItem clear,
        NumericUpDown[] cells,NumericUpDown[] xs,NumericUpDown[] ys,Action<int,bool> select,Action refresh,HashSet<int> tuned){
        var settings=new ToolStripMenuItem("Live autotune settings");
        int speed=1,limit=1;
        void Options(string text,string[] names,Action<int> change){
            var group=new ToolStripMenuItem(text);
            for(int j=0;j<names.Length;j++){
                int k=j;
                var entry=new ToolStripMenuItem(names[k]){Checked=k==1};
                entry.Click+=(_,_)=>{
                    foreach(ToolStripMenuItem other in group.DropDownItems)other.Checked=other==entry;
                    change(k);
                };
                group.DropDownItems.Add(entry);
            }
            settings.DropDownItems.Add(group);
        }
        var window=new VeWindow();
        Options("Regulator speed",["Fast","Normal","Slow"],n=>{speed=n;window.Reset();});
        Options("Max corrections",["Small adjustments","Normal","Large adjustments"],n=>{limit=n;window.Reset();});
        var enable=new ToolStripMenuItem("Enable live autotune with T"){CheckOnClick=true};
        menu.Items.Add(settings);menu.Items.Add(enable);
        clear.Click+=(_,_)=>{tuned.Clear();refresh();};
        menu.Opening+=(_,_)=>clear.Enabled=tuned.Count>0;
        var timer=new System.Windows.Forms.Timer{Interval=120};
        bool applying=false,once=false,pending=false,started=false,tDown=false;
        int generation=0,ticks=0;
        long lastFresh=0;
        uint? stamp=null;
        ProteusUsb.Identity? board=null;
        uint crc=0;
        decimal[] initial=[];
        string message="";
        string Local(string en,string pt)=>System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="pt"?pt:en;
        void Stop(string reason=""){
            generation++;timer.Stop();window.Reset();started=false;board=null;
            stamp=null;message=reason;
            if(!graph.IsDisposed)graph.Invalidate();
        }
        void Begin(bool single){
            if(timer.Enabled){Stop();return;}
            if(!single&&!enable.Checked){Stop("Live autotune settings · Enable live autotune with T");return;}
            board=target;
            if(board==null||Flashing||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,49)){
                Stop("AutoTune · Proteus USB 0.1.49+");return;
            }
            try{
                initial=cells.Select(c=>c.Value).ToArray();
                var raw=EncodeMain(0,xs.Select(c=>c.Value).ToArray(),ys.Select(c=>c.Value).ToArray(),initial);
                crc=ProteusUsb.TuneFingerprint(raw,(2+xs.Length+ys.Length+cells.Length)*4);
            }catch(Exception ex){Stop(ex.Message);return;}
            generation++;once=single;ticks=0;lastFresh=System.Diagnostics.Stopwatch.GetTimestamp();
            message="AutoTune · USB…";timer.Start();graph.Invalidate();
        }
        enable.CheckedChanged+=(_,_)=>Stop();
        foreach(var n in xs.Concat(ys).Concat(cells))n.ValueChanged+=(_,_)=>{
            if(timer.Enabled&&!applying)Stop("AutoTune · VE changed");
        };
        graph.KeyDown+=(_,e)=>{
            if(e.KeyCode!=Keys.T||e.Alt||e.Shift)return;
            e.SuppressKeyPress=true;
            if(!tDown)Begin(e.Control);
            tDown=true;
        };
        graph.KeyUp+=(_,e)=>{if(e.KeyCode==Keys.T)tDown=false;};
        graph.LostFocus+=(_,_)=>tDown=false;
        graph.VisibleChanged+=(_,_)=>{if(!graph.Visible)Stop();};
        graph.Disposed+=(_,_)=>{generation++;timer.Dispose();};
        graph.Paint+=(_,e)=>{
            if(message.Length==0||graph.Width<40)return;
            var bounds=new Rectangle(4,Math.Max(0,graph.Height-28),graph.Width-10,24);
            TextRenderer.DrawText(e.Graphics,message,graph.Font,bounds,started&&ticks%8<4?Color.Lime:Color.Gold,Color.Black,
                TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        };
        timer.Tick+=async (_,_)=>{
            if(pending||!timer.Enabled)return;
            if(board==null||target!=board||Flashing||!graph.Visible||!graph.Enabled||Form.ActiveForm!=this){Stop();return;}
            int session=generation;var current=board;pending=true;
            try{
                long sent=System.Diagnostics.Stopwatch.GetTimestamp();
                var p=await Task.Run(()=>Usb.AutoSample(current));
                if(session!=generation||graph.IsDisposed)return;
                if(target!=current||Flashing||!graph.Visible||!graph.Enabled||Form.ActiveForm!=this){Stop();return;}
                long now=System.Diagnostics.Stopwatch.GetTimestamp();
                if(now-lastFresh>System.Diagnostics.Stopwatch.Frequency){Stop("AutoTune · USB timeout");return;}
                if(p==null)return;
                if(now-sent>System.Diagnostics.Stopwatch.Frequency/5){Stop("AutoTune OFF · USB latency");return;}
                string feedback="";
                if(p.Invalid!=7){
                    string map=(p.Invalid&5)==0?(p.LivePa/1000m).ToString("0.0"):"—";
                    string lambda=(p.Invalid&6)==0?(p.LiveLambda/1000m).ToString("0.000"):"—";
                    feedback=$" · {map} kPa · λ {lambda}";
                }
                if(p.Status!=0){
                    string reason=p.Status switch{
                        1=>"Diagnostics",2=>Local("MAP / wideband feedback unavailable","Sem leitura válida do MAP / wideband"),
                        3=>"RPM / sync",4=>"Engine / warmup",5=>"Fuel / ignition cut",6=>"Acceleration",
                        7=>"VE / Lambda maps",8=>"Lambda correction",9=>"RPM / MAP range",_=>"ECU"};
                    window.Reset();
                    if(started&&!once&&p.Status is 5 or 6 or 9){message="AutoTune · "+reason+feedback;lastFresh=now;graph.Invalidate();return;}
                    Stop("AutoTune OFF · "+reason+(p.Status==2&&p.Invalid==7?" · WB01":"" ));return;
                }
                if(stamp==p.Time)return;
                stamp=p.Time;lastFresh=now;
                if(p.Fingerprint!=crc||p.Row<0||p.Row>=ys.Length||p.Column<0||p.Column>=xs.Length){
                    Stop("AutoTune OFF · VE / ECU mismatch");return;
                }
                int i=(ys.Length-1-p.Row)*xs.Length+p.Column;
                if(initial[i]*10!=p.BaseVe){Stop("AutoTune OFF · VE mismatch");return;}
                bool locked=cells[i].ReadOnly||cells[i].Value!=initial[i];
                started=true;ticks++;message=(locked?"AutoTune · Locked / tuned":"Autotuning…")+feedback+$" → {p.Target/1000m:0.000}";
                graph.Invalidate();
                if(once&&locked){Stop(message);return;}
                decimal? next=window.Step(p,i,initial[i],locked,speed,limit);
                if(next==null){if(once&&ticks>45)Stop("AutoTune · No adjustment");return;}
                applying=true;
                try{cells[i].Value=next.Value;tuned.Add(i);select(i,false);refresh();}
                finally{applying=false;}
                if(once)Stop("VE · "+next.Value+" %");
            }catch(Exception ex){if(session==generation&&!graph.IsDisposed)Stop("AutoTune OFF · "+ex.Message);}
            finally{pending=false;}
        };
    }
}
