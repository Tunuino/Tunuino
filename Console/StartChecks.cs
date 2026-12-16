using System.Xml.Linq;

namespace Tunuino;

internal static class StartChecks
{
    internal static void Run(XElement start, string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (var code in new[] { "en", "pt", "de", "fr" })
        {
            using var form = new StartWindow(start, code);
            form.WindowState = FormWindowState.Normal;
            form.ClientSize = new Size(920, 480);
            form.Show();
            Application.DoEvents();
            var expected = code switch { "pt" => "Tipo de ECU", "de" => "ECU-Typ", _ => "ECU Type" };
            if (form.Ecu.AccessibleName != expected || form.Ecu.Items.Count != 1 ||
                form.Ecu.Items[0]?.ToString() != "Proteus F4" || form.Ecu.SelectedIndex != -1 ||
                form.SelectedProfile != null || form.Features.Enabled)
                throw new InvalidOperationException("Unexpected startup state for " + code);
            Capture(form, Path.Combine(directory, code + "-start.png"));
            form.Ecu.SelectedIndex = 0;
            Application.DoEvents();
            if (form.SelectedProfile != "proteus-f4" || !form.Features.Enabled || form.Features.SelectedIndex != 0)
                throw new InvalidOperationException("Profile selection failed");
            Capture(form, Path.Combine(directory, code + "-proteus.png"));
            var tree = form.Controls.Find("navigation",true).OfType<TreeView>().Single();
            tree.Nodes[1].Expand();
            tree.SelectedNode = tree.Nodes[1].Nodes[0];
            Application.DoEvents();
            Control Find(string name)=>form.Controls.Find(name,true).Single();
            if(!Find("count").Visible || Find("angle1").Visible || ((ComboBox)Find("fire1")).SelectedIndex!=2)
                throw new InvalidOperationException("Engine defaults");
            if(code=="en") Capture(form,Path.Combine(directory,"engine.png"));
            ((ComboBox)Find("count")).SelectedIndex=5;
            ((ComboBox)Find("angleMode")).SelectedIndex=1;
            ((ComboBox)Find("fire0")).SelectedIndex=4;
            if(((ComboBox)Find("fire4")).SelectedIndex!=0 || !Find("angle5").Visible || Find("angle6").Visible ||
                StartWindow.CubicCm(1)!=16 || StartWindow.ValidAngles([0,20,20],720) ||
                !StartWindow.ValidAngles([0,120,240],360)) throw new InvalidOperationException("Engine edit");
            tree.SelectedNode = tree.Nodes[1].Nodes[1];
            if(!Find("select").Visible || Find("download").Enabled || Find("conditions").Visible ||
                Find("channels").Text!="6") throw new InvalidOperationException("Logging defaults");
            ((ComboBox)Find("enableLog")).SelectedIndex=1;
            if(code=="en") {
                form.ClientSize=new Size(1000,760);
                Application.DoEvents();
                Capture(form,Path.Combine(directory,"logging.png"));
            }
            ((ComboBox)Find("startLog")).SelectedIndex=4;
            if(!Find("aboveRPM").Visible || !Find("aboveMap").Visible || !Find("delay").Visible)
                throw new InvalidOperationException("Logging conditions");
            ((ComboBox)Find("startLog")).SelectedIndex=0;
            if(Find("conditions").Visible) throw new InvalidOperationException("Conditions still visible");
            tree.SelectedNode = tree.Nodes[1].Nodes[2];
            var wireless = Find("wirelessPage");
            static IEnumerable<Control> Fields(Control parent) =>
                parent.Controls.Cast<Control>().SelectMany(c => c is ComboBox or TextBox ? new[]{c} : Fields(c));
            var radios = Fields(wireless).ToArray();
            if(!wireless.Visible || radios.Length != 30 || Find("generate").Enabled || !Find("btFunction12").Visible || radios.Any(c => c.Enabled)
                || radios.OfType<ComboBox>().Any(c=>c.SelectedIndex!=0)
                || new[]{"ssid","wifiPassword","pin"}.Any(key=>Find(key).Text.Length!=0)
                || !((TextBox)Find("pin")).UseSystemPasswordChar || !((TextBox)Find("wifiPassword")).UseSystemPasswordChar)
                throw new InvalidOperationException("Wireless controls must stay disabled on Proteus F4");
            if(code=="en") { form.ClientSize=new Size(1096,760); Application.DoEvents(); Capture(form,Path.Combine(directory,"wireless.png")); }
            tree.SelectedNode = tree.Nodes[1].Nodes[3];
            var dev=(ComboBox)Find("showDev");
            if(!Find("manualPage").Visible || !Find("test8").Visible ||
                new[]{"ecuManualAction","bootUpdateAction","slaveUpdateAction","slaveBootAction","showMemoryAction"}
                .Any(key=>Find(key).Enabled) || Enumerable.Range(1,8).Any(i=>Find("test"+i).Enabled))
                throw new InvalidOperationException("Firmware operations must be offline");
            if(code=="en") {
                form.ClientSize = new Size(960,900);
                Application.DoEvents();
                Capture(form,Path.Combine(directory,"manual.png"));
            }
            dev.SelectedIndex=0;
            if(Find("test1").Visible || !Find("fwInfo").Visible) throw new InvalidOperationException("Development settings");
            dev.SelectedIndex=1;
            if(!Find("test8").Visible) throw new InvalidOperationException("Development settings hidden");
            tree.SelectedNode = tree.Nodes[1].Nodes[4];
            if (form.Ecu.Visible || !form.Controls.Find("check",true).Single().Visible)
                throw new InvalidOperationException("Update navigation failed");
            if(code == "en") Capture(form, Path.Combine(directory,"update.png"));
            tree.SelectedNode = tree.Nodes[0];
            if (!form.Ecu.Visible || form.SelectedProfile != "proteus-f4") throw new InvalidOperationException();
            form.Close();
            using var reopened = new StartWindow(start, code);
            if (reopened.SelectedProfile != null || reopened.Ecu.SelectedIndex != -1 || reopened.Features.Enabled)
                throw new InvalidOperationException("Profile persisted across offline sessions");
        }
    }

    private static void Capture(Form form, string path)
    {
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
}
