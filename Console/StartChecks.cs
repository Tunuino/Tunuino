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
