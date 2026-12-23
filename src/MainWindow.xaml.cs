using System.IO;
using System.Windows;
using Microsoft.Win32;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow : Window
{
    readonly DownloadMonitor _monitor;
    // vom Nutzer wiederhergestellte Dateien (gilt bis zum Beenden)
    readonly HashSet<string> _allowed = new();
    readonly SemaphoreSlim _gate = new(1);

    public MainWindow()
    {
        InitializeComponent();
        Refresh();
        _monitor = new DownloadMonitor(path => Dispatcher.InvokeAsync(() => CheckAsync(path)).Task.Unwrap());
        Closed += (_, _) => _monitor.Dispose();
    }

    async Task CheckAsync(string path)
    {
        await _gate.WaitAsync();
        try
        {
            var result = await Task.Run(() => FileAnalyzer.AnalyzeAsync(path));
            Write($"{result.Verdict}: {path}");
            if (_allowed.Contains(result.Sha256)) return;
            var details = $"{path}\n\n{string.Join("\n", result.Findings)}\n\n{DateTime.Now:g}";

            if (result.Verdict == Verdict.Bedrohung)
            {
                // erst isolieren, dann melden
                Quarantine.Add(result);
                Refresh();
                MessageBox.Show(this, "Die Datei wurde in Quarantäne verschoben.\n\n" + details, "SICHERHEITSWARNUNG", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else if (result.Verdict == Verdict.Verdaechtig)
            {
                var answer = MessageBox.Show(this, details + "\n\nIn Quarantäne verschieben? Bei 'Nein' bleibt die Datei liegen. Sie ist NICHT als sicher bestätigt.", "Verdächtige Datei", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer == MessageBoxResult.Yes) { Quarantine.Add(result); Refresh(); }
            }
        }
        catch (Exception ex)
        {
            Write($"FEHLER, Datei nicht geprüft oder nicht isoliert: {path} ({ex.Message})");
        }
        finally { _gate.Release(); }
    }

    void Write(string text)
    {
        var line = $"{DateTime.Now:g}  {text}";
        Log.Items.Insert(0, line);
        Directory.CreateDirectory(Quarantine.Root);
        File.AppendAllText(Path.Combine(Quarantine.Root, "verlauf.log"), line + Environment.NewLine);
    }

    void Refresh() => Items.ItemsSource = Quarantine.List().ToList();

    async Task ScanAsync(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var files = Directory.GetFiles(folder, "*", options);
        for (var i = 0; i < files.Length; i++)
        {
            Status.Text = $"Scan {i + 1}/{files.Length}: {Path.GetFileName(files[i])}";
            await CheckAsync(files[i]);
        }
        Status.Text = $"Scan beendet ({files.Length} Dateien). Überwachung aktiv.";
    }

    async void ScanDownloads(object sender, RoutedEventArgs e) =>
        await ScanAsync(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));

    async void ScanFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) == true) await ScanAsync(dialog.FolderName);
    }

    bool Confirm(string text) => MessageBox.Show(this, text, "Bitte bestätigen", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

    void Restore(object sender, RoutedEventArgs e)
    {
        if (Items.SelectedItem is not QuarantineItem item || !Confirm("Diese Datei kann gefährlich sein. Wirklich wiederherstellen?")) return;
        try
        {
            _allowed.Add(item.Sha256);
            Quarantine.Restore(item);
            Write($"Wiederhergestellt: {item.OriginalPath}");
        }
        catch (Exception ex) { Write($"Wiederherstellen fehlgeschlagen: {ex.Message}"); }
        Refresh();
    }

    void Remove(object sender, RoutedEventArgs e)
    {
        if (Items.SelectedItem is not QuarantineItem item || !Confirm("Endgültig löschen?")) return;
        Quarantine.Delete(item);
        Refresh();
    }
}
