using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal static Dictionary<string,double> ReadLive(Func<string,byte[]> read){
        byte[] Get(string cmd){
            var packet=read(cmd);
            if(packet.Length!=38||BinaryPrimitives.ReadUInt16BigEndian(packet)!=32||
               !packet.AsSpan(2,8).SequenceEqual(Encoding.ASCII.GetBytes(cmd))||
               Crc(packet.AsSpan(2,32))!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(34)))
                throw new InvalidDataException(cmd);
            return packet;
        }
        var values=new Dictionary<string,double>();
        uint U(byte[] b,int offset)=>BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(offset+2));
        var crank=Get("TNRPM001");
        if((crank[10]&1)!=0){
            values["Lost sync count"]=U(crank,20);
            if((crank[10]&2)!=0&&crank[11]==0)values["RPM"]=U(crank,12);
        }
        var first=Get("TNCAL000");
        uint valid=U(first,12);
        for(int p=0;p<5;p++){
            var page=p==0?first:Get("TNCAL00"+p);
            if(U(page,8)!=U(first,8)||U(page,12)!=valid)throw new InvalidDataException();
            for(int j=0;j<4;j++){
                int k=p*4+j;
                if(k>=19||(valid&(1u<<k))==0)continue;
                double n=unchecked((int)U(page,16+4*j));
                if(k<11)values[$"AV{k+1} (V)"]=n/1000;
                else if(k<15)values[$"AT{k-10} (Ω)"]=n;
                else if(k==15)values["Battery voltage (V)"]=n/1000;
                else if(k==18)values["Baro pressure (kPa)"]=n/1000;
                else values[$"KN{k-15} (V)"]=n/1000;
            }
        }
        return values;
    }
    internal Dictionary<string,double>? LiveSample(Identity expected){
        if(!System.Threading.Monitor.TryEnter(gate))return null;
        try{
            if(paused||port==null||!port.IsOpen)return null;
            var connection=port;
            if(Decode(Query(connection,"TUNUINO?"u8,38,250))!=expected)return null;
            return ReadLive(cmd=>Query(connection,Encoding.ASCII.GetBytes(cmd),38,250));
        }finally{System.Threading.Monitor.Exit(gate);}
    }
}

internal sealed partial class StartWindow
{
    private sealed class LiveSurface:Panel {
        internal LiveSurface(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(21,21,24);}
    }
    private sealed class LivePrefs {
        public string[] Favorites{get;set;}=[];
        public string[] Channels{get;set;}=["RPM","Battery voltage (V)","Baro pressure (kPa)"];
        public Dictionary<string,string[]> Tabs{get;set;}=new();
        public Dictionary<string,string[]> Presets{get;set;}=new();
        public Dictionary<string,int> Colors{get;set;}=new();
        public int Height{get;set;}
        public int MeterHeight{get;set;}=69;
    }
    private sealed record LivePoint(double Seconds,Dictionary<string,double> Data);
    private void InstallLivePanel(TreeView tree,Control heading,Control outline){
        var dock=new LiveSurface{Name="liveDock",Dock=DockStyle.Bottom};
        var top=new LiveSurface{Dock=DockStyle.Top,Height=27};
        var bottom=new LiveSurface{Dock=DockStyle.Bottom,Height=69};
        var body=new LiveSurface{Dock=DockStyle.Fill,Name="liveBody",BackColor=Color.FromArgb(36,36,39)};
        var bar=new HScrollBar{Dock=DockStyle.Bottom,Height=14,SmallChange=60};
        var grip=new LiveSurface{Dock=DockStyle.Top,Height=4,BackColor=Color.FromArgb(60,60,65)};
        dock.Controls.AddRange([body,bar,top,bottom,grip]);
        Controls.Add(dock);
        var path=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"live.json");
        var prefs=new LivePrefs();
        if(path!=null&&File.Exists(path)){
            try{
                var read=JsonSerializer.Deserialize<LivePrefs>(File.ReadAllText(path));
                if(read?.Favorites!=null&&read.Channels!=null&&read.Tabs!=null&&read.Presets!=null&&read.Colors!=null&&
                   read.Tabs.Values.Concat(read.Presets.Values).All(x=>x!=null&&x.Length>0&&x.All(v=>v!=null)))prefs=read;
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){}
        }
        void SaveLive(){
            if(path==null)return;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                File.WriteAllText(path+".tmp",JsonSerializer.Serialize(prefs));
                FrameworkApi.Move(path+".tmp",path,true);
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){MessageBox.Show(this,ex.Message);}
        }
        var groups=ChannelGroups.GroupBy(x=>x.Value).ToDictionary(g=>g.Key,g=>g.Select(v=>v.Key).ToArray());
        groups["Proteus F4"]=Enumerable.Range(1,11).Select(i=>$"AV{i} (V)").Concat(Enumerable.Range(1,4).Select(i=>$"AT{i} (Ω)")).Concat(new[]{"KN1 (V)","KN2 (V)"}).ToArray();
        string[] all=groups.Values.SelectMany(x=>x).Distinct().ToArray();
        var defaults=new Dictionary<string,string[]>{
            ["General Tuning"]=["RPM","MAP (kPa)","Throttle position (%)","Lambda","Coolant temp (°C)","Total fuel trim (%)","Fuel pulse primary (ms)","Fuel duty primary (%)","Ignition angle (BTDC)","Battery voltage (V)","Lost sync count"],
            ["Idle"]=["RPM","Idle Target RPM","Idle ctrl duty Air (%)","Idle ctrl duty Ign (%)","Coolant temp (°C)","Ignition angle (BTDC)","Battery voltage (V)"],
            ["Boost"]=["RPM","MAP (kPa)","Boost Target MAP (kPa)","Boost solenoid duty (%)","Boost Pressure Error (kPa)","Throttle position (%)","Lambda"],
            ["VVT"]=["RPM","Intake cam 1 position (°)","Exhaust cam 1 position (°)","Intake cam 1 ctrl duty (%)","Exhaust cam 1 ctrl duty (%)"],
            ["E-Throttle"]=["RPM","Main pedal position (%)","Backup pedal position (%)","Target throttle position 1 (%)","Main throttle 1 position (%)","Backup throttle 1 position (%)"],
            ["8HP"]=["RPM","Gear","Dodge 8HP Target Gear","Dodge 8HP Engine Torque (Nm)","Dodge 8HP Last Shift Time (ms)","Vehicle speed (km/h)"],
            ["DCT"]=["RPM","DCT gear","DCT Commanded Gear","DCT Shift Status","DCT Engine Torque (Nm)","Vehicle speed (km/h)"],
            ["Graph 1"]=["RPM","Battery voltage (V)","Baro pressure (kPa)"]
        };
        var tabs=defaults.Keys.ToArray();
        string active=tabs[0];
        string[] Strip()=>prefs.Tabs.TryGetValue(active,out var custom)?custom:defaults[active];
        int mode=1,zoom=1,plots=3;
        bool pausedLog=false,light=true;
        var open=new HashSet<string>();
        var live=new Dictionary<string,double>();
        var history=new Queue<LivePoint>();
        var clock=Stopwatch.StartNew();
        var search=new TextBox{Name="liveSearch",Left=5,Top=3,Width=148,BackColor=Color.Gainsboro,ForeColor=Color.Black,BorderStyle=BorderStyle.FixedSingle};
        var prompt=new Label{Text="search value",Left=8,Top=5,Width=136,Height=16,ForeColor=Color.Gray,BackColor=search.BackColor};
        prompt.Click+=(_,_)=>search.Focus();
        body.Controls.AddRange([prompt,search]);
        search.GotFocus+=(_,_)=>prompt.Visible=false;
        search.LostFocus+=(_,_)=>prompt.Visible=search.TextLength==0&&mode==1;
        var bold=new Font(Font,FontStyle.Bold);
        var meter=new Font(Font.FontFamily,12,FontStyle.Bold);
        var tip=new ToolTip();
        var menu=new ContextMenuStrip();
        var hits=new List<(Rectangle Box,string Key,bool Group)>();
        var tabHits=new List<(Rectangle Box,string Key)>();
        var meterHits=new List<(Rectangle Box,string Key)>();
        var items=new List<(string Key,bool Group)>();
        var mainTabs=new[]{"Logger","Real Time","Shortcuts"};
        int[] lefts=[0,68,146,224];
        string Unit(string k)=>k=="RPM"?"rpm":k.EndsWith(")")&&k.Contains("(")?k.Substring(k.LastIndexOf('(')+1).TrimEnd(')'):"";
        string Title(string k)=>k.EndsWith(")")&&k.Contains(" (")?k.Substring(0,k.LastIndexOf(" (",StringComparison.Ordinal)):k;
        string Value(string key,Dictionary<string,double> data){
            if(!data.TryGetValue(key,out var v))return "—";
            string u=Unit(key);
            return v.ToString(u=="V"?"0.000":u=="kPa"?"0.0":"0.##")+(u==""?"":" "+u);
        }
        void Draw(Graphics g,string value,Rectangle bounds,Color color,Font font,bool center=false){
            TextRenderer.DrawText(g,value,font,bounds,color,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        void Border(Graphics g,Rectangle bounds){
            if(bounds.Width>1&&bounds.Height>1)g.DrawRectangle(Pens.Firebrick,bounds.X,bounds.Y,bounds.Width-1,bounds.Height-1);
        }
        int col=160;
        int Reserved()=>mode==1?2:0;
        int Lines()=>Math.Max(1,(body.Height-5)/17);
        void Reflow(){
            col=mode==1&&open.Count==0&&search.TextLength==0?174:250;
            int availableRows=Math.Max(1,(dock.Height-grip.Height-top.Height-bottom.Height-5)/17);
            int width=mode==0?0:((items.Count+Reserved()+availableRows-1)/availableRows)*col+6;
            if(width>body.Width){
                int rows=Math.Max(1,(dock.Height-grip.Height-top.Height-bottom.Height-bar.Height-5)/17);
                width=((items.Count+Reserved()+rows-1)/rows)*col+6;
            }
            bar.LargeChange=Math.Max(1,body.Width);
            bar.Maximum=Math.Max(0,width-1);
            bar.Value=Math.Min(bar.Value,Math.Max(0,width-body.Width));
            bar.Enabled=width>body.Width;
            bar.Visible=width>body.Width;
            body.Invalidate();
        }
        string[] startupGroups=["Accelerometer","Analog Inputs (raw voltage)","Auto Transmission Control","Boost control","Cruise Control","Digital Input States","ECU Diagnostics","Engine Control","Engine Monitoring","E-Throttle","E-Throttle Voltages","Fuel","Fuel consumption","Idle control","Ignition","Ignition correction","Internal output states","Knock sensing","Logging","Math channels","Misc","Nitrous","O2 Diagnostics","Output states","Power Management","Speed/Gear","Switch Decoder","System States","Timers/Counters","Traction Control","Trigger","Trigger Debug","Trigger/Pulse inputs","User PID","User PWM Channels","User Scripts","User Tables","VVT","VVT PID","Proteus F4"];
        var regular= startupGroups.Where(groups.ContainsKey).Select(k=>new KeyValuePair<string,string[]>(k,groups[k])).ToArray();
        string[][] help=[
            ["Tuning","F5   Fuel table","F6   Lambda table","F7   Ignition table"],
            ["Diagnostics","F9   Trigger logger","F10   Trigger oscilloscope","F11   Trigger/Home inputs"],
            ["Logger","Space   Pause / resume","Up   Zoom in","Down   Zoom out"]
        ];
        void Populate(){
            items.Clear();
            if(mode==1){
                string filter=search.Text.Trim();
                foreach(var group in filter.Length==0?regular:groups.AsEnumerable()){
                    var data=filter.Length==0?group.Value:group.Value.Where(k=>(group.Key+" "+k).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                    if(data.Length==0)continue;
                    items.Add((group.Key,true));
                    if(filter.Length!=0||open.Contains(group.Key))foreach(var v in data)items.Add((v,false));
                }
            }
            Reflow();
        }
        void SelectMode(int m){
            mode=m;search.Visible=m==1;prompt.Visible=m==1&&search.TextLength==0&&!search.Focused;
            bar.Value=0;top.Invalidate();Populate();
        }
        search.TextChanged+=(_,_)=>{bar.Value=0;Populate();};
        bar.ValueChanged+=(_,_)=>{search.Left=5-bar.Value;prompt.Left=8-bar.Value;body.Invalidate();};
        body.Resize+=(_,_)=>Reflow();
        void ResizeDock(){
            int limit=Math.Max(160,ClientSize.Height-220);
            bottom.Height=Math.Min(Math.Max(69,prefs.MeterHeight),limit-90);
            int h=prefs.Height>0?prefs.Height:grip.Height+top.Height+69+6+8*17;
            dock.Height=Math.Max(bottom.Height+90,Math.Min(h+bottom.Height-69,limit));
        }
        Resize+=(_,_)=>ResizeDock();
        LiveSurface HandleFor(Control host,bool lower){
            var handle=new LiveSurface{Left=228,Top=1,Width=65,Height=19,Cursor=Cursors.SizeNS,BackColor=host.BackColor};
            handle.Paint+=(_,e)=>e.Graphics.FillRectangle(Brushes.Gainsboro,4,7,57,6);
            host.Controls.Add(handle);
            int start=0,original=0;
            bool dragging=false;
            handle.MouseDown+=(_,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                start=Cursor.Position.Y;original=lower?bottom.Height:dock.Height-bottom.Height+69;
                dragging=true;handle.Capture=true;
            };
            handle.MouseMove+=(_,_)=>{
                if(!dragging||!handle.Capture)return;
                int size=original+start-Cursor.Position.Y;
                if(lower)prefs.MeterHeight=Math.Max(69,Math.Min(size,ClientSize.Height-310));
                else prefs.Height=Math.Max(159,Math.Min(size,ClientSize.Height-220-bottom.Height+69));
                ResizeDock();
            };
            handle.MouseCaptureChanged+=(_,_)=>{if(dragging&&!handle.Capture){dragging=false;SaveLive();}};
            handle.MouseUp+=(_,_)=>handle.Capture=false;
            handle.DoubleClick+=(_,_)=>{if(lower)prefs.MeterHeight=69;else prefs.Height=0;ResizeDock();SaveLive();};
            return handle;
        }
        var topHandle=HandleFor(top,false);
        var meterHandle=HandleFor(bottom,true);
        var palette=new[]{Color.DeepSkyBlue,Color.Gold,Color.LimeGreen,Color.OrangeRed,Color.MediumPurple,Color.Turquoise};
        Color Series(string key,int index)=>prefs.Colors.TryGetValue(key,out var color)?Color.FromArgb(color):palette[index%palette.Length];
        StreamWriter? recording=null;
        int cursorX=-1;

        void Graph(Graphics g,Rectangle bounds,string[] channels,bool small){
            if(bounds.Width<20||bounds.Height<16)return;
            var samples=history.ToArray();
            int span=Math.Max(2,(small?200:1200)/zoom);
            var points=samples.Skip(Math.Max(0,samples.Length-span)).ToArray();

            var fore=light?Color.Black:Color.WhiteSmoke;
            int areas=small?1:Math.Min(plots,Math.Max(1,bounds.Height/38));
            for(int i=0;i<areas;i++){
                int y=bounds.Y+i*bounds.Height/areas,h=bounds.Height/areas;
                g.FillRectangle(light?Brushes.WhiteSmoke:Brushes.Black,bounds.X,y,bounds.Width,h);
                for(int line=1;line<10;line++)g.DrawLine(light?Pens.Gainsboro:Pens.DarkSlateGray,bounds.X+line*bounds.Width/10,y,bounds.X+line*bounds.Width/10,y+h);
                g.DrawLine(Pens.DimGray,bounds.Left,y+h/2,bounds.Right,y+h/2);
            }
            int position=!small&&cursorX>=0&&points.Length>0?Math.Min(points.Length-1,Math.Max(0,(cursorX-bounds.Left)*(points.Length-1)/Math.Max(1,bounds.Width-1))):points.Length-1;
            if(!small&&points.Length==0){
                for(int a=0;a<areas;a++){
                    int y=bounds.Top+a*bounds.Height/areas,h=bounds.Height/areas;
                    var r=new Rectangle(3,y+1,104,h-2);
                    g.FillRectangle(Brushes.Gainsboro,r);
                    Draw(g,"More values...",r,Color.Black,Font,true);
                    Draw(g,"No data",new Rectangle(110,y,Math.Max(1,bounds.Width-220),h),Color.Gray,Font,true);
                    g.DrawLine(Pens.DimGray,0,y,bounds.Width,y);
                }
                return;
            }
            int[] legends=new int[areas];
            for(int i=0;i<channels.Length;i++){
                string key=channels[i];int area=i%areas,y=bounds.Top+area*bounds.Height/areas,h=bounds.Height/areas;
                double min=double.MaxValue,max=double.MinValue;
                foreach(var p in points)if(p.Data.TryGetValue(key,out double v)){min=Math.Min(min,v);max=Math.Max(max,v);}
                if(min==max){min-=1;max+=1;}
                using var pen=new Pen(Series(key,i),1.5f);
                Point? last=null;
                for(int j=0;j<points.Length;j++){
                    if(!points[j].Data.TryGetValue(key,out double v)){last=null;continue;}
                    var point=new Point(bounds.Left+(int)((bounds.Width-1)*(points[j].Seconds-points[0].Seconds)/Math.Max(.001,points[points.Length-1].Seconds-points[0].Seconds)),y+h-4-(int)((h-8)*(v-min)/(max-min)));
                    if(last.HasValue&&points[j].Seconds-points[j-1].Seconds<.6)g.DrawLine(pen,last.Value,point);
                    last=point;
                }
                string label=Title(key)+" "+(position>=0?Value(key,points[position].Data):"—");
                int width=Math.Min(198,TextRenderer.MeasureText(label,Font).Width+10);
                Draw(g,label,new Rectangle(bounds.X+6+legends[area],y+1,width,17),pen.Color,Font);
                legends[area]+=width;
            }
            if(!small&&position>=0&&cursorX>=0){
                g.DrawLine(Pens.Silver,cursorX,bounds.Top,cursorX,bounds.Bottom);
                Draw(g,points[position].Seconds.ToString("0.000")+" s",new Rectangle(Math.Max(3,Math.Min(bounds.Right-95,cursorX+5)),bounds.Bottom-19,94,18),fore,Font);
            }
        }
        top.Paint+=(_,e)=>{
            for(int i=0;i<3;i++){
                var r=new Rectangle(lefts[i]+1,1,lefts[i+1]-lefts[i]-2,24);
                e.Graphics.FillRectangle(mode==i?Brushes.Black:Brushes.DimGray,r);
                if(mode==i)Border(e.Graphics,r);
                Draw(e.Graphics,mainTabs[i],r,Color.WhiteSmoke,bold,true);
            }
            if(mode==0){
                Draw(e.Graphics,pausedLog?"▶  Resume":"Ⅱ  Pause",new Rectangle(300,1,86,24),Color.WhiteSmoke,Font);
                Draw(e.Graphics,recording==null?"●  Record":"■  Stop",new Rectangle(388,1,84,24),Color.OrangeRed,Font);
                Draw(e.Graphics,zoom+"×",new Rectangle(475,1,48,24),Color.Silver,Font);
            }
        };
        body.Paint+=(_,e)=>{
            var g=e.Graphics;hits.Clear();
            if(mode==2){
                for(int c=0;c<help.Length;c++)
                    for(int j=0;j<help[c].Length;j++)
                        Draw(g,help[c][j],new Rectangle(6+c*body.Width/3,4+17*j,body.Width/3-7,17),Color.WhiteSmoke,j==0?bold:Font);
            }else if(mode==0)Graph(g,body.ClientRectangle,prefs.Channels,false);
            else{
                int rows=Lines();
                for(int i=Math.Max(0,bar.Value/col*rows-Reserved());i<items.Count;i++){
                    int slot=i+Reserved();
                    int x=5+slot/rows*col-bar.Value,y=2+slot%rows*17;
                    if(x>=body.Width)break;
                    var (key,category)=items[i];
                    var rect=new Rectangle(x,y,col-3,17);
                    hits.Add((rect,key,category));
                    if(category)Draw(g,(open.Contains(key)||search.TextLength>0?"− ":"+ ")+key,rect,Color.Yellow,bold);
                    else if(mode==2)Draw(g,key,rect,Color.WhiteSmoke,Font);
                    else{
                        Draw(g,Title(key),new Rectangle(x+10,y,150,17),Color.Gainsboro,Font);
                        Draw(g,Value(key,live),new Rectangle(x+164,y,82,17),Color.White,Font);
                    }
                }
            }
            Border(g,body.ClientRectangle);
        };
        ProteusUsb.Identity? connected=null;
        bottom.Paint+=(_,e)=>{
            var g=e.Graphics;tabHits.Clear();meterHits.Clear();
            int x=1;
            foreach(string name in tabs){
                int width=Math.Min(TextRenderer.MeasureText(name,Font).Width+19,Math.Max(52,(bottom.Width-x)/Math.Max(1,tabs.Length-tabHits.Count)));
                var rect=new Rectangle(x,0,width,21);tabHits.Add((rect,name));x+=width;
                g.FillRectangle(name==active?Brushes.Black:Brushes.DimGray,rect);
                if(name==active)Border(g,rect);
                Draw(g,name,rect,Color.WhiteSmoke,Font,true);
            }
            meterHandle.Left=x+2;
            var keys=Strip();
            var box=new Rectangle(0,21,bottom.Width,bottom.Height-22);
            if(active=="Graph 1")Graph(g,box,keys,true);
            else for(int i=0;i<keys.Length;i++){
                int start=i*bottom.Width/keys.Length;
                var cell=new Rectangle(start,22,(i+1)*bottom.Width/keys.Length-start,bottom.Height-24);
                string key=keys[i];meterHits.Add((cell,key));
                if(i>0)g.DrawLine(Pens.DimGray,start,26,start,bottom.Height-6);
                Draw(g,Title(key),new Rectangle(start+3,23,cell.Width-5,17),Color.Gainsboro,Font,false);
                string value=Value(key,live);
                if(connected==null&&active=="General Tuning"&&key!="Lambda"&&value=="—")
                    value=key=="RPM"?"0 rpm":key=="Lost sync count"?"0":(Unit(key) switch {"V"=>"0.00","ms"=>"0.000",_=>"0.0"})+" "+Unit(key);
                Draw(g,value,new Rectangle(start+1,39,cell.Width-2,bottom.Height-44),Color.WhiteSmoke,
                    TextRenderer.MeasureText(value,meter).Width>cell.Width?bold:meter,true);
            }
            Border(g,box);
        };
        string[]? Choose(string[] current){
            using var dialog=new Form{Text="Select channels",StartPosition=FormStartPosition.CenterParent,Size=new Size(460,520),BackColor=PanelColor,ForeColor=Color.White};
            var filter=new TextBox{Dock=DockStyle.Top};
            var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BackColor=Canvas,ForeColor=Color.White,IntegralHeight=false};
            var ok=new Button{Text="OK",Dock=DockStyle.Bottom,Height=32,DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat};
            var chosen=current.ToList();
            bool rebuilding=false;
            void Fill(){
                rebuilding=true;list.BeginUpdate();list.Items.Clear();
                foreach(string k in current.Concat(all).Distinct())if(k.IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)>=0)list.Items.Add(k,chosen.Contains(k));
                list.EndUpdate();rebuilding=false;
            }
            list.ItemCheck+=(_,e)=>{if(rebuilding)return;string k=(string)list.Items[e.Index];chosen.Remove(k);if(e.NewValue==CheckState.Checked)chosen.Add(k);};
            filter.TextChanged+=(_,_)=>Fill();Fill();
            dialog.Controls.AddRange([list,filter,ok]);dialog.AcceptButton=ok;
            return dialog.ShowDialog(this)==DialogResult.OK&&chosen.Count>0?chosen.ToArray():null;
        }
        void PickStrip(){
            if(Choose(Strip()) is not string[] keys)return;
            prefs.Tabs[active]=keys;SaveLive();bottom.Invalidate();
        }
        void ClearMenu(){while(menu.Items.Count>0)menu.Items[0].Dispose();}
        void Item(string label,Action action,bool check=false){
            var it=new ToolStripMenuItem(label){Checked=check};it.Click+=(_,_)=>action();menu.Items.Add(it);
        }
        IEnumerable<TreeNode> Walk(TreeNodeCollection nodes){
            foreach(TreeNode n in nodes){yield return n;foreach(var child in Walk(n.Nodes))yield return child;}
        }
        var quick=new ListBox{Dock=DockStyle.Fill,BackColor=tree.BackColor,ForeColor=Color.WhiteSmoke,BorderStyle=BorderStyle.None,Visible=false,IntegralHeight=false};
        outline.Controls.Add(quick);
        var quickTab=new Label{Text="Shortcuts",Left=118,Top=1,Width=80,Height=24,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.WhiteSmoke,BackColor=Color.FromArgb(52,52,55)};
        heading.Controls.Add(quickTab);
        void RefreshQuick(){
            quick.Items.Clear();
            foreach(var k in prefs.Favorites)quick.Items.Add(k);
        }
        heading.Click+=(_,_)=>{quick.Hide();tree.BringToFront();};
        quickTab.Click+=(_,_)=>{RefreshQuick();quick.Show();quick.BringToFront();};
        quick.MouseDown+=(_,e)=>{
            int index=quick.IndexFromPoint(e.Location);
            if(index<0)return;
            string key=prefs.Favorites[index];
            if(e.Button==MouseButtons.Right){ShortcutMenu(quick,e.Location,key);return;}
            var node=Walk(tree.Nodes).FirstOrDefault(n=>n.FullPath==key);
            if(node!=null){quick.Hide();tree.BringToFront();tree.SelectedNode=node;node.EnsureVisible();tree.Focus();}
        };
        void Favorite(string key){
            prefs.Favorites=prefs.Favorites.Contains(key)?prefs.Favorites.Where(k=>k!=key).ToArray():prefs.Favorites.Append(key).ToArray();
            SaveLive();RefreshQuick();Populate();
        }
        void ShortcutMenu(Control control,Point p,string key){
            ClearMenu();Item(prefs.Favorites.Contains(key)?"Remove from shortcuts page":"Add to shortcuts page",()=>Favorite(key));menu.Show(control,p);
        }
        tree.NodeMouseClick+=(_,e)=>{if(e.Button==MouseButtons.Right&&e.Node.Nodes.Count==0)ShortcutMenu(tree,e.Location,e.Node.FullPath);};
        workspace.MouseUp+=(_,e)=>{if(e.Button==MouseButtons.Right&&tree.SelectedNode is TreeNode n)ShortcutMenu(workspace,e.Location,n.FullPath);};
        void Toggle(){pausedLog=!pausedLog;top.Invalidate();}
        void Zoom(int n){zoom=Math.Max(1,Math.Min(32,n));body.Invalidate();top.Invalidate();}
        string[] columns=all.Where(k=>k is "RPM" or "Battery voltage (V)" or "Baro pressure (kPa)" or "Lost sync count").Concat(groups["Proteus F4"]).Distinct().ToArray();
        string Csv(LivePoint point)=>point.Seconds.ToString("F3",CultureInfo.InvariantCulture)+","+string.Join(",",columns.Select(k=>point.Data.TryGetValue(k,out double n)?n.ToString(CultureInfo.InvariantCulture):""));
        StreamWriter? NewLog(){
            using var box=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",DefaultExt="csv",FileName="Tunuino-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv"};
            if(box.ShowDialog(this)!=DialogResult.OK)return null;
            var writer=new StreamWriter(box.FileName,false,Encoding.UTF8);
            writer.WriteLine("Time (s),"+string.Join(",",columns.Select(k=>"\""+k.Replace("\"","\"\"")+"\"")));
            return writer;
        }
        void Record(){
            try{
                if(recording!=null){var old=recording;recording=null;old.Dispose();}
                else recording=NewLog();
            }catch(Exception ex){MessageBox.Show(this,ex.Message);}
            top.Invalidate();
        }
        void Export(){
            try{using var writer=NewLog();if(writer!=null)foreach(var p in history)writer.WriteLine(Csv(p));}
            catch(Exception ex){MessageBox.Show(this,ex.Message);}
        }
        void ChartMenu(Point pt){
            ClearMenu();
            Item("Select channels",()=>{if(Choose(prefs.Channels) is string[] keys){prefs.Channels=keys;SaveLive();body.Invalidate();}});
            var setup=new ToolStripMenuItem("Channel setup");
            foreach(string k in prefs.Channels){
                var item=new ToolStripMenuItem(k);
                item.Click+=(_,_)=>{using var colors=new ColorDialog{Color=Series(k,Array.IndexOf(prefs.Channels,k))};
                    if(colors.ShowDialog(this)==DialogResult.OK){prefs.Colors[k]=colors.Color.ToArgb();SaveLive();body.Invalidate();bottom.Invalidate();}};
                setup.DropDownItems.Add(item);
            }
            menu.Items.Add(setup);
            var preset=new ToolStripMenuItem("Channel presets");
            foreach(string tab in tabs){
                var pick=new ToolStripMenuItem(tab);
                pick.Click+=(_,_)=>{prefs.Channels=prefs.Tabs.TryGetValue(tab,out var saved)?saved:defaults[tab];SaveLive();body.Invalidate();};
                preset.DropDownItems.Add(pick);
            }
            menu.Items.Add(preset);
            var scale=new ToolStripMenuItem("Zoom");
            foreach(int n in new[]{1,2,4,8,16,32}){
                var level=new ToolStripMenuItem(n+"×"){Checked=zoom==n};
                level.Click+=(_,_)=>Zoom(n);scale.DropDownItems.Add(level);
            }
            menu.Items.Add(scale);
            Item("White background",()=>{light=!light;body.Invalidate();bottom.Invalidate();},light);
            Item("Add plot area",()=>{plots=Math.Min(plots+1,8);body.Invalidate();});
            Item("Remove plot area",()=>{plots=Math.Max(1,plots-1);body.Invalidate();});
            Item("Save last log data",Export);
            Item(pausedLog?"Resume (Space)":"Pause (Space)",Toggle);
            Item(recording==null?"Record":"Stop recording",Record);
            menu.Show(body,pt);
        }
        top.MouseDown+=(_,e)=>{
            for(int i=0;i<3;i++)if(e.X>=lefts[i]&&e.X<lefts[i+1]){SelectMode(i);return;}
            if(mode==0&&e.X>=300&&e.X<386)Toggle();
            else if(mode==0&&e.X>=388&&e.X<473)Record();
        };
        bottom.MouseDown+=(_,e)=>{
            foreach(var hit in tabHits)if(hit.Box.Contains(e.Location)){
                active=hit.Key;bottom.Invalidate();break;
            }
            if(e.Button==MouseButtons.Right){
                ClearMenu();Item("Select channels",PickStrip);
                Item("Restore defaults",()=>{prefs.Tabs.Remove(active);SaveLive();bottom.Invalidate();});
                menu.Show(bottom,e.Location);
            }
        };
        bottom.DoubleClick+=(_,_)=>PickStrip();
        string lastTip="";
        void Hint(Control ctrl,string message){if(message!=lastTip){tip.SetToolTip(ctrl,message);lastTip=message;}}
        bottom.MouseMove+=(_,e)=>{
            var hit=meterHits.FirstOrDefault(x=>x.Box.Contains(e.Location));
            Hint(bottom,hit.Key==null?"":hit.Key+"  "+Value(hit.Key,live));
        };
        body.MouseMove+=(_,e)=>{
            if(mode==0){cursorX=e.X;body.Invalidate();return;}
            var hit=hits.FirstOrDefault(x=>x.Box.Contains(e.Location));
            Hint(body,hit.Key??"");
        };
        body.MouseLeave+=(_,_)=>{cursorX=-1;if(mode==0)body.Invalidate();};
        body.MouseWheel+=(_,e)=>{
            if(mode==0)Zoom(e.Delta>0?zoom*2:zoom/2);
            else bar.Value=Math.Max(0,Math.Min(bar.Maximum-bar.LargeChange+1,bar.Value-Math.Sign(e.Delta)*col));
        };
        body.MouseDown+=(_,e)=>{body.Focus();
            if(mode==0){
                if(e.Button==MouseButtons.Right)ChartMenu(e.Location);
                else if(history.Count==0&&e.X<108){
                    int count=Math.Min(plots,Math.Max(1,body.Height/38));
                    int row=Math.Min(count-1,e.Y*count/Math.Max(1,body.Height));
                    var chosen=prefs.Channels.Where((_,i)=>i%count==row).ToArray();
                    if(Choose(chosen) is string[] selected){
                        var lanes=Enumerable.Range(0,count).Select(n=>n==row?selected:prefs.Channels.Where((_,i)=>i%count==n).ToArray()).ToArray();
                        prefs.Channels=Enumerable.Range(0,lanes.Max(l=>l.Length)).SelectMany(i=>lanes.Where(l=>i<l.Length).Select(l=>l[i])).Distinct().ToArray();
                        SaveLive();body.Invalidate();
                    }
                }
                return;
            }
            var hit=hits.FirstOrDefault(x=>x.Box.Contains(e.Location));
            if(hit.Key==null)return;
            string key=hit.Key;
            if(hit.Group){
                if(search.TextLength>0){search.Clear();open.Add(key);}
                else if(!open.Add(key))open.Remove(key);
                Populate();return;
            }
            if(e.Button==MouseButtons.Right){
                ClearMenu();
                Item("Add to Logger",()=>{prefs.Channels=prefs.Channels.Append(key).Distinct().ToArray();SaveLive();SelectMode(0);});
                Item("Add to "+active,()=>{prefs.Tabs[active]=Strip().Append(key).Distinct().ToArray();SaveLive();bottom.Invalidate();});
                menu.Show(body,e.Location);
            }
        };
        KeyDown+=(_,e)=>{
            if(mode!=0||(e.KeyData!=Keys.Space&&e.KeyData!=Keys.Up&&e.KeyData!=Keys.Down))return;
            Control? focused=ActiveControl;
            while(focused is ContainerControl c&&c.ActiveControl!=null)focused=c.ActiveControl;
            if(focused is TextBoxBase or ComboBox or ButtonBase or UpDownBase)return;
            if(e.KeyData!=Keys.Space&&!body.ContainsFocus)return;
            e.SuppressKeyPress=true;
            if(e.KeyData==Keys.Space)Toggle();else Zoom(e.KeyData==Keys.Up?zoom*2:zoom/2);
        };
        var timer=new System.Windows.Forms.Timer{Interval=80};
        bool busy=false;
        long lastUpdate=0;

        void ResetLive(){
            live=new();history.Clear();lastUpdate=0;
            body.Invalidate();bottom.Invalidate();
        }
        LiveConnection=state=>{
            var board=state.Access is {Open:false}?null:state.Board;
            if(board!=null&&(!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,41)))board=null;
            if(connected==board)return;
            connected=board;
            if(recording!=null)Record();
            ResetLive();
            timer.Enabled=board!=null;
        };
        timer.Tick+=async (_,_)=>{
            if(lastUpdate!=0&&(Flashing||clock.ElapsedMilliseconds-lastUpdate>500)){
                live=new();lastUpdate=0;body.Invalidate();bottom.Invalidate();
            }
            if(busy||Flashing||connected==null||IsDisposed)return;
            var board=connected;
            busy=true;
            try{
                var sample=await Task.Run(()=>Usb.LiveSample(board));
                if(IsDisposed||board!=connected||sample==null||Flashing)return;
                live=sample;lastUpdate=clock.ElapsedMilliseconds;
                var point=new LivePoint(clock.Elapsed.TotalSeconds,sample);
                if(!pausedLog){
                    history.Enqueue(point);
                    if(history.Count>12000)history.Dequeue();
                }
                if(recording!=null){
                    try{recording.WriteLine(Csv(point));}
                    catch(IOException ex){Record();MessageBox.Show(this,ex.Message);}
                }
                if(mode!=2)body.Invalidate();
                bottom.Invalidate();
            }catch(Exception ex)when(ex is IOException or TimeoutException or InvalidOperationException or UnauthorizedAccessException or InvalidDataException or ArgumentException){
                if(!IsDisposed){live=new();body.Invalidate();bottom.Invalidate();}
            }finally{busy=false;}
        };
        dock.Disposed+=(_,_)=>{
            timer.Dispose();tip.Dispose();menu.Dispose();meter.Dispose();bold.Dispose();
            try{recording?.Dispose();}catch(IOException){}
        };
        ResizeDock();SelectMode(1);
        CheckLiveUi=()=>{
            if(mode!=1||active!="General Tuning"||!dock.Visible||!search.Visible||items.Any(i=>!i.Group)||defaults[active].Length!=11)
                throw new InvalidOperationException("Live panel startup");
            if(topHandle.Cursor!=Cursors.SizeNS||meterHandle.Cursor!=Cursors.SizeNS||plots!=3)
                throw new InvalidOperationException("Live panel handles");
            int initialHeight=dock.Height;
            if(ClientSize.Height>initialHeight+260){
                int previous=prefs.MeterHeight,oldBody=body.Height;
                prefs.MeterHeight=bottom.Height+20;ResizeDock();
                if(dock.Height!=initialHeight+20||body.Height!=oldBody)throw new InvalidOperationException("Meter resize");
                prefs.MeterHeight=previous;ResizeDock();
            }
            SelectMode(1);search.Text="Battery voltage";
            if(!items.Any(i=>i.Key=="Battery voltage (V)"))throw new InvalidDataException("Channel search");
            search.Clear();
            SelectMode(0);Toggle();if(!pausedLog)throw new InvalidOperationException("Pause");Toggle();
            SelectMode(2);
            foreach(string tab in tabs){
                active=tab;
                if(Strip().Any(k=>!all.Contains(k)))throw new InvalidDataException("Unknown live channel "+tab+" "+string.Join(",",Strip().Where(k=>!all.Contains(k))));
            }
            active=tabs[0];SelectMode(1);
            if(dock.Bottom!=ClientSize.Height||workspace.Bottom>dock.Top)throw new InvalidOperationException("Live dock layout");
        };
    }
    internal Action CheckLiveUi=()=>{};
    internal static void VerifyLive(){
        byte[] Sample(string command){
            byte[] data=new byte[32];Encoding.ASCII.GetBytes(command).CopyTo(data,0);
            void Put(int pos,uint v)=>BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(pos),v);
            if(command=="TNRPM001"){data[8]=3;Put(12,2145);Put(20,7);}
            else{
                Put(8,90);Put(12,(1u<<15)|(1u<<18));
                if(command=="TNCAL003")Put(28,13820);
                if(command=="TNCAL004")Put(24,100120);
            }
            return ProteusUsb.Frame(data);
        }
        var result=ProteusUsb.ReadLive(Sample);
        if(result.Count!=4||result["RPM"]!=2145||result["Lost sync count"]!=7||
           result["Battery voltage (V)"]!=13.82||result["Baro pressure (kPa)"]!=100.12)
            throw new InvalidDataException("Live packet decoding");
        try{ProteusUsb.ReadLive(cmd=>{var packet=Sample(cmd);packet[18]^=1;return packet;});throw new Exception("Live CRC");}catch(InvalidDataException){}
    }
    private Action<ProteusUsb.State> LiveConnection=_=>{};
}
