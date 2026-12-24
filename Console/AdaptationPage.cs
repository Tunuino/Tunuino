using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    internal Action ResetLocalTrim {get; private set;} = null!;
    private Panel AdaptationPage()
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Adaptação de combustível","de"=>"Kraftstoffadaption","fr"=>"Adaptation carburant",_=>"Fuel Adaptation"};
        var page=new Panel {Name="adaptationPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("fi44"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"fuel-adaptation.json");
        var data=new Dictionary<string,decimal>();
        var source=file;
        if(source!=null && File.Exists(source)){
            try{data=JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(source))??throw new InvalidDataException();}
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                status.Text=L("revError");scroll.Enabled=false;
            }
        }
        var axes=new List<NumericUpDown[]>();
        void Save(){
            if(axes.Any(row=>row.Zip(row.Skip(1)).Any(pair=>pair.First.Value>=pair.Second.Value))){
                status.Text=L("fi45");return;
            }
            if(!scroll.Enabled)return;
            status.Text=L("fi44");
            if(file==null)return;
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(data));
                FrameworkApi.Move(tmp,file,true);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text=L("revError");}
            finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        Panel Group(string text){
            var box=new Panel {BackColor=PanelColor,Width=710};
            var label=Caption(text,10,0,500,18);
            label.AutoSize=true;label.Padding=new Padding(5,0,5,0);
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
        void Help(Panel owner,int x,int y){
            var link=Caption("?",x,y,18,21);link.ForeColor=Color.DeepSkyBlue;
            BindHelp(link,HelpTopic.Adaptation);owner.Controls.Add(link);
        }
        Label Center(Panel owner,string text,int x,int y,int width){
            var label=Caption(text,x,y,width,20);label.TextAlign=ContentAlignment.MiddleCenter;
            owner.Controls.Add(label);return label;
        }
        decimal Read(string key,decimal initial,decimal min,decimal max){
            decimal n=data.GetValueOrDefault(key,initial);
            if(n<min||n>max){scroll.Enabled=false;status.Text=L("revError");return initial;}
            return data[key]=n;
        }
        ComboBox Pick(Panel row,string key,int initial,params string[] items){
            var c=new ComboBox{Name=key,Left=254,Width=365,DropDownStyle=ComboBoxStyle.DropDownList};
            c.Items.AddRange(items);c.SelectedIndex=(int)Read(key,initial,0,items.Length-1);
            c.SelectedIndexChanged+=(_,_)=>{data[key]=c.SelectedIndex;Save();};
            row.Controls.Add(c);return c;
        }
        NumericUpDown Cell(Panel owner,string key,decimal initial,int digits,decimal min,decimal max,int x=254,int y=0,int width=100){
            var n=new MatrixNumber{Name=key,Minimum=min,Maximum=max,DecimalPlaces=digits,
                Increment=digits==0?1:digits==1?.1m:digits==2?.01m:.001m,Value=Read(key,initial,min,max),
                Left=x,Top=y,Width=width,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;Save();};
            owner.Controls.Add(n);return n;
        }
        Panel? range=null;
        var groups=new List<(Panel box,List<(Panel field,Func<bool> show)> fields)>();
        void Section(string text)=>groups.Add((Group(text),new()));
        Panel Row(string text,string unit="",Func<bool>? show=null){
            var row=new Panel{Left=10,Width=680,Height=25};
            row.Controls.Add(Caption(text,0,0,230,23));Help(row,232,0);
            if(unit!="")row.Controls.Add(Caption(unit,362,0,315,23));
            groups[^1].box.Controls.Add(row);groups[^1].fields.Add((row,show??(()=>true)));return row;
        }
        TableFrame Table(string text,int height,Func<bool>? show=null){
            var t=new TableFrame{Height=height};
            t.Attach(groups[^1].box,Caption(text,12,0,270,18),22);
            groups[^1].fields.Add((t,show??(()=>true)));
            return t;
        }
        bool arranging=false,ready=false;
        int lastWidth=-1;
        void Arrange(){
            if(!ready||arranging)return;
            arranging=true;
            try{
                lastWidth=scroll.ClientSize.Width;
                int top=scroll.AutoScrollPosition.Y+4;
                foreach(var (box,fields) in groups){
                    bool visible=box==groups[0].box||data["faMode"]!=0&&(box!=range||data["faRange"]==1);
                    if(!visible){box.Visible=false;continue;}
                    int y=23;
                    foreach(var (field,show) in fields){
                        bool on=show()&&(box!=groups[0].box||field==fields[0].field||data["faMode"]!=0);field.Visible=on;if(!on)continue;
                        field.Top=y;y+=field.Height+(field is TableFrame?8:1);
                    }
                    box.SetBounds(10+scroll.AutoScrollPosition.X,top,Math.Max(710,scroll.ClientSize.Width-28),y+7);
                    box.Visible=true;
                    top=box.Bottom+5;
                }
            }finally{arranging=false;}
        }
        void Scalar(string key,string text,string unit,decimal value,int digits,decimal min,decimal max,Func<bool> show){
            var t=Table(text,106,show);Help(t,8,16);
            Center(t,unit,40,15,170);
            var n=Cell(t,key,value,digits,min,max,40,37,68);
            EditRow([n]);ShadeCells([n]);
            AttachAxes(t,key,()=>Snapshot([n],[],"",unit),new Rectangle(8,37,32,23),Arrange,[n.ContextMenuStrip],scalar:true);
        }
        Section("Fuel Adaptation settings");
        var mode=Pick(Row("Fuel Adaptation"),"faMode",1,"Disable","Enable","Enabled by digital input");
        mode.Width=155;
        Pick(Row("Table edge behavior"),"faEdge",0,"Update and apply edge value if outside table (recommended)","Apply edge value if outside table","No correction if outside table");
        Cell(Row("Adaptation Start CLT","°C"),"faStart",70,1,-40,300);
        Cell(Row("Adaptation Max CLT","°C"),"faMax",102,1,-40,300);
        Cell(Row("Adaptation Max IAT","°C"),"faIat",100,1,-40,300);
        Cell(Row("Adaptation Min Runtime","sec"),"faRuntime",30,1,0,3600);
        var limits=Pick(Row("Correction range"),"faRange",0,"Lambda correction min/max settings","Separate settings for Fuel Adaptation");
        limits.Width=270;
        Section("Fuel Adaptation range");range=groups[^1].box;
        Scalar("faNeg","Max Negative Correction","%",-20,1,-100,0,()=>true);
        Scalar("faPos","Max Positive Correction","%",20,1,0,100,()=>true);
        Section("Fuel Adaptation rate");
        void Rate(){
            const string key="faRate";
            var frame=Table("Adaptation Rate",240);
            var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=17,Width=488,Height=208};
            var graph=new SurfacePanel{Name=key+"Graph",Visible=false};
            frame.Controls.AddRange([grid,graph]);
            Center(grid,"% per sec",92,0,378);Center(grid,"RPM (rpm)",92,184,378);
            grid.Paint+=(_,e)=>{
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,158);e.Graphics.RotateTransform(-90);
                e.Graphics.DrawString("MAP (kPa)",Font,Brushes.White,28,2);e.Graphics.Restore(state);
            };
            decimal[] pressure=[20,40,60,80,99.9m,119.9m];
            decimal[] trims=[.60m,.60m,.60m,.60m,.70m,.70m,
                .45m,.45m,.46m,.51m,.65m,.70m,
                .21m,.21m,.23m,.30m,.51m,.70m,
                .12m,.12m,.14m,.23m,.46m,.70m,
                .10m,.10m,.12m,.21m,.45m,.70m,
                .10m,.10m,.12m,.21m,.45m,.70m];
            Help(grid,4,0);
            var rpm=Enumerable.Range(0,6).Select(i=>Cell(grid,key+"Rpm"+i,1000*(i+1),0,0,50000,92+63*i,160,63)).ToArray();
            var map=pressure.Select((v,i)=>Cell(grid,key+"Map"+i,v,1,0,5000,24,22+23*(5-i),68)).ToArray();
            foreach(var axis in new[]{rpm,map}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
            var cells=trims.Select((v,i)=>Cell(grid,key+"Value"+i,v,2,0,100,92+63*(i%6),22+23*(i/6),63)).ToArray();
            foreach(var row in cells.Chunk(6))EditRow(row,false,rpm);
            ShadeCells(cells);
            MatrixViews(key,frame,grid,graph,cells,rpm,map,()=>"% per sec",()=>"RPM",()=>"MAP (kPa)",Arrange);
        }
        Rate();
        Section("Fuel Adaptation Table 1");
        var trim=Table("Adaptation Trim Table 1 (UPDATED BY THE ECU)",238);
        Help(trim,9,16);
        ResetLocalTrim=BuildAdaptationTrim(trim,data,Save,()=>scroll.Enabled=false);
        Section("Reset/Apply to VE-table");
        foreach(var name in new[]{"Reset trim","Apply correction to VE-table"}){
            var action=new Panel{Left=12,Width=260,Height=27};
            var button=new Button{Text=name,Name=name=="Reset trim"?"faReset":"faApply",Width=212,Height=26,BackColor=PanelColor,ForeColor=Color.White};
            if(name=="Reset trim"){
                button.FlatStyle=FlatStyle.Flat;
                button.FlatAppearance.BorderColor=Color.Gray;
                button.FlatAppearance.BorderSize=1;
            }
            if(name=="Reset trim")button.Click+=(_,_)=>{
                if(MessageBox.Show(this,"Reset the local fuel trim values to zero?",name,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)ResetLocalTrim();
            };
            else {
                button.Enabled=false;
                button.Paint+=(_,e)=>{
                    e.Graphics.Clear(PanelColor);
                    ControlPaint.DrawBorder(e.Graphics,button.ClientRectangle,Color.Gray,ButtonBorderStyle.Solid);
                    TextRenderer.DrawText(e.Graphics,button.Text,button.Font,button.ClientRectangle,Color.LightGray,
                        TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                };
            }
            action.Controls.Add(button);groups[^1].box.Controls.Add(action);groups[^1].fields.Add((action,()=>true));
        }
        foreach(var c in new[]{mode,limits})c.SelectedIndexChanged+=(_,_)=>Arrange();
        void Fit(){if(lastWidth!=scroll.ClientSize.Width)Arrange();}
        page.VisibleChanged+=(_,_)=>{if(page.Visible)Fit();};
        scroll.Resize+=(_,_)=>Fit();
        ready=true;Arrange();return page;
    }
}
