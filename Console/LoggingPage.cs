namespace Tunuino;

internal sealed partial class StartWindow
{
    private static readonly Dictionary<string,string[]> Catalog = new()
    {
        ["Engine Control"] = ["RPM","Intake air temp","Coolant temp","Throttle position","MAP","Battery voltage"],
        ["Fuel"] = ["Lambda","Lambda target","Injector duty","Fuel pressure","Injection time"],
        ["Ignition"] = ["Ignition angle","Dwell time"],
        ["Trigger"] = ["Trigger errors","Synchronization"],
        ["Speed/Gear"] = ["Vehicle speed","Gear"],
        ["Boost control"] = ["Boost target","Boost duty"],
        ["VVT"] = ["Camshaft angle","Camshaft target"],
        ["Engine Monitoring"] = ["Oil pressure","Oil temperature"]
    };

    private Panel LoggingPage()
    {
        var page = new Panel { Dock=DockStyle.Fill, AutoScroll=true };
        var title=Caption(L("logging"),12,4,430,24);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        page.Controls.Add(title);
        var selected=Catalog.First().Value.ToList();
        var rows=new Dictionary<string,(Label Number,Label Value,ComboBox Speed,Label Help)>();
        Panel Box(string key,int height)
        {
            var box=new Panel { Name=key, BackColor=PanelColor, Size=new Size(570,height) };
            var label=Caption(L(key),10,0,240,20);
            label.AutoSize=true;
            label.Padding=new Padding(5,1,7,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,9,box.Width-3,box.Height-11),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            page.Controls.Add(box);
            return box;
        }
        var actions=Box("logs",83);
        var settings=Box("logging",155);
        var conditions=Box("conditions",105);
        var channels=Box("toLog",200);
        var tips=new ToolTip();
        page.Disposed+=(_,_)=>tips.Dispose();
        Label Help(Panel box,int top,string message)
        {
            var q=Caption("?",183,top,17,23);
            q.ForeColor=Color.DeepSkyBlue;
            q.Cursor=Cursors.Help;
            tips.SetToolTip(q,message);
            q.Click+=(_,_)=>tips.Show(message,q,0,q.Height,4000);
            box.Controls.Add(q);
            return q;
        }
        Button ActionButton(string key,int y)
        {
            var b=new Button { Name=key, Text=L(key),Bounds=new Rectangle(20,y,190,24),
                BackColor=Color.FromArgb(51,51,55),FlatStyle=FlatStyle.Flat };
            b.FlatAppearance.BorderColor=Color.DimGray;
            actions.Controls.Add(b);
            return b;
        }
        ActionButton("download",23).Enabled=false;
        var choose=ActionButton("select",50);
        ComboBox Pick(string[] items,int index=0)
        {
            var field=Selector();
            field.Items.AddRange(items);
            field.SelectedIndex=index;
            return field;
        }
        void Row(Panel box,int i,string key,Control field,string unit="")
        {
            int y=24+25*i;
            box.Controls.Add(Caption(L(key),12,y,169,23));
            if(field is not Label) Help(box,y,L(key)+" "+unit);
            field.Name=key;
            field.AccessibleName=L(key);
            field.Location=new Point(203,y);
            box.Controls.Add(field);
            if(unit!="") {
                var label=Caption(unit,field.Right+6,y,60,23);
                label.Name=key+"Unit";
                box.Controls.Add(label);
            }
        }
        var enable=Pick([L("off"),L("on")]);
        enable.Width=130;
        var start=Pick([L("always"),L("switchLog"),L("launchSwitch"),L("launchActive"),L("thresholds")]);
        start.Width=305;
        string[] rates=["10 Hz","20 Hz","50 Hz","100 Hz","200 Hz","500 Hz","1000 Hz"];
        var frequency=Pick(rates,6);
        frequency.Width=130;
        var count=Caption("",0,0,100,21);
        count.BackColor=Color.LightGray;
        count.ForeColor=Color.Black;
        Row(settings,0,"enableLog",enable);
        Row(settings,1,"startLog",start);
        Row(settings,2,"frequency",frequency);
        Row(settings,3,"channels",count);
        Row(settings,4,"estimate",Caption("—",0,0,140,21));
        NumericUpDown Input(int max)=>new(){Maximum=max,Width=130,BorderStyle=BorderStyle.FixedSingle};
        Row(conditions,0,"aboveRPM",Input(65535),"rpm");
        var map=Input(65535);
        Row(conditions,1,"aboveMap",map,"kPa");
        decimal kpa=0;
        bool updating=false;
        map.ValueChanged+=(_,_)=>{ if(!updating) kpa=map.Value/prefs.PressureFactor; };
        void Pressure()
        {
            updating=true;
            string unit=prefs["pressureUnit"];
            map.DecimalPlaces=unit=="kPa"?0:2;
            map.Increment=unit=="bar"?0.01m:1m;
            map.Maximum=Math.Round(65535*prefs.PressureFactor,map.DecimalPlaces);
            map.Value=Math.Clamp(Math.Round(kpa*prefs.PressureFactor,map.DecimalPlaces),0,map.Maximum);
            conditions.Controls["aboveMapUnit"]!.Text=unit;
            updating=false;
        }
        Pressure();
        PreferencesChanged+=Pressure;
        Row(conditions,2,"delay",Input(65535),"s");
        channels.Controls.Add(Caption(L("value"),203,21,160,20));
        channels.Controls.Add(Caption(L("logSpeed"),383,21,145,20));
        foreach(var name in Catalog.Values.SelectMany(x=>x))
        {
            var number=Caption("",12,45,165,23);
            var value=Caption(name,203,45,163,22);
            value.BackColor=Color.WhiteSmoke;
            value.ForeColor=Color.Black;
            var speed=Pick([L("full"),.. rates.Take(6).Select(r=>L("limit")+" "+r)]);
            speed.Bounds=new Rectangle(383,45,144,23);
            speed.AccessibleName=name+" "+L("logSpeed");
            channels.Controls.AddRange([number,value,speed]);
            rows[name]=(number,value,speed,Help(channels,45,name));
        }
        void Arrange()
        {
            int D(int x)=>page.LogicalToDeviceUnits(x);
            int top=D(30)+page.AutoScrollPosition.Y;
            void Place(Panel box,int height)
            {
                box.SetBounds(D(12)+page.AutoScrollPosition.X,top,Math.Max(D(546),page.ClientSize.Width-D(28)),D(height));
                top+=D(height+4);
            }
            Place(actions,83);
            Place(settings,155);
            conditions.Visible=start.SelectedIndex==4;
            if(start.SelectedIndex==4) Place(conditions,105);
            Place(channels,55+prefs.RowHeight*selected.Count);
        }
        void ShowSelection()
        {
            count.Text=selected.Count.ToString();
            foreach(var (name,row) in rows)
            {
                int i=selected.IndexOf(name);
                row.Number.Text=L("channel")+" "+(i+1);
                foreach(var c in new Control[]{row.Number,row.Value,row.Speed,row.Help})
                {
                    c.Visible=i>=0;
                    if(i>=0) {
                        c.Top=page.LogicalToDeviceUnits(45+prefs.RowHeight*i);
                        if(c is Label) c.Height=page.LogicalToDeviceUnits(prefs.RowHeight-3);
                    }
                }
            }
            Arrange();
        }
        PreferencesChanged+=ShowSelection;
        choose.Click+=(_,_)=>{
            if(ChooseChannels(selected)) ShowSelection();
        };
        start.SelectedIndexChanged+=(_,_)=>Arrange();
        page.Resize+=(_,_)=> { if(page.Visible) Arrange(); };
        page.VisibleChanged+=(_,_)=> { if(page.Visible) ShowSelection(); };
        ShowSelection();
        return page;
    }

    private bool ChooseChannels(List<string> selected)
    {
        using var dialog=new Form { Text=L("select"),ClientSize=new Size(355,440),StartPosition=FormStartPosition.CenterParent,
            BackColor=PanelColor,ForeColor=Color.White,MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog };
        var search=new TextBox { PlaceholderText=L("search"),Bounds=new Rectangle(10,10,335,24) };
        var tree=new TreeView { CheckBoxes=true,BackColor=PanelColor,ForeColor=Color.White,Bounds=new Rectangle(10,42,335,350) };
        var ok=new Button { Text="OK",DialogResult=DialogResult.OK,Bounds=new Rectangle(174,401,80,28),FlatStyle=FlatStyle.Flat };
        var cancel=new Button { Text=L("cancel"),DialogResult=DialogResult.Cancel,Bounds=new Rectangle(260,401,85,28),FlatStyle=FlatStyle.Flat };
        dialog.Controls.AddRange([search,tree,ok,cancel]);
        dialog.AcceptButton=ok;
        dialog.CancelButton=cancel;
        var draft=selected.ToList();
        bool changing=false;
        void Populate()
        {
            changing=true;
            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach(var (group,names) in Catalog)
            {
                var parent=new TreeNode(group);
                foreach(string name in names)
                    if((group+" "+name).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))
                        parent.Nodes.Add(new TreeNode(name){ Checked=draft.Contains(name) });
                if(parent.Nodes.Count==0) continue;
                parent.Checked=parent.Nodes.Cast<TreeNode>().All(n=>n.Checked);
                tree.Nodes.Add(parent);
                if(search.Text.Length>0 || parent.Nodes.Cast<TreeNode>().Any(n=>n.Checked)) parent.Expand();
            }
            tree.EndUpdate();
            changing=false;
        }
        tree.AfterCheck+=(_,e)=>{
            if(changing || e.Node is not TreeNode node) return;
            changing=true;
            var parent=node.Parent??node;
            foreach(TreeNode child in parent.Nodes)
            {
                if(node==parent) child.Checked=node.Checked;
                if(!child.Checked) draft.Remove(child.Text);
                else if(!draft.Contains(child.Text)) draft.Add(child.Text);
            }
            parent.Checked=parent.Nodes.Cast<TreeNode>().All(n=>n.Checked);
            changing=false;
        };
        search.TextChanged+=(_,_)=>Populate();
        Populate();
        if(dialog.ShowDialog(this)!=DialogResult.OK) return false;
        selected.Clear();
        selected.AddRange(draft);
        return true;
    }
}