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
    static readonly string UpdateMarker = Path.Combine(Quarantine.Root, "update.txt");
    static readonly string UpdateLog = Path.Combine(Quarantine.Root, "update.log");
    bool _updateBuilt;

    record Release(int Build, string Url, string Digest);

    static int CurrentBuild => typeof(MainWindow).Assembly.GetName().Version?.Build ?? 0;

    // vier Schritte mit Häkchen, damit man sieht, wo das Update gerade ist
    static string Steps(int active) => string.Join("\n", new[] { "Nach neuer Version suchen", "Herunterladen", "Datei prüfen", "Installieren und neu starten" }
        .Select((name, i) => (i < active ? "✔  " : i == active ? "▶  " : "○  ") + name));

    internal async void BuildUpdate()
    {
        if (_updateBuilt) return;
        _updateBuilt = true;

        var tiles = (Panel)((StackPanel)((DockPanel)TabNamed("PC-Check").Content).Children[0]).Children[1];
        if (tiles.Children.OfType<Button>().FirstOrDefault(b => AutomationProperties.GetName(b) == "Update suchen") is { } old) tiles.Children.Remove(old);

        var version = new TextBlock { Text = $"Installiert: Version 0.5.{CurrentBuild}", FontSize = 22, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        var status = Line("Ein Klick sucht, lädt und installiert die neueste Version.", "#93A0C0");
        var steps = Line(Steps(-1), "#E8ECF6");
        var bar = new ProgressBar { Height = 12, Maximum = 100, Margin = new Thickness(0, 8, 0, 8), Visibility = Visibility.Collapsed };
        var button = new Button { Content = "Nach Updates suchen", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try { await UpdateAsync(status, steps, bar); }
            catch (Exception ex) { status.Text = "Update fehlgeschlagen: " + ex.Message; }
            button.IsEnabled = true;
            bar.Visibility = Visibility.Collapsed;
        };
        var auto = new CheckBox { Content = "Beim Start nach Updates suchen", IsChecked = !File.Exists(NoUpdateCheck), Margin = new Thickness(0, 14, 0, 0) };
        auto.Click += (_, _) =>
        {
            Directory.CreateDirectory(Quarantine.Root);
            if (auto.IsChecked == true) File.Delete(NoUpdateCheck);
            else File.WriteAllText(NoUpdateCheck, "");
        };
        var panel = new StackPanel();
        foreach (var element in new UIElement[] { version, status, steps, bar, button, auto }) panel.Children.Add(element);
        _settings.Children.Insert(1, Card("Updates", panel));

        CheckUpdateResult(status);
        if (File.Exists(NoUpdateCheck)) return;
        try
        {
            using var http = Client();
            var release = await LatestAsync(http);
            if (release.Build <= CurrentBuild) return;
            status.Text = $"Version 0.5.{release.Build} ist verfügbar.";
            Notify(status.Text + " Installieren unter Einstellungen.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { } // ohne Internet still bleiben
    }

    // nach dem Neustart: hat das Update wirklich geklappt?
    void CheckUpdateResult(TextBlock status)
    {
        if (!File.Exists(UpdateMarker)) return;
        int.TryParse(File.ReadAllText(UpdateMarker), out var target);
        File.Delete(UpdateMarker);
        if (CurrentBuild >= target)
        {
            status.Text = $"✔  Update auf Version 0.5.{CurrentBuild} wurde installiert.";
            Notify(status.Text);
            return;
        }
        status.Text = "✖  Das letzte Update wurde nicht installiert.";
        Info($"Das Update wurde NICHT installiert, du nutzt noch Version 0.5.{CurrentBuild}.\n\nOft blockiert ein Virenschutz (z. B. Norton) den Installer. Prüfe dessen Verlauf.\n\nProtokoll: {UpdateLog}");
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
        var tag = root.GetProperty("tag_name").GetString()!;
        int.TryParse(tag[(tag.LastIndexOf('.') + 1)..], out var build);
        var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
        return new(build, asset.GetProperty("browser_download_url").GetString()!, digest);
    }

    async Task UpdateAsync(TextBlock status, TextBlock steps, ProgressBar bar)
    {
        steps.Text = Steps(0);
        status.Text = "Suche …";
        using var http = Client();
        var release = await LatestAsync(http);
        if (release.Build <= CurrentBuild)
        {
            steps.Text = Steps(-1);
            status.Text = $"✔  Du hast die neueste Version (0.5.{CurrentBuild}).";
            return;
        }

        // nicht in Temp: dort blockieren Schutzprogramme das Starten besonders oft
        Directory.CreateDirectory(Quarantine.Root);
        var file = Path.Combine(Quarantine.Root, "W-Defender-Update.exe");
        steps.Text = Steps(1);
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
                status.Text = $"{done / 1_000_000} von {total / 1_000_000} MB geladen";
            }
        }

        steps.Text = Steps(2);
        string hash;
        await using (var stream = File.OpenRead(file)) hash = Convert.ToHexString(await SHA256.HashDataAsync(stream));
        if (!release.Digest.Equals("sha256:" + hash, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(file);
            status.Text = "✖  Prüfsumme stimmt nicht, nichts wurde installiert.";
            return;
        }
        steps.Text = Steps(3);
        status.Text = $"Version 0.5.{release.Build} ist bereit.";
        if (!Confirm($"Version 0.5.{release.Build} jetzt installieren?\n\nDie App schließt sich, ein Fenster zeigt den Fortschritt, danach startet sie neu.")) return;

        File.WriteAllText(UpdateMarker, release.Build.ToString());
        ((App)System.Windows.Application.Current).ReleaseSingleInstance();
        // kurz warten bis die App beendet ist; Fehlermeldungen des Installers bleiben sichtbar
        var command = $"/c ping -n 3 127.0.0.1 >nul & start /wait \"\" \"{file}\" /SILENT /CLOSEAPPLICATIONS /LOG=\"{UpdateLog}\" & start \"\" \"{Environment.ProcessPath}\"";
        Process.Start(new ProcessStartInfo("cmd.exe", command) { CreateNoWindow = true, UseShellExecute = false });
        _exit = true;
        Close();
    }
}
