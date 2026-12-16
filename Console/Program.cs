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
        using var stop=new CancellationTokenSource();
        var token=stop.Token;
        window.Shown += (_,_) => {
            var ui=SynchronizationContext.Current!;
            _=Task.Run(()=>new ProteusUsb().Watch(state=>ui.Post(_=>{
                if(!window.IsDisposed && !token.IsCancellationRequested) window.DisplayUsb(state);
            },null),token));
        };
        window.FormClosed += (_,_)=>stop.Cancel();
        Application.Run(window);
    }
}
