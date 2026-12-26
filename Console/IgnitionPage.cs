using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    static void FollowAdjustment(Control value,Control axis){
        void Sync()=>axis.SetBounds(value.Left,value.Bottom,value.Width,value.Height);
        value.SizeChanged+=(_,_)=>Sync();
        value.LocationChanged+=(_,_)=>Sync();
        value.VisibleChanged+=(_,_)=>Sync();
        Sync();
    }

    private Panel IgnitionSettingsPage(ComboBox count,bool correction=false,bool idle=false,bool acceleration=false,bool targetRpm=false,bool idleSettings=false)
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Definições de ignição","de"=>"Zündeinstellungen","fr"=>"Réglages d’allumage",_=>"Ignition settings"};
        if(correction)heading=lang switch{"pt"=>"Correção da ignição","de"=>"Zündkorrektur","fr"=>"Correction d’allumage",_=>"Ignition correction"};
        if(idle)heading=lang switch{"pt"=>"Bloqueio da ignição/controlo do ralenti","de"=>"Zündsperre/Leerlaufregelung","fr"=>"Verrouillage d’allumage/ralenti",_=>"Ignition lock/idle control"};
        if(acceleration)heading=lang switch{"pt"=>"Correção da ignição na aceleração","de"=>"Zündkorrektur bei Beschleunigung","fr"=>"Correction d’allumage en accélération",_=>"Ignition acc correction"};
        if(targetRpm)heading=lang switch{"pt"=>"RPM alvo do ralenti","de"=>"Leerlauf-Solldrehzahl","fr"=>"Régime cible de ralenti",_=>"Idle control target RPM"};
        if(idleSettings)heading=lang switch{"pt"=>"Definições do ralenti","de"=>"Leerlaufeinstellungen","fr"=>"Réglages du ralenti",_=>"Idle control settings"};
        var page=new Panel {Name=idleSettings?"idleSettingsPage":targetRpm?"idleTargetPage":acceleration?"ignitionAccPage":idle?"ignitionIdlePage":correction?"ignitionCorrectionPage":"ignitionSettingsPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        string offline=lang switch{"pt"=>"Apenas definições locais. Sem controlo da ignição.","de"=>"Nur lokale Einstellungen. Keine Zündsteuerung.","fr"=>"Réglages locaux uniquement. Aucun contrôle de l’allumage.",_=>"Local settings only. No ignition control."};
        var status=Caption(offline,0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,idleSettings?"idle-settings.json":targetRpm?"idle-target-rpm.json":acceleration?"ignition-acc.json":idle?"ignition-idle.json":correction?"ignition-correction.json":"ignition-settings.json");
        var data=new Dictionary<string,decimal>();
        var source=file;
        if(source!=null && File.Exists(source)){
            try{data=JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(source))??throw new InvalidDataException();}
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                status.Text=L("revError");scroll.Enabled=false;
            }
        }
        var axes=new List<NumericUpDown[]>();
        Action? menuChanged=null;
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
                FrameworkApi.Move(tmp,file,true);menuChanged?.Invoke();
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
            BindHelp(link,idleSettings?HelpTopic.IdleSettings:targetRpm?HelpTopic.IdleTarget:acceleration?HelpTopic.IgnitionAcc:idle?HelpTopic.IgnitionIdle:correction?HelpTopic.IgnitionCorrection:HelpTopic.IgnitionSettings);owner.Controls.Add(link);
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
            var c=new ComboBox{Name=key,Left=idle?247:200,Width=165,DropDownStyle=ComboBoxStyle.DropDownList};
            c.Items.AddRange(items);c.SelectedIndex=(int)Read(key,initial,0,items.Length-1);
            c.SelectedIndexChanged+=(_,_)=>{data[key]=c.SelectedIndex;Save();};
            row.Controls.Add(c);return c;
        }
        NumericUpDown Cell(Panel owner,string key,decimal initial,int digits,decimal min,decimal max,int x=200,int y=0,int width=100){
            var n=new MatrixNumber{Name=key,Minimum=min,Maximum=max,DecimalPlaces=digits,
                Increment=digits==0?1:digits==1?.1m:digits==2?.01m:.001m,Value=Read(key,initial,min,max),
                Left=idle&&x==200?247:x,Top=y,Width=width,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle};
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
            row.Controls.Add(Caption(text,0,0,idle?221:174,23));if(text!="RPM Adjust Table"&&text!="Duty Adjust Table")Help(row,idle?223:176,0);
            if(unit!="")row.Controls.Add(Caption(unit,idle?353:306,0,315,23));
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
        void Curve(string key,string name,string axisName,string unit,decimal[] temps,decimal[] limits,int digits,Func<bool> show){
            bool legacy=!idleSettings&&!targetRpm&&!idle&&!correction&&key!="igCrank";
            int cw=idle||correction?46:58;
            var frame=Table(name,106,show);
            if(!idleSettings)Help(frame,8,16);Center(frame,unit,98,15,cw*temps.Length);Center(frame,axisName,98,82,cw*temps.Length);
            var selector=new Button{Name=key+"Slice",Left=40,Top=36,Width=58,Height=23,FlatStyle=FlatStyle.Flat,
                BackColor=Color.White,AccessibleName="Section graph view",UseVisualStyleBackColor=false};
            selector.FlatAppearance.BorderColor=Color.LightGray;
            var section=new Panel{Name=key+"Section",Visible=false,Left=8,Top=106,Width=520,Height=208};
            frame.Controls.AddRange([selector,section,new Panel{Left=40,Top=59,Width=58,Height=23,BackColor=Color.White}]);
            var xs=temps.Select((v,i)=>Cell(frame,key+"X"+i,v,digits,idle?-30000:legacy?0:-100,idle?30000:2500,98+cw*i,59,cw)).ToArray();
            axes.Add(xs);
            var cells=limits.Select((v,i)=>Cell(frame,key+"Value"+i,v,targetRpm?0:1,targetRpm||legacy||idleSettings?0:-100,idleSettings?100:targetRpm?30000:legacy?1000:180,98+cw*i,36,cw)).ToArray();
            section.Paint+=(_,e)=>{
                var axis=xs;
                var data=cells.Select(c=>c.Value).ToArray();
                decimal low=Math.Min(0,data.Min()-10),high=Math.Max(0,data.Max())+10;
                if(data.Min()>=0)low=0;
                var g=e.Graphics;
                int w=section.Width-105;
                if(w<30||axis.Zip(axis.Skip(1)).Any(p=>p.First.Value>=p.Second.Value))return;
                void LabelAt(string text,float x,float y)=>g.DrawString(text,section.Font,Brushes.White,x,y);
                LabelAt("Section graph view",66,0);
                var state=g.Save();
                g.TranslateTransform(0,145);g.RotateTransform(-90);
                LabelAt(unit,0,0);
                g.Restore(state);
                LabelAt(axisName,65+(w-g.MeasureString(axisName,section.Font).Width)/2,184);
                g.FillRectangle(Brushes.DarkGray,65,20,w,140);
                for(int j=0;j<=6;j++){
                    float y=160-j*140f/6;
                    g.DrawLine(Pens.Gray,65,y,65+w,y);
                    LabelAt((low+(high-low)*j/6).ToString("0.0"),16,y-7);
                }
                var line=new PointF[axis.Length];
                float edge=-1;
                for(int j=0;j<axis.Length;j++){
                    float x=65+w*(float)((axis[j].Value-axis[0].Value)/(axis[^1].Value-axis[0].Value));
                    line[j]=new PointF(x,160-140*(float)((data[j]-low)/(high-low)));
                    g.DrawLine(Pens.Gray,x,20,x,160);
                    string tick=axis[j].Value.ToString("0.##");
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
                if(legacy)selector.BackColor=on?Color.FromArgb(205,205,255):Color.White;
                if(legacy)selector.FlatAppearance.BorderColor=on?Color.Black:Color.LightGray;
                frame.Height=on?320:106;
                Arrange();
            }
            if(legacy)selector.Click+=(_,_)=>ShowSection(true);
            foreach(var n in cells.Concat(xs)){
                n.Enter+=(_,_)=>ShowSection(false);
                n.ValueChanged+=(_,_)=>section.Invalidate();
            }
            ShadeCells(xs,true);ShadeCells(cells);
            EditRow(xs,true);EditRow(cells,false,xs);
            ((MatrixCanvas)cells[0].Parent!).Prepare(cells,xs);
            if(!legacy){
                frame.Controls.Remove(selector);selector.Dispose();
                AttachAxes(frame,key,()=>Snapshot(cells,xs,axisName,unit),new Rectangle(40,36,58,23),Arrange,
                    new[]{cells[0].ContextMenuStrip,xs[0].ContextMenuStrip},accX:xs);
                var slot=frame.Controls.Find(key+"ExtraYSlot",false).Single();
                slot.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left){section.Visible=true;frame.Height=320;Arrange();}};
                return;
            }
            foreach(var m in cells.Select(c=>c.ContextMenuStrip!).Distinct()){
                foreach(ToolStripItem item in m.Items)
                    item.Available=item.Text?.StartsWith("Interpolate horizontal")==true||item.Text?.StartsWith("Load from file")==true;
            }
            foreach(var m in xs.Select(c=>c.ContextMenuStrip!).Distinct()){
                foreach(ToolStripItem item in m.Items)item.Available=item.Text?.StartsWith("Edit")==true;
                m.Items.Add("Rescale axis...",null,(_,_)=>{
                    if(ScaleChannel(axisName,6,xs.Select(c=>c.Value).ToArray()) is not {Length:6} line)return;
                    line=line.Select(n=>Math.Round(n,digits)).ToArray();
                    if(!AxisMap.Ordered(line)||line.Any(n=>n<0||n>2500)){MessageBox.Show(this,L("fi45"));return;}
                    for(int i=0;i<6;i++)xs[i].Value=line[i];
                });
            }
            }

        if(idleSettings){
            Section("Idle control");
            var loop=Pick(Row("Control"),"iscMode",0,"Open loop","Closed loop, single mode (air or ignition)","Closed loop, dual mode (air AND ignition)","Test mode");
            loop.Width=290;
            bool Normal()=>loop.SelectedIndex!=3;
            bool Closed()=>loop.SelectedIndex is 1 or 2;
            var startDuty=Pick(Row("After start duty mode","",Normal),"iscStart",0,"Fixed values","Table");
            bool FixedStart()=>Normal()&&startDuty.SelectedIndex==0;
            Cell(Row("Idle Crank Duty","%",FixedStart),"iscCrank",90,1,0,100);
            Cell(Row("Idle Afterstart Hold Time","s",FixedStart),"iscHold",.5m,1,0,600);
            Cell(Row("Idle Stepper DutyTest","%",()=>!Normal()),"iscTest",100,1,0,100);

            const string mapKey="iscAfter";
            var mapFrame=Table("After start idle duty",210,()=>Normal()&&!FixedStart());
            var dutyGrid=new MatrixCanvas{Name=mapKey+"Grid",Left=7,Top=17,Width=438,Height=187};
            var dutyGraph=new SurfacePanel{Name=mapKey+"Graph",Visible=false};
            mapFrame.Controls.AddRange([dutyGrid,dutyGraph]);
            Center(dutyGrid,"(idle duty %)",90,0,348);
            Center(dutyGrid,"Engine runtime (sec)",90,162,348);
            dutyGrid.Paint+=(_,e)=>{
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,136);e.Graphics.RotateTransform(-90);
                e.Graphics.DrawString("Coolant temp (°C)",Font,Brushes.White,0,0);e.Graphics.Restore(state);
            };
            var seconds=Enumerable.Range(0,6).Select(i=>Cell(dutyGrid,mapKey+"X"+i,i*4,1,0,30000,90+58*i,138,58)).ToArray();
            var coolant=Enumerable.Range(0,5).Select(i=>Cell(dutyGrid,mapKey+"Y"+i,i*20,1,-100,300,24,115-23*i,66)).ToArray();
            foreach(var axis in new[]{seconds,coolant}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
            decimal[] duties=[70,20,0,0,0,0, 77.5m,33.8m,16.9m,0,0,0, 85,47.5m,23.8m,10,0,0, 92.5m,61.2m,30.6m,20,0,0, 100,75,50,25,20,0];
            var dutyCells=duties.Select((v,i)=>Cell(dutyGrid,mapKey+"Value"+i,v,1,0,100,90+58*(i%6),23+23*(i/6),58)).ToArray();
            foreach(var row in dutyCells.Chunk(6))EditRow(row,false,seconds);
            ShadeCells(dutyCells);
            MatrixViews(mapKey,mapFrame,dutyGrid,dutyGraph,dutyCells,seconds,coolant,()=>"(idle duty %)",()=>"Engine runtime (sec)",()=>"Coolant temp (°C)",Arrange);
            Curve("iscOpen","Open loop idle duty","Coolant temp (°C)","(idle duty %)",[-30,-10,0,15,30,50,70,90],[40,36.7m,35,32.5m,30,26.7m,23.3m,20],1,Normal);
            var dutyMode=Pick(Row("Duty Adjust Table","",Normal),"iscAdjustMode",0,"Disabled","Enabled");
            var adjust=Table("Duty Adjust",106,()=>Normal()&&dutyMode.SelectedIndex==1);
            Center(adjust,"(+/- %)",98,15,160);
            var delta=Cell(adjust,"iscAdjustValue",0,1,-100,100,98,36,58);
            EditRow([delta]);ShadeCells([delta]);
            adjust.Controls.Add(new Panel{Left=40,Top=59,Width=58,Height=23,BackColor=Color.White});
            AttachAxes(adjust,"iscAdjust",()=>Snapshot([delta],[],"","(+/- %)"),new Rectangle(40,36,58,23),Arrange,[delta.ContextMenuStrip],scalar:true);
            FollowAdjustment(delta,adjust.Controls.Find("iscAdjustExtraXSlot",false).Single());
            Cell(Row("AC Idle up","%",Normal),"iscAc",6,1,0,100);
            Cell(Row("Clutch Idle up","%",Normal),"iscClutch",0,1,0,100);
            Cell(Row("Radiator Fan Idle up","%",Normal),"iscFan",0,1,0,100);
            Cell(Row("Close Above MAP","kPa",Normal),"iscMap",500,1,0,5000);
            Section("Closed loop",Closed);
            Cell(Row("Control deadband","RPM"),"iscBand",25,0,0,30000);
            Cell(Row("Disable over RPM","target + RPM"),"iscRpm",800,0,0,30000);
            Cell(Row("Disable over TPS","%"),"iscTps",.5m,1,0,100);
            Cell(Row("Disable over speed","km/h"),"iscSpeed",300,1,0,1000);
            Cell(Row("Activation delay","sec"),"iscDelay",0,1,0,600);
            Section("Closed loop conditions",Closed);
            Cell(Row("Min CLT","°C"),"iscClt",0,1,-100,300);
            Cell(Row("Min Runtime","sec"),"iscRuntime",0,1,0,30000);
            Section("Closed loop ramp down",Closed);
            Cell(Row("Ramp down time","sec"),"iscRamp",0,1,0,600);
            Section("Closed loop PID",Closed);
            Cell(Row("P Gain","%/100rpm"),"iscP",25,1,0,1000);
            Cell(Row("I Gain","%/100rpm/sec"),"iscI",5,1,0,1000);
            Cell(Row("D Gain","%/100rpm/sec"),"iscD",20,1,0,1000);
            Section("Closed loop control range",Closed);
            Pick(Row("Range mode"),"iscRange",0,"Absolute position","Relative to open loop position").Width=235;
            Cell(Row("Min PID Range","%"),"iscMin",0,1,-100,100);
            Cell(Row("Max PID Range","%"),"iscMax",100,1,-100,100);
            Section("Closed loop PID, slow air follow",()=>loop.SelectedIndex==2);
            var secondary=Pick(Row("Secondary Air PID control"),"iscSecondary",1,"Disabled (fixed air flow)","Enabled (corrects air flow)");
            secondary.Width=225;
            Cell(Row("P Gain","%/%",()=>secondary.SelectedIndex==1),"iscAirP",20,1,0,1000);
            Cell(Row("I Gain","%/%/sec",()=>secondary.SelectedIndex==1),"iscAirI",20,1,0,1000);
            foreach(var option in new[]{loop,startDuty,dutyMode,secondary})option.SelectedIndexChanged+=(_,_)=>Arrange();
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }
        if(targetRpm){
            Section(heading);
            Curve("idleTarget","Idle RPM Target","Coolant temp (°C)","(rpm)",
                [-30,-10,0,15,30,50,70,90],[1400,1300,1250,1175,1100,1000,1000,1000],1,()=>true);
            var adjustMode=Pick(Row("RPM Adjust Table"),"idleAdjustMode",0,"Disabled","Enabled");
            var adjustFrame=Table("Target RPM Adjust",106,()=>adjustMode.SelectedIndex==1);
            Center(adjustFrame,"(RPM +/-)",98,15,160);
            var offset=Cell(adjustFrame,"idleAdjustValue",0,0,-30000,30000,98,36,58);
            EditRow([offset]);ShadeCells([offset]);
            adjustFrame.Controls.Add(new Panel{Left=40,Top=59,Width=58,Height=23,BackColor=Color.White});
            AttachAxes(adjustFrame,"idleAdjust",()=>Snapshot([offset],[],"","(RPM +/-)"),new Rectangle(40,36,58,23),Arrange,[offset.ContextMenuStrip],scalar:true);
            var adjustmentAxis=adjustFrame.Controls.Find("idleAdjustExtraXSlot",false).Single();
            FollowAdjustment(offset,adjustmentAxis);
            Cell(Row("AC idle up RPM","RPM"),"idleAcUp",100,0,0,30000);
            Cell(Row("Clutch idle up RPM","RPM"),"idleClutchUp",0,0,0,30000);
            adjustMode.SelectedIndexChanged+=(_,_)=>Arrange();
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }
        if(acceleration){
            Section("Ignition acceleration correction");
            var toggle=Pick(Row("Enable correction"),"igAccMode",0,"Disabled","Enabled");
            bool enabled()=>toggle.SelectedIndex==1;
            Cell(Row("Min TPS Rate","%/sec",enabled),"igAccMin",25,1,0,50000);
            Cell(Row("Hold time","events",enabled),"igAccHold",4,0,0,65535);
            Cell(Row("Decay rate","degrees/event",enabled),"igAccDecay",1,1,0,180);
            const string key="igAcc";
            var frame=Table("Acceleration correction",256,enabled);
            var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=17,Width=435,Height=233};
            var graph=new SurfacePanel{Name=key+"Graph",Visible=false};
            frame.Controls.AddRange([grid,graph]);
            Help(grid,3,0);
            Center(grid,"+/- degrees",90,0,232);Center(grid,"RPM (rpm)",90,208,232);
            grid.Paint+=(_,e)=>{
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,158);e.Graphics.RotateTransform(-90);
                e.Graphics.DrawString("TPS Rate (%/sec)",Font,Brushes.White,0,0);e.Graphics.Restore(state);
            };
            var revs=Enumerable.Range(0,4).Select(i=>Cell(grid,key+"X"+i,1000+2000*i,0,0,50000,90+58*i,184,58)).ToArray();
            var rates=new decimal[]{-1000,-500,-100,0,100,500,1000}.Select((v,i)=>Cell(grid,key+"Y"+i,v,1,-50000,50000,24,161-23*i,66)).ToArray();
            foreach(var axis in new[]{revs,rates}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
            var cells=Enumerable.Range(0,28).Select(i=>Cell(grid,key+"Value"+i,i<8?-5:i<12?-2:0,1,-180,180,90+58*(i%4),23+23*(i/4),58)).ToArray();
            foreach(var row in cells.Chunk(4))EditRow(row,false,revs);
            ShadeCells(cells);
            MatrixViews(key,frame,grid,graph,cells,revs,rates,()=>"+/- degrees",()=>"RPM (rpm)",()=>"TPS Rate (%/sec)",Arrange);
            toggle.SelectedIndexChanged+=(_,_)=>Arrange();
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }
        if(idle){
            Section(heading);
            var idleMode=Pick(Row("Idle angle mode"),"igIdleMode",0,"Disabled","Idle ignition locked/by seperate table","Idle ignition controlled by the idle control system");
            idleMode.Width=310;
            bool separate()=>idleMode.SelectedIndex==1;
            bool controlled()=>idleMode.SelectedIndex==2;
            bool active()=>idleMode.SelectedIndex!=0;
            var fromAngle=Pick(Row("Ignition angle from","",separate),"igIdleFrom",1,"Fixed value","Table");
            Cell(Row("Idle ign angle","Degrees BTDC",()=>separate()&&fromAngle.SelectedIndex==0),"igIdleFixed",10,1,-180,180);
            Curve("igIdle","Idle ignition angle","Idle RPM error ()","Degrees BTDC",
                [-400,-300,-200,-100,0,100,200,300,400],[0,5,8,10,15,18,22,24,24],0,()=>separate()&&fromAngle.SelectedIndex==1);
            Cell(Row("Max TPS","%",active),"igIdleTps",1,1,0,100);
            Cell(Row("Max RPM","",active),"igIdleRpm",2400,0,0,30000);
            Cell(Row("Max MAP","kPa",separate),"igIdleMap",100,1,0,5000);
            Cell(Row("Max Speed","km/h",separate),"igIdleSpeed",10,1,0,1000);
            Cell(Row("Idle ctrl max retard angle","For 0% idle duty (lowest rpm)",controlled),"igIdleRetard",-10,1,-180,180);
            Cell(Row("Idle ctrl max advance angle","For 100% idle duty (highest rpm)",controlled),"igIdleAdvance",35,1,-180,180);
            Pick(Row("Apply adjustments when idle ign active","",active),"igIdleApply",0,"Disabled","Enable");
            idleMode.SelectedIndexChanged+=(_,_)=>Arrange();
            fromAngle.SelectedIndexChanged+=(_,_)=>Arrange();
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }
        if(correction){
            void Correction(string key,string name,string axis,decimal[] temps,decimal[] values){
                Section(name);
                Curve(key,name,axis,"ignition angle correction",temps,values,1,()=>true);
            }
            Correction("igIat","IAT correction","Intake air temp (°C)",
                [-40,-20,0,20,40,60,70,80,90,100,110,120],[14,9.3m,4.7m,0,0,-1,-2,-3,-4,-5,-5,-6]);
            Correction("igClt","CLT correction","Coolant temp (°C)",
                [-20,0,20,40,50,60,70,80,90,100,110,120],[6,5,4,2,1,0,0,0,0,0,-2,-4]);
            page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
            scroll.Resize+=(_,_)=>Arrange();
            ready=true;Arrange();return page;
        }
        Section(heading);
        var system=Pick(Row("Ignition system type"),"igType",3,"Distributor","Dual distributor",
            "[4-stroke] Wasted Spark (Coil-on-plug/Shared coil)","[4-stroke] Sequential (Coil-on-plug)",
            "[Wankel/2-stroke] Sequential (Coil-on-plug)","[Wankel] Wasted Spark leading, Sequential trailing","Manual ignition distribution");
        system.Width=340;
        var bank=Pick(Row("Dual Bank Control"),"igBank",0,"Disabled","Dual Knock Trim","Dual Knock Trim + Dual Main Ignition Tables");
        bank.Width=305;
        for(int i=1;i<=count.Items.Count;i++){
            int cylinder=i;
            Pick(Row($"Cylinder {i} Table","",()=>bank.SelectedIndex>0&&cylinder<=count.SelectedIndex+1),
                "igBank"+i,0,"Trim/Ignition Table 1","Trim/Ignition Table 2");
        }
        Cell(Row("Ignition system delay","µs"),"igDelay",40,0,0,10000);
        Section("Lock angle");
        var locked=new CheckBox{Name="igLock",Left=200,Width=24,Checked=Read("igLock",0,0,1)==1};
        locked.CheckedChanged+=(_,_)=>{data["igLock"]=locked.Checked?1:0;Save();};
        Row("Lock ignition angle").Controls.Add(locked);
        Cell(Row("Ignition lock angle","degrees BTDC"),"igLockAngle",0,1,-180,180);
        Section("Cranking ignition angle");
        var crank=Pick(Row("Cranking angle"),"igCrankMode",0,"Fixed","Table");
        Cell(Row("Cranking angle","degrees BTDC",()=>crank.SelectedIndex==0),"igFixed",10,1,-180,180);
        Curve("igCrank","Cranking angle","Coolant temp (°C)","(degrees BTDC)",[-20,0,20,40,60,80],[30,30,25,20,15,10],1,()=>crank.SelectedIndex==1);
        Section("Dwell settings");
        var mode=Pick(Row("Dwell mode"),"igMode",0,"Time (dwell time + adjustments)","Time (table)","Duty %");
        mode.Width=235;
        Cell(Row("Dwell time","ms",()=>mode.SelectedIndex==0),"igTime",2,3,0,100);
        Cell(Row("Min discharge time","ms",()=>mode.SelectedIndex!=2),"igMin",1,3,0,100);
        Cell(Row("Dwell duty","% charge",()=>mode.SelectedIndex==2),"igDuty",50,1,0,100);
        Pick(Row("Output polarity"),"igPolarity",0,"Normal","Inverted (USE ONLY WITH CDI-SYSTEMS)").Width=285;
        Curve("igVoltage","Dwell voltage adjustment","Battery voltage (V)","Correction (%)",[8,10,12,14,16,18],[150,130,110,100,100,100],2,()=>mode.SelectedIndex==0);
        Curve("igMap","Dwell MAP adjustment","MAP (kPa)","Correction (%)",[20,55.8m,91.7m,128.2m,164.1m,199.9m],[100,100,100,100,100,100],1,()=>mode.SelectedIndex==0);
        void DwellTable(){
            const string key="igDwell";
            var frame=Table("Dwell",210,()=>mode.SelectedIndex==1);
            var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=17,Width=435,Height=187};
            var graph=new SurfacePanel{Name=key+"Graph",Visible=false};
            frame.Controls.AddRange([grid,graph]);
            Help(grid,3,0);
            Center(grid,"(ms)",90,0,290);Center(grid,"Battery voltage (V)",90,162,290);
            grid.Paint+=(_,e)=>{
                var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,115);e.Graphics.RotateTransform(-90);
                e.Graphics.DrawString("MAP (kPa)",Font,Brushes.White,0,0);e.Graphics.Restore(state);
            };
            var volts=Enumerable.Range(0,5).Select(i=>Cell(grid,key+"X"+i,8+2*i,2,0,100,90+58*i,138,58)).ToArray();
            var map=Enumerable.Range(0,5).Select(i=>Cell(grid,key+"Y"+i,50+25*i,1,0,5000,24,115-23*i,66)).ToArray();
            foreach(var axis in new[]{volts,map}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
            decimal[] initial=[
                3.730m,3.475m,3.220m,2.965m,2.710m,
                3.530m,3.275m,3.020m,2.765m,2.510m,
                3.330m,3.075m,2.820m,2.565m,2.310m,
                3.330m,3.075m,2.820m,2.565m,2.310m,
                3.330m,3.075m,2.820m,2.565m,2.310m];
            var cells=initial.Select((v,i)=>Cell(grid,key+"Value"+i,v,3,0,100,90+58*(i%5),23+23*(i/5),58)).ToArray();
            foreach(var row in cells.Chunk(5))EditRow(row,false,volts);
            ShadeCells(cells);
            MatrixViews(key,frame,grid,graph,cells,volts,map,()=>"(ms)",()=>"Battery voltage (V)",()=>"MAP (kPa)",Arrange);
        }
        DwellTable();
        Section("Ignition angle range");
        var range=Pick(Row("Angle range method"),"igRange",0,"Default","Custom settings");
        Cell(Row("Max angle before TDC","degrees BTDC",()=>range.SelectedIndex==1),"igBefore",80,1,0,180);
        Cell(Row("Max angle after TDC","degrees ATDC",()=>range.SelectedIndex==1),"igAfter",50,1,0,180);
        Section("Manual ignition distribution",()=>system.SelectedIndex==6);
        Pick(Row("Output entry method"),"igEntry",0,"Output number","Outputs as bit fields");
        Cell(Row("Maximum dwell","ms"),"coilMax",0,3,0,65);
        Cell(Row("Minimum coil off time","ms"),"coilOff",0,3,0,65);
        Cell(Row("Max dwell angle","degrees"),"igMax",180,1,0,720);
        for(int i=1;i<=count.Items.Count;i++){
            int output=i;
            Cell(Row($"Event {i} output number","",()=>output<=count.SelectedIndex+1),"igEvent"+i,i,0,0,65535);
        }
        foreach(var c in new[]{system,bank,count,crank,mode,range})c.SelectedIndexChanged+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
        scroll.Resize+=(_,_)=>Arrange();
        if(!idleSettings&&!targetRpm&&!acceleration&&!idle&&!correction&&file!=null&&scroll.Enabled)
            menuChanged=BindSettingsSync(7,page,scroll,status,file,data);
        ready=true;Arrange();return page;
    }
}
