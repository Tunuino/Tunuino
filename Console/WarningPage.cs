using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // Same fixed-point units as TNWN0001, except calibrated EGT is in tenths of °C.
    internal record WarningSample(int? Rpm,int? Map,int? Coolant,int? Lambda,int? Target,
        int? Duty,int? ExternalEgt,int? Voltage,bool Running);

    internal static int WarningFlags(WarningSample s,int[] v)
    {
        int flags=0;
        if(s.Rpm>v[0]) flags|=1;
        if(s.Map>v[1]) flags|=2;
        if(s.Coolant>v[2]) flags|=4;
        if(s.Rpm>1200 && s.Map>900 && s.Target>0 && (long?)s.Lambda-s.Target>v[3]) flags|=8;
        if(s.Duty>v[4]) flags|=16;
        if(s.Running && s.ExternalEgt>10*v[5]) flags|=32;
        if(s.Voltage>v[6]) flags|=64;
        return flags;
    }
    readonly TableLayoutPanel warningStrip=new() { Dock=DockStyle.Bottom,Height=44,Visible=false,
        ColumnCount=7,RowCount=1,BackColor=PanelColor,Name="warningStrip" };
    internal Action<WarningSample?> ShowWarnings {get; private set;}=_=>{};
    internal int ActiveWarnings {get; private set;}
    private Panel WarningPage()
    {
        var page=new Panel { Name="warnPage",Dock=DockStyle.Fill,Visible=false };
        var title=Caption(L("warnPage"),0,0,500,28);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var hint=Caption(L("warnLocal"),0,0,600,26);
        hint.Name="warnStatus";
        hint.Padding=new Padding(14,0,0,0);
        hint.Dock=DockStyle.Bottom;
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        page.Controls.AddRange([scroll,title,hint]);
        var tips=new ToolTip();
        page.Disposed+=(_,_)=>tips.Dispose();
        int[] v=[6500,1800,1000,100,900,950,1800];
        int[] low=[0,0,-600,0,0,0,0], high=[30000,10000,2000,5000,1000,2000,6000];
        bool Valid(int[] a)=>a.Length==7 && a.Select((x,i)=>x>=low[i] && x<=high[i]).All(ok=>ok);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"proteus-warnings.bin");
        if(file!=null && File.Exists(file)) {
            try {
                byte[] bytes=File.ReadAllBytes(file);
                if(bytes.Length!=36 || !bytes.AsSpan(0,8).SequenceEqual("TNWN0001"u8)) throw new InvalidDataException();
                var decoded=Enumerable.Range(0,7).Select(i=>BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8+i*4))).ToArray();
                if(!Valid(decoded)) throw new InvalidDataException();
                v=decoded;
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException) {
                scroll.Enabled=false;
                hint.Text=L("revError"); hint.ForeColor=Color.Gold;
            }
        }
        void Save()
        {
            if(!scroll.Enabled) return;
            hint.ForeColor=Color.Gold;
            if(!Valid(v)) throw new InvalidDataException();
            if(file==null) { hint.Text=L("warnLocal"); hint.ForeColor=ForeColor; return; }
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                using(var writer=new BinaryWriter(File.Create(tmp))) {
                    writer.Write("TNWN0001"u8);
                    foreach(var x in v) writer.Write(x);
                }
                File.Move(tmp,file,true);
                hint.Text=L("warnLocal"); hint.ForeColor=ForeColor;
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                hint.Text=L("revError");
            } finally { try { File.Delete(tmp); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
        }
        Panel Section(string key)
        {
            var box=new Panel { Name="warnings_"+key+"Group",BackColor=PanelColor };
            var label=Caption(L(key),10,0,200,20);
            label.AutoSize=true;
            label.Padding=new Padding(5,1,7,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,9,box.Width-3,box.Height-11),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);
            return box;
        }



        var box=Section("warnLevels");
        var fields=new NumericUpDown[7];
        var units=new Label[7];
        var live=new Label[7];
        var timer=new System.Windows.Forms.Timer {Interval=500};
        page.Disposed+=(_,_)=>timer.Dispose();
        WarningSample? current=null;
        bool syncing=false,flash=false;
        int left=language.Attribute("id")!.Value=="en"?190:218;
        decimal ConvertUnit(int i,decimal raw)
        {
            decimal value=i switch {1=>raw*prefs.PressureFactor/10,2 or 4=>raw/10,3=>raw/1000,6=>raw/100,_=>raw};
            return (i==2 || i==5) && prefs["tempUnit"]=="Fahrenheit"?value*1.8m+32:value;
        }
        void PaintWarnings()
        {
            for(int i=0;i<7;i++)
                live[i].BackColor=flash && (ActiveWarnings&(1<<i))!=0?Accent:PanelColor;
        }
        timer.Tick+=(_,_)=>{ flash=!flash; PaintWarnings(); };
        void Render()
        {
            var s=current;
            if(s==null || !scroll.Enabled) {
                timer.Stop();
                warningStrip.Visible=false;
                ActiveWarnings=0;
                flash=false;
                PaintWarnings();
                return;
            }
            int previous=ActiveWarnings;
            ActiveWarnings=WarningFlags(s,v);
            decimal?[] values=[s.Rpm,s.Map,s.Coolant,s.Lambda,s.Duty,s.ExternalEgt/10m,s.Voltage];
            string[] names=["RPM","MAP","CLT","Lambda","Inj. %","EGT","V"];
            for(int i=0;i<7;i++) {
                string number=values[i] is decimal x?ConvertUnit(i,x).ToString("F"+fields[i].DecimalPlaces):"—";
                live[i].Text=names[i]+Environment.NewLine+number;
            }
            warningStrip.Visible=true;
            if(previous!=ActiveWarnings) flash=ActiveWarnings!=0;
            timer.Enabled=ActiveWarnings!=0;
            PaintWarnings();
        }
        ShowWarnings=s=>{current=s; Render();};
        void Row(int i)
        {
            int y=24+25*i;
            var caption=Caption(L("warn"+i),12,y,left-33,21);
            var q=Caption("?",left-17,y,14,21);
            q.ForeColor=Color.DeepSkyBlue;
            q.Cursor=Cursors.Help;
            string help=L("warnHelp"+i);
            tips.SetToolTip(q,help);
            tips.SetToolTip(caption,help);
            q.Click+=(_,_)=>tips.Show(help,q,0,q.Height,6000);
            var n=fields[i]=new NumericUpDown {Name="warnValue"+i,Left=left,Top=y,Width=102,
                AccessibleName=caption.Text,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.WhiteSmoke};
            n.ValueChanged+=(_,_)=>{
                if(syncing) return;
                decimal zero=ConvertUnit(i,0);
                v[i]=(int)Math.Round((n.Value-zero)/(ConvertUnit(i,1)-zero),MidpointRounding.AwayFromZero);
                Save();
                Render();
            };
            units[i]=Caption("",left+110,y,360,21);
            box.Controls.AddRange([caption,q,n,units[i]]);
            warningStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/7));
            live[i]=new Label {Name="warnLive"+i,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill,
                Margin=new Padding(1),ForeColor=Color.WhiteSmoke};
            warningStrip.Controls.Add(live[i],i,0);
        }
        for(int i=0;i<7;i++) Row(i);
        void Sync()
        {
            syncing=true;
            string temp=prefs["tempUnit"]=="Fahrenheit"?"°F":"°C";
            string pressure=prefs["pressureUnit"];
            string[] suffix=["rpm",pressure,temp,L("warnLoad"),"%",temp+"  "+L("warnRun"),"V"];
            for(int i=0;i<7;i++) {
                var n=fields[i];
                n.DecimalPlaces=i switch {0=>0,1=>pressure=="bar"?3:pressure=="psi"?2:1,2 or 4=>1,3=>3,5=>temp=="°F"?1:0,_=>2};
                n.Minimum=ConvertUnit(i,low[i]);
                n.Maximum=ConvertUnit(i,high[i]);
                n.Increment=ConvertUnit(i,1)-ConvertUnit(i,0);
                n.Value=ConvertUnit(i,v[i]);
                units[i].Text=suffix[i];
            }
            syncing=false;
            Render();
        }
        Sync();
        PreferencesChanged+=Sync;
        void Arrange()=>box.SetBounds(10+scroll.AutoScrollPosition.X,scroll.AutoScrollPosition.Y,
            Math.Max(700,scroll.ClientSize.Width-28),207);
        scroll.Resize+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{ if(page.Visible) Arrange(); };
        Arrange();
        return page;
    }
}