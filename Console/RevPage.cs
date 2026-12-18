using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // TNREV002 stores the full desktop matrix separately from the legacy bench curve.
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
            0,25,45,65,95,120,6000,6000,6500,7500,7500,5000,
            6000,6000,6500,7500,7500,5000,5333,5333,5667,7500,7500,5000,
            4667,4667,4833,7500,7500,5000,4000,4000,4000,7500,7500,5000,0,25,50,75,100];
        var legacy=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"proteus-rev.bin");
        var path=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"rev-table-v2.bin");
        bool BadAxes()=>Enumerable.Range(29,5).Concat(Enumerable.Range(65,4)).Any(i=>values[i]<=values[i-1]);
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
                    if(visible) top+=row.items[0].Name=="revFrame"?row.items[0].Height:27;
                }
                box.SetBounds(10+scroll.AutoScrollPosition.X,y,Math.Max(630,scroll.ClientSize.Width-28),top+7);
                y+=box.Height+4;
            }
            scroll.ResumeLayout();
        }
        void SaveBench()
        {
            if(!ready || !readable || !dirty || path==null) return;
            if(BadAxes()) {
                hint.Text=L("revAxisError"); hint.ForeColor=Color.Gold; return;
            }
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                using(var writer=new BinaryWriter(File.Create(tmp))) {
                    writer.Write("TNREV002"u8);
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
            BindHelp(q,HelpTopic.Rev);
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
            n.ValueChanged+=(_,_)=>{
                if(i>=28 && (i<34 || i>=64) && n.Value!=Math.Round(n.Value)){n.Value=Math.Round(n.Value);return;}
                UpdateValue(i,(int)(n.Value*scale));
            };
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
        var outer=sections[^1].box;
        var lang=language.Attribute("id")!.Value;
        outer.Controls[0].Text=lang switch{"pt"=>"Tabela de limite de rotações","de"=>"Drehzahlbegrenzertabelle",_=>"Rev limit table"};
        var frame=new Panel{Name="revFrame",Left=12,Height=208,Width=606,BackColor=Color.FromArgb(65,67,69)};
        outer.Controls.Add(frame);
        sections[^1].rows.Add(([frame],()=>true));
        outer.Resize+=(_,_)=>frame.Width=Math.Max(606,outer.Width-24);
        frame.Paint+=(_,e)=>{
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(Pens.LightGray,new Rectangle(1,8,frame.Width-3,frame.Height-10),new Size(7,7));
        };
        var legend=Caption(L("revTab"),12,0,180,18);legend.AutoSize=true;
        var grid=new Panel{Name="revGrid",Left=7,Top=18,Width=448,Height=186};
        var graph=new Panel{Name="revGraph",Visible=false};
        frame.Controls.AddRange([legend,grid,graph]);
        var qTable=Caption("?",5,0,18,19);qTable.ForeColor=Color.DeepSkyBlue;BindHelp(qTable,HelpTopic.Rev);
        var heading=Caption(lang=="en"?"Rev limit RPM":L("revTab"),86,0,350,19);heading.TextAlign=ContentAlignment.MiddleCenter;
        grid.Controls.AddRange([qTable,heading]);
        grid.Paint+=(_,e)=>{
            e.Graphics.TranslateTransform(0,164);e.Graphics.RotateTransform(-90);
            using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            e.Graphics.DrawString(L("revTPS")+" (%)",Font,Brushes.White,new RectangleF(0,0,144,22),format);
        };
        string[] axisNames=[L("revCool"),L("revTPS"),L("revSpeed")];
        checks.Add(()=>values[27]>=0 && values[27]<axisNames.Length);
        var sourceLabel=Caption("",25,163,418,21);
        sourceLabel.Name="revSourceLabel";
        sourceLabel.AutoEllipsis=true;sourceLabel.TextAlign=ContentAlignment.MiddleCenter;
        grid.Controls.Add(sourceLabel);
        void ShowSource(){
            sourceLabel.Text=(lang=="en" && values[27]==0?"Coolant temp":axisNames[values[27]])+
                (values[27] switch{0=>" (°C)",1=>" (%)",_=>" (km/h)"});
            graph.Invalidate();
            tips.SetToolTip(sourceLabel,sourceLabel.Text);
        }
        setters.Add(ShowSource);
        var matrix=new List<NumericUpDown>();
        var throttleAxis=new List<NumericUpDown>();
        NumericUpDown[] revBreaks=[];
        for(int r=4;r>=-1;r--) {
            bool axis=r<0;
            var cells=new List<Control>();
            if(!axis){

                var tps=Field(64+r,0,100);
                tps.Left=25;tps.Width=60;tps.DecimalPlaces=1;tps.AccessibleName="TPS % "+(r+1);
                throttleAxis.Insert(0,tps);cells.Add(tps);ShadeCells([tps],true);
            }
            for(int j=0;j<6;j++){
                var n=axis?Field(28+j,-100,1000):Field(34+r*6+j,1,30000);
                n.Width=60;n.Left=85+j*60;
                if(axis)n.DecimalPlaces=1;
                n.AccessibleName=(axis?L("revAxis"):"RPM "+(r+1))+" "+(j+1);
                cells.Add(n);
                if(!axis)matrix.Add(n);
            }
            if(axis){revBreaks=cells.OfType<NumericUpDown>().ToArray();ShadeCells(revBreaks,true);}
            foreach(var cell in cells)cell.Top=20+(4-r)*24;
            grid.Controls.AddRange(cells.ToArray());
        }
        EditRow(throttleAxis,true);EditRow(revBreaks,true,sourceMenu:change=>{
            change.Enabled=true;
            for(int i=0;i<axisNames.Length;i++){
                int index=i;
                change.DropDownItems.Add(axisNames[i],null,(_,_)=>{
                    UpdateValue(27,index);ShowSource();
                });
            }
            change.DropDownOpening+=(_,_)=>{
                for(int i=0;i<axisNames.Length;i++)
                    ((ToolStripMenuItem)change.DropDownItems[i]).Checked=values[27]==i;
            };
        });
        foreach(var row in matrix.Chunk(6))EditRow(row,false,revBreaks);
        ShadeCells(matrix);
        int view=0;
        var buttons=new List<Button>();
        void ArrangeView(){
            bool stacked=view==2 && frame.Width<845;
            frame.Height=view==0?208:stacked?456:view==1?302:278;
            grid.Visible=view!=1;graph.Visible=view!=0;
            int x=view==2&&!stacked?460:8,y=stacked?207:37;
            graph.SetBounds(x,y,Math.Max(300,frame.Width-x-8),frame.Height-y-9);
            int right=frame.Width-10;
            for(int i=2;i>=0;i--){
                var b=buttons[i];right-=b.Width;b.Left=right;right-=4;
                b.BackColor=i==view?Color.FromArgb(95,102,107):PanelColor;
            }
            graph.Invalidate();frame.Invalidate();
        }
        foreach(string name in new[]{"2D","3D","2D+3D"}){
            int index=buttons.Count;
            var button=new Button{Name="revView"+index,Text=name,Width=index==2?63:36,Height=23,Top=11,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            button.FlatAppearance.BorderSize=0;
            button.Click+=(_,_)=>{view=index;ArrangeView();LayoutRows();};
            buttons.Add(button);frame.Controls.Add(button);button.BringToFront();
        }
        frame.Resize+=(_,_)=>{ArrangeView();if(ready)LayoutRows();};
        ArrangeView();
        foreach(var n in matrix.Concat(revBreaks).Concat(throttleAxis))n.ValueChanged+=(_,_)=>graph.Invalidate();
        graph.Paint+=(_,e)=>{
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            decimal lo=matrix.Min(n=>n.Value),hi=matrix.Max(n=>n.Value);
            float width=graph.Width-108,height=graph.Height-76;
            float Fraction(NumericUpDown[] a,int i)=>(float)((a[i].Value-a[0].Value)/Math.Max(1,a[^1].Value-a[0].Value));
            var ys=throttleAxis.ToArray();
            PointF PointAt(int i,int j,decimal z){
                float x=Fraction(revBreaks,i),y=Fraction(ys,j);
                return new PointF(54+width*(x*.78f+y*.22f),25+height*(1-y*.26f-.74f*(float)((z-lo)/Math.Max(1,hi-lo))));
            }
            decimal Z(int i,int j)=>matrix[(4-j)*6+i].Value;
            for(int j=4;j>=0;j--){
                var p=PointAt(0,j,lo);
                g.DrawLine(Pens.Gray,p,PointAt(5,j,lo));
                g.DrawString(ys[j].Value+"%",Font,Brushes.White,p.X-40,p.Y-6);
            }
            for(int i=0;i<6;i++){
                var p=PointAt(i,0,lo);g.DrawLine(Pens.Gray,p,PointAt(i,4,lo));
                g.DrawString(revBreaks[i].Value.ToString(),Font,Brushes.White,p.X-8,p.Y+4);
            }
            for(int j=3;j>=0;j--)for(int i=0;i<5;i++){
                PointF[] poly=[PointAt(i,j,Z(i,j)),PointAt(i+1,j,Z(i+1,j)),PointAt(i+1,j+1,Z(i+1,j+1)),PointAt(i,j+1,Z(i,j+1))];
                using var brush=new SolidBrush(TableShade((Z(i,j)+Z(i+1,j)+Z(i,j+1)+Z(i+1,j+1))/4,lo,hi));
                g.FillPolygon(brush,poly);g.DrawPolygon(Pens.DimGray,poly);
            }
            g.DrawString($"RPM   {lo:0} – {hi:0}     /     TPS (%)",Font,Brushes.White,8,1);
            g.DrawString(sourceLabel.Text,Font,Brushes.White,55,graph.Height-23);
        };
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
        Choice(16,"revRpm",["revFast","RPM"],custom);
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
        bool fromLegacy=!File.Exists(path);
        var sourceFile=fromLegacy?legacy:path;
        if(sourceFile!=null && File.Exists(sourceFile)) {
            var defaults=values.ToArray();
            try {
                var b=File.ReadAllBytes(sourceFile);
                int count=fromLegacy?40:values.Length;
                if(b.Length!=8+count*4 || !b.AsSpan(0,8).SequenceEqual(fromLegacy?"TNREV001"u8:"TNREV002"u8)) throw new InvalidDataException();
                for(int i=0;i<count;i++) values[i]=BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(8+i*4));
                if(fromLegacy) {
                    int[] initial=[0,20,40,60,80,100,7000,7000,7000,7000,7000,7000];
                    if(values[27]==0 && values.Skip(28).Take(12).SequenceEqual(initial))
                        Array.Copy(defaults,28,values,28,12);
                    if(values[27]!=0 || !values.Skip(28).Take(12).SequenceEqual(defaults.Skip(28).Take(12)))
                        for(int r=1;r<5;r++)Array.Copy(values,34,values,34+r*6,6);
                }
                if(checks.Any(check=>!check()) || BadAxes()) throw new InvalidDataException();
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