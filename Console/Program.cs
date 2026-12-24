using System.Globalization;
using System.Xml.Linq;

namespace Tunuino;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("Tunuino.Start.xml")!;
        var start = XElement.Load(stream);
        if (args is ["--verify", var directory])
        {
            LaunchPanel.Export();
            try { StartWindow.VerifyTdc(); StartWindow.VerifyToolbar(); StartChecks.Run(start, directory); }
            catch(Exception ex) { File.WriteAllText("verify-error.txt",ex.ToString()); Environment.ExitCode=1; }
            return;
        }

        using var splash = new LaunchPanel();
        splash.Show();
        splash.Refresh();
        var prefs=new Preferences();
        var path=Preferences.Location;
        bool loadFailed=false;
        if(File.Exists(path)) {
            try { prefs=Preferences.Load(path); }
            catch(Exception) { loadFailed=true; }
        }
        var locale=prefs.Locale(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        if(locale is "pt" or "de" or "en") CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(locale);
        using var plan=new PowerPlan();
        using var window=new StartWindow(start,locale,prefs,path);
        if(loadFailed) window.SettingsWarning("prefsError");
        if(prefs["powerMode"]=="enabled" && !plan.Enable()) window.SettingsWarning("planMissing");
        splash.FormClosed += async (_, _) => await Updates.Check(window);
        splash.LoadWindow(window);
        using var stop=new CancellationTokenSource();
        var token=stop.Token;
        window.Shown += (_,_) => {
            var ui=SynchronizationContext.Current!;
            _=Task.Run(()=>window.Usb.Watch(state=>ui.Post(_=>{
                if(!window.IsDisposed && !token.IsCancellationRequested) window.DisplayUsb(state);
            },null),token));
        };
        window.FormClosed += (_,_)=>stop.Cancel();
        Application.Run(window);
    }
}
