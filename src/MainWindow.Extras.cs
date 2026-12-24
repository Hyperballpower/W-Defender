using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow
{
    record Running(int Id, string Name, long Memory, string Path, bool Flagged)
    {
        public override string ToString() => $"{(Flagged ? "⚠ AUFFÄLLIG  " : "")}{Name} (PID {Id}), {Memory / 1048576} MB\n{Path}";
    }

    static readonly string DailyFile = System.IO.Path.Combine(Quarantine.Root, "tagesscan.txt");
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    readonly ListBox _processes = new();
    HashSet<string> _drives = new();
    bool _toolsBuilt;

    void BuildTools()
    {
        if (_toolsBuilt) return;
        _toolsBuilt = true;
        Title = "Windows 11 Defender 0.4";

        var top = new StackPanel();
        top.Children.Add(new TextBlock { Text = "Werkzeuge", Style = (Style)FindResource("H") });
        var daily = new CheckBox { Content = "Täglicher Schnellscan (solange die App läuft)", IsChecked = File.Exists(DailyFile), Margin = new Thickness(0, 0, 0, 16) };
        daily.Click += (_, _) =>
        {
            Directory.CreateDirectory(Quarantine.Root);
            if (daily.IsChecked == true) File.WriteAllText(DailyFile, "");
            else File.Delete(DailyFile);
        };
        top.Children.Add(daily);

        var buttons = new WrapPanel();
        void Add(string text, Func<Task> action)
        {
            var button = new Button { Content = text };
            button.Click += async (_, _) => await action();
            buttons.Children.Add(button);
        }
        Add("Prozesse prüfen", LoadProcesses);
        Add("Prozess beenden", EndProcess);
        Add("Datei bei VirusTotal nachschlagen", LookupHash);
        Add("Nach Update suchen", CheckUpdate);
        Add("Protokollordner öffnen", () => { Directory.CreateDirectory(Quarantine.Root); OpenShell(Quarantine.Root); return Task.CompletedTask; });
        top.Children.Add(buttons);

        var panel = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);
        panel.Children.Add(_processes);
        Tabs.Items.Add(new TabItem { Header = "Werkzeuge", Content = panel });

        _drives = Removable();
        _timer.Tick += async (_, _) => await Tick();
        _timer.Start();
    }

    static HashSet<string> Removable() => DriveInfo.GetDrives()
        .Where(d => d.DriveType == DriveType.Removable && d.IsReady)
        .Select(d => d.RootDirectory.FullName).ToHashSet();

    // neue USB-Laufwerke und fälligen Tagesscan prüfen
    async Task Tick()
    {
        if (_scan is not null) return;
        var now = Removable();
        var added = now.Except(_drives).ToList();
        _drives = now;
        if (added.Count > 0 && _monitor is not null)
        {
            Notify("USB-Laufwerk erkannt, Scan startet");
            await ScanAsync(added, false);
        }
        else if (File.Exists(DailyFile) && File.ReadAllText(DailyFile) != DateTime.Today.ToString("yyyy-MM-dd"))
        {
            File.WriteAllText(DailyFile, DateTime.Today.ToString("yyyy-MM-dd"));
            QuickScan(this, new RoutedEventArgs());
        }
    }

    // auffällig = läuft aus Temp/AppData und hat keine gültige eingebettete Signatur
    async Task LoadProcesses() => _processes.ItemsSource = await Task.Run(() =>
    {
        var list = new List<Running>();
        var temp = System.IO.Path.GetTempPath();
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    var path = process.MainModule?.FileName ?? "";
                    var flagged = (path.StartsWith(temp, StringComparison.OrdinalIgnoreCase) || path.StartsWith(appData, StringComparison.OrdinalIgnoreCase))
                        && Signature.Check(path).Text != "Signatur gültig";
                    list.Add(new Running(process.Id, process.ProcessName, process.WorkingSet64, path, flagged));
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            }
        }
        return list.OrderByDescending(p => p.Flagged).ThenByDescending(p => p.Memory).ToList();
    });

    async Task EndProcess()
    {
        if (_processes.SelectedItem is not Running item) { Info("Wähle zuerst einen Prozess aus der Liste."); return; }
        if (!Confirm($"{item.Name} beenden? Nicht gespeicherte Daten gehen verloren.")) return;
        try
        {
            using var process = Process.GetProcessById(item.Id);
            process.Kill();
            Write($"Prozess beendet: {item.Name} ({item.Path})");
        }
        catch (Exception ex) { Info("Beenden nicht möglich: " + ex.Message); }
        await Task.Delay(500);
        await LoadProcesses();
    }

    // sendet nur den Hash, nie die Datei, und nur nach Bestätigung
    async Task LookupHash()
    {
        var dialog = new OpenFileDialog();
        if (dialog.ShowDialog(this) != true) return;
        await using var stream = File.OpenRead(dialog.FileName);
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream)).ToLowerInvariant();
        if (Confirm($"SHA-256:\n{hash}\n\nDiesen Hash im Browser bei VirusTotal nachschlagen? Die Datei wird nicht hochgeladen."))
            OpenShell("https://www.virustotal.com/gui/file/" + hash);
    }

    // vergleicht das Veröffentlichungsdatum mit dem Baudatum der installierten exe
    async Task CheckUpdate()
    {
        try
        {
            using var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Windows11Defender");
            using var json = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/Hyperballpower/Windows-11-Defender/releases/latest"));
            var tag = json.RootElement.GetProperty("tag_name").GetString();
            var published = json.RootElement.GetProperty("published_at").GetDateTime().ToUniversalTime();
            if (published <= File.GetLastWriteTimeUtc(Environment.ProcessPath!).AddMinutes(3)) Info($"Du hast die neueste Version ({tag}).");
            else if (Confirm($"Neue Version {tag} verfügbar. Download-Seite öffnen?"))
                OpenShell("https://github.com/Hyperballpower/Windows-11-Defender/releases/latest");
        }
        catch (Exception ex) { Info("Update-Prüfung fehlgeschlagen: " + ex.Message); }
    }

    static void OpenShell(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
}
