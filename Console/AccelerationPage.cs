using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel AccelerationPage()
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Enriquecimento de aceleração","de"=>"Beschleunigungsanreicherung","fr"=>"Enrichissement à l’accélération",_=>"Acceleration Enrichment"};
        var page=new Panel {Name="accPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("fi44"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"acceleration.json");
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
                File.Move(tmp,file,true);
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
            BindHelp(link,HelpTopic.Acceleration);owner.Controls.Add(link);
        }
        Label Center(Panel owner,string text,int x,int y,int width){
            var label=Caption(text,x,y,width,20);label.TextAlign=ContentAlignment.MiddleCenter;
            owner.Controls.Add(label);return label;
        }
        var settings=Group("Fuel acceleration enrichment");
        var table=Group("Fuel acceleration enrichment table");
        var corrections=Group("Fuel acceleration enrichment correction");
        var rows=new List<(Panel panel,int mode)>();
        Panel Row(string text,string unit="",int when=-1){
            var row=new Panel{Left=10,Width=678,Height=25};
            row.Controls.Add(Caption(text,0,0,202,23));Help(row,206,0);
            if(unit.Length>0)row.Controls.Add(Caption(unit,335,0,338,23));
            rows.Add((row,when));settings.Controls.Add(row);return row;
        }
        decimal Read(string key,decimal initial,decimal min,decimal max){
            decimal n=data.GetValueOrDefault(key,initial);
            if(n<min||n>max){scroll.Enabled=false;status.Text=L("revError");return initial;}
            return data[key]=n;
        }
        ComboBox Pick(Panel row,string key,int initial,params string[] items){
            var c=new ComboBox{Name=key,Left=226,Width=266,DropDownStyle=ComboBoxStyle.DropDownList};
            c.Items.AddRange(items);c.SelectedIndex=(int)Read(key,initial,0,items.Length-1);
            c.SelectedIndexChanged+=(_,_)=>{data[key]=c.SelectedIndex;Save();};
            row.Controls.Add(c);return c;
        }
        NumericUpDown Cell(Panel owner,string key,decimal initial,int digits,int min,int max,int x=226,int y=0,int width=100){
            var n=new NumericUpDown{Name=key,Minimum=min,Maximum=max,DecimalPlaces=digits,
                Increment=digits==0?1:digits==1?.1m:.001m,Value=Read(key,initial,min,max),
                Left=x,Top=y,Width=width,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;Save();};
            owner.Controls.Add(n);return n;
        }
        var mode=Pick(Row("Enable acceleration enrichment",when:0),"accMode",2,"Disabled","Enabled (Time based)","Enabled (Event based, recommended)");
        Pick(Row("Acceleration source"),"accSource",0,"Mechanical TPS/E-Throttle Pedal","E-Throttle","E-Throttle Target","MAP");
        Cell(Row("Hold events","fuel injection events",2),"accEvents",2,0,0,1000);
        Cell(Row("Decay rate","% per fuel injection event",2),"accRate",50,1,0,100);
        Cell(Row("Hold time","seconds",1),"accHold",.100m,3,0,100);
        Cell(Row("Decay time","seconds",1),"accDecay",.100m,3,0,100);
        Cell(Row("Min TPS rate","%/sec (to trigger acc enrichment)"),"accMin",25,1,0,50000);
        var frame=new TableFrame();
        frame.Attach(table,Caption("Acceleration fuel table",12,0,200,18),22);
        var grid=new Panel{Name="accGrid",Left=7,Top=17,Width=488,Height=208};
        var graph=new SurfacePanel{Name="accGraph",Visible=false};
        frame.Controls.AddRange([grid,graph]);Help(grid,3,0);
        Center(grid,"% fuel added (of base fuel)",92,0,378);

        void PaintRate(object? sender,PaintEventArgs e){
            var state=e.Graphics.Save();
            e.Graphics.TranslateTransform(0,158);e.Graphics.RotateTransform(-90);
            e.Graphics.DrawString("TPS Rate (%/sec)",Font,Brushes.White,8,2);
            e.Graphics.Restore(state);
        }
        int[] rates=[20,100,300,800,1400,2000];
        decimal[] defaults=[
            80,65,50,35,20,5,
            61.8m,50.3m,38.7m,27.2m,15.6m,4.1m,
            43.6m,35.5m,27.4m,19.4m,11.3m,3.2m,
            40.5m,35.3m,18.1m,12.8m,7.6m,2.4m,
            34.4m,30.3m,14.3m,10.2m,6.2m,2.1m,
            32,28.4m,12.8m,9.2m,5.6m,2];
        // Earlier builds persisted all 36 cells even if only a mode changed.
        bool legacy=Enumerable.Range(0,30).Any(i=>data.GetValueOrDefault("accValue"+i,defaults[i])!=defaults[i])
            ||rates.Where((v,i)=>data.GetValueOrDefault("accTps"+i,v)!=v).Any();
        if(legacy)grid.Paint+=PaintRate;
        else{grid.Height=94;frame.Height=116;}
        Center(grid,"RPM (rpm)",92,legacy?184:69,378);
        var rpm=Enumerable.Range(0,6).Select(i=>Cell(grid,"accRpm"+i,1000*(i+1),0,0,50000,92+63*i,legacy?160:45,63)).ToArray();
        var rate=legacy?rates.Select((v,i)=>Cell(grid,"accTps"+i,v,1,0,50000,24,22+23*(5-i),68)).ToArray():Array.Empty<NumericUpDown>();
        foreach(var axis in new[]{rpm,rate}){
            if(axis.Length==0)continue;
            axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);
        }
        var cells=defaults.Skip(legacy?0:30).Select((v,i)=>Cell(grid,"accValue"+(legacy?i:i+30),v,1,0,1000,92+63*(i%6),22+23*(i/6),63)).ToArray();
        foreach(var row in cells.Chunk(6))EditRow(row,false,rpm);
        ShadeCells(cells);
        var first=new TableFrame{Height=128};
        first.Attach(corrections,Caption("Enrichment Correction",12,0,200,18),22);
        Help(first,9,16);Center(first,"Correction (+/- %)",40,14,400);
        var clt=Center(first,"Coolant temp",40,101,400);
        PrimeGrid(first,data,Save,clt,true);
        var second=new TableFrame{Height=102};
        second.Attach(corrections,Caption("Enrichment Correction 2",12,0,200,18),154);
        Help(second,9,16);Center(second,"Correction (+/- %)",40,15,160);
        var single=Cell(second,"accCorrection2",0,1,-100,1000,40,37,68);
        EditRow([single]);ShadeCells([single]);
        bool arranging=false;
        void Arrange(){
            if(arranging)return;
            arranging=true;
            try{
                int y=23;
                foreach(var (panel,when) in rows){
                    bool show=when==0||mode.SelectedIndex!=0&&(when==-1||mode.SelectedIndex==when);
                    panel.Visible=show;
                    if(show){panel.Top=y;y+=26;}
                }
                int left=scroll.AutoScrollPosition.X+10,top=scroll.AutoScrollPosition.Y+4,width=Math.Max(710,scroll.ClientSize.Width-28);
                settings.SetBounds(left,top,width,y+7);
                table.Visible=corrections.Visible=mode.SelectedIndex!=0;
                table.SetBounds(left,settings.Bottom+4,width,frame.Bottom+9);
                corrections.SetBounds(left,table.Bottom+4,width,second.Bottom+10);
            }finally{arranging=false;}
        }
        first.SizeChanged+=(_,_)=>{second.Top=first.Bottom+4;corrections.Height=second.Bottom+10;};
        AttachAxes(second,"accCorrection2",()=>Snapshot([single],[],"","%"),new Rectangle(8,37,32,23),
            Arrange,[single.ContextMenuStrip],scalar:true);
        if(!legacy){
            AttachAxes(frame,"acc",()=>Snapshot(cells,rpm,"RPM (rpm)","% fuel added (of base fuel)"),
                new Rectangle(31,39,68,23),Arrange,cells.Concat(rpm).Select(n=>n.ContextMenuStrip),accX:rpm);
        }else MatrixViews("acc",frame,grid,graph,cells,rpm,rate,()=>"%",()=>"RPM",()=>"TPS Rate (%/sec)",Arrange);
        foreach(var button in frame.Controls.OfType<Button>())
            button.Click+=(_,_)=>scroll.ScrollControlIntoView(table);
        mode.SelectedIndexChanged+=(_,_)=>Arrange();
        scroll.Resize+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
        Arrange();return page;
    }
}
