using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    internal sealed class OilSettings
    {
        public bool Enabled {get;set;}
        public bool Latch {get;set;}
        public decimal Runtime {get;set;}=5;
        public decimal Delay {get;set;}=1;
        public int[] Rpm {get;set;}=[1000,2000,4000,6000,8000];
        public int TableVersion {get;set;}
        public decimal[] Kpa {get;set;}=[100,200,500,500,500];
        internal bool Valid()=>Runtime is >=0 and <=600 && Delay is >=0 and <=600 &&
            Rpm is {Length:5} && Kpa is {Length:5} && Kpa.All(p=>p is >=0 and <=5000) &&
            Rpm.All(r=>r is >=0 and <=30000) && Rpm.Zip(Rpm.Skip(1)).All(p=>p.First<p.Second);
        internal decimal Minimum(int rpm)
        {
            if(rpm<=Rpm[0]) return Kpa[0];
            for(int i=1;i<5;i++)
                if(rpm<=Rpm[i]) return Kpa[i-1]+(Kpa[i]-Kpa[i-1])*(rpm-Rpm[i-1])/(Rpm[i]-Rpm[i-1]);
            return Kpa[4];
        }
    }

    // Offline test model only. No transport or physical outputs.
    internal sealed class OilBench(OilSettings settings)
    {
        decimal? lowSince;
        bool latched;
        internal void Restart(){latched=false;lowSince=null;}
        internal int Sample(decimal runtime,int rpm,decimal? kpa)
        {
            if(latched) return 46;
            if(!settings.Enabled || !settings.Valid() || runtime<settings.Runtime || rpm<=0 ||
                kpa==null || kpa<0 || kpa>=settings.Minimum(rpm)) {
                lowSince=null;
                return 0;
            }
            if(lowSince==null || runtime<lowSince) lowSince=runtime;
            if(runtime-lowSince<settings.Delay) return 0;
            latched=settings.Latch;
            return 46;
        }
    }

    private Panel OilCutPage()
    {
        string O(int i)=>L("oil"+i);
        var page=new Panel {Name="oilPage",Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(O(0),0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("aw37"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"oil-cut.json");
        var cfg=new OilSettings();
        if(file!=null && File.Exists(file)) {
            try {
                var saved=JsonSerializer.Deserialize<OilSettings>(File.ReadAllText(file));
                if(saved==null || !saved.Valid()) throw new InvalidDataException();
                if(saved.TableVersion==0 && saved.Kpa.All(x=>x==0) && saved.Rpm.SequenceEqual(cfg.Rpm))
                    saved.Kpa=cfg.Kpa;
                cfg=saved;
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException) {
                status.Text=L("revError"); scroll.Enabled=false;
            }
        }
        void Save()
        {
            if(!scroll.Enabled || file==null) return;
            if(!cfg.Valid()){status.Text=O(11); return;}
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                cfg.TableVersion=1;
                File.WriteAllText(tmp,JsonSerializer.Serialize(cfg));
                FrameworkApi.Move(tmp,file,true);
                status.Text=L("aw37");
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){status.Text=L("revError");}
            finally {try {File.Delete(tmp);} catch(IOException){} catch(UnauthorizedAccessException){}}
        }
        Panel Box(int id,int y,int h)
        {
            var box=new Panel {Left=10,Top=y,Width=580,Height=h,BackColor=PanelColor};
            var label=Caption(O(id),10,0,450,18);
            label.AutoSize=true; label.Padding=new Padding(5,0,5,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);
            return box;
        }
        var main=Box(0,0,136);
        var outer=Box(9,140,150);
        var table=new TableFrame{Height=123};
        table.Attach(outer,Caption(O(10),12,0,180,18),21);
        void ResizeBoxes()=>main.Width=outer.Width=Math.Max(580,scroll.ClientSize.Width-28);
        scroll.Resize+=(_,_)=>ResizeBoxes();
        page.VisibleChanged+=(_,_)=>ResizeBoxes();
        void Row(int id,int y,Control input)
        {
            int x=language.Attribute("id")!.Value=="en"?182:240;
            input.Location=new Point(x,y);
            input.AccessibleName=O(id);
            var help=Caption("?",x-18,y,16,22);
            help.ForeColor=Color.DeepSkyBlue; help.Cursor=Cursors.Help;
            BindHelp(help,HelpTopic.OilCut);
            main.Controls.AddRange([Caption(O(id),12,y,x-32,22),help,input]);
            if(input is NumericUpDown) main.Controls.Add(Caption("s",x+111,y,40,22));
        }
        var enable=Selector(); enable.Name="oilEnable"; enable.Width=164;
        enable.Items.AddRange([O(2),O(3)]); enable.SelectedIndex=cfg.Enabled?1:0;
        Row(1,23,enable);
        var mode=Selector(); mode.Name="oilMode"; mode.Width=252;
        mode.Items.AddRange([O(5),O(6)]); mode.SelectedIndex=cfg.Latch?1:0;
        Row(4,49,mode);
        mode.SelectedIndexChanged+=(_,_)=>{cfg.Latch=mode.SelectedIndex==1; Save();};
        NumericUpDown Field(string name,decimal max,decimal value,int precision)=>new MatrixNumber() {
            Name=name,Width=104,BorderStyle=BorderStyle.FixedSingle,Maximum=max,DecimalPlaces=precision,
            Value=value,Increment=precision==0?1:0.1m,TextAlign=HorizontalAlignment.Center
        };
        var run=Field("oilRun",600,cfg.Runtime,1);
        var delay=Field("oilDelay",600,cfg.Delay,1);
        Row(7,75,run); Row(8,101,delay);
        run.ValueChanged+=(_,_)=>{cfg.Runtime=run.Value; Save();};
        delay.ValueChanged+=(_,_)=>{cfg.Delay=delay.Value; Save();};
        var unit=Caption("",207,18,140,20);
        unit.TextAlign=ContentAlignment.MiddleCenter;
        var axis=Caption("RPM (rpm)",207,92,140,20);
        axis.TextAlign=ContentAlignment.MiddleCenter;
        var tableHelp=Caption("?",9,17,18,20);
        tableHelp.ForeColor=Color.DeepSkyBlue;
        BindHelp(tableHelp,HelpTopic.OilCut);
        table.Controls.AddRange([tableHelp,unit,axis]);
        var cells=new NumericUpDown[5];
        bool syncing=false;
        for(int j=0;j<5;j++) {
            int i=j;
            var p=cells[i]=Field("oilPressure"+i,5000,cfg.Kpa[i],1);
            var r=Field("oilRpm"+i,30000,cfg.Rpm[i],0);
            p.Location=new Point(26+104*i,41); r.Location=new Point(p.Left,65);
            p.AccessibleName=O(10)+" "+(i+1); r.AccessibleName="RPM "+(i+1);
            p.ValueChanged+=(_,_)=>{
                if(syncing) return;
                cfg.Kpa[i]=Math.Min(5000,Math.Round(p.Value/prefs.PressureFactor,4)); Save();
            };
            r.ValueChanged+=(_,_)=>{cfg.Rpm[i]=(int)r.Value; Save();};
            table.Controls.AddRange([p,r]);
        }
        var rpmAxis=Enumerable.Range(0,5).Select(i=>(NumericUpDown)table.Controls["oilRpm"+i]!).ToArray();
        EditRow(rpmAxis,true);EditRow(cells,false,rpmAxis);
        ShadeCells(cells);
        ShadeCells(table.Controls.OfType<NumericUpDown>().Except(cells),true);
            table.Prepare(cells,rpmAxis);
        void Units()
        {
            syncing=true;
            unit.Text="("+prefs["pressureUnit"]+")";
            decimal scale=prefs.PressureFactor;
            for(int i=0;i<5;i++){
                cells[i].DecimalPlaces=scale<1?3:1;
                cells[i].Maximum=5000*scale;
                cells[i].Value=cfg.Kpa[i]*scale;
            }
            syncing=false;
        }
        Units(); PreferencesChanged+=Units;
        AttachAxes(table,"oil",()=>Snapshot(cells,rpmAxis,axis.Text,unit.Text),new Rectangle(4,41,22,23),
            ()=>outer.Height=table.Bottom+6,cells.Concat(rpmAxis).Select(n=>n.ContextMenuStrip));
        void ShowControls(){
            main.Height=cfg.Enabled?136:57;
            foreach(Control c in main.Controls) if(c.Top>=49) c.Visible=cfg.Enabled;
            outer.Visible=cfg.Enabled;
        }
        ShowControls();
        enable.SelectedIndexChanged+=(_,_)=>{cfg.Enabled=enable.SelectedIndex==1; ShowControls(); Save();};
        return page;
    }
}
