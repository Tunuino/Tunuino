using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // TNBC0002 is desktop-only and adds the Boost Target MAP axis.
    private Panel BoostPage()
    {
        var page=new Panel { Name="bcPage",Dock=DockStyle.Fill,Visible=false };
        var title=Caption(L("bcPage"),0,0,500,28);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var hint=Caption(L("bcLocal"),0,0,600,26);
        hint.Name="bcStatus";
        hint.Padding=new Padding(14,0,0,0);
        hint.Dock=DockStyle.Bottom;
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        page.Controls.AddRange([scroll,title,hint]);
        var tips=new ToolTip();
        page.Disposed+=(_,_)=>tips.Dispose();
        // Local table: 38 little-endian integers. Tenths of kPa, %, °C and RPM, ms.
        int[] previous=[0,0,2000,0,0,200,300,0,1,0,250,500,750,1000,600,800,1000,1050,
            2000,2000,2000,2000,2000,2500,2625,2750,2875,3000,
            2500,2625,2750,2875,3000,2000,2000,2000,2000,2000];
        int[] v=[0,0,2000,0,0,200,300,3,4,10000,27500,45000,62500,80000,999,1999,2999,3999,
            1500,1500,1500,1500,1500,2500,2500,2500,2500,2500,
            3500,3500,3500,3500,3500,4500,4500,4500,4500,4500];
        int[] lower=[0,0,1,0,0,0,1,0,0],upper=[2,1,10000,60000,1,1000,1000,4,4];
        int[] maxAxis=[1000,2000,1000,300000,20000];
        bool Valid(int[] a)
        {
            for(int i=0;i<9;i++) if(a[i]<lower[i] || a[i]>upper[i]) return false;
            if(a[7]==a[8]) return false;
            for(int i=9;i<18;i++) {
                int source=a[i<14?7:8];
                if(a[i]<(source==1?-600:0) || a[i]>maxAxis[source] ||
                    (i!=9 && i!=14 && a[i]<=a[i-1])) return false;
            }
            return a.Skip(18).All(p=>p>=1 && p<=10000);
        }
        var legacy=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"proteus-boost.bin");
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"boost-table-v2.bin");
        bool fromLegacy=!File.Exists(file);
        var inputFile=fromLegacy?legacy:file;
        if(inputFile!=null && File.Exists(inputFile)) {
            try {
                byte[] bytes=File.ReadAllBytes(inputFile);
                if(bytes.Length!=160 || !bytes.AsSpan(0,8).SequenceEqual(fromLegacy?"TNBC0001"u8:"TNBC0002"u8)) throw new InvalidDataException();
                var decoded=Enumerable.Range(0,38).Select(i=>BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8+i*4))).ToArray();
                if(!Valid(decoded)) throw new InvalidDataException();
                if(fromLegacy && decoded.Skip(7).SequenceEqual(previous.Skip(7)))Array.Copy(decoded,v,7);
                else v=decoded;
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException) {
                scroll.Enabled=false;
                hint.Text=L("revError"); hint.ForeColor=Color.Gold;
            }
        }
        void Save()
        {
            if(file==null || !scroll.Enabled) return;
            hint.ForeColor=Color.Gold;
            if(!Valid(v)) { hint.Text=L("bcInvalid"); return; }
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                using(var writer=new BinaryWriter(File.Create(tmp))) {
                    writer.Write("TNBC0002"u8);
                    foreach(var x in v) writer.Write(x);
                }
                File.Move(tmp,file,true);
                hint.Text=L("bcLocal"); hint.ForeColor=ForeColor;
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                hint.Text=L("revError");
            } finally { try { File.Delete(tmp); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
        }
        Panel Section(string key)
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
            return box;
        }

        var main=Section("bcPage");
        var table=Section("bcTable");
        var react=Section("bcReact");
        var numbers=new Dictionary<int,NumericUpDown>();
        var choices=new Dictionary<int,ComboBox>();
        var units=new Dictionary<int,Label>();
        var lines=new Dictionary<int,Control[]>();
        bool syncing=true;
        string[] names=["bcEnable","bcSource","bcLevel","bcDelay","bcMode","bcTPS","bcDelta"];
        void Line(int index,Control input)
        {
            var parent=index<4?main:react;
            string label=L(names[index]);
            int left=language.Attribute("id")!.Value=="en"?212:263;
            var q=Caption("?",left-18,0,16,23);
            q.ForeColor=Color.DeepSkyBlue;
            q.Cursor=Cursors.Help;
            tips.SetToolTip(q,L("bcH"+index));
            BindHelp(q,HelpTopic.Boost);
            input.Left=left; input.AccessibleName=label;
            units[index]=Caption(index==3?"s":index>=5?"%":"",left+input.Width+6,0,60,23);
            lines[index]=[Caption(label,12,0,left-33,23),q,input,units[index]];
            parent.Controls.AddRange(lines[index]);
        }
        var frame=new Panel {Name="bcFrame",Left=10,Top=22,Width=606,Height=208,BackColor=Color.FromArgb(65,67,69)};
        table.Controls.Add(frame);
        frame.Paint+=(_,e)=>{
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(Pens.LightGray,new Rectangle(1,8,frame.Width-3,frame.Height-10),new Size(7,7));
        };
        var grid=new Panel{Name="bcGrid",Left=7,Top=18,Width=448,Height=186};
        var graph=new Panel{Name="bcGraph",Visible=false};
        var caption=Caption(L("bcTable"),12,0,200,18);caption.AutoSize=true;
        frame.Controls.AddRange([caption,grid,graph]);
        var help=Caption("?",6,2,18,19);help.ForeColor=Color.DeepSkyBlue;BindHelp(help,HelpTopic.Boost);grid.Controls.Add(help);
        void Arrange()
        {
            scroll.SuspendLayout();
            int left=10+scroll.AutoScrollPosition.X,top=scroll.AutoScrollPosition.Y;
            int width=Math.Max(626,scroll.ClientSize.Width-28);
            void Place(Panel box,int height) {
                box.SetBounds(left,top,width,height);
                top+=height+4;
            }
            int y=23;
            void Show(int i,bool visible) {
                foreach(var c in lines[i]) { c.Visible=visible; if(visible) c.Top=y; }
                if(visible) y+=27;
            }
            bool active=v[0]!=0;
            Show(0,true); Show(1,active); Show(2,active && v[1]==0); Show(3,active);
            Place(main,y+7);
            table.Visible=active && v[1]==1;
            if(active && v[1]==1) {frame.Width=width-20;Place(table,frame.Height+29);frame.Invalidate();}
            react.Visible=active;
            y=23;
            Show(4,true); Show(5,true); Show(6,v[4]==1);
            if(active) Place(react,y+7);
            scroll.ResumeLayout();
        }
        void ResetAxis(int i)
        {
            int[] points=(v[i],i) switch {
                (1,8)=>[600,800,1000,1050],(1,7)=>[0,400,600,800,1000],
                (4,8)=>[999,1999,2999,3999],(4,7)=>[999,1999,2999,3999,4999],
                (3,7)=>[10000,27500,45000,62500,80000],(3,8)=>[10000,30000,50000,70000],
                (_,7)=>[0,250,500,750,1000],_=>[0,300,600,1000]
            };
            points.CopyTo(v,i==7?9:14);
        }
        var tableTitle=Caption("",12,23,240,23);
        grid.Controls.Add(tableTitle);tableTitle.TextAlign=ContentAlignment.MiddleCenter;
        string[] sources=[L("bcEthanol"),L("revCool"),L("revTPS"),"RPM",L("bcTargetMap")];
        ComboBox Pick(int i,params string[] items)
        {
            var box=Selector(); box.Name="bcChoice"+i;
            box.Width=i==4?336:i>=7?305:255;
            box.DropDownWidth=Math.Max(box.Width,370);
            box.Items.AddRange(items); box.SelectedIndex=v[i];
            choices.Add(i,box);
            box.SelectedIndexChanged+=(_,_)=>{
                if(syncing || box.SelectedIndex<0) return;
                int old=v[i];
                v[i]=box.SelectedIndex;
                if(i>=7) {
                    int other=15-i;
                    if(v[other]==v[i]) { v[other]=old; ResetAxis(other); }
                    ResetAxis(i);
                    SyncUnits();
                }
                Arrange(); Save();
            };
            if(i<7) Line(i,box);
            return box;
        }
        decimal Display(int i,int raw)
        {
            if(i==2 || i>=18 || i>=9 && v[i<14?7:8]==4) return raw*prefs.PressureFactor/10;
            if(i==3) return raw/1000m;
            if(i>=9 && v[i<14?7:8]==1 && prefs["tempUnit"]=="Fahrenheit") return raw*0.18m+32;
            return raw/10m;
        }
        void Colors()
        {
            int low=v.Skip(18).Min(),high=v.Skip(18).Max();
            for(int i=18;i<38;i++) {
                numbers[i].BackColor=TableShade(v[i],low,high);
            }
        }
        NumericUpDown Number(int i)
        {
            var n=new NumericUpDown {Name="bcValue"+i,Width=i<7?112:78,BackColor=Color.WhiteSmoke,
                BorderStyle=BorderStyle.FixedSingle,TextAlign=i<7?HorizontalAlignment.Left:HorizontalAlignment.Center};
            numbers.Add(i,n);
            n.ValueChanged+=(_,_)=>{
                if(syncing) return;
                decimal zero=Display(i,0);
                v[i]=(int)Math.Round((n.Value-zero)/(Display(i,1)-zero),MidpointRounding.AwayFromZero);
                if(i>=18) Colors();
                Save();
            };
            if(i<7) Line(i,n);
            return n;
        }
        Pick(0,L("disabled"),L("bcFuel"),L("bcIgn"));
        Pick(1,L("bcFixed"),L("revTable"));
        Number(2); Number(3);
        Pick(4,L("bcBelow"),L("bcChange"));
        Number(5); Number(6);
        var horizontal=Pick(7,sources);
        var vertical=Pick(8,sources);
        horizontal.Visible=vertical.Visible=false;
        table.Controls.AddRange([horizontal,vertical]);
        tableTitle.Location=new Point(136,0);
        var xLabel=Caption("",36,145,395,24);xLabel.TextAlign=ContentAlignment.MiddleCenter;
        xLabel.Name="bcXAxisCaption";grid.Controls.Add(xLabel);
        horizontal.TextChanged+=(_,_)=>xLabel.Text=horizontal.SelectedItem?.ToString()??string.Empty;
        xLabel.Text=horizontal.SelectedItem?.ToString()??string.Empty;
        grid.Paint+=(_,e)=>{
            e.Graphics.TranslateTransform(0,164);e.Graphics.RotateTransform(-90);
            using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            e.Graphics.DrawString(vertical.SelectedItem?.ToString()??string.Empty,Font,Brushes.White,new RectangleF(0,0,144,23),format);
        };
        void AxisOptions(ToolStripMenuItem action,ComboBox choice){
            action.Enabled=true;
            action.DropDownOpening+=(_,_)=>{
                action.DropDownItems.Clear();
                for(int i=0;i<choice.Items.Count;i++){
                    int index=i;
                    var item=new ToolStripMenuItem(choice.Items[i]!.ToString()){Checked=choice.SelectedIndex==i};
                    item.Click+=(_,_)=>choice.SelectedIndex=index;
                    action.DropDownItems.Add(item);
                }
            };
            action.DropDownItems.Add("…");
        }
        for(int row=0;row<5;row++)
            for(int col=0;col<6;col++) {
                if(row==4 && col==0) continue;
                int i=row==4?9+col-1:col==0?14+3-row:18+(3-row)*5+col-1;
                var cell=Number(i);
                cell.Location=new Point(28+col*69,24+row*24);

                cell.AccessibleName=i<14?"X "+col:i<18?"Y "+(4-row):L("bcLimit")+" "+col+", "+(4-row);
                if(i<18) cell.ForeColor=Color.DarkBlue;
                cell.Width=69;grid.Controls.Add(cell);
            }
        var xBreaks=Enumerable.Range(9,5).Select(i=>numbers[i]).ToArray();
        var yBreaks=Enumerable.Range(14,4).Select(i=>numbers[i]).ToArray();
        EditRow(xBreaks,true,sourceMenu:m=>AxisOptions(m,horizontal));
        EditRow(yBreaks,true,sourceMenu:m=>AxisOptions(m,vertical));
        for(int j=0;j<4;j++)EditRow(Enumerable.Range(18+j*5,5).Select(i=>numbers[i]),false,xBreaks);
        void SyncUnits()
        {
            syncing=true;
            units[2].Text=prefs["pressureUnit"];
            tableTitle.Text=L("bcLimit")+" ("+units[2].Text+")";
            foreach(int i in new[]{7,8}) {
                var combo=choices[i];
                combo.Items[0]=sources[0]+" (%)";
                combo.Items[1]=sources[1]+(prefs["tempUnit"]=="Fahrenheit"?" (°F)":" (°C)");
                combo.Items[2]=sources[2]+" (%)";
                combo.Items[4]=sources[4]+" ("+prefs["pressureUnit"]+")";
                combo.SelectedIndex=v[i];
            }
            foreach(var (i,n) in numbers) {
                bool pressure=i==2 || i>=18;
                int source=i>=9 && i<18?v[i<14?7:8]:-1;
                int min=pressure?1:source>=0?(source==1?-600:0):lower[i];
                int max=pressure?10000:source>=0?maxAxis[source]:upper[i];
                n.DecimalPlaces=pressure || source==4?(prefs["pressureUnit"]=="bar"?3:prefs["pressureUnit"]=="psi"?2:1):i==3?3:1;
                n.Minimum=Display(i,min); n.Maximum=Display(i,max);
                n.Increment=Display(i,1)-Display(i,0);
                n.Value=Display(i,v[i]);
            }

            grid.Controls["bcXAxisCaption"]!.Text=choices[7].SelectedItem?.ToString()??string.Empty;
            grid.Invalidate();graph.Invalidate();
            syncing=false;
        }
        SyncUnits();
        Colors();
        var matrix=Enumerable.Range(0,20).Select(i=>numbers[18+(3-i/5)*5+i%5]).ToArray();
        MatrixViews("bc",frame,grid,graph,matrix,xBreaks,yBreaks,()=>tableTitle.Text,()=>horizontal.Text,()=>vertical.SelectedItem?.ToString()??string.Empty,Arrange);
        PreferencesChanged+=SyncUnits;
        scroll.Resize+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{ if(page.Visible) Arrange(); };
        Arrange();
        return page;
    }
}