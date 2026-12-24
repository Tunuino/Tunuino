using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel CylinderAdjustmentsPage(ComboBox count,bool ignitionTrim=false,bool knock=false,bool sensing=false,bool controlMode=false)
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Ajustes por cilindro","de"=>"Zylinderanpassungen","fr"=>"Réglages par cylindre",_=>"Cylinder Adjustments"};
        if(ignitionTrim)heading=lang switch{"pt"=>"Ajuste de ignição por cilindro","de"=>"Zündwinkelkorrektur pro Zylinder","fr"=>"Correction d’allumage par cylindre",_=>"Cylinder Angle Trim"};
        if(knock)heading=lang switch{"pt"=>"Sensores de detonação","de"=>"Klopfsensoren","fr"=>"Capteurs de cliquetis",_=>"Knock Sensors"};
        if(sensing)heading=lang switch{"pt"=>"Deteção de detonação","de"=>"Klopferkennung","fr"=>"Détection du cliquetis",_=>"Knock Sensing"};
        if(controlMode)heading=lang switch{"pt"=>"Controlo de detonação","de"=>"Klopfregelung","fr"=>"Contrôle du cliquetis",_=>"Knock Control"};
        var page=new Panel {Name=controlMode?"knockControlPage":sensing?"knockSensingPage":knock?"knockSensorsPage":ignitionTrim?"cylinderTrimPage":"cylinderAdjustmentsPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        string offline=(ignitionTrim||knock||sensing||controlMode)?(lang switch{"pt"=>"Apenas definições locais. Sem controlo da ignição.","de"=>"Nur lokale Einstellungen. Keine Zündsteuerung.","fr"=>"Réglages locaux uniquement. Aucun contrôle de l’allumage.",_=>"Local settings only. No ignition control."}):L("fi44");
        var status=Caption(offline,0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,controlMode?"ignition-knock-control.json":sensing?"ignition-knock-sensing.json":knock?"ignition-knock-sensors.json":ignitionTrim?"ignition-cylinder-trim.json":"fuel-cylinderAdjustments.json");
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
            status.Text=offline;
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
            BindHelp(link,controlMode?HelpTopic.KnockControl:sensing?HelpTopic.KnockSensing:knock?HelpTopic.KnockSensors:ignitionTrim?HelpTopic.CylinderTrim:HelpTopic.CylinderAdjustments);owner.Controls.Add(link);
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
            var c=new ComboBox{Name=key,Left=knock?240:200,Width=165,DropDownStyle=ComboBoxStyle.DropDownList};
            c.Items.AddRange(items);c.SelectedIndex=(int)Read(key,initial,0,items.Length-1);
            c.SelectedIndexChanged+=(_,_)=>{data[key]=c.SelectedIndex;Save();};
            row.Controls.Add(c);return c;
        }
        NumericUpDown Cell(Panel owner,string key,decimal initial,int digits,decimal min,decimal max,int x=200,int y=0,int width=100){
            var n=new MatrixNumber{Name=key,Minimum=min,Maximum=max,DecimalPlaces=digits,
                Increment=digits==0?1:digits==1?.1m:digits==2?.01m:.001m,Value=Read(key,initial,min,max),
                Left=knock?240:x,Top=y,Width=width,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;Save();};
            owner.Controls.Add(n);return n;
        }
        
        var groups=new List<(Panel box,List<(Panel field,Func<bool> show)> fields)>();
        var conditions=new Dictionary<Panel,Func<bool>>();
        void Section(string text,Func<bool>? condition=null){
            var box=Group(text);
            conditions[box]=condition??(()=>true);
            groups.Add((box,new()));
        }
        Panel Row(string text,string unit="",Func<bool>? show=null){
            var row=new Panel{Left=10,Width=680,Height=25};
            row.Controls.Add(Caption(text,0,0,knock?214:174,23));Help(row,knock?216:176,0);
            if(unit!="")row.Controls.Add(Caption(unit,knock?346:306,0,315,23));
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
                    bool visible=conditions[box]();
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
        int Cylinders()=>count.SelectedIndex+1;
        if(controlMode){
            Section(heading);
            var mode=Pick(Row("Enable"),"kcMode",0,"Disable","Enable, single accumulator (old system)","Enable, trim table");
            mode.Width=270;
            bool Active()=>mode.SelectedIndex>0;
            Cell(Row("Max accumulated retard","degrees",()=>mode.SelectedIndex==1),"kcMax",10,1,0,180);
            Cell(Row("Retard step size","degrees",Active),"kcStep",.5m,1,0,180);
            Pick(Row("Retard step mode","",Active),"kcMethod",1,"Fixed size","Progressive");
            NumericUpDown[] Matrix(string key,string name,string unit,int columns,int rows,int digits,Func<int,decimal> initial,bool trim=false){
                int cellWidth=Math.Max(54,TextRenderer.MeasureText(digits==3?"180.000":"50000",Font).Width+6);
                int width=cellWidth*columns,bottom=23+23*rows;
                var frame=Table(name,bottom+72);
                var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=17,Width=width+90,Height=bottom+49};
                frame.Controls.Add(grid);
                if(!trim)Help(grid,3,0);
                Center(grid,unit,90,0,width);Center(grid,"RPM (rpm)",90,bottom+24,width);
                grid.Paint+=(_,e)=>{
                    var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,bottom/2+47);e.Graphics.RotateTransform(-90);
                    e.Graphics.DrawString("MAP (kPa)",Font,Brushes.White,0,0);e.Graphics.Restore(state);
                };
                var rpm=Enumerable.Range(0,columns).Select(i=>Cell(grid,key+"Rpm"+i,1000+1000*i,0,0,50000,90+cellWidth*i,bottom,cellWidth)).ToArray();
                var map=Enumerable.Range(0,rows).Select(i=>Cell(grid,key+"Map"+i,trim?40+24*i:20+40*i,1,0,5000,24,bottom-23*(i+1),66)).ToArray();
                foreach(var axis in new[]{rpm,map}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
                var cells=Enumerable.Range(0,rows*columns).Select(i=>Cell(grid,key+"Value"+i,initial(i),digits,0,180,90+cellWidth*(i%columns),23+23*(i/columns),cellWidth)).ToArray();
                foreach(var row in cells.Chunk(columns))EditRow(row,false,rpm);
                ShadeCells(cells);
                if(!trim){
                    var graph=new SurfacePanel{Name=key+"Graph",Visible=false,KnockPalette=true};
                    frame.Controls.Add(graph);
                    MatrixViews(key,frame,grid,graph,cells,rpm,map,()=>unit,()=>"RPM",()=>"MAP (kPa)",Arrange);
                }else grid.Prepare(cells,rpm);
                return cells;
            }
            Section("Retard Range Table",Active);
            Matrix("cyKcRange","Max retard","(degrees retard)",8,8,1,i=>i<32?25:i<40?20:5);
            Section("Advance Rate Table",Active);
            var note=new Panel{Left=12,Height=38,Width=680};
            note.Controls.Add(Caption("Timing is restored at this rate after knock retard.\r\nRetard is applied immediately when knock is detected.",0,0,660,37));
            groups[^1].box.Controls.Add(note);groups[^1].fields.Add((note,Active));
            int[] rates=[10,16,21,27,33,39,44,50,10,14,17,21,24,28,31,35,10,11,13,14,16,17,19,20];
            Matrix("cyKcRate","Advance rate","(degrees/second)",8,6,3,i=>(i<rates.Length?rates[i]:10)/1000m);
            Section("Trim table",()=>mode.SelectedIndex==2);
            var trims=Matrix("cyKcTrim","Ignition Trim Table (UPDATED BY THE ECU)","(degrees retard)",6,6,3,_=>0,true);
            var manual=new Panel{Left=10,Width=650,Height=28};
            var reset=new Button{Name="kcReset",Text="Reset trim",Left=200,Width=110,Height=25,ForeColor=Color.White,BackColor=PanelColor,FlatStyle=FlatStyle.Flat};
            reset.FlatAppearance.BorderColor=Color.Gray;
            reset.Click+=(_,_)=>{foreach(var n in trims)n.Value=0;};
            manual.Controls.AddRange([Caption("Manual reset",0,0,174,25),reset]);
            groups[^1].box.Controls.Add(manual);groups[^1].fields.Add((manual,()=>true));
            mode.SelectedIndexChanged+=(_,_)=>Arrange();
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }else if(sensing){
            Section(heading);
            var tables=Pick(Row("Sensitivity tables"),"knMode",0,"Single table","Per cylinder tables");
            const string key="cyKnock",unit="(knock intensity)";
            var frame=Table("Sensitivity",233,()=>tables.SelectedIndex==0);
            var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=17,Width=490,Height=210};
            var graph=new SurfacePanel{Name=key+"Graph",Visible=false,KnockPalette=true};
            frame.Controls.AddRange([grid,graph]);
            Help(grid,3,0);
            Center(grid,unit,90,0,368);Center(grid,"RPM (rpm)",90,185,368);
            grid.Paint+=(_,e)=>{
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,127);e.Graphics.RotateTransform(-90);
                e.Graphics.DrawString("MAP (kPa)",Font,Brushes.White,0,0);e.Graphics.Restore(state);
            };
            var rpm=Enumerable.Range(0,8).Select(i=>Cell(grid,key+"Rpm"+i,1000+1000*i,0,0,50000,90+46*i,161,46)).ToArray();
            var map=Enumerable.Range(0,6).Select(i=>Cell(grid,key+"Map"+i,20+40*i,1,0,5000,24,138-23*i,66)).ToArray();
            foreach(var axis in new[]{rpm,map}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
            decimal[] upper=[90,90,100,120,140,140,140,140];
            var cells=Enumerable.Range(0,48).Select(i=>Cell(grid,key+"Value"+i,i<24?upper[i%8]:i<32?80:60,0,0,65535,90+46*(i%8),23+23*(i/8),46)).ToArray();
            foreach(var row in cells.Chunk(8))EditRow(row,false,rpm);
            ShadeCells(cells);
            MatrixViews(key,frame,grid,graph,cells,rpm,map,()=>unit,()=>"RPM",()=>"MAP (kPa)",Arrange);
            void Scalar(string titleText,string id,string units,decimal initial,int precision,Func<bool> show){
                var host=Table(titleText,106,show);
                Center(host,units,94,15,190);
                var value=Cell(host,id+"Value",initial,precision,0,65535,94,37,58);
                EditRow([value]);ShadeCells([value]);
                host.Controls.Add(new Panel{Left=36,Top=60,Width=58,Height=23,BackColor=Color.White});
                AttachAxes(host,id,()=>Snapshot([value],[],"",units),new Rectangle(36,37,58,23),Arrange,[value.ContextMenuStrip],scalar:true);
            }
            for(int i=1;i<=count.Items.Count;i++){
                int cylinder=i;
                Scalar($"Cylinder {i} Sensitivity","cyKns"+i+"_",unit,140,0,()=>tables.SelectedIndex==1&&cylinder<=Cylinders());
            }
            Section("Transient Hold");
            var hold=Pick(Row("Transient Hold"),"knHold",0,"Disabled","Enabled");
            bool holding()=>hold.SelectedIndex==1;
            Cell(Row("Transient Hold Time","sec",holding),"knDuration",0,3,0,1000);
            Cell(Row("Transient TPS Rate","%/sec",holding),"knTps",500,1,0,100000);
            Cell(Row("Transient RPM Rate","rpm/sec",holding),"knRpm",5000,0,0,1000000);
            Section("Knock Window");
            var window=Pick(Row("Knock Sensing Window"),"knWindow",0,"Default","User defined");
            Scalar("Window Length","cyKnsWindow","(degrees after ignition event)",60,1,()=>window.SelectedIndex==1);
            Section("Temporary Knock");
            Cell(Row("Time","sec"),"knTime",1,1,0,1000);
            Cell(Row("Ignition angle","degrees BTDC"),"knAngle",0,1,-180,180);
            var action=new Panel{Left=15,Width=150,Height=28};
            var induce=new Button{Name="knInduce",Text="Induce Knock",Enabled=false,Width=125,Height=25,FlatStyle=FlatStyle.Flat};
            induce.Paint+=(_,e)=>{
                e.Graphics.Clear(Color.FromArgb(52,52,55));
                ControlPaint.DrawBorder(e.Graphics,induce.ClientRectangle,Color.DimGray,ButtonBorderStyle.Solid);
                TextRenderer.DrawText(e.Graphics,induce.Text,induce.Font,induce.ClientRectangle,Color.Gainsboro,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            action.Controls.Add(induce);
            groups[^1].box.Controls.Add(action);groups[^1].fields.Add((action,()=>true));
            foreach(var input in new[]{tables,hold,window,count})input.SelectedIndexChanged+=(_,_)=>Arrange();
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }
        if(knock){
            Section(heading);
            var sensors=Pick(Row("Knock Sensors"),"ksMode",0,"Disable","Enable");
            bool active()=>sensors.SelectedIndex==1;
            Cell(Row("Cylinder diameter","mm",active),"ksBore",86,0,1,1000);
            Pick(Row("Input Sensitivity","",active),"ksSensitivity",0,
                "GEN1 Equivalent Readings (lower knock values)","GEN2 Higher Sensitivity (higher knock values)").Width=325;
            Section("Sensor assignment",active);
            for(int i=1;i<=count.Items.Count;i++){
                int cylinder=i;
                Pick(Row($"Cylinder {i} knock sensor","",()=>cylinder<=Cylinders()),"ksSensor"+i,
                    i<=2?0:i<=4?1:2,"Sensor 1","Sensor 2","Not used");
            }
            Section("Cylinder sensitivity adjustments");
            var individual=Pick(Row("Individual sensitivity adjustments"),"ksIndividual",0,"Disable","Enable");
            for(int i=1;i<=count.Items.Count;i++){
                int cylinder=i;
                Cell(Row($"Cylinder {i} adjustment","% of normal",()=>active()&&individual.SelectedIndex==1&&cylinder<=Cylinders()),
                    "ksAdjust"+i,100,1,0,1000);
            }
            foreach(var input in new[]{sensors,individual,count})input.SelectedIndexChanged+=(_,_)=>Arrange();
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }
        Section(ignitionTrim?"Individual cylinder adjustments":"Individual cylinder fuel adjustments");
        var adjustments=Pick(Row(ignitionTrim?"Cylinder adjustments":"Cylinder fuel adjustments"),ignitionTrim?"cyTrim":"cyFuel",0,"Disable","Enable, fixed values","Enable, tables");
        void Fixed(bool gain){
            Section(gain?"Gain":"Offset",()=>adjustments.SelectedIndex==1);
            for(int i=1;i<=count.Items.Count;i++){
                int cylinder=i;
                var row=Row($"Output {i} "+(gain?"gain":"offset"),gain?"+/- %":"+/- ms",()=>cylinder<=Cylinders());
                Cell(row,(gain?"cyGain":"cyOffset")+i,0,gain?1:2,-100,100);
            }
        }
        if(ignitionTrim){
            Section("Offset",()=>adjustments.SelectedIndex==1);
            for(int i=1;i<=count.Items.Count;i++){
                int cylinder=i;
                Cell(Row($"Cylinder {i} offset","+/- degrees BTDC",()=>cylinder<=Cylinders()),"cyTrimOffset"+i,0,1,-180,180);
            }
        }else{Fixed(true);Fixed(false);}
        void CylinderTable(int cylinder){
            string key=(ignitionTrim?"cyTrim":"cyFuel")+cylinder+"_";
            Section(ignitionTrim?$"Cylinder {cylinder} Offset":$"Cylinder {cylinder} adjustment",()=>adjustments.SelectedIndex==2&&cylinder<=Cylinders());
            string unit=ignitionTrim?"+/- degrees BTDC":"% +/-";
            var frame=Table(ignitionTrim?"Cylinder ignition angle adjustment":"Cylinder fuel adjustment",142);
            var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=17,Width=435,Height=118};
            var graph=new SurfacePanel{Name=key+"Graph",Visible=false,ZeroSurfaceColor=ignitionTrim?Color.LightBlue:null};
            frame.Controls.AddRange([grid,graph]);
            Help(grid,3,0);
            Center(grid,unit,90,0,290);Center(grid,"RPM (rpm)",90,93,290);
            grid.Paint+=(_,e)=>{
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,87);e.Graphics.RotateTransform(-90);
                e.Graphics.DrawString("MAP (kPa)",Font,Brushes.White,0,0);e.Graphics.Restore(state);
            };
            var rpm=Enumerable.Range(0,5).Select(i=>Cell(grid,key+"Rpm"+i,1000+(ignitionTrim?1750:1500)*i,0,0,50000,90+58*i,69,58)).ToArray();
            var map=Enumerable.Range(0,2).Select(i=>Cell(grid,key+"Map"+i,20+680*i,1,0,5000,24,46-23*i,66)).ToArray();
            foreach(var axis in new[]{rpm,map}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
            var cells=Enumerable.Range(0,10).Select(i=>Cell(grid,key+"Value"+i,0,1,ignitionTrim?-180:-100,ignitionTrim?180:100,90+58*(i%5),23+23*(i/5),58)).ToArray();
            foreach(var row in cells.Chunk(5))EditRow(row,false,rpm);
            ShadeCells(cells);
            MatrixViews(key,frame,grid,graph,cells,rpm,map,()=>unit,()=>"RPM",()=>"MAP (kPa)",Arrange);
        }
        for(int i=1;i<=count.Items.Count;i++)CylinderTable(i);
        adjustments.SelectedIndexChanged+=(_,_)=>Arrange();
        count.SelectedIndexChanged+=(_,_)=>Arrange();
        if(!ignitionTrim){
        Section("Individual cylinder injection angle adjustments");
        var angle=Pick(Row("Cylinder angle adjustments"),"cyAngle",0,"Disable","Enable, tables");
        void AngleTable(int cylinder){
            string key="cyAngle"+cylinder+"_";
            Section($"Cylinder {cylinder} angle adjustment",()=>angle.SelectedIndex==1&&cylinder<=Cylinders());
            var frame=Table("Cylinder angle adjustment",106);
            Help(frame,8,16);Center(frame,"degrees +/-",40,15,170);
            var n=Cell(frame,key+"Value",0,1,-720,720,94,37,58);
            EditRow([n]);ShadeCells([n]);
            frame.Controls.Add(new Panel{Left=36,Top=60,Width=58,Height=23,BackColor=Color.White});
            AttachAxes(frame,key,()=>Snapshot([n],[],"","degrees +/-"),new Rectangle(36,37,58,23),Arrange,[n.ContextMenuStrip],scalar:true);
        }
        for(int i=1;i<=count.Items.Count;i++)AngleTable(i);
        angle.SelectedIndexChanged+=(_,_)=>Arrange();
        }
        page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
        scroll.Resize+=(_,_)=>Arrange();
        ready=true;Arrange();return page;
    }
}
