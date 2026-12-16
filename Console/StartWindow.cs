using System.Xml.Linq;

namespace Tunuino;

internal sealed class StartWindow : Form
{
    private static readonly Color Canvas = Color.FromArgb(12, 12, 14);
    private static readonly Color PanelColor = Color.FromArgb(30, 30, 32);
    private static readonly Color Accent = Color.FromArgb(232, 48, 23);
    private readonly XElement profile;
    private readonly XElement language;
    internal string? SelectedProfile { get; private set; }
    internal ComboBox Ecu { get; } = Selector();
    internal ComboBox Features { get; } = Selector();

    internal StartWindow(XElement start, string locale)
    {
        profile = start.Elements("ecu").Single();
        var languages = start.Elements("language");
        language = languages.SingleOrDefault(x => (string?)x.Attribute("id") == locale)
            ?? languages.Single(x => (string?)x.Attribute("id") == "en");
        Text = "Tunuino Console " + VersionText + "  DISCONNECTED";
        BackColor = Canvas;
        ForeColor = Color.WhiteSmoke;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1080, 620);
        MinimumSize = new Size(700, 400);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;

        var header = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = PanelColor };
        var offline = Caption("OFFLINE", 256, 6, 210, 26);
        offline.BackColor = Color.FromArgb(177, 177, 179);
        offline.ForeColor = Color.FromArgb(56, 56, 59);
        offline.TextAlign = ContentAlignment.MiddleCenter;
        header.Controls.Add(offline);
        var brand = Caption("Tunuino", 0, 0, 120, 36);
        brand.Dock = DockStyle.Right;
        brand.Font = new Font(Font.FontFamily, 15, FontStyle.Bold | FontStyle.Italic);
        brand.TextAlign = ContentAlignment.MiddleCenter;
        brand.ForeColor = Accent;
        header.Controls.Add(brand);

        var navigation = new Panel { Dock = DockStyle.Left, Width = 244, Padding = new Padding(6, 0, 4, 6) };
        var heading = Caption(L("tuning"), 0, 0, 0, 26);
        heading.Dock = DockStyle.Top;
        heading.Padding = new Padding(7, 0, 0, 0);
        var outline = new Panel { Dock = DockStyle.Fill, BackColor = Accent, Padding = new Padding(1) };
        var tree = new TreeView
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = PanelColor,
            ForeColor = ForeColor, HideSelection = false, ItemHeight = 21, Indent = 15,
            LineColor = Color.Silver, DrawMode = TreeViewDrawMode.OwnerDrawText,
            AccessibleName = L("tuning"), TabIndex = 1
        };
        tree.DrawNode += (_, e) =>
        {
            if (e.Node == null) return;
            using var brush = new SolidBrush(Accent);
            e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Node.Text, tree.Font, e.Bounds, Color.White,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        tree.SelectedNode = tree.Nodes.Add(L("title"));
        tree.NodeMouseClick += (_, _) => Ecu.Focus();
        outline.Controls.Add(tree);
        navigation.Controls.Add(outline);
        navigation.Controls.Add(heading);

        var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabIndex = 0 };
        int y = 16;
        foreach (var key in new[] { "version", "firmware", "hardware", "serial" })
        {
            page.Controls.Add(Caption(L(key), 12, y, 150, 18));
            page.Controls.Add(Caption(key == "version" ? VersionText : "—", 164, y, 220, 18));
            y += 18;
        }
        y += 14;
        void Row(string key, ComboBox box, int top)
        {
            box.AccessibleName = L(key);
            box.Location = new Point(164, top);
            page.Controls.Add(Caption(L(key), 12, top, 150, box.Height));
            page.Controls.Add(box);
        }
        Row("type", Ecu, y);
        Row("features", Features, y + 30);
        Ecu.Items.Add((string)profile.Attribute("name")!);
        Ecu.DrawMode = DrawMode.OwnerDrawFixed;
        Ecu.DrawItem += (_, e) =>
        {
            e.DrawBackground();
            string value = e.Index < 0 ? L("prompt") : Ecu.Items[e.Index]!.ToString()!;
            TextRenderer.DrawText(e.Graphics, value, Ecu.Font, e.Bounds, e.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            e.DrawFocusRectangle();
        };
        Features.Items.Add(L("standard"));
        Features.Enabled = false;
        Ecu.SelectedIndexChanged += (_, _) =>
        {
            SelectedProfile = Ecu.SelectedIndex == 0 ? (string?)profile.Attribute("id") : null;
            Features.Enabled = SelectedProfile != null;
            Features.SelectedIndex = Features.Enabled ? 0 : -1;
        };
        Controls.Add(page);
        Controls.Add(navigation);
        Controls.Add(header);
        Shown += (_, _) => Ecu.Focus();
    }

    private static string VersionText => typeof(StartWindow).Assembly.GetName().Version!.ToString(3);
    private string L(string key) => language.Attribute(key)!.Value;
    private static ComboBox Selector() => new()
    {
        Width = 210, DropDownStyle = ComboBoxStyle.DropDownList,
        BackColor = Color.WhiteSmoke, ForeColor = Color.FromArgb(25, 25, 28), FlatStyle = FlatStyle.Flat
    };
    private static Label Caption(string text, int x, int y, int width, int height) => new()
    {
        Text = text, Bounds = new Rectangle(x, y, width, height),
        TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true
    };
}
