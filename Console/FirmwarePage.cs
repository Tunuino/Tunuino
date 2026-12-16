namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel FirmwarePage()
    {
        var page = new Panel { Dock = DockStyle.Fill, Name = "manualPage" };
        var title = Caption(L("manualUpdate"),0,0,420,26);
        title.Dock = DockStyle.Top;
        title.Padding = new Padding(12,0,0,0);
        title.Font = new Font(Font.FontFamily,11,FontStyle.Bold);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var stack = new TableLayoutPanel {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1,
            Padding = new Padding(10,0,14,10), MinimumSize = new Size(560,0)
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        scroll.Controls.Add(stack);
        page.Controls.Add(scroll);
        page.Controls.Add(title);
        Panel Section(string key,int height)
        {
            var box = new Panel { Dock=DockStyle.Top, Height=height, BackColor=PanelColor,
                Margin=new Padding(0,0,0,5), Name=key };
            var label=Caption(L(key),8,0,350,18);
            label.AutoSize=true;
            label.Padding=new Padding(4,0,6,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen = new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            stack.Controls.Add(box);
            return box;
        }
        // Keep ECU operations unavailable until the Tunuino firmware protocol exists.
        void Inactive(Panel parent,string key,int y,int width)
        {
            var button=new Button { Name=key+"Action", Text=L(key)+(key=="ecuManual"?"...":""),
                FlatStyle=FlatStyle.Flat, Enabled=false, Bounds=new Rectangle(20,y,width,24) };
            button.Paint+=(_,e)=>{
                e.Graphics.Clear(Color.FromArgb(48,48,53));
                e.Graphics.DrawRectangle(Pens.DimGray,0,0,button.Width-1,button.Height-1);
                TextRenderer.DrawText(e.Graphics,button.Text,button.Font,button.ClientRectangle,
                    Color.Silver,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            parent.Controls.Add(button);
        }
        var manual=Section("ecuManual",96);
        manual.Controls.Add(Caption(L("fwDesc"),21,22,510,16));
        manual.Controls.Add(Caption(L("fwWarning"),21,38,510,16));
        Inactive(manual,"ecuManual",57,270);
        var advanced=Section("advancedDev",387);
        advanced.Controls.Add(Caption(L("showDev"),12,22,219,23));
        var help=Caption("?",232,22,15,23);
        help.ForeColor=Color.DeepSkyBlue;
        help.Cursor=Cursors.Help;
        var tip=new ToolTip();
        page.Disposed+=(_,_)=>tip.Dispose();
        tip.SetToolTip(help,L("devWarning"));
        help.Click+=(_,_)=>tip.Show(L("devWarning"),help,0,help.Height,4000);
        advanced.Controls.Add(help);
        var show=Selector();
        show.Name="showDev";
        show.AccessibleName=L("showDev");
        show.Bounds=new Rectangle(248,22,130,23);
        show.Items.AddRange([L("noDev"),L("yesDev")]);
        advanced.Controls.Add(show);
        var details=new Panel { Name="devFields", Bounds=new Rectangle(0,47,534,335) };
        advanced.Controls.Add(details);
        details.Controls.Add(Caption(L("devInfo"),21,0,510,16));
        details.Controls.Add(Caption(L("devWarning"),21,16,510,16));
        Inactive(details,"bootUpdate",35,210);
        Inactive(details,"slaveUpdate",65,210);
        Inactive(details,"slaveBoot",95,210);
        for(int i=1;i<=8;i++)
        {
            int y=125+(i-1)*25;
            var text=L("testField")+" "+i;
            details.Controls.Add(Caption(text,12,y,220,22));
            details.Controls.Add(new TextBox { Name="test"+i, AccessibleName=text, Text="0",
                Enabled=false, BorderStyle=BorderStyle.FixedSingle, Bounds=new Rectangle(248,y,100,22) });
        }
        show.SelectedIndexChanged+=(_,_)=>{
            details.Visible=show.SelectedIndex==1;
            advanced.Height=page.LogicalToDeviceUnits(show.SelectedIndex==1?387:56);
        };
        show.SelectedIndex=1;
        var memory=Section("tableMemory",62);
        Inactive(memory,"showMemory",24,200);
        var info=Section("fwInfo",164);
        int top=22;
        foreach(string key in new[]{"firmware","fwChecksum","hardwareId","bootVersion","keysSet","fwFeatures","wirelessModule"})
        {
            info.Controls.Add(Caption(L(key),12,top,229,19));
            bool absent=key=="wirelessModule" && (string?)profile.Attribute("wifi")=="false"
                && (string?)profile.Attribute("bluetooth")=="false";
            var value=Caption(absent?L("absent"):"—",250,top,255,19);
            value.Name=key+"Value";
            value.Font=new Font(Font,FontStyle.Bold);
            info.Controls.Add(value);
            top+=19;
        }
        return page;
    }
}