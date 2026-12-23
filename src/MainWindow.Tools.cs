using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace Windows11Defender;

public partial class MainWindow
{
    readonly List<FileSystemWatcher> _guards = new();
    readonly Queue<DateTime> _changes = new();
    DateTime _lastAlarm;

    // Warnt bei Massenänderungen. Erkennt NICHT den Prozess und blockiert nichts.
    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (_guards.Count > 0) return;
        foreach (var kind in new[] { Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.DesktopDirectory })
        {
            var folder = Environment.GetFolderPath(kind);
            if (!Directory.Exists(folder)) continue;
            var guard = new FileSystemWatcher(folder) { IncludeSubdirectories = true, InternalBufferSize = 65536 };
            guard.Changed += (_, _) => Dispatcher.BeginInvoke(CountChange);
            guard.Renamed += (_, _) => Dispatcher.BeginInvoke(CountChange);
            guard.Deleted += (_, _) => Dispatcher.BeginInvoke(CountChange);
            guard.EnableRaisingEvents = true;
            _guards.Add(guard);
        }
    }

    void CountChange()
    {
        var now = DateTime.Now;
        _changes.Enqueue(now);
        while (now - _changes.Peek() > TimeSpan.FromSeconds(10)) _changes.Dequeue();
        if (_changes.Count < 100 || now - _lastAlarm < TimeSpan.FromMinutes(5)) return;
        _lastAlarm = now;
        Write("WARNUNG: Sehr viele Dateiänderungen in kurzer Zeit");
        MessageBox.Show(this, "Über 100 Dateiänderungen in 10 Sekunden. Falls du das nicht selbst ausgelöst hast (Kopieren, Entpacken, Synchronisieren), trenne das Internet und prüfe den PC.", "Möglicher Ransomware-Angriff", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    async void ShowNetwork(object sender, RoutedEventArgs e)
    {
        var info = new ProcessStartInfo("netstat.exe", "-ano -p tcp") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        using var process = Process.Start(info)!;
        var output = await process.StandardOutput.ReadToEndAsync();
        foreach (var line in output.Split('\n'))
        {
            var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (p.Length < 5 || !int.TryParse(p[4], out var id) || p[2].StartsWith("0.0.0.0") || p[2].StartsWith("127.")) continue;
            string name;
            try { using var owner = Process.GetProcessById(id); name = owner.ProcessName; }
            catch (ArgumentException) { name = "beendet"; }
            Write($"Netzwerk: {name} (PID {id}) -> {p[2]} {p[3]}");
        }
    }

    void ShowAutostart(object sender, RoutedEventArgs e)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (key is null) continue;
            foreach (var name in key.GetValueNames()) Write($"Autostart: {name} = {key.GetValue(name)}");
        }
    }
}
