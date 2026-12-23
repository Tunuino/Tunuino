using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;

namespace Tunuino;

internal static class Updates
{
    const string Channel = "https://github.com/Tunuino/Tunuino/releases/latest/download/";
    internal record Release(string Version, string Sha256, int Parts = 0);

    private static bool busy;
    internal static bool Busy=>busy;
    internal static async Task Check(StartWindow owner)
    {
        if (owner.Flashing || busy || owner.IsDisposed) return;
        busy = true;
        owner.Report("checking","");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };

        try
        {
            var release = await http.GetFromJsonAsync<Release>(Channel+"latest.json");
            if (owner.IsDisposed) return;
            if (release == null || !Version.TryParse(release.Version,out var version))
                throw new InvalidDataException();
            if (version <= Version.Parse(LaunchPanel.Build))
            {
                owner.Report("current","");
                return;
            }
            owner.Report("available","  "+version);
            var question = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch {
                "pt" => "Transferir e instalar a versão ",
                "de" => "Herunterladen und installieren – Version ",
                _ => "Download and install version "
            };
            if (MessageBox.Show(owner, question + version + "?", "Tunuino", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;
            owner.Report("downloading","");
            var package = $"https://github.com/Tunuino/Tunuino/releases/download/v{version}/";
            var name = $"Tunuino-Setup-{version}.exe";
            if (release.Parts is < 0 or > 100) throw new InvalidDataException("Invalid package");
            using var buffer = new MemoryStream();
            if (release.Parts == 0) await buffer.WriteAsync(await http.GetByteArrayAsync(package+name));
            for (int i=1; i<=release.Parts; i++)
            {
                var chunk = await http.GetByteArrayAsync(package+name+"."+i.ToString("D3"));
                await buffer.WriteAsync(chunk);
                if (owner.IsDisposed) return;
            }
            var bytes = buffer.ToArray();
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),Convert.FromHexString(release.Sha256)))
                throw new InvalidDataException("SHA-256");
            if(owner.IsDisposed) return;
            var file = Path.Combine(Directory.CreateTempSubdirectory("Tunuino-").FullName,name);
            await File.WriteAllBytesAsync(file,bytes);
            if(owner.IsDisposed) return;
            Process.Start(new ProcessStartInfo(file,"/NORESTART") { UseShellExecute=true });
            owner.Close();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            owner.Report("failed","");
        }
        finally { busy = false; }
    }
}