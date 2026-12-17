using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // TNREV001 matches config/rev_limit.h in the Proteus bench tests.
    private Panel RevPage()
    {
        var page=new Panel { Name="revPage",Dock=DockStyle.Fill,Visible=false };
        var title=Caption(L("revPage"),0,0,500,28);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var hint=Caption(L("revLocal"),0,0,600,26);
        hint.Name="revStatus";
        hint.Padding=new Padding(14,0,0,0);
        hint.Dock=DockStyle.Bottom;
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        page.Controls.AddRange([scroll,title,hint]);
        var tips=new ToolTip();
        page.Disposed+=(_,_)=>tips.Dispose();
        int[] values=[0,7000,5000,0,0,0,0,0,400,0,0,1,200,0,0,0,0,250,100,0,20,80,200,300,0,300,50,0,
            0,25,45,65,95,120,6000,6000,6500,7500,7500,5000];
        var path=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"proteus-rev.bin");
        bool readable=true,ready=false,dirty=false;
        var checks=new List<Func<bool>>();
        var setters=new List<Action>();
        var sections=new List<(Panel box,Func<bool> show,List<(Control[] items,Func<bool> show)> rows)>();
        void LayoutRows()
        {
            if(!ready) return;
            scroll.SuspendLayout();
            int y=scroll.AutoScrollPosition.Y;
            foreach(var section in sections) {
                var box=section.box;
                box.Visible=section.show();
                if(!section.show()) continue;
                int top=23;
                foreach(var row in section.rows) {
                    var visible=row.show();
                    foreach(var item in row.items) {
                        item.Visible=visible;
                        if(visible) item.Top=top;
                    }
                    if(visible) top+=27;
                }
                box.SetBounds(10+scroll.AutoScrollPosition.X,y,Math.Max(630,scroll.ClientSize.Width-28),top+7);
                y+=box.Height+4;
            }
            scroll.ResumeLayout();
        }
        void SaveBench()
        {
            if(!ready || !readable || !dirty || path==null) return;
            if(Enumerable.Range(29,5).Any(i=>values[i]<=values[i-1])) {
                hint.Text=L("revAxisError"); hint.ForeColor=Color.Gold; return;
            }
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                using(var writer=new BinaryWriter(File.Create(tmp))) {
                    writer.Write("TNREV001"u8);
                    foreach(var v in values) writer.Write(v);
                }
                File.Move(tmp,path,true);
                dirty=false;
                hint.Text=L("revLocal"); hint.ForeColor=ForeColor;
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                hint.Text=L("revError"); hint.ForeColor=Color.Gold;
            } finally { try { File.Delete(tmp); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
        }
        void UpdateValue(int index,int value,bool layout=false)
        {
            if(!ready) return;
            values[index]=value;
            dirty=true;
            if(layout) LayoutRows();
            SaveBench();
        }
        void Section(string key,Func<bool>? show=null)
        {
            var box=new Panel { Name=key+"Group",BackColor=PanelColor };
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
            sections.Add((box,show??(()=>true),new()));
        }
        int left=language.Attribute("id")!.Value=="en"?226:282;
        void Row(string key,Control input,Func<bool>? show=null,string unit="",string? help=null)
        {
            var label=Caption(L(key),12,0,left-34,23);
            var q=Caption("?",left-18,0,16,23);
            q.ForeColor=Color.DeepSkyBlue;
            q.Cursor=Cursors.Help;
            string detail=L(help??key);
            tips.SetToolTip(label,L(key)); tips.SetToolTip(q,detail);
            q.Click+=(_,_)=>tips.Show(detail,q,0,q.Height,4000);
            input.AccessibleName=L(key);
            input.Left=left;
            Control[] items=[label,q,input,Caption(unit,left+input.Width+7,0,90,23)];
            sections[^1].box.Controls.AddRange(items);
            sections[^1].rows.Add((items,show??(()=>true)));
        }
        void Choice(int i,string key,string[] options,Func<bool>? show=null,string? help=null)
        {
            var input=Selector();
            input.Name=key+i;
            input.Width=options.Length>2 || i==5?292:202;
            input.Items.AddRange(options.Select(k=>k=="RPM"?k:L(k)).ToArray());
            checks.Add(()=>values[i]>=0 && values[i]<options.Length);
            setters.Add(()=>input.SelectedIndex=values[i]);
            input.SelectedIndexChanged+=(_,_)=>UpdateValue(i,input.SelectedIndex,true);
            Row(key,input,show,help:help);
        }
        NumericUpDown Field(int i,int min,int max,int scale=1)
        {
            var n=new NumericUpDown {Name="revValue"+i,Minimum=(decimal)min/scale,Maximum=(decimal)max/scale,
                Width=112,Increment=1m/scale,DecimalPlaces=scale==1?0:scale==10?1:3,
                BorderStyle=BorderStyle.FixedSingle,BackColor=Color.WhiteSmoke};
            checks.Add(()=>values[i]>=min && values[i]<=max);
            setters.Add(()=>n.Value=(decimal)values[i]/scale);
            n.ValueChanged+=(_,_)=>UpdateValue(i,(int)(n.Value*scale));
            return n;
        }
        string[] toggle=["disabled","enabled"];
        bool table()=>values[0]==2;
        bool second()=>values[0]==1;
        bool pi()=>values[4]==1;
        bool custom()=>values[15]==1;
        bool predictive()=>values[24]==1;
        bool throttle()=>values[19]==1;
        Section("revTitle");
        Choice(0,"revSource",["revSingle","revSwitch","revTable"],help:"revHelp");
        Choice(4,"revMode",["revBand","revReg"]);
        Row("revPrimary",Field(1,1,30000),()=>!table(),"rpm");
        Row("revSecond",Field(2,1,30000),second,"rpm");
        Choice(3,"revTC",toggle,second);
        Section("revTab",table);
        Choice(27,"revAxis",["revCool","revTPS","revSpeed"]);
        for(int r=1;r>=0;r--) {
            var cells=new List<Control>();
            var caption=Caption(r==0?L("revAxis"):"RPM",12,0,145,23);
            cells.Add(caption);
            for(int j=0;j<6;j++) {
                var n=r==0?Field(28+j,-100,1000):Field(34+j,1,30000);
                n.Width=73; n.Left=158+j*76;
                n.AccessibleName=caption.Text+" "+(j+1);
                cells.Add(n);
            }
            ShadeCells(cells.OfType<NumericUpDown>(),r==0);
            sections[^1].box.Controls.AddRange(cells.ToArray());
            sections[^1].rows.Add((cells.ToArray(),()=>true));
        }
        void Mode(int offset)
        {
            Choice(7+offset,"revType",["revFuel","revIgn","revFI","revIF"]);
            if(offset==0) {
                Choice(5,"revDual",["disabled","revOn"],help:"revHelp");
                Choice(6,"revPattern",["revRandom","revSeq"]);
            }
            Row("revRange",Field(8+offset,1,10000),()=>!pi(),"rpm","revBandHelp");
            Row("revRetard",Field(9+offset,-90,0),unit:"°");
            Row("revEnrich",Field(10+offset,0,1000,10),unit:"%",help:"revEnrichHelp");
        }
        Section("revSettings"); Mode(0);
        Section("revDualSettings",()=>values[5]==1); Mode(4);
        Section("revReg",pi);
        Choice(15,"revGain",["revDefault","revCustom"]);
        Choice(16,"revRpm",["revFast","RPM"]);
        Row("revP",Field(17,0,10000,1000),custom);
        Row("revI",Field(18,0,10000,1000),custom);
        Section("revThrottle",pi);
        Choice(19,"revThrottle",toggle);
        Row("revTarget",Field(20,0,100),throttle,"%");
        Row("revClose",Field(21,0,1000),throttle,"%/s");
        Row("revOpen",Field(22,0,1000),throttle,"%/s");
        Row("revRelease",Field(23,0,10000),throttle,"rpm");
        Section("revPredict");
        Choice(24,"revPredict",toggle,help:"revPredictHelp");
        Row("revMax",Field(25,0,10000),predictive,"rpm");
        Row("revFactor",Field(26,0,1000),predictive,"ms");
        if(path!=null && File.Exists(path)) {
            var defaults=values.ToArray();
            try {
                var b=File.ReadAllBytes(path);
                if(b.Length!=168 || !b.AsSpan(0,8).SequenceEqual("TNREV001"u8)) throw new InvalidDataException();
                for(int i=0;i<values.Length;i++) values[i]=BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(8+i*4));
                if(checks.Any(check=>!check()) || Enumerable.Range(29,5).Any(i=>values[i]<=values[i-1])) throw new InvalidDataException();
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException) {
                values=defaults; readable=false; scroll.Enabled=false;
                hint.Text=L("revError"); hint.ForeColor=Color.Gold;
            }
        }
        foreach(var set in setters) set();
        ready=true;
        scroll.Resize+=(_,_)=>LayoutRows();
        page.VisibleChanged+=(_,_)=>{ if(page.Visible) LayoutRows(); else SaveBench(); };
        FormClosing+=(_,_)=>SaveBench();
        LayoutRows();
        return page;
    }
}