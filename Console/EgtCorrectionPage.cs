using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel EgtCorrectionPage()
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Correção EGT","de"=>"EGT-Korrektur","fr"=>"Correction EGT",_=>"EGT Correction"};
        var page=new Panel {Name="egtCorrectionPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        string offline=lang switch{"pt"=>"Configuração local. A Proteus requer um módulo EGT externo.","de"=>"Lokale Einstellungen. Proteus benötigt ein externes EGT-Modul.","fr"=>"Réglages locaux. Proteus nécessite un module EGT externe.",_=>"Local settings only. Proteus requires an external EGT module."};
        var status=Caption(offline,0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"fuel-egtCorrection.json");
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
            var box=new EditorPanel {BackColor=PanelColor,Width=710};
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
            BindHelp(link,HelpTopic.EgtCorrection);owner.Controls.Add(link);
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
            var c=new ComboBox{Name=key,Left=176,Width=135,DropDownStyle=ComboBoxStyle.DropDownList};
            c.Items.AddRange(items);c.SelectedIndex=(int)Read(key,initial,0,items.Length-1);
            c.SelectedIndexChanged+=(_,_)=>{data[key]=c.SelectedIndex;Save();};
            row.Controls.Add(c);return c;
        }
        NumericUpDown Cell(Panel owner,string key,decimal initial,int digits,decimal min,decimal max,int x=176,int y=0,int width=100){
            var n=new MatrixNumber{Name=key,Minimum=min,Maximum=max,DecimalPlaces=digits,
                Increment=digits==0?1:digits==1?.1m:digits==2?.01m:.001m,Value=Read(key,initial,min,max),
                Left=x,Top=y,Width=width,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;Save();};
            owner.Controls.Add(n);return n;
        }
        
        var groups=new List<(Panel box,List<(Panel field,Func<bool> show)> fields)>();
        void Section(string text)=>groups.Add((Group(text),new()));
        Panel Row(string text,string unit="",Func<bool>? show=null){
            var row=new EditorPanel{Left=10,Width=680,Height=25};
            row.Controls.Add(Caption(text,0,0,150,23));Help(row,152,0);
            if(unit!="")row.Controls.Add(Caption(unit,282,0,315,23));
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
            scroll.SuspendLayout();
            try{
                int top=scroll.AutoScrollPosition.Y+4;
                foreach(var (box,fields) in groups){
                    bool visible=box==groups[0].box||data["ecMode"]==1;
                    box.Visible=visible;if(!visible)continue;
                    int y=23;
                    foreach(var (field,show) in fields){
                        bool on=show()&&(box!=groups[0].box||field==fields[0].field||data["ecMode"]!=0);field.Visible=on;if(!on)continue;
                        field.Top=y;y+=field.Height+(field is TableFrame?8:1);
                    }
                    box.SetBounds(10+scroll.AutoScrollPosition.X,top,Math.Max(710,scroll.ClientSize.Width-28),y+7);
                    top=box.Bottom+5;
                }
            }finally{try{scroll.ResumeLayout(true);}finally{arranging=false;}}
        }
        Section("Fuel EGT correction");
        var mode=Pick(Row("Fuel EGT correction"),"ecMode",1,"Disable","Enable");
        Section("Conditions");
        Cell(Row("Activate above RPM"),"ecRpm",3000,0,0,50000);
        Cell(Row("Activate above MAP","kPa"),"ecMap",200,1,0,5000);
        Section("Correction table");
        var type=Pick(Row("Table type"),"ecType",0,"List (old)","Table");
        const string egtAxis="EGT Highest (°C)",unit="Added fuel (+/-%)";
        void Curve(bool legacy,decimal[] temps,decimal[] limits){
        string key=legacy?"ecList":"ecTable";
        var frame=Table("Fuel EGT correction",106,()=>type.SelectedIndex==(legacy?0:1));
        Help(frame,8,16);Center(frame,unit,98,15,58*temps.Length);Center(frame,egtAxis,98,82,58*temps.Length);
        var selector=new Button{Name=key+"Slice",Left=40,Top=36,Width=58,Height=23,FlatStyle=FlatStyle.Flat,
            BackColor=Color.White,AccessibleName="Section graph view",UseVisualStyleBackColor=false};
        selector.FlatAppearance.BorderColor=Color.LightGray;
        var section=new Panel{Name=key+"Section",Visible=false,Left=8,Top=106,Width=520,Height=208};
        frame.Controls.AddRange([selector,section,new Panel{Left=40,Top=59,Width=58,Height=23,BackColor=Color.White}]);
        var xs=temps.Select((v,i)=>Cell(frame,key+"X"+i,v,0,-100,2500,98+58*i,59,58)).ToArray();
        axes.Add(xs);
        var cells=limits.Select((v,i)=>Cell(frame,key+"Value"+i,v,1,-100,1000,98+58*i,36,58)).ToArray();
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
            LabelAt(egtAxis,65+(w-g.MeasureString(egtAxis,section.Font).Width)/2,184);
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
                string tick=axis[j].Value.ToString("0");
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
        type.SelectedIndexChanged+=(_,_)=>{if(section.Visible)ShowSection(false);};
        ShadeCells(xs,true);ShadeCells(cells);
        EditRow(xs,true);EditRow(cells,false,xs);
            ((MatrixCanvas)cells[0].Parent!).Prepare(cells,xs);
        MatrixCanvas.AddBand(frame,xs).Visible=true;
        if(!legacy){
            frame.Controls.Remove(selector);selector.Dispose();
            AttachAxes(frame,key,()=>Snapshot(cells,xs,egtAxis,unit),new Rectangle(40,36,58,23),Arrange,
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
                if(ScaleChannel(egtAxis,8,xs.Select(c=>c.Value).ToArray()) is not {Length:8} line)return;
                line=line.Select(n=>Math.Round(n,0)).ToArray();
                if(!AxisMap.Ordered(line)||line.Any(n=>n< -100||n>2500)){MessageBox.Show(this,L("fi45"));return;}
                for(int i=0;i<8;i++)xs[i].Value=line[i];
            });
        }
        }
        Curve(true,[750,800,850,900,950,1000,1100,1200],[0,0,0,12,20,30,30,30]);
        Curve(false,[900,950,1000,1050,1100,1150,1200],[0,10,20,20,20,20,20]);
        foreach(var c in new[]{mode,type})c.SelectedIndexChanged+=(_,_)=>Arrange();

        scroll.Resize+=(_,_)=>Arrange();
        ready=true;Arrange();return page;
    }
}
