using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow : Window
{
    static readonly string[] Risky = { ".exe", ".msi", ".scr", ".com", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".jse", ".wsf", ".hta", ".lnk", ".zip", ".rar", ".7z", ".iso", ".docm", ".xlsm" };
    static readonly string ExceptionFile = Path.Combine(Quarantine.Root, "ausnahmen.txt");
    readonly HashSet<string> _allowed = new();
    readonly SemaphoreSlim _gate = new(1);
    readonly List<string> _exceptions = new();
    readonly System.Windows.Forms.NotifyIcon _tray = new() { Icon = System.Drawing.SystemIcons.Shield, Text = "Windows 11 Defender", Visible = true };
    DownloadMonitor? _monitor;
    CancellationTokenSource? _scan;
    int _checked, _threats, _warnings;
    string _lastScan = "noch keiner in dieser Sitzung";
    bool _exit;

    public MainWindow()
    {
        InitializeComponent();
        if (File.Exists(ExceptionFile)) _exceptions.AddRange(File.ReadAllLines(ExceptionFile));
        Exceptions.ItemsSource = _exceptions.ToList();
        _tray.ContextMenuStrip = new();
        _tray.ContextMenuStrip.Items.Add("Öffnen", null, (_, _) => Open());
        _tray.ContextMenuStrip.Items.Add("Beenden", null, (_, _) => { _exit = true; Close(); });
        _tray.DoubleClick += (_, _) => Open();
        Closed += (_, _) => { _monitor?.Dispose(); _tray.Dispose(); };
        Refresh();
        StartMonitor();
    }

    // Schließen minimiert in den Infobereich, der Schutz läuft weiter
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exit) { e.Cancel = true; Hide(); }
        base.OnClosing(e);
    }

    void Open() { Show(); WindowState = WindowState.Normal; Activate(); }

    void Notify(string text) => _tray.ShowBalloonTip(5000, "Windows 11 Defender", text, System.Windows.Forms.ToolTipIcon.Warning);

    void Info(string text) => MessageBox.Show(this, text, "Windows 11 Defender", MessageBoxButton.OK, MessageBoxImage.Information);

    void StartMonitor() => _monitor = new DownloadMonitor(path => Dispatcher.InvokeAsync(() => CheckAsync(path, true)).Task.Unwrap());

    void ToggleLive(object sender, RoutedEventArgs e)
    {
        _monitor?.Dispose();
        _monitor = null;
        if (Live.IsChecked == true) StartMonitor();
        Refresh();
    }

    bool Excluded(string path) => _exceptions.Any(x => path.StartsWith(x.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));

    // false = Datei konnte nicht geprüft werden
    async Task<bool> CheckAsync(string path, bool popup)
    {
        if (Excluded(path)) return true;
        ScanResult result;
        await _gate.WaitAsync();
        try
        {
            result = await Task.Run(() => FileAnalyzer.AnalyzeAsync(path));
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is ".exe" or ".msi" or ".dll" or ".scr")
            {
                var (text, tampered) = Signature.Check(path);
                result.Findings.Add(text);
                if (tampered && result.Verdict == Verdict.Unauffaellig) result = result with { Verdict = Verdict.Verdaechtig };
            }
            _checked++;
            if (result.Verdict == Verdict.Unauffaellig || _allowed.Contains(result.Sha256)) { Refresh(); return true; }
            Write($"{result.Verdict}: {path} ({string.Join("; ", result.Findings)})");
            if (result.Verdict == Verdict.Bedrohung)
            {
                _threats++;
                Quarantine.Add(result);
                Notify("Bedrohung in Quarantäne: " + Path.GetFileName(path));
            }
            else _warnings++;
            Refresh();
        }
        catch (Exception ex)
        {
            if (popup) Write($"FEHLER bei {path}: {ex.Message}");
            return false;
        }
        finally { _gate.Release(); }

        if (!popup) return true;
        // Dialoge erst nach Freigabe, damit weitere Prüfungen nicht warten
        var details = $"{path}\n\n{string.Join("\n", result.Findings)}\n\n{DateTime.Now:g}";
        Open();
        if (result.Verdict == Verdict.Bedrohung)
            MessageBox.Show(this, "Die Datei wurde in Quarantäne verschoben.\n\n" + details, "SICHERHEITSWARNUNG", MessageBoxButton.OK, MessageBoxImage.Error);
        else if (Confirm(details + "\n\nIn Quarantäne verschieben? Bei 'Nein' bleibt die Datei liegen. Sie ist NICHT als sicher bestätigt.") && File.Exists(path))
        {
            try { Quarantine.Add(result); }
            catch (Exception ex) { Info("Isolieren fehlgeschlagen: " + ex.Message); }
            Refresh();
        }
        return true;
    }

    void Write(string text)
    {
        var line = $"{DateTime.Now:g}  {text}";
        Log.Items.Insert(0, line);
        // ein gesperrtes Protokoll darf keine Prüfung abbrechen
        try
        {
            Directory.CreateDirectory(Quarantine.Root);
            File.AppendAllText(Path.Combine(Quarantine.Root, "verlauf.log"), line + Environment.NewLine);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void Refresh()
    {
        var items = Quarantine.List().ToList();
        Items.ItemsSource = items;
        var (text, color) = _monitor is null ? ("Schutz deaktiviert", "#F87171")
            : _threats > 0 ? ("Bedrohung erkannt und isoliert", "#F87171")
            : _warnings > 0 ? ("Aufmerksamkeit erforderlich", "#FBBF24")
            : ("Überwachung aktiv", "#4ADE80");
        Status.Text = text;
        Status.Foreground = (Brush)new BrushConverter().ConvertFromString(color)!;
        Stats.Text = $"Geprüfte Dateien: {_checked}\nBedrohungen: {_threats}\nWarnungen: {_warnings}\nIn Quarantäne: {items.Count}\nLetzter Scan: {_lastScan}\nAusnahmen: {_exceptions.Count}";
    }

    async Task ScanAsync(IEnumerable<string> roots, bool riskyOnly)
    {
        if (_scan is not null) { Info("Es läuft bereits ein Scan."); return; }
        _scan = new CancellationTokenSource();
        var token = _scan.Token;
        Tabs.SelectedIndex = 1;
        ScanButtons.IsEnabled = false;
        ScanInfo.Text = "Dateien werden gesammelt …";
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        try
        {
            var files = await Task.Run(() => roots.Where(Directory.Exists)
                .SelectMany(r => Directory.EnumerateFiles(r, "*", options))
                .TakeWhile(_ => !token.IsCancellationRequested)
                .Where(f => !riskyOnly || Risky.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .ToList());
            var watch = Stopwatch.StartNew();
            int failed = 0, before = _threats, warned = _warnings;
            Progress.Value = 0;
            Progress.Maximum = Math.Max(files.Count, 1);
            for (var i = 0; i < files.Count && !token.IsCancellationRequested; i++)
            {
                var left = i == 0 ? "…" : (watch.Elapsed * (files.Count - i) / i).ToString(@"hh\:mm\:ss");
                ScanInfo.Text = $"{i + 1} von {files.Count}\n{files[i]}\nBedrohungen: {_threats - before}\nVergangen: {watch.Elapsed:hh\\:mm\\:ss}, verbleibend ca. {left}";
                if (!await CheckAsync(files[i], false)) failed++;
                Progress.Value = i + 1;
            }
            _lastScan = $"{DateTime.Now:g}{(token.IsCancellationRequested ? " (abgebrochen)" : "")}";
            ScanInfo.Text = files.Count == 0 ? "Keine passenden Dateien zum Prüfen gefunden."
                : $"Scan {(token.IsCancellationRequested ? "abgebrochen" : "beendet")}. Bedrohungen: {_threats - before}, Warnungen: {_warnings - warned} (siehe Verlauf), nicht prüfbar: {failed}.";
            Write(ScanInfo.Text);
        }
        finally
        {
            _scan = null;
            ScanButtons.IsEnabled = true;
            Refresh();
        }
    }

    static string Downloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    async void QuickScan(object s, RoutedEventArgs e) => await ScanAsync(new[] { Downloads, Path.GetTempPath(), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Startup) }, true);
    async void FullScan(object s, RoutedEventArgs e) => await ScanAsync(new[] { @"C:\" }, true);
    async void ScanDownloads(object s, RoutedEventArgs e) => await ScanAsync(new[] { Downloads }, false);
    async void ScanUsb(object s, RoutedEventArgs e)
    {
        var drives = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady).Select(d => d.RootDirectory.FullName).ToList();
        if (drives.Count == 0) Info("Kein USB-Laufwerk gefunden.");
        else await ScanAsync(drives, false);
    }
    async void ScanFolder(object s, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) == true) await ScanAsync(new[] { dialog.FolderName }, false);
    }
    async void ScanFile(object s, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog();
        if (dialog.ShowDialog(this) != true) return;
        if (Excluded(dialog.FileName)) { Info("Diese Datei liegt in einem ausgeschlossenen Ordner und wurde nicht geprüft."); return; }
        var before = _threats + _warnings;
        if (!await CheckAsync(dialog.FileName, true)) Info("Die Datei konnte nicht geprüft werden. Details stehen im Verlauf.");
        else if (_threats + _warnings == before) Info("Keine Auffälligkeiten gefunden. Das ist keine Garantie, dass die Datei sicher ist.");
    }
    void Cancel(object s, RoutedEventArgs e) => _scan?.Cancel();

    bool Confirm(string text) => MessageBox.Show(this, text, "Bitte bestätigen", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

    void Details(object s, RoutedEventArgs e)
    {
        if (Items.SelectedItem is QuarantineItem i)
            MessageBox.Show(this, $"{i.OriginalPath}\n\n{i.Reason}\n\nSHA-256: {i.Sha256}\n{i.Date:g}", "Details");
    }

    void Restore(object s, RoutedEventArgs e)
    {
        if (Items.SelectedItem is not QuarantineItem item || !Confirm("Diese Datei kann gefährlich sein. Wirklich wiederherstellen?")) return;
        try
        {
            _allowed.Add(item.Sha256);
            Quarantine.Restore(item);
            Write($"Wiederhergestellt: {item.OriginalPath}");
        }
        catch (Exception ex) { Info("Wiederherstellen fehlgeschlagen: " + ex.Message); }
        Refresh();
    }

    void Remove(object s, RoutedEventArgs e)
    {
        if (Items.SelectedItem is not QuarantineItem item || !Confirm("Endgültig löschen?")) return;
        Quarantine.Delete(item);
        Refresh();
    }

    void SaveExceptions()
    {
        Directory.CreateDirectory(Quarantine.Root);
        File.WriteAllLines(ExceptionFile, _exceptions);
        Exceptions.ItemsSource = _exceptions.ToList();
        Refresh();
    }

    void AddException(object s, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) != true || !Confirm($"{dialog.FolderName} nicht mehr prüfen?")) return;
        _exceptions.Add(dialog.FolderName);
        Write($"Ausnahme hinzugefügt: {dialog.FolderName}");
        SaveExceptions();
    }

    void RemoveException(object s, RoutedEventArgs e)
    {
        if (Exceptions.SelectedItem is string folder && _exceptions.Remove(folder)) SaveExceptions();
    }

    void SystemCheck(object s, RoutedEventArgs e)
    {
        static string State(object? value) => value is int v ? (v == 1 ? "an" : "AUS") : "unbekannt";
        const string policy = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\";
        SystemInfo.Text = $"Defender-Prozess: {(Process.GetProcessesByName("MsMpEng").Length > 0 ? "läuft" : "nicht gefunden")}\n"
            + $"Firewall privat: {State(Registry.GetValue(policy + "StandardProfile", "EnableFirewall", null))}\n"
            + $"Firewall öffentlich: {State(Registry.GetValue(policy + "PublicProfile", "EnableFirewall", null))}\n"
            + $"Benutzerkontensteuerung: {State(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", null))}";
    }
}
