namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel WirelessPage()
    {
        bool Supports(string radio) =>
            bool.TryParse((string?)profile.Attribute(radio), out var supported) && supported;
        bool wifi = Supports("wifi"), bluetooth = Supports("bluetooth");
        var page = new Panel { Name = "wirelessPage", Dock = DockStyle.Fill, AutoScroll = true };
        var title = Caption(L("wireless"), 12, 4, 420, 25);
        title.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
        title.Margin = new Padding(0,0,0,2);
        var stack = new TableLayoutPanel {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1,
            Padding = new Padding(12, 4, 12, 12), MinimumSize = new Size(734, 0)
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        page.Controls.Add(stack);
        stack.Controls.Add(title);
        string reason = string.Format(L("unavailable"), (string?)profile.Attribute("name"));
        var tips = new ToolTip();
        page.Disposed += (_,_) => tips.Dispose();

        Panel Section(string text, int rows)
        {
            var box = new Panel {
                Dock = DockStyle.Top, Height = 30 + 25 * rows, BackColor = PanelColor,
                Margin = new Padding(0,0,0,2)
            };
            var label = Caption(text,10,0,220,20);
            label.AutoSize = true;
            label.Padding = new Padding(5,1,7,0);
            box.Controls.Add(label);
            box.Paint += (_,e) => {
                using var pen = new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,9,box.Width-3,box.Height-11),new Size(7,7));
            };
            box.Resize += (_,_) => box.Invalidate();
            stack.Controls.Add(box);
            return box;
        }
        ComboBox Toggle(bool digital = false, bool tune = false)
        {
            var field = Selector();
            field.Width = digital ? 146 : 130;
            field.Items.AddRange([L(tune ? "disabled" : "radioOff"),L(tune ? "enabled" : "radioOn")]);
            if(digital) field.Items.Add(L("byInput"));
            field.SelectedIndex = 0;
            return field;
        }
        void Row(Panel box, int row, string name, string label, Control field, bool available, string? hint = null)
        {
            int y = 24 + row * 25;
            var caption = Caption(label,11,y,129,21);
            var help = Caption("?",142,y,16,21);
            help.ForeColor = Color.DeepSkyBlue;
            help.Cursor = Cursors.Help;
            string detail = available ? hint ?? label : reason;
            tips.SetToolTip(help,detail);
            help.Click += (_,_) => tips.Show(detail,help,0,help.Height,4000);
            field.Name = name;
            field.AccessibleName = label;
            field.AccessibleDescription = detail;
            field.Location = new Point(159,y);
            field.Enabled = available;
            box.Controls.AddRange([caption,help,field]);
            if (hint != null)
                box.Controls.Add(Caption("("+hint+")",field.Right+6,y,name=="wifiPassword" ? 222 : 380,21));
        }
        TextBox Entry(bool secret = false) => new() {
            Width = 100, UseSystemPasswordChar = secret, BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.WhiteSmoke
        };
        var network = Section(L("wifiGroup"),3);
        Row(network,0,"wifi","WiFi",Toggle(true),wifi);
        Row(network,1,"ssid",L("wifiName"),Entry(),wifi,L("ssidHint"));
        Row(network,2,"wifiPassword",L("wifiPass"),Entry(true),wifi,L("passHint"));
        var generate = new Button { Name="generate",Text=L("generate"),Enabled=wifi,
            Bounds=new Rectangle(490,73,145,23),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(52,52,55) };
        generate.FlatAppearance.BorderColor=Color.DimGray;
        generate.Paint+=(_,e)=>{
            if(generate.Enabled) return;
            e.Graphics.Clear(generate.BackColor);
            e.Graphics.DrawRectangle(Pens.DimGray,0,0,generate.Width-1,generate.Height-1);
            TextRenderer.DrawText(e.Graphics,generate.Text,generate.Font,generate.ClientRectangle,
                Color.Silver,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        };
        generate.Click+=(_,_)=>{
            if(wifi) network.Controls["wifiPassword"]!.Text =
                System.Security.Cryptography.RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789",16);
        };
        network.Controls.Add(generate);
        var bt = Section(L("btGroup"),3);
        Row(bt,0,"bluetooth","Bluetooth",Toggle(),bluetooth,L("restartBt"));
        Row(bt,1,"pin",L("pin"),Entry(true),bluetooth,L("restartPin"));
        Row(bt,2,"tuneSwitch",L("tuneSwitch"),Toggle(tune:true),bluetooth,L("tuneHint"));
        var switches = Section(L("btGroupSwitches"),12);
        for(int i=1;i<=12;i++)
        {
            int y=24+(i-1)*25;
            var name=Entry();
            name.Text=i<=4 ? "BTSwitch"+i : "Switch "+i;
            Row(switches,i-1,"btName"+i,L("btSwitch")+" "+i,name,bluetooth);
            var input = Selector();
            input.Name="btFunction"+i;
            input.AccessibleName=L("switchFunction")+" "+i;
            input.Items.Add(L("noDirect"));
            input.SelectedIndex=0;
            input.Bounds=new Rectangle(302,y,405,21);
            input.Enabled=bluetooth;
            var help=Caption("?",286,y,16,21);
            help.ForeColor=Color.DeepSkyBlue;
            help.Cursor=Cursors.Help;
            string detail=bluetooth ? L("switchFunction") : reason;
            tips.SetToolTip(help,detail);
            help.Click+=(_,_)=>tips.Show(detail,help,0,help.Height,4000);
            switches.Controls.AddRange([help,input]);
        }
        return page;
    }
}