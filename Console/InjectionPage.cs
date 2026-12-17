using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel InjectionPage()
    {
        string F(int id)=>L("fi"+id);
        var page=new Panel {Name="injectionPage",Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(F(0),0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(F(44),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"injection.json");
        var data=new Dictionary<string,decimal>();
        if(file!=null && File.Exists(file)) {
            try {
                data=JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(file))??throw new InvalidDataException();
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException) {
                status.Text=L("revError"); scroll.Enabled=false;
            }
        }
        var groups=new List<(Panel box,List<(Control[] fields,Func<bool> show)> rows)>();
        var axes=new List<string>();
        var units=new List<Action>();
        bool syncing=false;
        void Arrange()
        {
            scroll.SuspendLayout();
            int y=scroll.AutoScrollPosition.Y;
            foreach(var (box,rows) in groups) {
                int top=23;
                foreach(var (fields,show) in rows) {
                    bool visible=show();
                    foreach(var c in fields){c.Visible=visible;if(visible)c.Top=top;}
                    if(visible) top+=27;
                }
                box.SetBounds(10+scroll.AutoScrollPosition.X,y,Math.Max(680,scroll.ClientSize.Width-28),top+6);
                y+=box.Height+4;
            }
            scroll.ResumeLayout();
        }
        void Save()
        {
            if(file==null || !scroll.Enabled) return;
            if(axes.Any(key=>Enumerable.Range(1,4).Any(i=>data[key+i]<=data[key+(i-1)]))){
                status.Text=F(45);return;
            }
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(data));
                File.Move(tmp,file,true);status.Text=F(44);
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){status.Text=L("revError");}
            finally {try {File.Delete(tmp);} catch(IOException){} catch(UnauthorizedAccessException){}}
        }
        void Group(int id)
        {
            var box=new Panel {BackColor=PanelColor};
            var label=Caption(F(id),10,0,500,18);
            label.AutoSize=true; label.Padding=new Padding(5,0,5,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);groups.Add((box,new()));
        }
        void Add(Control[] fields,Func<bool>? show=null){
            groups[^1].box.Controls.AddRange(fields);
            groups[^1].rows.Add((fields,show??(()=>true)));
        }
        void Row(int id,Control field,string suffix="",Func<bool>? show=null)
        {
            int x=language.Attribute("id")!.Value=="en"?182:225;
            field.Left=x; field.AccessibleName=F(id);
            var help=Caption("?",x-18,0,16,22);
            help.ForeColor=Color.DeepSkyBlue; help.Cursor=Cursors.Help;
            help.Click+=(_,_)=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://www.maxxecu.com/webhelp/settings-fuel-fuel_inj_general.html"){UseShellExecute=true});
            var label=Caption(suffix,x+field.Width+6,0,Math.Max(30,670-x-field.Width),22);
            if(id==30) units.Add(()=>label.Text=prefs["pressureUnit"]);
            Add([Caption(F(id),12,0,x-32,22),help,field,label],show);
        }
        decimal Read(string key,decimal value,decimal min,decimal max,int digits){
            decimal v=data.GetValueOrDefault(key,value);
            if(v<min || v>max || Math.Round(v,digits)!=v){
                scroll.Enabled=false;status.Text=L("revError");v=value;
            }
            return data[key]=v;
        }
        ComboBox Pick(int id,string[] options,int width=162,bool locked=false){
            var p=Selector();p.Width=width;p.Name="inj"+id;p.Enabled=!locked;
            p.Items.AddRange(options);
            p.SelectedIndex=locked?0:(int)Read(p.Name,0,0,options.Length-1,0);
            if(!locked) p.SelectedIndexChanged+=(_,_)=>{
                if(p.SelectedIndex<0)return;
                data[p.Name]=p.SelectedIndex;Arrange();Save();
            };
            Row(id,p,id==16?F(17):"");
            return p;
        }
        NumericUpDown Number(string key,decimal value,int digits,decimal min=0,decimal max=50000,bool pressure=false)
        {
            var n=new NumericUpDown {Name=key,Width=108,BorderStyle=BorderStyle.FixedSingle};
            Read(key,value,min,max,pressure?5:digits);
            void Sync(){
                decimal scale=pressure?prefs.PressureFactor:1;
                n.Minimum=min*scale;n.Maximum=max*scale;
                n.DecimalPlaces=scale<1?3:digits;
                n.Increment=n.DecimalPlaces==0?1:0.1m;
                n.Value=data[key]*scale;
            }
            Sync();if(pressure)units.Add(Sync);
            n.ValueChanged+=(_,_)=>{
                if(syncing)return;
                data[key]=pressure?Math.Clamp(Math.Round(n.Value/prefs.PressureFactor,5),min,max):n.Value;
                Save();
            };
            return n;
        }
        void Line(string key,string name,decimal[] values,int digits,Func<bool>? show=null,bool axis=false,decimal min=0,bool pressure=false)
        {
            if(axis)axes.Add(key);
            var caption=Caption(pressure?prefs["pressureUnit"]:name,12,0,207,22);
            if(pressure)units.Add(()=>caption.Text=prefs["pressureUnit"]);
            var fields=new List<Control>{caption};
            for(int i=0;i<5;i++){
                var n=Number(key+i,values[i],digits,min,pressure?5000:50000,pressure);
                n.Left=225+89*i;n.Width=88;n.AccessibleName=name+" "+(i+1);
                fields.Add(n);
            }
            Add(fields.ToArray(),show);
        }
        string[] toggle=[L("oil2"),L("oil3")];
        Group(1);
        Pick(2,["VE","DUAL VE"]);
        Pick(3,[F(46)+" 720",F(47)+" 720",F(47)+" 360",F(47)+" 180",F(48)+" 360 (4T)",
            F(48)+" 360 (2T / Wankel)",F(48)+" 720",F(48)+" 720 "+F(49)],320);
        Pick(4,toggle);Pick(5,toggle);Pick(6,toggle);
        Group(7);
        var type=Pick(8,[F(9)+" (14.7)","E100 (9.0)","E85 (9.7)","E75 (10.2)",F(10)+" (6.4)","Flex fuel",F(11)],225);
        foreach(int rpm in new[]{18000,0}){
            var fields=new List<Control>{Caption("RPM "+rpm,12,0,200,22)};
            for(int i=0;i<2;i++){
                var n=Number("afr"+rpm+"_"+i,14.7m,2,0.01m,100);
                n.Left=225+i*110;fields.Add(n);
            }
            Add(fields.ToArray(),()=>type.SelectedIndex==6);
        }
        Add([Caption("DIN 1 Active       0                         1",130,0,350,22)],()=>type.SelectedIndex==6);
        Pick(12,toggle);
        Group(13);
        Pick(14,[F(15)],220,true);
        Pick(16,[toggle[0]],136,true);
        Row(18,Number("inj18",1,0,1,16));Row(19,Number("inj19",1,0,1,16));
        Group(20);
        var flow=Pick(21,[F(22),F(23),F(24)],385);
        Row(25,Number("inj25",0,2),"cc/min @ 3 bar",()=>flow.SelectedIndex==0);
        Line("flowP","kPa",[100,200,300,400,500],1,()=>flow.SelectedIndex!=0,true,0,true);
        Line("flowV","cc/min",new decimal[5],2,()=>flow.SelectedIndex==1);
        Line("flowT","cc/min",new decimal[5],2,()=>flow.SelectedIndex==2);
        var tracking=Pick(26,[F(27),F(28),F(29)+" 1",F(29)+" 2"],335);
        Row(30,Number("inj30",0,1,0,5000,true),prefs["pressureUnit"],()=>tracking.SelectedIndex<2);
        Group(31);
        var method=Pick(32,[F(33),F(34)],310);
        Line("deadV",F(50)+" (V)",[8,10,12,14,16],1,null,true);
        Line("deadMs",F(35)+" (ms)",new decimal[5],3,()=>method.SelectedIndex==0);
        for(int j=1;j<=5;j++){
            int kpa=j*100;
            string PressureLabel()=>(kpa*prefs.PressureFactor).ToString("0.###")+" "+prefs["pressureUnit"]+" (ms)";
            Line("deadP"+j+"_",PressureLabel(),new decimal[5],3,()=>method.SelectedIndex==1);
            var label=groups[^1].rows[^1].fields[0];
            units.Add(()=>label.Text=PressureLabel());
        }
        Group(36);
        Line("pulseX","ms",[0,1,2,3,4],3,null,true);
        Line("pulseY",F(36)+" (ms)",new decimal[5],3,null,false,-100);
        Group(37);
        Line("minV",F(50)+" (V)",[8,10,12,14,16],1,null,true);
        Line("minMs","ms",new decimal[5],3);
        Group(38);
        Pick(39,["° BTDC","° ATDC"]);Pick(40,[F(41),F(42)]);
        Group(43);
        Line("angleR","RPM",[1000,2000,4000,6000,8000],0,null,true);
        Line("angleY","°",new decimal[5],1,null,false,-720);
        PreferencesChanged+=()=>{syncing=true;try{foreach(var sync in units)sync();}finally{syncing=false;}};
        scroll.Resize+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{if(page.Visible)Arrange();};
        Arrange();return page;
    }
}
