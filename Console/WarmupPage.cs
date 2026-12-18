using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel WarmupPage()
    {
        string W(int i)=>L("wu"+i);
        var page=new Panel {Name="warmupPage",Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(W(0),0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("fi44"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"warmup.json");
        var data=new Dictionary<string,decimal>();
        if(file!=null && File.Exists(file)){
            try{data=JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(file))??throw new InvalidDataException();}
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                status.Text=L("revError");scroll.Enabled=false;
            }
        }
        var axes=new List<NumericUpDown[]>();
        var maps=new List<NumericUpDown[]>();
        void UpdateCells(bool save)
        {
            foreach(var map in maps){
                decimal min=map.Min(n=>n.Value),max=map.Max(n=>n.Value);
                foreach(var n in map)n.BackColor=TableShade(n.Value,min,max);
            }
            if(!scroll.Enabled)return;
            if(axes.Any(a=>a.Zip(a.Skip(1)).Any(pair=>pair.First.Value>=pair.Second.Value))){
                status.Text=L("fi45");return;
            }
            status.Text=L("fi44");
            if(file==null || !save)return;
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(data));
                File.Move(tmp,file,true);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text=L("revError");}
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
            var n=new NumericUpDown {Name=key,AccessibleName=key,Left=x,Top=top,Width=74,
                BorderStyle=BorderStyle.FixedSingle,Minimum=lo,Maximum=hi,DecimalPlaces=digits,
                Increment=digits==3?0.001m:digits==0?1:0.1m,Value=v,ForeColor=Color.Black};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;UpdateCells(true);};
            p.Controls.Add(n);return n;
        }
        void Help(Panel p,int x,int top){
            var h=Caption("?",x,top,20,22);h.ForeColor=Color.DeepSkyBlue;
            BindHelp(h,HelpTopic.Warmup);p.Controls.Add(h);
        }
        void Seconds(Panel p,int id,int top){
            p.Controls.Add(Caption(W(id),12,top,294,23));Help(p,306,top);
            Cell(p,"wuTime"+id,330,top,id==2?3:0,0,id==2?30:10,id==2?1:3).Width=112;
            p.Controls.Add(Caption("s",450,top,40,23));
        }
        void Map(Panel p,int id,int[] x,int[]? temps,decimal[] values,decimal lo,decimal hi)
        {
            string key="wu"+id;
            Help(p,12,22);p.Controls.Add(Caption(W(id)+" (%)",36,22,630,22));
            int rows=temps?.Length??1;
            var map=new NumericUpDown[values.Length];
            if(temps!=null)p.Controls.Add(Caption("CLT (°C)",12,48,80,24));
            for(int j=0;j<rows;j++){
                int top=48+26*(rows-1-j);
                for(int i=0;i<x.Length;i++){
                    int k=j*x.Length+i;
                    bool zero=id!=4 && i==x.Length-1;
                    var n=Cell(p,key+"v"+k,96+75*i,top,values[k],zero?0:lo,zero?0:hi);
                    n.ReadOnly=zero;map[k]=n;
                }
            }
            maps.Add(map);
            if(temps!=null)axes.Add(temps.Select((v,i)=>Cell(p,key+"y"+i,12,48+26*(rows-1-i),v,-40,200,0)).ToArray());
            int bottom=48+26*rows;
            axes.Add(x.Select((v,i)=>Cell(p,key+"x"+i,96+75*i,bottom,v,temps==null?-40:0,temps==null?200:300,0)).ToArray());
            p.Controls.Add(Caption(temps==null?"CLT (°C)":W(11)+" (s)",96,bottom+24,500,22));
        }
        Seconds(Group(1,57),2,23);
        var start=Group(3,185);
        Map(start,4,[-30,-10,5,20,40,55,75,90],null,[320,283.3m,255.8m,228.3m,191.7m,164.2m,127.5m,100],-40,3200);
        Seconds(start,5,123);Seconds(start,6,151);
        Map(Group(7,126),8,[-30,-15,0,15,30,45,60,75],null,[54,44.4m,34.8m,25.2m,15.6m,6,0,0],-40,300);
        Map(Group(9,256),10,[0,5,10,20,40,60],[0,20,40,60,80,100],[
            60,45,30,0,0,0, 48,35.2m,22.5m,0,0,0, 36,25.5m,15,0,0,0,
            24,15.8m,7.5m,0,0,0, 12,6,5,0,0,0, 5,4,3,0,0,0],-50,400);
        scroll.Resize+=(_,_)=>{foreach(Control box in scroll.Controls)box.Width=Math.Max(710,scroll.ClientSize.Width-28);};
        UpdateCells(false);return page;
    }
}
