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
            Padding = new Padding(12, 4, 12, 12), MinimumSize = new Size(480, 0)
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
                Dock = DockStyle.Top, Height = 32 + 27 * rows, BackColor = PanelColor,
                Margin = new Padding(0,0,0,5)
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
        ComboBox Toggle(bool digital = false)
        {
            var field = Selector();
            field.Items.AddRange([L("disabled"),L("enabled")]);
            if(digital) field.Items.Add(L("byInput"));
            field.SelectedIndex = 0;
            return field;
        }
        void Row(Panel box, int row, string name, string label, Control field, bool available)
        {
            int y = 24 + row * 27;
            var caption = Caption(label,12,y,169,23);
            var help = Caption("?",183,y,17,23);
            help.ForeColor = Color.DeepSkyBlue;
            help.Cursor = Cursors.Help;
            string detail = available ? label : reason;
            tips.SetToolTip(help,detail);
            help.Click += (_,_) => tips.Show(detail,help,0,help.Height,4000);
            field.Name = name;
            field.AccessibleName = label;
            field.AccessibleDescription = detail;
            field.Location = new Point(203,y);
            field.Enabled = available;
            box.Controls.AddRange([caption,help,field]);
        }
        TextBox Entry(bool secret = false) => new() {
            Width = 210, UseSystemPasswordChar = secret, BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.WhiteSmoke
        };
        var network = Section(L("wifiGroup"),3);
        Row(network,0,"wifi","Wi-Fi",Toggle(true),wifi);
        Row(network,1,"ssid",L("wifiName"),Entry(),wifi);
        Row(network,2,"wifiPassword",L("wifiPass"),Entry(true),wifi);
        var bt = Section(L("btGroup"),3);
        Row(bt,0,"bluetooth","Bluetooth",Toggle(),bluetooth);
        Row(bt,1,"pin",L("pin"),Entry(true),bluetooth);
        Row(bt,2,"tuneSwitch",L("tuneSwitch"),Toggle(),bluetooth);
        for(int i=1;i<=8;i++)
        {
            var box = Section(L("btSwitch")+" "+i,2);
            var input = Selector();
            input.Items.Add(L("disabled"));
            input.SelectedIndex = 0;
            input.Width = 245;
            Row(box,0,"btName"+i,L("switchName"),Entry(),bluetooth);
            Row(box,1,"btFunction"+i,L("switchFunction"),input,bluetooth);
        }
        return page;
    }
}