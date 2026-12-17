namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel EgtPage()
    {
        var page=new Panel { Name="egtPage",Dock=DockStyle.Fill,Visible=false };
        var title=Caption(L("egtPage"),0,0,500,28);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var hint=Caption(L("egtLock"),0,0,600,26);
        hint.Name="egtStatus";
        hint.Padding=new Padding(14,0,0,0);
        hint.Dock=DockStyle.Bottom;
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        page.Controls.AddRange([scroll,title,hint]);
        var tips=new ToolTip();
        page.Disposed+=(_,_)=>tips.Dispose();
        Panel Section(string key)
        {
            var box=new Panel { Name="egt_"+key+"Group",BackColor=PanelColor };
            var label=Caption(L(key),10,0,200,20);
            label.AutoSize=true;
            label.Padding=new Padding(5,1,7,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,9,box.Width-3,box.Height-11),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);
            return box;
        }



        // Reference only. No configuration file, USB handler or control output.
        var groups=new[] { Section("egtPage"),Section("lcActive"),Section("bcReact") };
        var rows=new int[groups.Length];
        int left=language.Attribute("id")!.Value=="en"?205:255;
        void Row(int group,string key,Control input,string unitKey,string help)
        {
            var box=groups[group];
            int top=22+26*rows[group]++;
            var label=Caption(L(key),12,top,left-34,22);
            var q=Caption("?",left-18,top,15,22);
            q.ForeColor=Color.DeepSkyBlue;
            q.Cursor=Cursors.Help;
            tips.SetToolTip(q,L(help));
            tips.SetToolTip(label,L(help));
            q.Click+=(_,_)=>tips.Show(L(help),q,0,q.Height,6000);
            input.Name="egt_"+key;
            input.AccessibleName=L(key);
            input.Enabled=false;
            input.TabStop=false;
            input.Location=new Point(left,top);
            var unit=Caption(unitKey,left+input.Width+6,top,54,22);
            unit.Name=input.Name+"Unit";
            box.Controls.AddRange([label,q,input,unit]);
        }
        ComboBox Pick(int width,params string[] keys)
        {
            var pick=Selector();
            pick.Width=width;
            pick.Items.AddRange(keys.Select(L).ToArray());
            pick.SelectedIndex=0;
            return pick;
        }
        TextBox Field(string text)=>new() {ReadOnly=true,Width=112,Text=text,
            BackColor=Color.WhiteSmoke,BorderStyle=BorderStyle.FixedSingle};
        var pressure=Field("");
        var temperature=Field("");
        Row(0,"egtEnable",Pick(160,"disabled"),"","egtHelp");
        Row(1,"lcMap",pressure,"kPa","lcH1");
        Row(1,"lcRpm",Field("5000"),"rpm","lcH2");
        Row(1,"bcDelay",Field(1m.ToString("0.0")),"s","egtDelay");
        Row(1,"egtTemp",temperature,"°C","egtPeak");
        Row(2,"bcMode",Pick(328,"bcBelow","bcChange"),"","egtReact");
        Row(2,"bcTPS",Field("—"),"%","bcH5");
        Row(2,"bcDelta",Field("—"),"%","bcH6");
        void SyncUnits()
        {
            string unit=prefs["pressureUnit"];
            pressure.Text=(180m*prefs.PressureFactor).ToString(unit=="kPa"?"0.0":"0.00");
            groups[1].Controls["egt_lcMapUnit"]!.Text=unit;
            bool fahrenheit=prefs["tempUnit"]=="Fahrenheit";
            temperature.Text=fahrenheit?"1832":"1000";
            groups[1].Controls["egt_egtTempUnit"]!.Text=fahrenheit?"°F":"°C";
        }
        SyncUnits();
        PreferencesChanged+=SyncUnits;
        void Arrange()
        {
            int y=scroll.AutoScrollPosition.Y;
            for(int i=0;i<groups.Length;i++) {
                groups[i].SetBounds(10+scroll.AutoScrollPosition.X,y,Math.Max(600,scroll.ClientSize.Width-28),28+26*rows[i]);
                y+=groups[i].Height+4;
            }
        }
        scroll.Resize+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{ if(page.Visible) Arrange(); };
        Arrange();
        return page;
    }
}