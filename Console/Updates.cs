using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;

namespace Tunuino;

internal static class Updates
{
    const string Channel = "https://raw.githubusercontent.com/Tunuino/Tunuino_Q6/master/distribution/tunuino/";
    internal record Release(string Version, string Sha256, int Parts = 0);

    internal static async Task Check(Form owner)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        bool accepted = false;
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
            if (MessageBox.Show(owner, question + version + "?", "Tunuino", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;
            accepted = true;
            var name = $"Tunuino-Setup-{version}.exe";
            if (release.Parts is < 0 or > 100) throw new InvalidDataException("Invalid package");
            using var buffer = new MemoryStream();
            if (release.Parts == 0) await buffer.WriteAsync(await http.GetByteArrayAsync(Channel+name));
            for (int i=1; i<=release.Parts; i++)
            {
                var chunk = await http.GetByteArrayAsync(Channel+name+"."+i.ToString("D3"));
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
        catch (Exception ex) when (!accepted && ex is (HttpRequestException or TaskCanceledException or System.Text.Json.JsonException))
        {
            Debug.WriteLine(ex.Message);
        }
        catch (Exception ex)
        {
            if (!owner.IsDisposed) MessageBox.Show(owner,ex.Message,"Tunuino");
        }
    }
}