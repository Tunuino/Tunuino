using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;

namespace Tunuino;

internal static class Updates
{
    const string Channel = "https://raw.githubusercontent.com/Tunuino/Tunuino_documents/main/console/";
    internal record Release(string Version, string Sha256);

    internal static async Task Check(Form owner)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        try
        {
            var release = await http.GetFromJsonAsync<Release>(Channel+"latest.json");
            if (owner.IsDisposed || release == null || !Version.TryParse(release.Version,out var version)
                || version <= Version.Parse(LaunchPanel.Build)) return;
            var question = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch {
                "pt" => "Transferir e instalar a versão ",
                "de" => "Herunterladen und installieren – Version ",
                _ => "Download and install version "
            };
            if (MessageBox.Show(owner, question + version + "?", "Tunuino Console", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;
            var name = $"Tunuino-Console-Setup-{version}.exe";
            var bytes = await http.GetByteArrayAsync(Channel+name);
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),Convert.FromHexString(release.Sha256)))
                throw new InvalidDataException("SHA-256");
            if(owner.IsDisposed) return;
            var file = Path.Combine(Directory.CreateTempSubdirectory("Tunuino-").FullName,name);
            await File.WriteAllBytesAsync(file,bytes);
            if(owner.IsDisposed) return;
            Process.Start(new ProcessStartInfo(file,"/NORESTART") { UseShellExecute=true });
            owner.Close();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Debug.WriteLine(ex.Message);
        }
        catch (Exception ex)
        {
            if (!owner.IsDisposed) MessageBox.Show(owner,ex.Message,"Tunuino Console");
        }
    }
}