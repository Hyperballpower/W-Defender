using System.IO;
using System.Security.Cryptography;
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
    readonly StackPanel _settings = new();
    Prefs _prefs = new();
    bool _moreBuilt;

    void BuildMore()
    {
        if (_moreBuilt) return;
        _moreBuilt = true;
        try { if (File.Exists(PrefsFile)) _prefs = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(PrefsFile)) ?? new(); }
        catch (JsonException) { }

        var dashboard = (Panel)((ScrollViewer)((TabItem)Tabs.Items[0]).Content).Content;
        dashboard.Children.Insert(dashboard.Children.Count - 1, _visuals);
        DrawVisuals();
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(Stats, (_, _) => DrawVisuals());
        BuildSettings();

        Tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != Tabs) return;
            if (Tabs.SelectedIndex == 0) DrawVisuals();
            if (_prefs.Animations && Tabs.SelectedContent is UIElement page)
                page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        };
        Closing += (_, e) => { if (!_prefs.CloseToTray) e.Cancel = false; };
        Loaded += (_, _) => Organize();
        Topmost = _prefs.OnTop;
        ApplyZoom();
        if (!_prefs.Monitor) { Live.IsChecked = false; ToggleLive(this, new RoutedEventArgs()); }
        ContentRendered += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            _guards.ForEach(g => g.EnableRaisingEvents = _prefs.Ransomware);
            if (_prefs.StartHidden) Hide();
        });
    }

    TabItem TabNamed(string name) => Tabs.Items.OfType<TabItem>()
        .First(t => t.Header is StackPanel s && s.Children.OfType<TextBlock>().Any(b => b.Text == name));

    // sortiert alles um: Schalter in die Einstellungen, weniger Tabs
    void Organize()
    {
        if (Live.Parent is FrameworkElement liveCard) liveCard.Visibility = Visibility.Collapsed;

        var guardTab = TabNamed("Wächter");
        var helper = (StackPanel)((ScrollViewer)guardTab.Content).Content;
        var guardCard = helper.Children.OfType<Border>().First();
        helper.Children.Remove(guardCard);
        _settings.Children.Insert(2, guardCard);
        ((TextBlock)helper.Children[0]).Text = "Sicherheits-Helfer";
        ((StackPanel)guardTab.Header).Children.OfType<TextBlock>().Last().Text = "Helfer";
        helper.Children.Add(PasswordCard());

        var tools = TabNamed("Werkzeuge");
        var top = (StackPanel)((DockPanel)tools.Content).Children[0];
        var daily = top.Children.OfType<CheckBox>().First();
        top.Children.Remove(daily);
        ((Panel)((Border)guardCard).Child).Children.Add(daily);

        var system = TabNamed("System");
        var content = (DockPanel)system.Content;
        system.Content = null;
        ((StackPanel)content.Children[0]).Children.RemoveAt(0);
        Exceptions.MaxHeight = 160;
        _settings.Children.Add(content);
        Tabs.Items.Remove(system);

        Tabs.Items.Remove(tools);
        Tabs.Items.Insert(Tabs.Items.Count - 1, tools);
        TabNamed("Einstellungen").Margin = new Thickness(0, 28, 0, 0);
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
        panel.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
        panel.Children.Add(content);
        return new Border { Style = (Style)FindResource("Card"), Child = panel };
    }

    static TextBlock Line(string text, string color = "#E8ECF6") => new() { Text = text, Foreground = Paint(color), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };

    // Sicherheitsring und Speicher nebeneinander
    void DrawVisuals()
    {
        if (_scan is not null) return;
        const string firewall = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile";
        (string Name, bool Ok)[] checks =
        {
            ("Überwachung", _monitor is not null),
            ("Microsoft Defender", System.Diagnostics.Process.GetProcessesByName("MsMpEng").Length > 0),
            ("Firewall", Registry.GetValue(firewall, "EnableFirewall", null) is 1),
            ("Kontensteuerung", Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", null) is 1)
        };
        var score = checks.Count(c => c.Ok) * 25;
        var color = score == 100 ? "#22A866" : score >= 50 ? "#FBBF24" : "#F87171";

        var list = new StackPanel();
        list.Children.Add(new TextBlock { Text = $"{score}%", FontSize = 34, FontWeight = FontWeights.Bold, Foreground = Paint(color) });
        list.Children.Add(new ProgressBar { Height = 8, Maximum = 100, Value = score, Margin = new Thickness(0, 4, 0, 12) });
        foreach (var (name, ok) in checks) list.Children.Add(Line($"{(ok ? "✔" : "✖")}  {name}", ok ? "#22A866" : "#F87171"));

        var drive = new DriveInfo(@"C:\");
        var storage = new StackPanel();
        storage.Children.Add(new TextBlock { Text = $"{drive.AvailableFreeSpace / 1_000_000_000} GB frei", FontSize = 34, FontWeight = FontWeights.Bold });
        storage.Children.Add(new ProgressBar { Height = 8, Maximum = drive.TotalSize, Value = drive.TotalSize - drive.AvailableFreeSpace, Margin = new Thickness(0, 4, 0, 12) });
        storage.Children.Add(Line($"von {drive.TotalSize / 1_000_000_000} GB auf C:", "#93A0C0"));

        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        var left = Card("Sicherheitscheck", list);
        left.Margin = new Thickness(0, 0, 12, 12);
        var right = Card("Speicher", storage);
        right.Margin = new Thickness(0, 0, 12, 12);
        grid.Children.Add(left);
        grid.Children.Add(right);
        _visuals.Children.Clear();
        _visuals.Children.Add(grid);
    }

    void BuildSettings()
    {
        _settings.Children.Add(new TextBlock { Text = "Einstellungen", Style = (Style)FindResource("H") });

        void Switch(Panel panel, string title, string help, bool value, Action<bool> set)
        {
            var box = new CheckBox { Content = title, IsChecked = value, Margin = new Thickness(0, 8, 0, 2), ToolTip = help };
            box.Click += (_, _) => { set(box.IsChecked == true); SavePrefs(); };
            panel.Children.Add(box);
        }
        Button Action(Panel panel, string text, Action run, string style = "Ghost")
        {
            var button = new Button { Content = text, Style = (Style)FindResource(style) };
            button.Click += (_, _) => run();
            panel.Children.Add(button);
            return button;
        }

        var protection = new StackPanel();
        Switch(protection, "Download-Überwachung", "Prüft neue Dateien automatisch", _prefs.Monitor, v => { _prefs.Monitor = v; Live.IsChecked = v; ToggleLive(this, new RoutedEventArgs()); });
        Switch(protection, "Ransomware-Warnung", "Meldet sehr viele Dateiänderungen", _prefs.Ransomware, v => { _prefs.Ransomware = v; _guards.ForEach(g => g.EnableRaisingEvents = v); });
        _settings.Children.Add(Card("Schutz", protection));

        var start = new StackPanel();
        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        Switch(start, "Mit Windows starten", "Startet bei der Anmeldung", run?.GetValue("Windows11Defender") is not null || File.Exists(Shortcut), v =>
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            File.Delete(Shortcut);
            if (v) key.SetValue("Windows11Defender", $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue("Windows11Defender", false);
        });
        Switch(start, "Versteckt starten", "Nur das Symbol neben der Uhr", _prefs.StartHidden, v => _prefs.StartHidden = v);
        Switch(start, "Beim Schließen weiterlaufen", "Aus: Das X beendet den Schutz", _prefs.CloseToTray, v => _prefs.CloseToTray = v);
        Switch(start, "Animationen", "Sanftes Einblenden", _prefs.Animations, v => _prefs.Animations = v);
        Switch(start, "Immer im Vordergrund", "Fenster bleibt oben", _prefs.OnTop, v => _prefs.OnTop = Topmost = v);
        var sizes = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        foreach (var (name, zoom) in new[] { ("Klein", 0.9), ("Normal", 1.0), ("Groß", 1.15) })
            Action(sizes, name, () => { _prefs.Zoom = zoom; ApplyZoom(); SavePrefs(); });
        start.Children.Add(sizes);
        _settings.Children.Add(Card("Verhalten und Darstellung", start));

        var care = new WrapPanel();
        Action(care, "Temp aufräumen", async () => await CleanTemp());
        Action(care, "Große Downloads", ShowLargeFiles);
        Action(care, "Bericht speichern", () =>
        {
            var dialog = new SaveFileDialog { FileName = "Sicherheitsbericht.txt", Filter = "Textdatei|*.txt" };
            if (dialog.ShowDialog(this) == true) File.WriteAllText(dialog.FileName, Stats.Text + "\n\n" + string.Join("\n", Log.Items.Cast<object>()));
        });
        Action(care, "Zurücksetzen", () =>
        {
            if (!Confirm("Alle Einstellungen auf Standard setzen? Quarantäne und Ausnahmen bleiben.")) return;
            foreach (var file in new[] { PrefsFile, AutoOff, StartOff, DailyFile }) File.Delete(file);
            Info("Die Standardwerte gelten nach einem Neustart der App.");
        });
        _settings.Children.Add(Card("Wartung", care));

        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock { Text = "\uE713", Style = (Style)FindResource("Icon") });
        header.Children.Add(new TextBlock { Text = "Einstellungen" });
        Tabs.Items.Add(new TabItem { Header = header, Content = new ScrollViewer { Content = _settings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
    }

    Border PasswordCard()
    {
        const string chars = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789!#$%&*+-?";
        var box = new TextBox { IsReadOnly = true, FontSize = 18, FontFamily = new FontFamily("Consolas"), Padding = new Thickness(10), Background = Paint("#0B1020"), Foreground = Paint("#E8ECF6"), Margin = new Thickness(0, 0, 0, 12) };
        void Create() => box.Text = new string(Enumerable.Range(0, 18).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
        Create();
        var buttons = new WrapPanel();
        var again = new Button { Content = "Neues Passwort" };
        again.Click += (_, _) => Create();
        var copy = new Button { Content = "Kopieren", Style = (Style)FindResource("Ghost") };
        copy.Click += (_, _) => Clipboard.SetText(box.Text);
        buttons.Children.Add(again);
        buttons.Children.Add(copy);
        var panel = new StackPanel();
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        return Card("Passwort-Generator", panel);
    }

    void ShowLargeFiles()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        if (!Directory.Exists(Downloads)) return;
        var files = new DirectoryInfo(Downloads).EnumerateFiles("*", options).OrderByDescending(f => f.Length).Take(12)
            .Select(f => $"{f.Length / 1_000_000} MB   {f.Name}").ToList();
        Info(files.Count == 0 ? "Der Download-Ordner ist leer." : "Größte Dateien in Downloads:\n\n" + string.Join("\n", files));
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
        Info($"{deleted} Dateien gelöscht.");
    }
}
