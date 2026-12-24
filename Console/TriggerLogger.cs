using System.Globalization;

namespace Tunuino;

internal sealed partial class StartWindow
{
    internal sealed class TriggerPlot : Panel
    {
        private (int Time,int Flag)[] samples=[];
        private int first,hover=-1,zero;
        internal event Action? SamplesChanged;
        internal int Count=>samples.Length;
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal int Offset {get=>first;set{first=FrameworkApi.Clamp(value,0,Math.Max(0,Count-100));hover=-1;Invalidate();}}
        internal void LoadSamples(IEnumerable<string> lines){
            var data=new List<(int,int)>();
            foreach(string line in lines){
                if(string.IsNullOrWhiteSpace(line))continue;
                var parts=line.Split('\t');
                if(parts.Length!=2||!int.TryParse(parts[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out int time)||time<0||
                    !int.TryParse(parts[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int flag)||data.Count>=1000000)
                    throw new InvalidDataException("Invalid trigger log");
                data.Add((time,flag));
            }
            if(data.Count==0)throw new InvalidDataException("Empty trigger log");
            samples=data.ToArray();zero=0;Offset=Count;SamplesChanged?.Invoke();
        }
        internal IEnumerable<string> Lines()=>samples.Select(s=>FormattableString.Invariant($"{s.Time}\t{s.Flag}"));
        internal void ClearSamples(){samples=[];zero=0;Offset=0;SamplesChanged?.Invoke();}
        internal TriggerPlot(){
            DoubleBuffered=true;ResizeRedraw=true;
            MouseMove+=(_,e)=>{int i=Hit(e.Location);if(i!=hover){hover=i;Invalidate();}};
            MouseLeave+=(_,_)=>{hover=-1;Invalidate();};
            MouseClick+=(_,e)=>{int i=Hit(e.Location);if(i>=0&&e.Button==MouseButtons.Left){zero=i;Invalidate();}};
        }
        private Rectangle Plot=>new(52,12,Math.Max(1,Width-66),Math.Max(1,Height-46));
        private int Hit(Point pt){
            var r=Plot;
            if(!r.Contains(pt))return -1;
            int i=first+(pt.X-r.X)*100/r.Width;
            return i<Count?i:-1;
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;var r=Plot;
            g.FillRectangle(Brushes.Black,r);
            int end=Math.Min(Count,first+100);
            double max=1000;
            for(int i=first;i<end;i++)max=Math.Max(max,Math.Ceiling(samples[i].Time/1000d)*1000);
            for(int i=0;i<=10;i++){
                int y=r.Bottom-i*r.Height/10;
                g.DrawLine(Pens.LightGray,r.Left,y,r.Right,y);
                TextRenderer.DrawText(g,(i*max/10).ToString("0"),Font,new Rectangle(0,y-10,r.Left,20),Color.White,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
            }
            g.DrawRectangle(Pens.LightGray,r);
            float step=r.Width/100f;
            for(int i=first;i<end;i++){
                float x=r.Left+(i-first+.5f)*step,h=(float)(r.Height*(samples[i].Time/max));
                g.FillRectangle(i==hover?Brushes.DarkRed:Brushes.Orange,x-step*.4f,r.Bottom-h,step*.8f,h);
                if((i-zero)%10==0){
                    var state=g.Save();
                    g.TranslateTransform(x-7,r.Bottom+33);g.RotateTransform(-90);
                    g.DrawString((i-zero).ToString(),Font,Brushes.White,0,0);g.Restore(state);
                }
            }
            if(hover>=first&&hover<end){
                int time=samples[hover].Time;
                string ratio=hover>0&&samples[hover-1].Time>0?(100d*time/samples[hover-1].Time).ToString("0")+"%":"—";
                string info=$"{hover-zero}\n{time}µs\n{ratio}";
                var size=TextRenderer.MeasureText(info,Font);
                var b=new Rectangle(r.Right-size.Width-10,r.Top+2,size.Width+7,size.Height+6);
                g.FillRectangle(Brushes.Black,b);g.DrawRectangle(Pens.White,b);
                TextRenderer.DrawText(g,info,Font,new Point(b.X+3,b.Y+3),Color.White);
            }
        }
    }

    private Panel TriggerLoggerPage(){
        var page=new Panel{Name="triggerLoggerPage",Dock=DockStyle.Fill,Visible=false};
        var title=Caption("Trigger logger",10,0,350,25);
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
        var settings=Group("Trigger logger (time between trigger signals)",2,58);
        var actions=Group("Control",65,60);
        var results=Group("Result",130,486);
        settings.Controls.Add(Caption("Logging mode",10,23,100,23));
        var help=Caption("?",115,23,18,23);help.ForeColor=Color.DeepSkyBlue;
        BindHelp(help,HelpTopic.TriggerLogger);settings.Controls.Add(help);
        var mode=new ComboBox{Name="triggerLogMode",Left=134,Top=23,Width=132,DropDownStyle=ComboBoxStyle.DropDownList};
        mode.Items.AddRange(new object[]{"Normal","Home/Cam","VVT Intake 1","VVT Exhaust 1","VVT Intake 2","VVT Exhaust 2"});
        mode.SelectedIndex=0;settings.Controls.Add(mode);
        var chart=new TriggerPlot{Name="triggerPlot",Left=18,Top=24};
        var slider=new TrackBar{Name="triggerPosition",Left=18,Minimum=0,Maximum=0,TickStyle=TickStyle.BottomRight,LargeChange=100};
        results.Controls.Add(chart);results.Controls.Add(slider);
        void LayoutLog(){
            int width=Math.Max(570,scroll.ClientSize.Width-28);
            settings.Width=actions.Width=results.Width=width;
            results.Height=FrameworkApi.Clamp(scroll.ClientSize.Height-142,290,486);
            chart.Size=new Size(width-36,results.Height-90);
            slider.Top=chart.Bottom+6;slider.Width=Math.Min(900,width-40);
        }
        scroll.Resize+=(_,_)=>LayoutLog();LayoutLog();
        slider.ValueChanged+=(_,_)=>chart.Offset=slider.Value;
        Button Command(string name,string text,int x,int width){
            var b=new Button{Name=name,Text=text,Left=x,Top=24,Width=width,Height=24,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(49,49,51),ForeColor=Color.White};
            b.FlatAppearance.BorderColor=Color.DimGray;actions.Controls.Add(b);return b;
        }
        Command("triggerStop","Stop",18,65).Enabled=false;
        Command("triggerStart","Start",103,65).Enabled=false;
        var clear=Command("triggerClear","Clear",223,65);
        var save=Command("triggerSave","Save to file",343,94);
        var open=Command("triggerOpen","Open file",463,85);
        void RefreshLog(){
            save.Enabled=chart.Count>0;
            slider.TickFrequency=Math.Max(1,chart.Count/100);
            slider.Maximum=Math.Max(0,chart.Count-100);slider.Value=slider.Maximum;
        }
        chart.SamplesChanged+=RefreshLog;
        RefreshLog();
        clear.Click+=(_,_)=>{chart.ClearSamples();};
        const string filter="Trigger log|*.MaxxECU-triggerlog";
        open.Click+=(_,_)=>{
            using var dialog=new OpenFileDialog{Filter=filter,Title="Open trigger log"};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{
                if(new FileInfo(dialog.FileName).Length>32000000)throw new InvalidDataException("Trigger log too large");
                chart.LoadSamples(File.ReadLines(dialog.FileName));
            }catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException){
                MessageBox.Show(this,ex.Message,title.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        };
        save.Click+=(_,_)=>{
            using var dialog=new SaveFileDialog{Filter=filter,Title="Save trigger log",DefaultExt="MaxxECU-triggerlog",FileName=$"triggerlog_trig_{DateTime.Now:yyyy-MM-dd_HHmmss}"};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{File.WriteAllLines(dialog.FileName,chart.Lines());}
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){
                MessageBox.Show(this,ex.Message,title.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        };
        return page;
    }
}
