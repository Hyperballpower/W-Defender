using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow
{
    class Prefs
    {
        public bool Monitor { get; set; } = true;
        public bool Ransomware { get; set; } = true;
        public bool CloseToTray { get; set; } = true;
        public bool StartHidden { get; set; }
        public bool OnTop { get; set; }
        public bool Animations { get; set; } = true;
        public double Zoom { get; set; } = 1;
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string PrefsFile = Path.Combine(Quarantine.Root, "einstellungen.json");
    static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Windows 11 Defender.lnk");
    readonly StackPanel _visuals = new();
    Prefs _prefs = new();
    bool _moreBuilt;

    void BuildMore()
    {
        if (_moreBuilt) return;
        _moreBuilt = true;
        try { if (File.Exists(PrefsFile)) _prefs = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(PrefsFile)) ?? new(); }
        catch (JsonException) { }

        var dashboard = (Panel)((ScrollViewer)((TabItem)Tabs.Items[0]).Content).Content;
        dashboard.Children.Insert(3, _visuals);
        DrawVisuals();
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(Stats, (_, _) => DrawVisuals());
        BuildSettings();

        Tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != Tabs) return;
            if (Tabs.SelectedIndex == 0) DrawVisuals();
            if (_prefs.Animations && Tabs.SelectedContent is UIElement page)
                page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        };
        Closing += (_, e) => { if (!_prefs.CloseToTray) e.Cancel = false; };
        Topmost = _prefs.OnTop;
        ApplyZoom();
        if (!_prefs.Monitor) { Live.IsChecked = false; ToggleLive(this, new RoutedEventArgs()); }
        // erst nach dem ersten Zeichnen, dann existieren die Ransomware-Wächter
        ContentRendered += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            _guards.ForEach(g => g.EnableRaisingEvents = _prefs.Ransomware);
            if (_prefs.StartHidden) Hide();
        });
    }

    void ApplyZoom() => Tabs.LayoutTransform = new ScaleTransform(_prefs.Zoom, _prefs.Zoom);

    void SavePrefs()
    {
        Directory.CreateDirectory(Quarantine.Root);
        File.WriteAllText(PrefsFile, JsonSerializer.Serialize(_prefs));
    }

    Border Card(string title, UIElement content)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) });
        panel.Children.Add(content);
        return new Border { Style = (Style)FindResource("Card"), Child = panel };
    }

    static TextBlock Line(string text, string color = "#E8ECF6") => new() { Text = text, Foreground = Paint(color), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };

    // Sicherheitsring, 7-Tage-Diagramm und Speicherplatz
    void DrawVisuals()
    {
        // während eines Scans nicht bei jeder Datei neu zeichnen (bremst stark)
        if (_scan is not null) return;
        const string firewall = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile";
        (string Name, bool Ok)[] checks =
        {
            ("Download-Überwachung", _monitor is not null),
            ("Defender-Prozess", System.Diagnostics.Process.GetProcessesByName("MsMpEng").Length > 0),
            ("Firewall (öffentlich)", Registry.GetValue(firewall, "EnableFirewall", null) is 1),
            ("Benutzerkontensteuerung", Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", null) is 1)
        };
        var score = checks.Count(c => c.Ok) * 25;
        var color = score == 100 ? "#22A866" : score >= 50 ? "#FBBF24" : "#F87171";

        var ring = new Grid { Width = 130, Height = 130, Margin = new Thickness(0, 0, 28, 0) };
        ring.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = Paint("#26314F"), StrokeThickness = 13 });
        if (score > 0)
            ring.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Stroke = Paint(color), StrokeThickness = 13,
                StrokeDashArray = new DoubleCollection { Math.PI * 117 / 13 * score / 100, 100 },
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-90)
            });
        ring.Children.Add(new TextBlock { Text = $"{score}%", FontSize = 28, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        var list = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var (name, ok) in checks) list.Children.Add(Line($"{(ok ? "✔" : "✖")}  {name}", ok ? "#22A866" : "#F87171"));
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(ring);
        row.Children.Add(list);

        var days = Enumerable.Range(0, 7).Select(i => DateTime.Today.AddDays(i - 6)).ToList();
        var log = Path.Combine(Quarantine.Root, "verlauf.log");
        var hits = (File.Exists(log) ? File.ReadAllLines(log) : Array.Empty<string>())
            .Where(l => l.Contains("  Bedrohung: ") || l.Contains("  Verdaechtig: "))
            .Select(l => DateTime.TryParse(l.Split("  ")[0], out var d) ? d.Date : DateTime.MinValue).ToList();
        var max = Math.Max(1, days.Max(d => hits.Count(h => h == d)));
        var chart = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Height = 130 };
        foreach (var day in days)
        {
            var count = hits.Count(h => h == day);
            var bar = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            bar.Children.Add(new TextBlock { Text = count.ToString(), HorizontalAlignment = HorizontalAlignment.Center });
            bar.Children.Add(new Border { Height = 4 + 80.0 * count / max, Width = 26, CornerRadius = new CornerRadius(5), Background = Paint(count > 0 ? "#FBBF24" : "#3B6EF6") });
            bar.Children.Add(new TextBlock { Text = day.ToString("ddd"), Foreground = Paint("#93A0C0"), HorizontalAlignment = HorizontalAlignment.Center });
            chart.Children.Add(bar);
        }

        var drive = new DriveInfo(@"C:\");
        var storage = new StackPanel();
        storage.Children.Add(new ProgressBar { Height = 14, Maximum = drive.TotalSize, Value = drive.TotalSize - drive.AvailableFreeSpace });
        storage.Children.Add(Line($"{drive.AvailableFreeSpace / 1_000_000_000} GB frei von {drive.TotalSize / 1_000_000_000} GB", "#93A0C0"));

        _visuals.Children.Clear();
        _visuals.Children.Add(Card("Sicherheitscheck", row));
        _visuals.Children.Add(Card("Funde der letzten 7 Tage", chart));
        _visuals.Children.Add(Card("Laufwerk C:", storage));
    }

    void BuildSettings()
    {
        var page = new StackPanel();
        page.Children.Add(new TextBlock { Text = "Einstellungen", Style = (Style)FindResource("H") });

        CheckBox Switch(Panel panel, string title, string help, bool value, Action<bool> set)
        {
            var box = new CheckBox { Content = title, IsChecked = value, Margin = new Thickness(0, 8, 0, 2) };
            box.Click += (_, _) => { set(box.IsChecked == true); SavePrefs(); };
            panel.Children.Add(box);
            panel.Children.Add(Line(help, "#93A0C0"));
            return box;
        }

        var protection = new StackPanel();
        Switch(protection, "Download-Überwachung beim Start", "Prüft neue Dateien automatisch.", _prefs.Monitor, v => { _prefs.Monitor = v; Live.IsChecked = v; ToggleLive(this, new RoutedEventArgs()); });
        Switch(protection, "Ransomware-Warnung", "Meldet sehr viele Dateiänderungen in kurzer Zeit.", _prefs.Ransomware, v => { _prefs.Ransomware = v; _guards.ForEach(g => g.EnableRaisingEvents = v); });
        page.Children.Add(Card("Schutz", protection));

        var start = new StackPanel();
        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        Switch(start, "Mit Windows starten", "Startet die App bei der Anmeldung.", run?.GetValue("Windows11Defender") is not null || File.Exists(Shortcut), v =>
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            File.Delete(Shortcut);
            if (v) key.SetValue("Windows11Defender", $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue("Windows11Defender", false);
        });
        Switch(start, "Versteckt starten", "Nur das Symbol neben der Uhr anzeigen.", _prefs.StartHidden, v => _prefs.StartHidden = v);
        Switch(start, "Beim Schließen weiterlaufen", "Aus: Das X beendet die App und damit den Schutz.", _prefs.CloseToTray, v => _prefs.CloseToTray = v);
        page.Children.Add(Card("Start und Verhalten", start));

        var look = new StackPanel();
        Switch(look, "Animationen", "Sanftes Einblenden beim Seitenwechsel.", _prefs.Animations, v => _prefs.Animations = v);
        Switch(look, "Immer im Vordergrund", "Fenster bleibt über anderen Fenstern.", _prefs.OnTop, v => _prefs.OnTop = Topmost = v);
        var sizes = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var (name, zoom) in new[] { ("Klein", 0.9), ("Normal", 1.0), ("Groß", 1.15) })
        {
            var button = new Button { Content = name, Style = (Style)FindResource("Ghost") };
            button.Click += (_, _) => { _prefs.Zoom = zoom; ApplyZoom(); SavePrefs(); };
            sizes.Children.Add(button);
        }
        look.Children.Add(sizes);
        page.Children.Add(Card("Darstellung", look));

        var care = new WrapPanel();
        var clean = new Button { Content = "Alte Temp-Dateien aufräumen" };
        clean.Click += async (_, _) => await CleanTemp();
        var report = new Button { Content = "Bericht speichern", Style = (Style)FindResource("Ghost") };
        report.Click += (_, _) =>
        {
            var dialog = new SaveFileDialog { FileName = "Sicherheitsbericht.txt", Filter = "Textdatei|*.txt" };
            if (dialog.ShowDialog(this) == true) File.WriteAllText(dialog.FileName, Stats.Text + "\n\n" + string.Join("\n", Log.Items.Cast<object>()));
        };
        care.Children.Add(clean);
        care.Children.Add(report);
        page.Children.Add(Card("Wartung", care));

        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock { Text = "\uE713", Style = (Style)FindResource("Icon") });
        header.Children.Add(new TextBlock { Text = "Einstellungen" });
        Tabs.Items.Add(new TabItem { Header = header, Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
    }

    async Task CleanTemp()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var old = await Task.Run(() => new DirectoryInfo(Path.GetTempPath()).EnumerateFiles("*", options)
            .Where(f => f.LastWriteTime < DateTime.Now.AddDays(-7)).ToList());
        if (!Confirm($"{old.Count} Temp-Dateien, älter als 7 Tage ({old.Sum(f => f.Length) / 1_000_000} MB), endgültig löschen?")) return;
        var deleted = 0;
        foreach (var file in old)
        {
            try { file.Delete(); deleted++; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        Write($"Aufgeräumt: {deleted} von {old.Count} Temp-Dateien gelöscht");
        MessageBox.Show(this, $"{deleted} Dateien gelöscht.");
    }
}
