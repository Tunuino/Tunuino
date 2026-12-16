using System.Globalization;
using System.Xml.Linq;

namespace Tunuino;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("Tunuino.Start.xml")!;
        var start = XElement.Load(stream);
        if (args is ["--verify", var directory])
        {
            LaunchPanel.Export();
            StartChecks.Run(start, directory);
            return;
        }

        using var splash = new LaunchPanel();
        splash.Show();
        splash.Refresh();
        using var window = new StartWindow(start, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        splash.FormClosed += async (_, _) => await Updates.Check(window);
        splash.LoadWindow(window);
        Application.Run(window);
    }
}
