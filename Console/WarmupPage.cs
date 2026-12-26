using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel WarmupPage(bool prime=false)
    {
        string W(int i)=>L("wu"+i);
        var page=new Panel {Name=prime?"primePage":"warmupPage",Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(W(prime?12:0),0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("fi44"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,prime?"priming.json":"warmup.json");
        var data=new Dictionary<string,decimal>();
        var source=prime && file!=null && !File.Exists(file)?Path.ChangeExtension(preferenceFile,"warmup.json"):file;
        if(source!=null && File.Exists(source)){
            try{data=JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(source))??throw new InvalidDataException();}
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                status.Text=L("revError");scroll.Enabled=false;
            }
        }
        if(prime && source!=file)data=new(){{"wuTime2",data.GetValueOrDefault("wuTime2",3m)}};
        var axes=new List<NumericUpDown[]>();
        var maps=new List<NumericUpDown[]>();
        Action? menuChanged=null;
        void UpdateCells(bool save)
        {
            foreach(var map in maps){
                decimal min=map.Min(n=>n.Value),max=map.Max(n=>n.Value);
                foreach(var n in map)n.BackColor=TableShade(n.Value,min,max);
                if(map[0].Parent is MatrixCanvas canvas)canvas.RefreshShades();
            }
            if(!scroll.Enabled)return;
            if(axes.Any(a=>a.Zip(a.Skip(1)).Any(pair=>pair.First.Value>=pair.Second.Value))){
                if(save)menuChanged?.Invoke();
                status.Text=L("fi45");return;
            }
            status.Text=L("fi44");
            if(file==null || !save)return;
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(data));
                FrameworkApi.Move(tmp,file,true);
                menuChanged?.Invoke();
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
                if(menuChanged!=null)syncMaps[8].InvalidLocal=true;
                status.Text=L("revError");
            }
            finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        int y=4;
        Panel Group(int id,int height)
        {
            var box=new Panel {BackColor=PanelColor,Left=10,Top=y,Width=710,Height=height};
            y+=height+5;
            var label=Caption(W(id),10,0,500,18);
            label.AutoSize=true;label.Padding=new Padding(5,0,5,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);return box;
        }
        NumericUpDown Cell(Panel p,string key,int x,int top,decimal value,decimal lo,decimal hi,int digits=1)
        {
            decimal v=data.GetValueOrDefault(key,value);
            if(v<lo || v>hi || decimal.Round(v,digits)!=v){
                status.Text=L("revError");scroll.Enabled=false;v=value;
            }
            data[key]=v;
            var n=new MatrixNumber {Name=key,AccessibleName=key,Left=x,Top=top,Width=73,
                BorderStyle=BorderStyle.FixedSingle,Minimum=lo,Maximum=hi,DecimalPlaces=digits,
                Increment=digits==3?0.001m:digits==0?1:0.1m,Value=v,ForeColor=Color.Black};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;UpdateCells(true);};
            p.Controls.Add(n);return n;
        }
        void Help(Panel p,int x,int top){
            var h=Caption("?",x,top,20,22);h.ForeColor=Color.DeepSkyBlue;
            BindHelp(h,prime?HelpTopic.Priming:HelpTopic.Warmup);p.Controls.Add(h);
        }
        void Seconds(Panel p,int id,int top){
            p.Controls.Add(Caption(W(id),12,top,294,23));Help(p,306,top);
            Cell(p,"wuTime"+id,330,top,id==2?3:0,0,id==2?30:10,id==2?1:3).Width=112;
            p.Controls.Add(Caption("s",450,top,40,23));
        }
        void Map(Panel owner,int id,int[] x,int[]? temps,decimal[] values,decimal lo,decimal hi)
        {
            string key="wu"+id;
            var frame=new TableFrame{Name=key+"Frame"};
            frame.Attach(owner,Caption(W(id),12,0,180,18),20);
            Panel p=frame;
            if(temps!=null){
                p=new MatrixCanvas{Name="aseGrid",Top=17,Left=5,Width=530};
                frame.Controls.Add(p);
            }
            Help(p,9,temps==null?17:0);
            var unit=Caption(temps==null?"(%)":"Trim (+/- %)",88,temps==null?18:0,x.Length*73,22);
            unit.TextAlign=ContentAlignment.MiddleCenter;
            p.Controls.Add(unit);
            int rows=temps?.Length??1;
            var map=new NumericUpDown[values.Length];
            int origin=temps==null?41:22;
            if(temps!=null)p.Controls.Add(Caption("CLT (°C)",26,0,62,22));
            for(int j=0;j<rows;j++){
                int top=origin+24*(rows-1-j);
                for(int i=0;i<x.Length;i++){
                    int k=j*x.Length+i;
                    bool zero=!prime && id!=4 && i==x.Length-1;
                    var n=Cell(p,key+"v"+k,88+73*i,top,values[k],zero?0:lo,zero?0:hi);
                    n.ReadOnly=zero;map[k]=n;
                }
            }
            maps.Add(map);
            var low=map.Min(n=>n.Value);var high=map.Max(n=>n.Value);
            foreach(var n in map)n.BackColor=TableShade(n.Value,low,high);
            if(temps!=null)axes.Add(temps.Select((v,i)=>Cell(p,key+"y"+i,15,origin+24*(rows-1-i),v,-40,200,0)).ToArray());
            if(temps!=null)EditRow(axes[^1],true);
            int bottom=origin+24*rows;
            axes.Add(x.Select((v,i)=>Cell(p,key+"x"+i,88+73*i,bottom,v,temps==null?-40:0,temps==null?200:300,0)).ToArray());
            foreach(var field in axes[^1].Concat(temps==null?Array.Empty<NumericUpDown>():axes[^2])){
                field.TextAlign=HorizontalAlignment.Center;
                field.BackColor=Color.FromArgb(233,237,245);
            }
            var corner=new Panel{Name=key+"Corner",Left=15,Top=bottom,Width=73,Height=24,BackColor=Color.FromArgb(233,237,245)};
            p.Controls.Add(corner);
            void AlignCorner(){
                var first=(MatrixNumber)axes[^1][0];
                corner.Height=first.Band?.Height??first.Height;
            }
            EditRow(axes[^1],true);
            foreach(var row in map.Chunk(x.Length))EditRow(row,false,axes[^1]);
            var axis=Caption(temps==null?W(25):W(11)+" (s)",88,bottom+24,x.Length*73,22);
            axis.TextAlign=ContentAlignment.MiddleCenter;
            p.Controls.Add(axis);
            p.Height=axis.Bottom+6;
            if(temps==null){
                var temperatures=axes[^1];
                frame.Prepare(map,temperatures);
                MatrixCanvas.AddAxisBands(frame,temperatures,Array.Empty<NumericUpDown>());
                AlignCorner();
                AttachAxes(frame,key,()=>Snapshot(map,temperatures,axis.Text,"%"),new Rectangle(15,origin,73,24),
                    ()=>{},map.Concat(temperatures).Select(n=>n.ContextMenuStrip),axesSaved:()=>UpdateCells(true));
                return;
            }
            var graph=new SurfacePanel{Name="aseGraph",Visible=false,Tilt=1.15f,Angle=.19f};
            frame.Controls.Add(graph);
            // Storage starts at the lowest CLT. The editor expects the top row first.
            var display=map.Chunk(x.Length).Reverse().SelectMany(row=>row).ToArray();
            MatrixViews("ase",frame,p,graph,display,axes[^1],axes[^2],
                ()=>"%",()=>axis.Text,()=>W(25),()=>owner.Height=frame.Bottom+9,axesSaved:()=>UpdateCells(true));
            AlignCorner();
            foreach(var button in frame.Controls.OfType<Button>())
                button.Click+=(_,_)=>scroll.ScrollControlIntoView(owner);
        }
        if(prime){
            Seconds(Group(1,57),2,23);
            ComboBox Mode(Panel box,int id,int initial,params int[] options){
                box.Controls.Add(Caption(W(id),12,23,294,23));Help(box,306,23);
                string key="primeMode"+id;
                var c=new ComboBox {Name=key,Left=330,Top=23,Width=340,DropDownStyle=ComboBoxStyle.DropDownList};
                foreach(int option in options)c.Items.Add(W(option));
                decimal index=data.GetValueOrDefault(key,initial);
                if(index<0 || index>=options.Length || index!=decimal.Truncate(index)){
                    status.Text=L("revError");scroll.Enabled=false;index=initial;
                }
                c.SelectedIndex=(int)index;
                c.SelectedIndexChanged+=(_,_)=>{data[key]=c.SelectedIndex;UpdateCells(true);};
                box.Controls.Add(c);return c;
            }
            var pulse=Group(13,190);
            var mode=Mode(pulse,14,1,15,16,17);
            var curve=new TableFrame{Height=132};
            curve.Attach(pulse,Caption(W(18),12,0,180,18),50);
            Help(curve,10,17);
            foreach(var label in new[]{Caption(W(24),30,16,650,21),Caption(W(25),30,106,650,21)}){
                label.TextAlign=ContentAlignment.MiddleCenter;
                curve.Controls.Add(label);
            }
            PrimeGrid(curve,data,()=>UpdateCells(true));
            var manual=Group(19,120);
            var enable=Mode(manual,20,0,15,21);
            var extra=new Panel {Left=0,Top=49,Width=704,Height=65};
            manual.Controls.Add(extra);
            extra.Controls.Add(Caption(W(22),12,2,294,23));Help(extra,306,2);
            Cell(extra,"manualPump",330,2,0,0,10).Width=112;
            extra.Controls.Add(Caption("s",450,2,40,23));
            extra.Controls.Add(Caption(W(23),12,30,294,23));
            Cell(extra,"manualPulse",330,30,50,0,1000).Width=112;
            extra.Controls.Add(Caption(W(24),450,30,232,23));
            void LayoutPrime(){
                curve.Visible=mode.SelectedIndex!=0;
                pulse.Height=mode.SelectedIndex==0?57:curve.Bottom+8;
                manual.Top=pulse.Bottom+5;
                extra.Visible=enable.SelectedIndex!=0;
                manual.Height=enable.SelectedIndex==0?57:120;
            }
            curve.SizeChanged+=(_,_)=>LayoutPrime();
            mode.SelectedIndexChanged+=(_,_)=>LayoutPrime();
            enable.SelectedIndexChanged+=(_,_)=>LayoutPrime();
            LayoutPrime();
        }else{
        var start=Group(3,211);
        Map(start,4,[-30,-10,5,20,40,55,75,90],null,[320,283.3m,255.8m,228.3m,191.7m,164.2m,127.5m,100],-40,3200);
        Seconds(start,5,149);Seconds(start,6,177);
        Map(Group(7,150),8,[-30,-15,0,15,30,45,60,75],null,[54,44.4m,34.8m,25.2m,15.6m,6,0,0],-40,300);
        Map(Group(9,270),10,[0,5,10,20,40,60],[0,20,40,60,80,100],[
            60,45,30,0,0,0, 48,35.2m,22.5m,0,0,0, 36,25.5m,15,0,0,0,
            24,15.8m,7.5m,0,0,0, 12,6,5,0,0,0, 5,4,3,0,0,0],-50,400);
        }
        if(!prime){
            var boxes=scroll.Controls.OfType<Panel>().OrderBy(b=>b.Top).ToArray();
            foreach(var b in boxes.Take(2)){
                var table=b.Controls.OfType<TableFrame>().Single();
                int previous=table.Height;
                table.SizeChanged+=(_,_)=>{
                    int delta=table.Height-previous;previous=table.Height;
                    if(delta==0)return;
                    foreach(Control field in b.Controls)if(field!=table&&field.Top>table.Top)field.Top+=delta;
                    b.Height+=delta;
                    foreach(var next in boxes.SkipWhile(x=>x!=b).Skip(1))next.Top+=delta;
                };
            }
        }
        scroll.Resize+=(_,_)=>{foreach(Control box in scroll.Controls)box.Width=Math.Max(710,scroll.ClientSize.Width-28);};
        UpdateCells(false);
        if(!prime&&scroll.Enabled&&file!=null)
            menuChanged=BindSettingsSync(8,page,scroll,status,file,data);
        return page;
    }
}
