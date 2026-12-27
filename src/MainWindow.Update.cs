using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow
{
    static readonly string NoUpdateCheck = Path.Combine(Quarantine.Root, "updatepruefung.aus");
    bool _updateBuilt;

    record Release(string Tag, bool Newer, string Url, string Digest);

    internal async void BuildUpdate()
    {
        if (_updateBuilt) return;
        _updateBuilt = true;

        // der alte Knopf im PC-Check entfällt, Updates stehen jetzt in den Einstellungen
        var tiles = (Panel)((StackPanel)((DockPanel)TabNamed("PC-Check").Content).Children[0]).Children[1];
        if (tiles.Children.OfType<Button>().FirstOrDefault(b => AutomationProperties.GetName(b) == "Update suchen") is { } old) tiles.Children.Remove(old);

        var status = Line("Lädt eine neue Version direkt herunter und installiert sie.", "#93A0C0");
        var bar = new ProgressBar { Height = 10, Maximum = 100, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
        var button = new Button { Content = "Nach Updates suchen", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try { await UpdateAsync(status, bar); }
            catch (Exception ex) { status.Text = "Update fehlgeschlagen: " + ex.Message; }
            button.IsEnabled = true;
            bar.Visibility = Visibility.Collapsed;
        };
        var auto = new CheckBox { Content = "Beim Start nach Updates suchen", IsChecked = !File.Exists(NoUpdateCheck), Margin = new Thickness(0, 12, 0, 0) };
        auto.Click += (_, _) =>
        {
            Directory.CreateDirectory(Quarantine.Root);
            if (auto.IsChecked == true) File.Delete(NoUpdateCheck);
            else File.WriteAllText(NoUpdateCheck, "");
        };
        var panel = new StackPanel();
        panel.Children.Add(button);
        panel.Children.Add(status);
        panel.Children.Add(bar);
        panel.Children.Add(auto);
        _settings.Children.Insert(1, Card("Updates", panel));

        if (File.Exists(NoUpdateCheck)) return;
        try
        {
            using var http = Client();
            var release = await LatestAsync(http);
            if (!release.Newer) return;
            status.Text = $"Neue Version {release.Tag} verfügbar.";
            Notify(status.Text + " Installieren unter Einstellungen.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { } // ohne Internet still bleiben
    }

    static HttpClient Client()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("W-Defender");
        return http;
    }

    static async Task<Release> LatestAsync(HttpClient http)
    {
        using var json = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/Hyperballpower/W-Defender/releases/latest"));
        var root = json.RootElement;
        var asset = root.GetProperty("assets").EnumerateArray().First(a => a.GetProperty("name").GetString() == "W-Defender-Setup.exe");
        var published = root.GetProperty("published_at").GetDateTime().ToUniversalTime();
        var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
        return new(root.GetProperty("tag_name").GetString()!, published > File.GetLastWriteTimeUtc(Environment.ProcessPath!).AddMinutes(3), asset.GetProperty("browser_download_url").GetString()!, digest);
    }

    async Task UpdateAsync(TextBlock status, ProgressBar bar)
    {
        status.Text = "Suche …";
        using var http = Client();
        var release = await LatestAsync(http);
        if (!release.Newer) { status.Text = $"Du hast die neueste Version ({release.Tag})."; return; }

        var file = Path.Combine(Path.GetTempPath(), "W-Defender-Update.exe");
        bar.Visibility = Visibility.Visible;
        using (var response = await http.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? 0;
            await using var source = await response.Content.ReadAsStreamAsync();
            await using var target = File.Create(file);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read));
                done += read;
                if (total > 0) bar.Value = 100.0 * done / total;
                status.Text = $"Lade {release.Tag}: {done / 1_000_000} MB";
            }
        }

        // nur installieren, wenn die Datei mit der Prüfsumme von GitHub übereinstimmt
        string hash;
        await using (var stream = File.OpenRead(file)) hash = Convert.ToHexString(await SHA256.HashDataAsync(stream));
        if (!release.Digest.Equals("sha256:" + hash, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(file);
            status.Text = "Prüfsumme stimmt nicht, nichts wurde installiert.";
            return;
        }
        status.Text = $"Version {release.Tag} ist bereit.";
        if (!Confirm($"Version {release.Tag} jetzt installieren? Die App startet danach neu.")) return;

        ((App)System.Windows.Application.Current).ReleaseSingleInstance();
        var command = $"/c start /wait \"\" \"{file}\" /SILENT /SUPPRESSMSGBOXES & start \"\" \"{Environment.ProcessPath}\"";
        Process.Start(new ProcessStartInfo("cmd.exe", command) { CreateNoWindow = true, UseShellExecute = false });
        _exit = true;
        Close();
    }
}
