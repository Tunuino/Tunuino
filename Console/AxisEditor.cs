using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    internal sealed class AxisButton : Label
    {
        internal Action<string> AddSource=null!;
        internal Action AddLayer=null!;
    }
    private sealed class AxisMap
    {
        public string X {get;set;}="";
        public string Y {get;set;}="";
        public string Z {get;set;}="";
        public decimal[] Columns {get;set;}=[];
        public decimal[] Rows {get;set;}=[];
        public decimal[] Layers {get;set;}=[0];
        public decimal[][] Values {get;set;}=[];
        public bool[] Locked {get;set;}=[];
        public bool Freeze {get;set;}=true;
        public int Digits {get;set;}
        public decimal Min {get;set;}
        public decimal Max {get;set;}
        public string Unit {get;set;}="";
        internal static bool Ordered(decimal[] a)=>a is {Length:>0 and <=64} &&
            a.All(v=>v>=-1000000 && v<=1000000)&&a.Zip(a.Skip(1)).All(p=>p.First<p.Second);
        internal bool Valid()=>Ordered(Columns)&&Ordered(Rows)&&Ordered(Layers)&&
            X!=null&&Y!=null&&Z!=null&&Unit!=null&&Digits is >=0 and <=6&&Min<=Max&&
            Values?.Length==Layers.Length&&Locked?.Length==Rows.Length*Columns.Length&&
            Values.All(v=>v?.Length==Locked.Length&&v.All(n=>n>=Min&&n<=Max));
    }
    private static readonly Dictionary<string,decimal[]> Presets=new(){
        ["RPM"]=[1000,2000,3000,4000,5000,6000],
        ["MAP (kPa)"]=[20,40,60,80,100,150,200],
        ["Throttle position (%)"]=[0,25,50,75,100],
        ["TPS Rate (%/sec)"]=[20,100,300,800,1400,2000],
        ["Coolant temp (°C)"]=[-40,-20,0,20,40,60,80,100],
        ["Intake air temp (°C)"]=[-40,-20,0,20,40,60,80,100],
        ["Battery voltage (V)"]=[8,10,12,14,16,18],
        ["Engine runtime (s)"]=[0,5,10,20,40,60],
        ["Baro pressure (kPa)"]=[60,70,80,90,100,110],
        ["Ethanol concentration (%)"]=[0,85],
        ["Vehicle speed (km/h)"]=[0,50,100,150,200],
        ["Lambda"]=[.7m,.8m,.9m,1,1.1m,1.2m],
        ["AFR"]=[10,12,14,16,18],
        ["Gear"]=[1,2,3,4,5,6],
        ["MAP Rate (kPa/s)"]=[0,50,100,200,400]
    };
    private static readonly Dictionary<string,string> ChannelGroups=ReadGroups();
    private static Dictionary<string,string> ReadGroups(){
        var result=new Dictionary<string,string>();
        string group="";
        foreach(var line in ChannelList.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length!=0)){
            if(line.StartsWith("#"))group=line[1..];
            else result.Add(line,group);
        }
        return result;
    }
    private static decimal[] Points(string key){
        if(key=="Engine Oil Pressure (kPa)")return [0,600,1200,1800,2400,3000];
        if(Presets.TryGetValue(key,out var values))return values.ToArray();
        if(key.EndsWith(" (%)"))return [0,25,50,75,100];
        if(key.EndsWith(" (°C)"))return [-40,0,40,80,120];
        if(key.EndsWith(" (V)"))return [0,1,2,3,4,5];
        if(key.EndsWith(" (kPa)"))return [0,50,100,150,200];
        if(key.EndsWith(" (km/h)"))return [0,50,100,150,200];
        if(key.EndsWith(" (rpm)",StringComparison.OrdinalIgnoreCase))return [0,1000,2000,3000,4000,5000,6000];
        return [0,1];
    }
    internal static void CheckChannels(){
        if(ChannelGroups.Count!=1766||ChannelGroups.Values.Distinct().Count()!=90||
            Presets.Keys.Any(k=>!ChannelGroups.ContainsKey(k))||
            ChannelGroups.Any(p=>p.Value==""||p.Key==""||!AxisMap.Ordered(Points(p.Key))))
            throw new InvalidDataException("Channel catalog");
    }
    internal Action<Form>? InspectAxisDialog;
    private decimal[]? ScaleChannel(string key,int? fixedCount=null,decimal[]? existing=null,bool boundsOnly=false,decimal[]? defaults=null){
        var points=existing??defaults??Points(key);
        int count=fixedCount??points.Length;
        string unit=key.EndsWith(")")?key[(key.LastIndexOf('(')+1)..^1]:key=="RPM"?"rpm":"";
        using var d=new Form{Text="Rescale axis",ClientSize=new Size(292,300),BackColor=PanelColor,ForeColor=Color.White,
            FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false};
        var box=new GroupBox{Text=d.Text,ForeColor=Color.White,Bounds=new Rectangle(6,4,280,290)};
        d.Controls.Add(box);
        box.Paint+=(_,e)=>{using var p=new Pen(Color.OrangeRed,2);e.Graphics.DrawLines(p,new Point[]{new(6,10),new(1,10),new(1,288),new(278,288),new(278,10),new(14+TextRenderer.MeasureText(box.Text,box.Font).Width,10)});};
        TextBox Field(string label,int top,decimal v){
            var t=new TextBox{Left=144,Top=top,Width=75,Text=v.ToString()};
            if(boundsOnly&&top>=140)return t;
            box.Controls.Add(Caption(label,14,top,130,23));box.Controls.Add(t);
            return t;
        }
        var lo=Field("Axis lowest value:",25,points[0]);
        var hi=Field("Axis highest value:",62,points[^1]);
        foreach(int y in new[]{25,62})box.Controls.Add(Caption(unit,222,y,55,24));
        var change=new CheckBox{Left=15,Top=103,Width=240,Text="Change number of cells",Checked=fixedCount==null&&existing==null,Enabled=fixedCount==null};
        var size=Field("Number of cells:",144,count);
        var step=Field("Cell division:",181,0);
        var cancel=new Button{Text="Cancel",Left=113,Top=247,Width=75,Height=30,BackColor=Color.Firebrick,DialogResult=DialogResult.Cancel};
        var ok=new Button{Text="OK",Left=192,Top=247,Width=75,Height=30,BackColor=Color.Green,DialogResult=DialogResult.OK};
        if(!boundsOnly)box.Controls.Add(change);box.Controls.AddRange([cancel,ok]);d.AcceptButton=ok;d.CancelButton=cancel;
        decimal[]? result=null;
        bool updating=false;
        bool Read(TextBox t,out decimal v)=>decimal.TryParse(t.Text,System.Globalization.NumberStyles.Float,null,out v)&&v>=-1000000&&v<=1000000;
        void UpdateFields(object? sender,EventArgs e){
            if(updating)return;
            updating=true;
            size.Enabled=step.Enabled=change.Checked;
            if(!change.Checked)size.Text=count.ToString();
            ok.Enabled=false;result=null;
            if(Read(lo,out var a)&&int.TryParse(size.Text,out int n)&&n>=2&&n<=64){
                bool valid=true;
                if(sender==step){
                    valid=Read(step,out decimal delta)&&delta>0;
                    if(valid)hi.Text=(a+delta*(n-1)).ToString();
                }
                if(valid&&Read(hi,out var b)&&b>a&&(!boundsOnly||(a>=points[0]&&b<=points[^1]))){
                    if(sender!=step)step.Text=((b-a)/(n-1)).ToString("0.######");
                    var line=Enumerable.Range(0,n).Select(i=>i==n-1?b:decimal.Round(a+(b-a)*i/(n-1),6)).ToArray();
                    if(AxisMap.Ordered(line)){result=line;ok.Enabled=true;}
                }
            }
            updating=false;
        }
        foreach(var t in new[]{lo,hi,size,step})t.TextChanged+=UpdateFields;
        change.CheckedChanged+=UpdateFields;UpdateFields(null,EventArgs.Empty);
        d.Shown+=(_,_)=>InspectAxisDialog?.Invoke(d);
        return d.ShowDialog(this)==DialogResult.OK?result:null;
    }
    private string? PickChannel(params string[] exclude){
        using var dialog=new Form{Text="Select data channel",BackColor=PanelColor,ForeColor=Color.White,
            StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(342,462),FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false};
        var search=new CueBox{PlaceholderText="search",Left=12,Top=12,Width=318};
        var tree=new TreeView{Left=12,Top=44,Width=318,Height=360,BackColor=PanelColor,ForeColor=Color.White,HideSelection=false};
        var ok=new Button{Text="OK",DialogResult=DialogResult.OK,Left=240,Top=416,Height=32,Width=90,BackColor=Color.Green};
        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Left=140,Top=416,Height=32,Width=90,BackColor=Color.Firebrick};
        void Filter(){
            tree.BeginUpdate();
            try{
                tree.Nodes.Clear();ok.Enabled=false;
                string term=search.Text.Trim();
                foreach(var category in ChannelGroups.GroupBy(p=>p.Value)){
                    var group=new TreeNode(category.Key);
                    foreach(var item in category){
                        if(exclude.Contains(item.Key)||!(category.Key+" "+item.Key).Contains(term,StringComparison.OrdinalIgnoreCase))continue;
                        group.Nodes.Add(item.Key);
                    }
                    if(group.Nodes.Count==0)continue;
                    tree.Nodes.Add(group);
                    if(term.Length>0)group.Expand();
                }
                if(tree.Nodes.Count>0)tree.TopNode=tree.Nodes[0];
            }finally{tree.EndUpdate();}
        }
        search.TextChanged+=(_,_)=>Filter();
        tree.AfterSelect+=(_,e)=>ok.Enabled=e.Node?.Parent!=null;
        tree.NodeMouseDoubleClick+=(_,e)=>{if(e.Node.Parent!=null)ok.PerformClick();};
        dialog.Controls.AddRange([search,tree,cancel,ok]);dialog.AcceptButton=ok;dialog.CancelButton=cancel;Filter();
        dialog.Shown+=(_,_)=>InspectAxisDialog?.Invoke(dialog);
        return dialog.ShowDialog(this)==DialogResult.OK?tree.SelectedNode?.Text:null;
    }

    private static AxisMap Snapshot(NumericUpDown[] cells,NumericUpDown[] xs,string x,string unit,
        NumericUpDown[]? ys=null,string y="")=>new(){
        Columns=xs.Length==0?[0]:xs.Select(n=>n.Value).ToArray(),X=xs.Length==0?"":x,
        Rows=ys?.Select(n=>n.Value).ToArray()??[0],Y=y,
        Values=[cells.Select(n=>n.Value).ToArray()],Locked=cells.Select(n=>n.ReadOnly).ToArray(),
        Digits=cells[0].DecimalPlaces,Min=cells.Min(n=>n.Minimum),Max=cells.Max(n=>n.Maximum),Unit=unit
    };
    private (string X,string Y,decimal[] Columns,decimal[] Rows)? copiedAxes;
    private void AttachAxes(TableFrame host,string id,Func<AxisMap> snapshot,Rectangle slot,
        Action layout,IEnumerable<ContextMenuStrip?> menus,bool scalar=false,bool matrix=false,Func<bool>? active=null,NumericUpDown[]? accX=null,NumericUpDown[]? accY=null,ComboBox? userResolution=null,HelpTopic? mapHelp=null,AltMapBinding? altBinding=null,Action? axesSaved=null){
        bool custom=userResolution!=null||mapHelp!=null;
        string prefix=id+"Extra";
        string? path=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"axes-"+id+".json");
        AxisMap? saved=null;
        if(path!=null&&File.Exists(path)){
            try{
                saved=JsonSerializer.Deserialize<AxisMap>(File.ReadAllText(path));
                if(saved==null||!saved.Valid())throw new InvalidDataException();
            }catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException or InvalidDataException){
                host.Enabled=false;host.Controls.Add(Caption(L("revError"),20,20,460,24));return;
            }
        }
        bool Save(AxisMap m){
            if(!m.Valid()){MessageBox.Show(this,L("fi45"));return false;}
            if(path==null)return true;
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                File.WriteAllText(temp,JsonSerializer.Serialize(m));FrameworkApi.Move(temp,path,true);axesSaved?.Invoke();return true;
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){MessageBox.Show(this,L("revError"));return false;}
            finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        int initial=host.Height,layer=0;
        var hidden=new List<Control>();
        bool expanded=false;
        Panel? editor=null;
        bool frozen=true;
        AxisMap Current()=>saved??snapshot();
        void Commit(AxisMap m){
            if(!Save(m))return;
            saved=m;Render();
        }
        AxisMap Clone()=>JsonSerializer.Deserialize<AxisMap>(JsonSerializer.Serialize(Current()))!;
        decimal[] DefaultAxis(string key)=>id=="ecTable"&&key=="MAP (kPa)"?[0,400,800,1200,1600,2000]:Points(key);
        void Expand(bool horizontal,string channel,decimal[]? scale=null){
            var m=Clone();
            var points=scale??DefaultAxis(channel);
            m.Freeze=frozen;
            if(horizontal){
                if(m.X!="")return;
                m.X=channel;m.Columns=points;
                m.Values=m.Values.Select(a=>a.SelectMany(t=>Enumerable.Repeat(t,points.Length)).ToArray()).ToArray();
                m.Locked=m.Locked.SelectMany(t=>Enumerable.Repeat(t,points.Length)).ToArray();
            }else{
                if(m.Y!="")return;
                m.Y=channel;m.Rows=points;
                m.Values=m.Values.Select(a=>Enumerable.Range(0,points.Length).SelectMany(_=>a).ToArray()).ToArray();
                m.Locked=Enumerable.Range(0,points.Length).SelectMany(_=>m.Locked).ToArray();
            }
            Commit(m);
        }
        void AddLayer(string channel,decimal[]? scale=null){
            var m=Clone();if(m.Layers.Length>1)return;
            m.Z=channel;m.Layers=scale??Points(channel);m.Values=m.Layers.Select(_=>m.Values[0].ToArray()).ToArray();Commit(m);
        }
        void Copy(){
            var m=Current();copiedAxes=(m.X,m.Y,m.Columns.ToArray(),m.Rows.ToArray());
        }
        void Import(){
            if(copiedAxes is not {} a)return;
            var m=Clone();
            if((m.X!=""&&m.Columns.Length!=a.Columns.Length)||(m.Y!=""&&m.Rows.Length!=a.Rows.Length)){
                MessageBox.Show(this,"Axis sizes must match the existing table.");return;
            }
            int oldWidth=m.Columns.Length,oldHeight=m.Rows.Length;
            var indices=Enumerable.Range(0,a.Columns.Length*a.Rows.Length)
                .Select(i=>(oldHeight==1?0:i/a.Columns.Length)*oldWidth+(oldWidth==1?0:i%a.Columns.Length)).ToArray();
            m.Values=m.Values.Select(row=>indices.Select(i=>row[i]).ToArray()).ToArray();
            m.Locked=indices.Select(i=>m.Locked[i]).ToArray();
            m.X=a.X;m.Y=a.Y;m.Columns=a.Columns.ToArray();m.Rows=a.Rows.ToArray();Commit(m);
        }
        void Extend(ContextMenuStrip menu){
            var all=menu.Items.OfType<ToolStripMenuItem>().ToArray();
            var fourth=all.FirstOrDefault(t=>t.Text=="4D Axis");
            if(fourth==null)return;
            fourth.Enabled=true;fourth.DropDownItems.Clear();
            var add=fourth.DropDownItems.Add("Add 4D axis",null,(_,_)=>{var a=Current();if(PickChannel(a.X,a.Y) is string key&&ScaleChannel(key) is {} values)AddLayer(key,values);});
            var copy=all.FirstOrDefault(t=>t.Text=="Copy/Import axis");
            ToolStripItem? paste=null;
            if(copy!=null){
                copy.DropDownItems.Add("Copy X and Y-axis",null,(_,_)=>Copy());
                paste=copy.DropDownItems.Add("Import X and Y-axis",null,(_,_)=>Import());
            }
            menu.Opening+=(_,_)=>{
                add.Enabled=saved==null||saved.Layers.Length==1;
                if(paste!=null)paste.Visible=copiedAxes!=null;
            };
        }
        void BindMatrixAxis(NumericUpDown[] axis,bool horizontal){
            var menu=(RowMenu)axis[0].ContextMenuStrip!;
            ToolStripMenuItem Item(string name)=>menu.Items.OfType<ToolStripMenuItem>().Single(t=>t.Text==name);
            void ResizeAxis(decimal[] next,string name){
                var m=Clone();
                var old=horizontal?m.Columns:m.Rows;
                if(!m.Valid()||!AxisMap.Ordered(next))return;
                if((name=="RPM"||name=="TPS Rate (%/sec)")&&(next[0]<0||next[^1]>50000)){MessageBox.Show(this,"Axis limits: 0 to 50000.");return;}
                if(m.Locked.Any(x=>x)&&!next.SequenceEqual(old)){
                    MessageBox.Show(this,"Unlock cells before resizing the axis.");return;
                }
                int w=m.Columns.Length,h=m.Rows.Length;
                int width=horizontal?next.Length:w,height=horizontal?h:next.Length;
                decimal[] Project(decimal[] layerValues){
                    var result=new decimal[width*height];
                    for(int i=0;i<result.Length;i++){
                        int x=i%width,y=i/width;
                        decimal p=next[horizontal?x:height-1-y];
                        int b=Array.FindIndex(old,v=>v>=p);
                        if(b<0)b=old.Length-1;
                        int a=Math.Max(0,b-1);
                        decimal At(int k)=>layerValues[horizontal?y*w+k:(h-1-k)*w+x];
                        result[i]=a==b||p>=old[b]?At(b):Math.Round(At(a)+(At(b)-At(a))*(p-old[a])/(old[b]-old[a]),m.Digits);
                    }
                    return result;
                }
                if(!next.SequenceEqual(old)){
                    m.Values=m.Values.Select(Project).ToArray();
                    m.Locked=new bool[width*height];
                }
                if(horizontal){m.Columns=next;m.X=name;}else{m.Rows=next;m.Y=name;}
                Commit(m);
            }
            string NameOfAxis()=>horizontal?Current().X:Current().Y;
            decimal[] Values()=>axis.Select(n=>n.Value).ToArray();
            var rescale=Item("Rescale axis...");
            int index=menu.Items.IndexOf(rescale);menu.Items.Remove(rescale);rescale.Dispose();
            menu.Items.Insert(index,new ToolStripMenuItem("Rescale axis...",null,(_,_)=>{
                var name=NameOfAxis();
                if(ScaleChannel(name,existing:Values()) is {} line)ResizeAxis(line,name);
            }));
            if(saved==null){
                var change=Item("Change axis source...");
                change.Enabled=true;
                change.Click+=(_,_)=>{
                    var a=Current();
                    if(PickChannel(horizontal?a.Y:a.X,a.Z) is not string channel||ScaleChannel(channel,axis.Length) is not {} line)return;
                    var m=Clone();
                    if(horizontal){m.X=channel;m.Columns=line;}else{m.Y=channel;m.Rows=line;}
                    Commit(m);
                };
            }
            if(saved==null&&(id.StartsWith("lc")||id=="faRate"||(id=="cyKnock"||id=="igAcc"||id=="igDwell"||id.StartsWith("cyTrim")||id.StartsWith("cyFuel"))&&!horizontal)){
                var unfreeze=new ToolStripMenuItem("Unfreeze axis position");
                unfreeze.Click+=(_,_)=>{var next=Clone();next.Freeze=false;Commit(next);};
                menu.Items.Insert(menu.Items.IndexOf(Item("Copy/Import axis")),unfreeze);
            }
            var drop=Item("Remove axis");
            drop.Enabled=true;
            drop.Click+=(_,_)=>{
                var m=Clone();
                if(!m.Valid())return;
                int width=m.Columns.Length;
                int[] kept=horizontal?Enumerable.Range(0,m.Rows.Length).Select(i=>i*width).ToArray():
                    Enumerable.Range((m.Rows.Length-1)*width,width).ToArray();
                if(m.Locked.Where((v,i)=>v&&!kept.Contains(i)).Any()){
                    MessageBox.Show(this,"Unlock cells before removing the axis.");return;
                }
                if(InspectAxisDialog==null&&MessageBox.Show(this,
                    "Remove "+(horizontal?m.X:m.Y)+"? Only the values at the lowest axis point will be kept in each layer.",
                    "Remove axis",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                m.Values=m.Values.Select(values=>kept.Select(i=>values[i]).ToArray()).ToArray();
                m.Locked=kept.Select(i=>m.Locked[i]).ToArray();
                if(horizontal){m.X="";m.Columns=[0];}else{m.Y="";m.Rows=[0];}
                Commit(m);
            };
            var remove=Item("Remove column/row");
            remove.Enabled=axis.Length>2;
            remove.Click+=(_,_)=>ResizeAxis(Values().Where((_,i)=>i!=menu.ActiveIndex()).ToArray(),NameOfAxis());
            foreach(bool before in new[]{true,false}){
                var insert=Item("Insert column/row "+(before?"before":"after"));
                insert.Enabled=axis.Length<64;
                insert.Click+=(_,_)=>{
                    var a=Values().ToList();
                    int k=menu.ActiveIndex()+((before==horizontal)?0:1);
                    decimal p=k==0?2*a[0]-a[1]:k==a.Count?2*a[^1]-a[^2]:(a[k-1]+a[k])/2;
                    if(k==0&&p<0&&a[0]>0)p=a[0]/2;
                    if(p<0||p>50000||decimal.Round(p,6)!=p){MessageBox.Show(this,"Rescale axis first.");return;}
                    a.Insert(k,p);ResizeAxis(a.ToArray(),NameOfAxis());
                };
            }
        }
        if(accX!=null)BindMatrixAxis(accX,true);
        if(accY!=null)BindMatrixAxis(accY,false);
        void Empty(Panel owner,Rectangle bounds,bool horizontal){
            var button=new AxisButton{Name=prefix+(owner==host?"":"Expanded")+(horizontal?"XSlot":"YSlot"),Bounds=bounds,BackColor=Color.White,
                AccessibleName=horizontal?"Add X axis":"Add Y axis",Cursor=Cursors.Hand};
            button.AddSource=channel=>Expand(horizontal,channel);button.AddLayer=()=>AddLayer("Ethanol concentration (%)");
            var menu=new ContextMenuStrip();
            void Choose(){
                var m=Current();
                if(PickChannel(horizontal?m.Y:m.X,m.Z) is string channel&&ScaleChannel(channel,defaults:DefaultAxis(channel)) is {} axis)Expand(horizontal,channel,axis);
            }
            menu.Items.Add("Add axis",null,(_,_)=>Choose());
            var freeze=menu.Items.Add("Unfreeze axis position",null,(_,_)=>{
                frozen=!frozen;button.BorderStyle=frozen?BorderStyle.None:BorderStyle.FixedSingle;
                if(saved!=null){saved.Freeze=frozen;Save(saved);}
            });
            menu.Items.Add(new ToolStripMenuItem("Copy/Import axis"));
            menu.Items.Add(new ToolStripMenuItem("4D Axis"));Extend(menu);
            menu.Opening+=(_,_)=>freeze.Text=frozen?"Unfreeze axis position":"Freeze axis position";
            if(horizontal&&(id.StartsWith("cyAngle")||id.StartsWith("cyKns")))freeze.Available=false;
            button.ContextMenuStrip=menu;button.Disposed+=(_,_)=>menu.Dispose();
            button.DoubleClick+=(_,_)=>Choose();
            button.MouseDown+=(_,_)=>button.BackColor=Color.Lavender;
            button.MouseLeave+=(_,_)=>button.BackColor=Color.White;
            owner.Controls.Add(button);button.BringToFront();
        }
        void Render(){
            if(editor!=null){
                editor.Dispose();editor=null;
            }
            host.MinimumSize=Size.Empty;
            if(saved==null){
                expanded=false;
                foreach(var field in hidden)field.Visible=true;
                hidden.Clear();
                host.Height=initial;layout();return;
            }
            var m=saved;
            frozen=m.Freeze;
            var panel=new Panel{Name=prefix+"Panel",BackColor=host.BackColor,Top=18,Left=4,Width=host.Width-8};
            editor=panel;
            if(custom){
                var help=Caption("?",6,0,20,20);
                BindHelp(help,mapHelp??HelpTopic.UserTables);panel.Controls.Add(help);
            }
            int nx=m.Columns.Length,ny=m.Rows.Length;
            int cw=FrameworkApi.Clamp((host.Width-130)/nx,54,80);
            bool surface=nx>1&&ny>1;
            var grid=new MatrixCanvas{Name=prefix+"Grid",AutoScroll=true,Top=34,Left=6,Height=Math.Min(320,ny*25+84)};
            if(id=="acc"&&!surface&&m.Layers.Length==1)grid.Top=1;
            if(mapHelp!=null&&!surface&&m.Layers.Length==1)grid.Top=22;
            var graph=new SurfacePanel{Name=prefix+"Graph",Visible=false};
            panel.Controls.Add(grid);
            var fixedLabels=new List<(Control,Point,bool)>();
            NumericUpDown Number(string name,decimal value,int x,int y,int digits,decimal min,decimal max){
                var n=new MatrixNumber{Name=prefix+name,Minimum=min,Maximum=max,DecimalPlaces=digits,
                    Increment=1m/(decimal)Math.Pow(10,digits),Value=value,Width=x>=94?cw:80,Left=x,Top=y,
                    BorderStyle=BorderStyle.FixedSingle,TextAlign=HorizontalAlignment.Center};
                grid.Controls.Add(n);return n;
            }
            NumericUpDown[] Axis(bool horizontal){
                var a=horizontal?m.Columns:m.Rows;
                if((horizontal?m.X:m.Y)=="")return [];
                var row=a.Select((v,i)=>Number((horizontal?"X":"Y")+i,v,horizontal?94+cw*i:12,
                    horizontal?24+ny*25:24+(ny-1-i)*25,mapHelp!=null&&!horizontal&&m.Y=="Lambda ()"?3:custom&&horizontal&&m.X=="RPM"?0:Math.Max(1,(int)((decimal.GetBits(v)[3]>>16)&255)),-1000000,1000000)).ToArray();
                for(int i=0;i<row.Length;i++){
                    int j=i;
                    var n=row[i];
                    fixedLabels.Add((n,n.Location,horizontal));
                    n.ValueChanged+=(_,_)=>{
                        a[j]=n.Value;
                        bool valid=AxisMap.Ordered(a);
                        foreach(var item in row)item.BackColor=valid?Color.WhiteSmoke:Color.LightPink;
                        if(valid)Save(m);
                    };
                }
                EditRow(row,true);ShadeCells(row,true);Extend(row[0].ContextMenuStrip!);
                var items=row[0].ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().ToArray();
                var change=items.Single(t=>t.Text=="Change axis source...");
                change.Enabled=true;
                change.Click+=(_,_)=>{
                    if(PickChannel(horizontal?m.Y:m.X,m.Z) is not string source)return;
                    if(ScaleChannel(source,a.Length) is not {} scale)return;
                    var next=Clone();
                    if(horizontal){next.X=source;next.Columns=scale;}else{next.Y=source;next.Rows=scale;}
                    Commit(next);
                };
                if(custom||(id=="cyKnock"||id=="igAcc"||id=="igDwell"||id=="igCrank"||id=="igIat"||id=="igClt"||id=="igIdle"||id.StartsWith("cy"))||id=="ecTable"||id=="acc"||(id.StartsWith("lc")||id=="faRate"))BindMatrixAxis(row,horizontal);
                var freeze=new ToolStripMenuItem();
                void FreezeText()=>freeze.Text=m.Freeze?"Unfreeze axis position":"Freeze axis position";
                FreezeText();
                freeze.Click+=(_,_)=>{m.Freeze=!m.Freeze;Save(m);Render();};
                var actions=row[0].ContextMenuStrip!.Items;
                actions.Insert(actions.IndexOf(items.Single(t=>t.Text=="Copy/Import axis")),freeze);
                return row;
            }
            var xs=Axis(true);var ys=Axis(false);
            if(xs.Length==0)Empty(grid,new Rectangle(94,24+ny*25,80,23),true);
            if(ys.Length==0)Empty(grid,new Rectangle(12,24,80,23),false);
            var cells=m.Values[layer].Select((v,i)=>Number("Value"+i,v,94+i%nx*cw,24+i/nx*25,m.Digits,m.Min,m.Max)).ToArray();
            for(int i=0;i<cells.Length;i++){
                int k=i;
                cells[i].ReadOnly=m.Locked[i];
                cells[i].ValueChanged+=(_,_)=>{m.Values[layer][k]=cells[k].Value;Save(m);};
            }
            foreach(var row in cells.Chunk(nx)){
                EditRow(row,false,xs.Length>0?xs:null);Extend(row[0].ContextMenuStrip!);
            }
            ShadeCells(cells);
            grid.Controls.Add(Caption(m.Y,12,0,290,21));
            grid.Controls.Add(Caption(id=="acc"?"% fuel added (of base fuel)":m.Unit,mapHelp!=null&&!surface?94:320,0,310,21));
            if(xs.Length>0)grid.Controls.Add(Caption((custom||id=="acc")&&m.X=="RPM"?"RPM (rpm)":m.X,94,50+ny*25,460,21));
            grid.Scroll+=(_,_)=>{
                foreach(var (n,origin,horizontal) in fixedLabels){
                    if(!m.Freeze)continue;
                    if(horizontal)n.Top=Math.Min(origin.Y+grid.AutoScrollPosition.Y,grid.ClientSize.Height-24);
                    else n.Left=origin.X;
                    n.BringToFront();
                }
            };
            var restore=new Button{Name=prefix+"Restore",Text=id=="acc"?"Restore original":"Remove axis",Left=6,Top=1,Width=112,Height=27,BackColor=PanelColor};
            restore.Click+=(_,_)=>{
                if(MessageBox.Show(this,"Return to the original table and discard all added axes and their edits?",
                    "Remove axis",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                try{if(path!=null)File.Delete(path);}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException){MessageBox.Show(this,L("revError"));return;}
                saved=null;layer=0;Render();axesSaved?.Invoke();
            };
            panel.Controls.Add(restore);restore.Visible=!custom&&!(id=="cyKnock"||id=="igAcc"||id=="igDwell"||id=="igCrank"||id=="igIat"||id=="igClt"||id=="igIdle"||id.StartsWith("cy"))&&id!="ecTable"&&id!="acc"&&!(id.StartsWith("lc")||id=="faRate");
            if(m.Layers.Length>1){
                var z=Selector();z.Name=prefix+"Layer";z.SetBounds(126,2,214,24);
                foreach(decimal v in m.Layers)z.Items.Add(m.Z+" "+v);
                z.SelectedIndex=layer;
                z.SelectedIndexChanged+=(_,_)=>{
                    if(z.SelectedIndex<0)return;
                    if(!m.Valid()){if(z.SelectedIndex!=layer)z.SelectedIndex=layer;return;}
                    if(layer!=z.SelectedIndex){layer=z.SelectedIndex;Render();}
                };
                panel.Controls.Add(z);
                var point=Number("LayerPoint",m.Layers[layer],347,2,1,-1000000,1000000);
                panel.Controls.Add(point);point.Location=new Point(347,2);
                point.ValueChanged+=(_,_)=>{
                    m.Layers[layer]=point.Value;
                    point.BackColor=AxisMap.Ordered(m.Layers)?Color.White:Color.LightPink;
                    if(m.Valid()){z.Items[layer]=m.Z+" "+point.Value;Save(m);}
                };
            }
            if(!expanded){
                initial=host.Height;
                expanded=true;
                foreach(Control field in host.Controls){
                    if(!field.Visible || field is Label && field.Top==0)continue;
                    hidden.Add(field);
                    field.Visible=false;
                }
            }
            void Fit(){
                grid.Width=Math.Max(300,panel.Width-14);
                host.MinimumSize=new Size(0,panel.Bottom+6);
                host.Height=panel.Bottom+6;
                layout();
            }
            panel.Resize+=(_,_)=>grid.Width=Math.Max(300,panel.Width-14);
            if(!surface && xs.Length>0)grid.Prepare(cells,xs);
            if(surface){
                panel.Controls.Add(graph);
                MatrixViews(prefix,panel,grid,graph,cells,xs,ys,()=>m.Unit,()=>m.X,()=>m.Y,Fit);
            }else panel.Height=grid.Bottom+6;
            host.Controls.Add(panel);panel.BringToFront();
            panel.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
            Fit();
        }
        foreach(var menu in menus.OfType<ContextMenuStrip>().Distinct())Extend(menu);
        if(!matrix)Empty(host,slot,false);
        if(scalar)Empty(host,new Rectangle(slot.Right,slot.Bottom,(id.StartsWith("cyAngle")||id.StartsWith("cyKns"))?58:68,(id.StartsWith("cyAngle")||id.StartsWith("cyKns"))?23:22),true);
        if(active!=null){
            host.Layout+=(_,_)=>{
                bool available=active();
                foreach(var field in host.Controls.OfType<AxisButton>().ToArray())field.Visible=available&&!expanded;
                if(editor!=null&&!editor.IsDisposed)editor.Visible=available;
            };
        }
        if(matrix){
            host.Layout+=(_,_)=>{
                if(!expanded)return;
                foreach(var field in hidden)if(field.Visible)field.Visible=false;
            };
        }
        if(mapHelp!=null)saved??=snapshot();
        if(altBinding!=null){
            altBinding.Get=Current;
            altBinding.Set=next=>{layer=0;saved=next;Render();};
        }
        if(userResolution!=null){
            saved??=snapshot();
            userResolution.SelectedIndex=saved.Digits;
            userResolution.SelectedIndexChanged+=(_,_)=>{
                int digits=userResolution.SelectedIndex;
                if(digits<0||digits==Current().Digits)return;
                var next=Clone();
                decimal scale=(decimal)Math.Pow(10,digits);
                decimal previous=(decimal)Math.Pow(10,next.Digits);
                foreach(var plane in next.Values)
                    for(int i=0;i<plane.Length;i++)plane[i]=decimal.Round(plane[i]*previous)/scale;
                next.Min=-32768m/scale;next.Max=32767m/scale;next.Digits=digits;
                Commit(next);
                userResolution.SelectedIndex=Current().Digits;
            };
        }
        if(saved!=null){
            host.VisibleChanged+=(_,_)=>{if(host.Visible&&editor==null&&saved!=null)Render();};
        }
    }
}
