using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow
{
    static readonly string SnapshotFile = Path.Combine(Quarantine.Root, "autostart.json");
    static readonly string AutoOff = Path.Combine(Quarantine.Root, "autostartwaechter.aus");
    static readonly string StartOff = Path.Combine(Quarantine.Root, "programmwaechter.aus");
    readonly DispatcherTimer _guardTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    readonly HashSet<string> _warned = new(StringComparer.OrdinalIgnoreCase);
    HashSet<int> _pids = new();
    bool _guardBuilt, _checking;

    void BuildGuard()
    {
        if (_guardBuilt) return;
        _guardBuilt = true;

        var page = new StackPanel();
        page.Children.Add(new TextBlock { Text = "Wächter & Link-Prüfung", Style = (Style)FindResource("H") });

        var guards = new StackPanel();
        void Switch(string title, string help, string offFile)
        {
            var box = new CheckBox { Content = title, IsChecked = !File.Exists(offFile), Margin = new Thickness(0, 8, 0, 2) };
            box.Click += (_, _) =>
            {
                Directory.CreateDirectory(Quarantine.Root);
                if (box.IsChecked == true) File.Delete(offFile);
                else File.WriteAllText(offFile, "");
            };
            guards.Children.Add(box);
            guards.Children.Add(Line(help, "#93A0C0"));
        }
        Switch("Autostart-Wächter", "Meldet neue oder geänderte Programme, die mit Windows starten.", AutoOff);
        Switch("Programmstart-Wächter", "Meldet unsignierte Programme, die aus Temp oder Downloads starten. Sehr kurze Starts können unbemerkt bleiben.", StartOff);
        page.Children.Add(Card("Echtzeit-Wächter", guards));

        var link = new StackPanel();
        var input = new TextBox { FontSize = 15, Padding = new Thickness(10), Background = Paint("#0B1020"), Foreground = Paint("#E8ECF6"), CaretBrush = Paint("#E8ECF6"), BorderBrush = Paint("#26314F"), Margin = new Thickness(0, 0, 0, 12) };
        var output = Line("Füge einen Link ein. Er wird nicht geöffnet und nirgendwohin gesendet.", "#93A0C0");
        var button = new Button { Content = "Link prüfen", HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) =>
        {
            var reasons = LinkCheck.Check(input.Text.Trim());
            output.Text = reasons.Count == 0 ? "Keine typischen Warnzeichen gefunden. Das ist keine Garantie, dass die Seite sicher ist." : "Vorsicht:\n• " + string.Join("\n• ", reasons);
            output.Foreground = Paint(reasons.Count == 0 ? "#22A866" : "#FBBF24");
        };
        link.Children.Add(input);
        link.Children.Add(button);
        link.Children.Add(output);
        page.Children.Add(Card("Link-Prüfung", link));

        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock { Text = "\uE7B3", Style = (Style)FindResource("Icon") });
        header.Children.Add(new TextBlock { Text = "Wächter" });
        // vor den Einstellungen einordnen, diese bleiben ganz unten
        Tabs.Items.Insert(Tabs.Items.Count, new TabItem { Header = header, Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        var settings = Tabs.Items[Tabs.Items.Count - 2];
        Tabs.Items.Remove(settings);
        Tabs.Items.Add(settings);

        // Dateien und Ordner per Ziehen ins Fenster prüfen
        AllowDrop = true;
        Drop += async (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] items) return;
            var folders = items.Where(Directory.Exists).ToList();
            if (folders.Count > 0) await ScanAsync(folders, false);
            var files = items.Where(File.Exists).ToList();
            if (files.Count == 0) return;
            int before = _threats + _warnings, failed = 0;
            foreach (var file in files)
                if (!await CheckAsync(file, true)) failed++;
            MessageBox.Show(this, $"{files.Count - failed} Datei(en) geprüft, {_threats + _warnings - before} mit Fund, {failed} nicht prüfbar.");
        };

        _pids = Process.GetProcesses().Select(p => p.Id).ToHashSet();
        _guardTimer.Tick += async (_, _) =>
        {
            if (_checking) return;
            _checking = true;
            try
            {
                if (!File.Exists(AutoOff)) CheckAutostart();
                await CheckNewProcesses();
            }
            finally { _checking = false; }
        };
        _guardTimer.Start();
    }

    static Dictionary<string, string> ReadAutostart()
    {
        var entries = new Dictionary<string, string>();
        foreach (var (prefix, root) in new[] { ("HKCU", Registry.CurrentUser), ("HKLM", Registry.LocalMachine) })
        {
            using var key = root.OpenSubKey(RunKey);
            if (key is null) continue;
            foreach (var name in key.GetValueNames()) entries[$"{prefix}|{name}"] = key.GetValue(name)?.ToString() ?? "";
        }
        foreach (var folder in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.CommonStartup })
        {
            var path = Environment.GetFolderPath(folder);
            if (Directory.Exists(path))
                foreach (var file in Directory.GetFiles(path)) entries[$"Ordner|{file}"] = file;
        }
        return entries;
    }

    // vergleicht mit dem letzten Stand, auch über Neustarts hinweg
    void CheckAutostart()
    {
        var now = ReadAutostart();
        Dictionary<string, string>? before = null;
        try { if (File.Exists(SnapshotFile)) before = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SnapshotFile)); }
        catch (JsonException) { }
        Directory.CreateDirectory(Quarantine.Root);
        File.WriteAllText(SnapshotFile, JsonSerializer.Serialize(now));
        if (before is null) return;

        foreach (var (id, value) in now)
        {
            if (before.TryGetValue(id, out var old) && old == value) continue;
            if (id.Contains("Windows11Defender") || id.Contains("Windows 11 Defender")) continue;
            var name = id.Split('|', 2)[1];
            Write($"Verdaechtig: neuer Autostart-Eintrag {name} = {value}");
            Notify("Neuer Autostart-Eintrag: " + Path.GetFileName(name));
            if (!id.StartsWith("HKCU|")) continue;
            Open();
            if (Confirm($"Neues Programm im Autostart:\n\n{name}\n{value}\n\nEintrag entfernen? Bei 'Nein' bleibt er bestehen."))
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                key?.DeleteValue(name, false);
                Write($"Autostart-Eintrag entfernt: {name}");
            }
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetLongPathName(string path, StringBuilder longPath, uint size);

    // macht aus abgekürzten Pfaden (RUNNER~1) die lange Schreibweise, damit der Vergleich stimmt
    static string LongPath(string path)
    {
        var buffer = new StringBuilder(1024);
        var length = GetLongPathName(path, buffer, (uint)buffer.Capacity);
        return length > 0 && length < buffer.Capacity ? buffer.ToString() : path;
    }

    async Task CheckNewProcesses()
    {
        var processes = Process.GetProcesses();
        var added = processes.Where(p => !_pids.Contains(p.Id)).ToList();
        _pids = processes.Select(p => p.Id).ToHashSet();
        if (!File.Exists(StartOff))
        {
            foreach (var process in added)
            {
                string path;
                try { path = LongPath(process.MainModule?.FileName ?? ""); }
                catch (System.ComponentModel.Win32Exception) { continue; }
                catch (InvalidOperationException) { continue; }
                var risky = path.StartsWith(LongPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) || path.StartsWith(Downloads + "\\", StringComparison.OrdinalIgnoreCase);
                if (!risky || Excluded(path) || !_warned.Add(path)) continue;
                if (await Task.Run(() => Signature.Check(path).Text) == "Signatur gültig") continue;
                Write($"Verdaechtig: unsigniertes Programm gestartet: {path}");
                Notify("Unsigniertes Programm gestartet: " + Path.GetFileName(path));
            }
        }
        foreach (var process in processes) process.Dispose();
    }
}
