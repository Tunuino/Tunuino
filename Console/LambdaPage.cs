using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel LambdaPage()
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Controlo lambda","de"=>"Lambda-Regelung","fr"=>"Régulation lambda",_=>"Lambda Control"};
        var page=new Panel {Name="lambdaPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("fi44"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"lambda-control.json");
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
            BindHelp(link,HelpTopic.Lambda);owner.Controls.Add(link);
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
            var c=new ComboBox{Name=key,Left=254,Width=260,DropDownStyle=ComboBoxStyle.DropDownList};
            c.Items.AddRange(items);c.SelectedIndex=(int)Read(key,initial,0,items.Length-1);
            c.SelectedIndexChanged+=(_,_)=>{data[key]=c.SelectedIndex;Save();};
            row.Controls.Add(c);return c;
        }
        NumericUpDown Cell(Panel owner,string key,decimal initial,int digits,decimal min,decimal max,int x=254,int y=0,int width=100){
            var n=new MatrixNumber{Name=key,Minimum=min,Maximum=max,DecimalPlaces=digits,
                Increment=digits==0?1:digits==1?.1m:.001m,Value=Read(key,initial,min,max),
                Left=x,Top=y,Width=width,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;Save();};
            owner.Controls.Add(n);return n;
        }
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
        void Arrange(){
            if(!ready||arranging)return;
            arranging=true;
            try{
                int top=scroll.AutoScrollPosition.Y+4;
                foreach(var (box,fields) in groups){
                    bool visible=box==groups[0].box||data["lcType"]!=0;
                    box.Visible=visible;if(!visible)continue;
                    int y=23;
                    foreach(var (field,show) in fields){
                        bool on=show();field.Visible=on;if(!on)continue;
                        field.Top=y;y+=field.Height+(field is TableFrame?8:1);
                    }
                    box.SetBounds(10+scroll.AutoScrollPosition.X,top,Math.Max(710,scroll.ClientSize.Width-28),y+7);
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
        Section("Closed loop lambda regulator");
        var type=Pick(Row("Lambda controller type"),"lcType",2,"Disabled","Narrow band (stoich)","Wideband (target=lambda table)");
        Section("Lambda feedback conditions");
        Cell(Row("Min CLT","°C"),"lcClt",10,1,-40,300);
        Cell(Row("Min run time","sec"),"lcRuntime",15,1,2,600);
        Section("Transient deactivation");
        var rate=Pick(Row("Rate type"),"lcRate",1,"Change per cycle (old)","Rate/sec (recommended)");
        Cell(Row("Max TPS rate","%/s",()=>rate.SelectedIndex==1),"lcTPS",25,1,10,3000);
        Cell(Row("Max MAP rate","kPa/s",()=>rate.SelectedIndex==1),"lcMap",40,1,10,3000);
        Cell(Row("Max TPS delta","%/cycle",()=>rate.SelectedIndex==0),"lcTPSDelta",3,1,1,100);
        Cell(Row("Max MAP delta","kPa/cycle",()=>rate.SelectedIndex==0),"lcMapDelta",4,1,1,2000);
        Section("Reactivation delay");
        var delay=Pick(Row("Reactivation delay"),"lcDelay",0,"Fixed","Table");
        for(int i=0;i<2;i++){
            string suffix=i==0?"throttle changes":"fuel/ign cuts";
            Pick(Row("Deactivation type, "+suffix),"lcPause"+i,i,"Off (no correction)","Hold (keeps correction until reactivated)");
            string text="Reactivation delay, "+suffix;
            Cell(Row(text,"sec",()=>delay.SelectedIndex==0),"lcTime"+i,i==0?.1m:.4m,3,.01m,10);
            Scalar("lcTable"+i,text,"seconds",i==0?.1m:.5m,3,.01m,10,()=>delay.SelectedIndex==1);
        }
        Section("Lambda regulator");
        var freq=Pick(Row("Controller frequency mode"),"lcMode",0,"RPM based","User Table");
        var curve=Table("Controller frequency",126,()=>freq.SelectedIndex==0);
        Help(curve,8,16);Center(curve,"Frequency (cycles/sec)",58,14,300);
        var label=Center(curve,"RPM",58,99,300);
        PrimeGrid(curve,data,Save,label,frequency:true);
        Scalar("lcUser","Controller frequency","Frequency (cycles/sec)",5,1,1,20,()=>freq.SelectedIndex==1);
        Cell(Row("Regulator gain","%/λ err/step (wideband sensor)",()=>type.SelectedIndex==2),"lcGain",20,1,0,1000);
        Cell(Row("Step size","%/step (narrowband sensor)",()=>type.SelectedIndex==1),"lcStep",1,1,.2m,5);
        Section("Regulator correction range");
        void Map(string key,bool negative){
            var frame=Table(negative?"Max negative correction":"Max positive correction",240);
            var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=17,Width=488,Height=208};
            var graph=new SurfacePanel{Name=key+"Graph",Visible=false};
            frame.Controls.AddRange([grid,graph]);
            Center(grid,"lambda fuel correction (%)",92,0,378);Center(grid,"RPM (rpm)",92,184,378);
            grid.Paint+=(_,e)=>{
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,158);e.Graphics.RotateTransform(-90);
                e.Graphics.DrawString("MAP (kPa)",Font,Brushes.White,28,2);e.Graphics.Restore(state);
            };
            decimal[] pressure=[30.3m,70.3m,99.9m,negative?130.3m:139.9m,199.9m,299.9m];
            decimal[] trims=[0,0,0,0,0,0,0,0,0,0,0,0,-10,-10,-10,-5,0,0,-20,-20,-20,-20,0,0,-30,-30,-30,-25,0,0,-35,-35,-35,-25,0,0];
            var rpm=Enumerable.Range(0,6).Select(i=>Cell(grid,key+"Rpm"+i,1000*(i+1),0,0,50000,92+63*i,160,63)).ToArray();
            var map=pressure.Select((v,i)=>Cell(grid,key+"Map"+i,v,1,0,5000,24,22+23*(5-i),68)).ToArray();
            foreach(var axis in new[]{rpm,map}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
            var cells=trims.Select((v,i)=>Cell(grid,key+"Value"+i,negative?v:30,1,negative?-100:0,negative?0:100,92+63*(i%6),22+23*(i/6),63)).ToArray();
            foreach(var row in cells.Chunk(6))EditRow(row,false,rpm);
            ShadeCells(cells);
            MatrixViews(key,frame,grid,graph,cells,rpm,map,()=>"lambda fuel correction (%)",()=>"RPM",()=>"MAP (kPa)",Arrange);
        }
        Map("lcNeg",true);Map("lcPos",false);
        foreach(var c in new[]{type,rate,delay,freq})c.SelectedIndexChanged+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
        scroll.Resize+=(_,_)=>Arrange();
        ready=true;Arrange();return page;
    }
}
