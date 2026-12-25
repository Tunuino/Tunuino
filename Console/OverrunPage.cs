using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel OverrunPage()
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Corte em desaceleração","de"=>"Schubabschaltung","fr"=>"Coupure en décélération",_=>"Overrun Cut"};
        var page=new Panel {Name="overrunPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("fi44"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"fuel-overrun.json");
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
            BindHelp(link,HelpTopic.Overrun);owner.Controls.Add(link);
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
            var c=new ComboBox{Name=key,Left=254,Width=200,DropDownStyle=ComboBoxStyle.DropDownList};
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
                    bool visible=box!=groups[2].box||data["ocMode"]==1;
                    box.Visible=visible;if(!visible)continue;
                    int y=23;
                    foreach(var (field,show) in fields){
                        bool on=show()&&(box!=groups[0].box||field==fields[0].field||data["ocMode"]!=0);field.Visible=on;if(!on)continue;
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
        var options=new[]{"Disabled","Enabled"};
        Section("Overrun fuel cut");
        var mode=Pick(Row("Enable overrun fuel cut"),"ocMode",1,options);
        Cell(Row("Under TPS","%"),"ocTps",.5m,1,0,100);
        var map=Pick(Row("Use MAP signal"),"ocMap",0,"Use MAP sensor","Ignore MAP sensor");
        Cell(Row("Under MAP","kPa",()=>map.SelectedIndex==0),"ocPressure",24,1,0,5000);
        void Seconds(string label,string key)=>Cell(Row(label,"sec"),key,0,3,0,3600);
        Cell(Row("Activation delay","sec"),"ocDelay",.6m,1,0,3600);
        Seconds("Cut Ramp In Time","ocIn");Seconds("Cut Ramp Out Time","ocOut");
        var type=Pick(Row("Table type"),"ocType",0,"Fixed CLT dependent (old)","Dynamic table");
        const string rpm="Overrun deactivation RPM",clt="Coolant temp (°C)";
        var frame=Table(rpm,106,()=>type.SelectedIndex==0);
        Help(frame,8,16);Center(frame,"RPM",98,15,348);Center(frame,clt,98,82,348);
        var selector=new Button{Name="ocSlice",Left=40,Top=36,Width=58,Height=23,FlatStyle=FlatStyle.Flat,
            BackColor=Color.White,AccessibleName="Section graph view",UseVisualStyleBackColor=false};
        selector.FlatAppearance.BorderColor=Color.LightGray;
        var section=new Panel{Name="ocSection",Visible=false,Left=8,Top=106,Width=520,Height=208};
        frame.Controls.AddRange([selector,section,new Panel{Left=40,Top=59,Width=58,Height=23,BackColor=Color.White}]);
        decimal[] temps=[-30,0,10,40,70,90],limits=[3000,2571,2429,2000,2000,2000];
        var xs=temps.Select((v,i)=>Cell(frame,"ocX"+i,v,1,-100,300,98+58*i,59,58)).ToArray();
        axes.Add(xs);
        var cells=limits.Select((v,i)=>Cell(frame,"ocRpm"+i,v,0,0,50000,98+58*i,36,58)).ToArray();
        section.Paint+=(_,e)=>{
            var axis=xs;
            var data=cells.Select(c=>c.Value).ToArray();
            decimal padding=Math.Max(1m,Math.Ceiling((data.Max()-data.Min())/10m));
            decimal low=Math.Max(0,data.Min()-padding),high=data.Max()+padding;
            var g=e.Graphics;
            int w=section.Width-105;
            if(w<30||axis.Zip(axis.Skip(1)).Any(p=>p.First.Value>=p.Second.Value))return;
            void LabelAt(string text,float x,float y)=>g.DrawString(text,section.Font,Brushes.White,x,y);
            LabelAt("Section graph view",66,0);
            var state=g.Save();
            g.TranslateTransform(0,107);g.RotateTransform(-90);
            LabelAt("RPM",0,0);
            g.Restore(state);
            LabelAt(clt,65+(w-g.MeasureString(clt,section.Font).Width)/2,184);
            g.FillRectangle(Brushes.DarkGray,65,20,w,140);
            for(int j=0;j<=6;j++){
                float y=160-j*140f/6;
                g.DrawLine(Pens.Gray,65,y,65+w,y);
                LabelAt((low+(high-low)*j/6).ToString("0.##"),16,y-7);
            }
            var line=new PointF[axis.Length];
            float edge=-1;
            for(int j=0;j<axis.Length;j++){
                float x=65+w*(float)((axis[j].Value-axis[0].Value)/(axis[^1].Value-axis[0].Value));
                line[j]=new PointF(x,160-140*(float)((data[j]-low)/(high-low)));
                g.DrawLine(Pens.Gray,x,20,x,160);
                string tick=axis[j].Value.ToString("0.0");
                float width=g.MeasureString(tick,section.Font).Width;
                if(x-width/2>edge){LabelAt(tick,x-width/2,162);edge=x+width/2;}
            }
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var red=new Pen(Color.Red,2);
            g.DrawLines(red,line);
            foreach(var pt in line)g.DrawEllipse(red,pt.X-3,pt.Y-3,6,6);
        };
        void ShowSection(bool on){
            section.Visible=on;
            selector.BackColor=on?Color.FromArgb(205,205,255):Color.White;
            selector.FlatAppearance.BorderColor=on?Color.Black:Color.LightGray;
            frame.Height=on?320:106;
            Arrange();
        }
        selector.Click+=(_,_)=>ShowSection(true);
        foreach(var n in cells.Concat(xs)){
            n.Enter+=(_,_)=>ShowSection(false);
            n.ValueChanged+=(_,_)=>section.Invalidate();
        }
        type.SelectedIndexChanged+=(_,_)=>ShowSection(false);
        ShadeCells(xs,true);ShadeCells(cells);
        EditRow(xs,true);EditRow(cells,false,xs);
            ((MatrixCanvas)cells[0].Parent!).Prepare(cells,xs);
        MatrixCanvas.AddAxisBands(frame,xs,Array.Empty<NumericUpDown>());
        foreach(var m in cells.Select(c=>c.ContextMenuStrip!).Distinct()){
            foreach(ToolStripItem item in m.Items)
                item.Available=item.Text?.StartsWith("Interpolate horizontal")==true||item.Text?.StartsWith("Load from file")==true;
        }
        foreach(var m in xs.Select(c=>c.ContextMenuStrip!).Distinct()){
            foreach(ToolStripItem item in m.Items)item.Available=item.Text?.StartsWith("Edit")==true;
            m.Items.Add("Rescale axis...",null,(_,_)=>{
                if(ScaleChannel(clt,6,xs.Select(c=>c.Value).ToArray()) is not {Length:6} line)return;
                line=line.Select(n=>Math.Round(n,1)).ToArray();
                if(!AxisMap.Ordered(line)||line.Any(n=>n< -100||n>300)){MessageBox.Show(this,L("fi45"));return;}
                for(int i=0;i<6;i++)xs[i].Value=line[i];
            });
        }
        Scalar("ocDynamic",rpm,"RPM",0,0,0,50000,()=>type.SelectedIndex==1);
        Section("Overrun Retard");
        var retard=Pick(Row("Overrun Ignition Retard"),"ocRetard",1,options);
        foreach(var (label,key) in new[]{("Retard Ramp In Time","ocRetIn"),("Retard Ramp Out Time","ocRetOut")})
            Cell(Row(label,"sec",()=>retard.SelectedIndex==1),key,0,3,0,3600);
        Cell(Row("Retard Angle","degrees of retard",()=>retard.SelectedIndex==1),"ocAngle",0,1,0,180);
        Section("Reactivation Enrichment");
        var enrich=Pick(Row("Reactivation Enrichment"),"ocEnrich",1,options);
        Scalar("ocFuel","Reactivation Enrichment","%",0,1,0,1000,()=>enrich.SelectedIndex==1);
        foreach(var c in new[]{mode,map,type,retard,enrich})c.SelectedIndexChanged+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
        scroll.Resize+=(_,_)=>Arrange();
        ready=true;Arrange();return page;
    }
}
