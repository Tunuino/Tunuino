namespace Tunuino;

internal sealed partial class StartWindow
{
    internal sealed class ScopeDisplay : Panel
    {
        private readonly List<(float[] Trigger,float[] Home)> history=new();
        private PointF[] trace=Array.Empty<PointF>();
        private int index,zoom=1;
        private double center=.5;
        internal bool[] Channels {get;}=[true,true];
        internal bool Combined {get; private set;}
        internal int Frames=>history.Count;
        internal event Action? Changed;
        internal ScopeDisplay(){
            DoubleBuffered=true;ResizeRedraw=true;
            MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left&&zoom>1){center=FrameworkApi.Clamp((double)e.X/Math.Max(1,Width),0,1);Invalidate();}};
        }
        internal void AddFrame(float[] trigger,float[] home){
            if(trigger.Length<2||trigger.Length!=home.Length)throw new ArgumentException("Invalid scope frame");
            history.Add((trigger.ToArray(),home.ToArray()));
            index=Frames-1;Changed?.Invoke();Invalidate();
        }
        internal void SelectFrame(int n){index=FrameworkApi.Clamp(n,0,Math.Max(0,Frames-1));Invalidate();}
        internal void ClearFrames(){history.Clear();index=0;zoom=1;center=.5;Changed?.Invoke();Invalidate();}
        internal void ToggleZoom(){zoom=zoom==1?2:1;center=.5;Invalidate();}
        internal void ToggleCombined(){Combined=!Combined;Invalidate();}
        internal Bitmap Snapshot(){
            var image=new Bitmap(Width,Height);
            using var g=Graphics.FromImage(image);g.Clear(PanelColor);Render(g);return image;
        }
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Render(e.Graphics);}
        private void Render(Graphics g){
            bool split=Channels[0]&&Channels[1]&&!Combined;
            int h=split?(Height-14)/2:Height;
            for(int c=0;c<2;c++){
                if(!Channels[c])continue;
                var r=new Rectangle(0,split?c*(h+14):0,Math.Max(1,Width-1),Math.Max(1,h-1));
                if(split||c==0||!Channels[0]){
                    g.FillRectangle(Brushes.Black,r);g.DrawRectangle(Pens.White,r);
                    if(Frames==0)TextRenderer.DrawText(g,"No data. Start a measurement to get some :)",Font,r,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                }
                if(Frames==0)continue;
                var frame=history[index];
                var values=c==0?frame.Trigger:frame.Home;
                int count=Math.Max(2,values.Length/zoom);
                int start=FrameworkApi.Clamp((int)(center*values.Length)-count/2,0,values.Length-count);
                float peak=1;
                for(int i=start;i<start+count;i++)peak=Math.Max(peak,Math.Abs(values[i]));
                PointF At(int i)=>new(r.Left+r.Width*(float)i/(count-1),r.Top+r.Height*(.5f-.46f*values[start+i]/peak));
                if(trace.Length!=count)trace=new PointF[count];
                for(int i=0;i<count;i++)trace[i]=At(i);
                g.DrawLines(c==0?Pens.LightGreen:Pens.Orange,trace);
            }
        }
    }

    private Panel TriggerScopePage(int[] selection){
        var page=new Panel{Name="scopePage",Dock=DockStyle.Fill,Visible=false};
        var title=Caption("Trigger oscilloscope",10,0,350,25);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill};
        title.Dock=DockStyle.Top;
        page.Controls.Add(scroll);page.Controls.Add(title);
        Panel Group(string text,int top,int height){
            var box=new Panel{Left=10,Top=top,Height=height,Width=600,BackColor=PanelColor};
            var label=Caption(text,10,0,300,18);label.AutoSize=true;label.Padding=new Padding(5,0,5,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);return box;
        }
        var settings=Group("Trigger/Home Oscilloscope",2,138);
        var results=Group("Result",145,535);
        var history=Group("History",685,80);
        int field=0;
        ComboBox Pick(string label,string name,int top,int width,int initial,string[] values){
            var row=new Panel{Left=10,Top=top,Height=25,Width=420};
            row.Controls.Add(Caption(label,0,0,100,23));
            var help=Caption("?",105,0,18,23);help.ForeColor=Color.DeepSkyBlue;
            BindHelp(help,HelpTopic.TriggerScope);row.Controls.Add(help);
            var pick=new ComboBox{Name=name,Left=124,Width=width,DropDownWidth=190,DropDownStyle=ComboBoxStyle.DropDownList};
            pick.Items.AddRange(values);int slot=field++;pick.SelectedIndex=selection[slot];
            pick.SelectedIndexChanged+=(_,_)=>selection[slot]=pick.SelectedIndex;row.Controls.Add(pick);settings.Controls.Add(row);return pick;
        }
        Pick("Sample time","scopeTime",24,155,3,["10 ms","25 ms","50 ms","100 ms","200 ms","400 ms","800 ms","Auto, RPM based 360°","Auto, RPM based 720°"]);
        Pick("Start mode","scopeMode",49,130,0,["Single","Continuous"]);
        var source=Pick("Trigger source","scopeSource",74,140,0,["Direct","Trigger Home signal","Trigger Error","Cylinder TDC"]);
        var cylinder=Pick("Cylinder #","scopeCylinder",99,130,0,["Cylinder 1","Cylinder 2","Cylinder 3","Cylinder 4","Cylinder 5","Cylinder 6","Cylinder 7","Cylinder 8","Cylinder 9","Cylinder 10","Cylinder 11","Cylinder 12"]);
        Button Command(Panel box,string name,string text,int width){
            var b=new Button{Name=name,Text=text,Width=width,Height=24,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(49,49,51),ForeColor=Color.White};
            b.FlatAppearance.BorderColor=Color.DimGray;box.Controls.Add(b);return b;
        }
        var start=Command(settings,"scopeStart","Start measurement",146);
        start.Enabled=false;
        var plot=new ScopeDisplay{Name="scopePlot",BackColor=PanelColor};results.Controls.Add(plot);
        var zoom=Command(results,"scopeZoom","⊕",24);
        var save=Command(results,"scopeSave","▣",24);
        var merge=Command(results,"scopeMerge","↕",24);
        var ch1=Command(results,"scopeCH1","CH1",31);
        var ch2=Command(results,"scopeCH2","CH2",31);
        void Channels(){
            ch1.BackColor=plot.Channels[0]?Color.LightGreen:Color.Gray;
            ch2.BackColor=plot.Channels[1]?Color.LightGreen:Color.Gray;
            ch1.ForeColor=ch2.ForeColor=Color.Black;plot.Invalidate();
        }
        Channels();
        ch1.Click+=(_,_)=>{plot.Channels[0]=!plot.Channels[0];Channels();};
        ch2.Click+=(_,_)=>{plot.Channels[1]=!plot.Channels[1];Channels();};
        zoom.Click+=(_,_)=>plot.ToggleZoom();
        merge.Click+=(_,_)=>plot.ToggleCombined();
        void Export(){
            using var dialog=new SaveFileDialog{FileName="trigger_oscilloscope",DefaultExt="png",Filter="PNG|*.png"};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{using var image=plot.Snapshot();image.Save(dialog.FileName,System.Drawing.Imaging.ImageFormat.Png);}
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException){
                MessageBox.Show(this,ex.Message,title.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        save.AccessibleName="Save as image...";save.Click+=(_,_)=>Export();
        var menu=new ContextMenuStrip();menu.Items.Add("Save as image...",null,(_,_)=>Export());
        plot.ContextMenuStrip=menu;plot.Disposed+=(_,_)=>menu.Dispose();
        var slider=new TrackBar{Name="scopeHistory",Left=18,Top=24,Maximum=0};
        history.Controls.Add(slider);
        var clear=Command(history,"scopeClear","Clear",66);
        clear.Click+=(_,_)=>plot.ClearFrames();
        plot.Changed+=()=>{slider.Maximum=Math.Max(0,plot.Frames-1);slider.Value=slider.Maximum;};
        slider.ValueChanged+=(_,_)=>plot.SelectFrame(slider.Value);
        void Arrange(){
            int extra=source.SelectedIndex==3?25:0;
            cylinder.Parent!.Visible=extra!=0;
            start.Location=new Point(18,99+extra);
            var pos=scroll.AutoScrollPosition;
            int w=Math.Max(470,scroll.ClientSize.Width-28);
            int h=FrameworkApi.Clamp(scroll.ClientSize.Height-240-extra,272,535);
            settings.SetBounds(pos.X+10,pos.Y+2,w,138+extra);
            results.SetBounds(settings.Left,settings.Bottom+5,w,h);
            history.SetBounds(settings.Left,results.Bottom+5,w,80);
            plot.SetBounds(68,34,w-119,h-64);
            int x=plot.Right+4;
            zoom.Location=new Point(x,h/2-102);save.Location=new Point(x,h/2-54);
            merge.Location=new Point(x,h/2-29);ch1.Location=new Point(x,h/2+45);ch2.Location=new Point(x,h/2+70);
            slider.Width=Math.Min(750,w-126);clear.Location=new Point(slider.Right+20,35);
        }
        source.SelectedIndexChanged+=(_,_)=>Arrange();
        scroll.Resize+=(_,_)=>Arrange();Arrange();
        // Keep the native controls but preserve the old per-visit display state.
        page.VisibleChanged+=(_,_)=>{
            if(page.Visible||page.Disposing||page.IsDisposed||Disposing)return;
            plot.ClearFrames();
            if(plot.Combined)plot.ToggleCombined();
            plot.Channels[0]=plot.Channels[1]=true;
            Channels();
            scroll.AutoScrollPosition=Point.Empty;
        };
        return page;
    }
}
