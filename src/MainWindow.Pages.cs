using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow
{
    static readonly string NoSplash = Path.Combine(Quarantine.Root, "ladebildschirm.aus");
    static readonly string StartScan = Path.Combine(Quarantine.Root, "startscan.an");
    bool _pagesBuilt;

    internal void BuildPages()
    {
        if (_pagesBuilt) return;
        _pagesBuilt = true;
        if (!File.Exists(NoSplash)) Splash();
        QuarantinePage();
        ActivityPage();
        CheckPage();
        HelperPage();
        MoreSettings();
        if (File.Exists(StartScan)) QuickScan(this, new RoutedEventArgs());
    }

    void Splash()
    {
        var bar = new ProgressBar { Width = 320, Height = 8, Maximum = 100, Margin = new Thickness(0, 28, 0, 14) };
        var box = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var source = new BitmapImage(new Uri("pack://application:,,,/logo.png"));
        int w = source.PixelWidth, h = source.PixelHeight;
        box.Children.Add(new Image { Width = 140, Height = 140, Source = new CroppedBitmap(source, new Int32Rect((int)(w * 0.0646), (int)(h * 0.0574), (int)(w * 0.8708), (int)(h * 0.874))) });
        box.Children.Add(new TextBlock { Text = "W Defender", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Paint("#FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) });
        box.Children.Add(bar);
        box.Children.Add(new TextBlock { Text = "Schutz wird gestartet …", Foreground = Paint("#93A0C0"), HorizontalAlignment = HorizontalAlignment.Center });
        var overlay = new Grid { Background = Paint("#0B1020") };
        overlay.Children.Add(box);

        var content = (UIElement)Content;
        Content = null;
        var root = new Grid();
        root.Children.Add(content);
        root.Children.Add(overlay);
        Content = root;

        var load = new DoubleAnimation(0, 100, TimeSpan.FromSeconds(1.8)) { EasingFunction = new SineEase() };
        load.Completed += (_, _) =>
        {
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
            fade.Completed += (_, _) => root.Children.Remove(overlay);
            overlay.BeginAnimation(OpacityProperty, fade);
        };
        bar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, load);
    }

    static void Rename(TabItem tab, string name) => ((StackPanel)tab.Header).Children.OfType<TextBlock>().Last().Text = name;

    // Karte mit grossem Symbol, Titel und Erklaerung
    Border InfoCard(string glyph, string color, string title, string text)
    {
        var words = new StackPanel();
        words.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        words.Children.Add(Line(text, "#93A0C0"));
        var icon = new TextBlock { Text = glyph, Style = (Style)FindResource("Icon"), FontSize = 34, Foreground = Paint(color), Margin = new Thickness(0, 0, 18, 0) };
        var row = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(words);
        return new Border { Style = (Style)FindResource("Card"), Padding = new Thickness(18), Margin = new Thickness(0, 0, 0, 12), Child = row };
    }

    Button Tile(string glyph, string color, string title, string text, Action run)
    {
        var panel = new StackPanel { Width = 190 };
        panel.Children.Add(new TextBlock { Text = glyph, FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 32, Foreground = Paint(color) });
        panel.Children.Add(new TextBlock { Text = title, FontSize = 15, Margin = new Thickness(0, 8, 0, 4), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = text, FontWeight = FontWeights.Normal, FontSize = 12, Foreground = Paint("#93A0C0"), TextWrapping = TextWrapping.Wrap });
        var button = new Button { Content = panel, Background = Paint("#1B2541"), Margin = new Thickness(0, 0, 12, 12), VerticalContentAlignment = VerticalAlignment.Top };
        button.Click += (_, _) => run();
        return button;
    }

    void QuarantinePage()
    {
        var page = (DockPanel)TabNamed("Quarantäne").Content;
        var state = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
        var head = new StackPanel();
        head.Children.Add(InfoCard("\uE72E", "#A78BFA", "Das Gefängnis für gefährliche Dateien", "Hier eingesperrte Dateien können nicht starten. Du kannst sie ansehen, zurückholen oder löschen."));
        head.Children.Add(state);
        DockPanel.SetDock(head, Dock.Top);
        page.Children.Insert(1, head);
        Items.ItemTemplate = (DataTemplate)XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Border Background='#222D4D' CornerRadius='10' Padding='14' Margin='0,3' BorderBrush='#F87171' BorderThickness='4,0,0,0'><StackPanel><TextBlock Text='{Binding OriginalPath}' FontWeight='SemiBold' TextWrapping='Wrap'/><TextBlock Text='{Binding Reason}' Foreground='#FBBF24' TextWrapping='Wrap' Margin='0,4'/><TextBlock Text='{Binding Date}' Foreground='#93A0C0' FontSize='12'/></StackPanel></Border></DataTemplate>");
        Items.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        void Update()
        {
            state.Text = Items.Items.Count == 0 ? "✔  Alles sauber, nichts eingesperrt" : $"{Items.Items.Count} Datei(en) eingesperrt";
            state.Foreground = Paint(Items.Items.Count == 0 ? "#22A866" : "#FBBF24");
        }
        ((INotifyCollectionChanged)Items.Items).CollectionChanged += (_, _) => Update();
        Update();
    }

    void ActivityPage()
    {
        var tab = TabNamed("Verlauf");
        Rename(tab, "Aktivität");
        var page = (DockPanel)tab.Content;
        ((TextBlock)page.Children[0]).Text = "Was passiert auf deinem PC?";
        page.Children.RemoveAt(1);
        var results = new WrapPanel();
        void Result(string glyph, string color, string title, string text)
        {
            var card = InfoCard(glyph, color, title, text);
            card.Width = 370;
            card.Margin = new Thickness(0, 0, 12, 12);
            results.Children.Add(card);
        }
        var tiles = new WrapPanel();
        tiles.Children.Add(Tile("\uE774", "#22D3EE", "Wer ist im Internet?", "Zeigt Programme, die gerade Daten senden oder empfangen.", async () =>
        {
            var info = new ProcessStartInfo("netstat.exe", "-ano -p tcp") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using var netstat = Process.Start(info)!;
            var lines = (await netstat.StandardOutput.ReadToEndAsync()).Split('\n')
                .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Where(p => p.Length >= 5 && !p[2].StartsWith("0.0.0.0") && !p[2].StartsWith("127.") && int.TryParse(p[4], out _));
            results.Children.Clear();
            // PID 0 sind auslaufende Verbindungen ohne Programm ("Idle")
            foreach (var group in lines.GroupBy(p => int.Parse(p[4])).Where(g => g.Key != 0))
            {
                string name;
                try { using var owner = Process.GetProcessById(group.Key); name = owner.ProcessName; }
                catch (ArgumentException) { continue; }
                Result("\uE774", "#22D3EE", name, $"{group.Count()} Verbindung(en)\n" + string.Join("\n", group.Take(3).Select(p => p[2])));
            }
            if (results.Children.Count == 0) Result("\uE73E", "#22A866", "Gerade ruhig", "Kein Programm hat im Moment eine Verbindung nach außen.");
        }));
        tiles.Children.Add(Tile("\uE7E8", "#FBBF24", "Was startet mit Windows?", "Zeigt Programme, die beim Anmelden von selbst starten.", () =>
        {
            results.Children.Clear();
            foreach (var (id, value) in ReadAutostart())
            {
                var part = id.Split('|', 2);
                Result("\uE7E8", "#FBBF24", Path.GetFileName(part[1]), (part[0] == "HKLM" ? "Für alle Benutzer" : "Für dein Konto") + "\n" + value);
            }
        }));
        var top = new StackPanel();
        top.Children.Add(tiles);
        top.Children.Add(new ScrollViewer { Content = results, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        top.Children.Add(new TextBlock { Text = "Meldungen von W Defender", FontSize = 16, Margin = new Thickness(0, 6, 0, 10) });
        DockPanel.SetDock(top, Dock.Top);
        page.Children.Insert(1, top);
    }

    void CheckPage()
    {
        var tab = TabNamed("Werkzeuge");
        Rename(tab, "PC-Check");
        var top = (StackPanel)((DockPanel)tab.Content).Children[0];
        ((TextBlock)top.Children[0]).Text = "PC-Check";
        top.Children.RemoveRange(1, top.Children.Count - 1);
        var tiles = new WrapPanel();
        tiles.Children.Add(Tile("\uE9D9", "#5B8CFF", "Laufende Programme", "Liste aller Programme. Auffällige stehen oben.", async () => await LoadProcesses()));
        tiles.Children.Add(Tile("\uE711", "#F87171", "Programm beenden", "Erst in der Liste anklicken, dann hier.", async () => await EndProcess()));
        tiles.Children.Add(Tile("\uE721", "#A78BFA", "Datei nachschlagen", "Fragt bei VirusTotal nach, ohne die Datei hochzuladen.", async () => await LookupHash()));
        tiles.Children.Add(Tile("\uE895", "#22A866", "Update suchen", "Gibt es eine neuere Version von W Defender?", async () => await CheckUpdate()));
        top.Children.Add(tiles);
    }

    void HelperPage()
    {
        var tab = TabNamed("Helfer");
        Rename(tab, "Link & Passwort");
        var page = (StackPanel)((ScrollViewer)tab.Content).Content;
        ((TextBlock)page.Children[0]).Text = "Link & Passwort";
        page.Children.Insert(1, InfoCard("\uE8D7", "#F472B6", "Zwei Helfer für das Internet", "Oben prüfst du, ob ein Link verdächtig aussieht, bevor du ihn anklickst. Unten bekommst du ein starkes Passwort für neue Konten."));
    }

    void MoreSettings()
    {
        var start = new StackPanel();
        void Marker(string title, string file, bool onWhenExists)
        {
            var box = new CheckBox { Content = title, IsChecked = File.Exists(file) == onWhenExists, Margin = new Thickness(0, 8, 0, 2) };
            box.Click += (_, _) =>
            {
                Directory.CreateDirectory(Quarantine.Root);
                if ((box.IsChecked == true) == onWhenExists) File.WriteAllText(file, "");
                else File.Delete(file);
            };
            start.Children.Add(box);
        }
        Marker("Ladebildschirm beim Öffnen", NoSplash, false);
        Marker("Bei jedem Start einen Schnellscan machen", StartScan, true);
        _settings.Children.Add(Card("Start-Extras", start));

        var data = new WrapPanel();
        data.Children.Add(Tile("\uE74D", "#F87171", "Meldungen leeren", "Löscht das Protokoll.", () =>
        {
            if (!Confirm("Alle Meldungen löschen?")) return;
            File.Delete(Path.Combine(Quarantine.Root, "verlauf.log"));
            Log.Items.Clear();
        }));
        data.Children.Add(Tile("\uE8B7", "#FBBF24", "Datenordner", "Öffnet Protokoll und Einstellungen.", () => { Directory.CreateDirectory(Quarantine.Root); OpenShell(Quarantine.Root); }));
        _settings.Children.Add(Card("Deine Daten", data));
        _settings.Children.Add(InfoCard("\uE946", "#5B8CFF", "Über W Defender", $"Stand: {File.GetLastWriteTime(Environment.ProcessPath!):d}. Ergänzt Microsoft Defender und ersetzt keinen Virenschutz."));
    }
}
