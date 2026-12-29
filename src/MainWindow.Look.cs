using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Windows11Defender;

public partial class MainWindow
{
    bool _lookBuilt;

    internal void BuildLook()
    {
        if (_lookBuilt) return;
        _lookBuilt = true;
        NewSplash();

        // Startseite wie ein Sicherheitscenter: Status oben, darunter ein Feld je Bereich
        var page = (StackPanel)((ScrollViewer)((TabItem)Tabs.Items[0]).Content).Content;
        var hero = page.Children.OfType<Border>().First();
        page.Children.Clear();
        var areas = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        var summary = Line("", "#93A0C0");
        page.Children.Add(new TextBlock { Text = "Sicherheit auf einen Blick", Style = (Style)FindResource("H") });
        page.Children.Add(hero);
        page.Children.Add(new TextBlock { Text = "SCHUTZBEREICHE", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Paint("#93A0C0"), Margin = new Thickness(2, 6, 0, 10) });
        page.Children.Add(areas);
        page.Children.Add(summary);
        page.Children.Add(Line("F5 Schnellscan  ·  Esc abbrechen  ·  Strg+1 bis 7 Seite wechseln", "#5F6C8F"));

        void Area(string glyph, string title, string state, bool ok, int tab)
        {
            var color = ok ? "#22A866" : "#FBBF24";
            var panel = new StackPanel { Width = 190 };
            var head = new DockPanel();
            var mark = new TextBlock { Text = ok ? "\uE73E" : "\uE7BA", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 18, Foreground = Paint(color), HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(mark, Dock.Right);
            head.Children.Add(mark);
            head.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 30, Foreground = Paint("#5B8CFF") });
            panel.Children.Add(head);
            panel.Children.Add(new TextBlock { Text = title, FontSize = 16, Margin = new Thickness(0, 14, 0, 4), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock { Text = state, FontSize = 12, FontWeight = FontWeights.Normal, Foreground = Paint(color), TextWrapping = TextWrapping.Wrap });
            var button = new Button { Content = panel, Background = Paint("#151D33"), Margin = new Thickness(0, 0, 12, 12), MinHeight = 130 };
            AutomationProperties.SetName(button, title);
            button.Click += (_, _) => Tabs.SelectedIndex = tab;
            areas.Children.Add(button);
        }

        void Draw()
        {
            // während eines Scans nicht ständig neu bauen, aber beim ersten Mal immer
            if (_scan is not null && areas.Children.Count > 0) return;
            var locked = Items.Items.Count;
            var firewall = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile", "EnableFirewall", null) is 1;
            areas.Children.Clear();
            Area("\uE721", "Virenscanner", "Letzter Scan: " + _lastScan, true, 1);
            Area("\uEA18", "Echtzeitschutz", _monitor is not null ? "Aktiv" : "Ausgeschaltet", _monitor is not null, 6);
            Area("\uE72E", "Quarantäne", locked == 0 ? "Leer" : $"{locked} Datei(en) eingesperrt", locked == 0, 2);
            Area("\uE774", "Netzwerk & Autostart", "Ansehen, was gerade läuft", true, 3);
            Area("\uE8D7", "Link & Passwort", "Links prüfen, Passwort erzeugen", true, 4);
            Area("\uE9D9", "PC-Check", firewall ? "Firewall an" : "Firewall AUS", firewall, 5);
            summary.Text = $"In dieser Sitzung geprüft: {_checked}   ·   Bedrohungen: {_threats}   ·   Warnungen: {_warnings}";
        }
        Draw();
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(Stats, (_, _) => Draw());
        Tabs.SelectionChanged += (_, e) => { if (e.Source == Tabs && Tabs.SelectedIndex == 0) Draw(); };
    }

    // ersetzt den einfachen Ladebildschirm durch drehende Ringe um das Logo
    void NewSplash()
    {
        if (File.Exists(NoSplash) || Content is not Grid root || root.Children.Count < 2) return;
        root.Children.RemoveAt(root.Children.Count - 1);

        var overlay = new Grid { Background = new RadialGradientBrush((Color)ColorConverter.ConvertFromString("#182552"), (Color)ColorConverter.ConvertFromString("#070A14")) };
        var center = new Grid { Width = 230, Height = 230 };
        void Ring(double size, string color, double dash, double seconds, double direction)
        {
            var rotate = new RotateTransform();
            center.Children.Add(new System.Windows.Shapes.Ellipse { Width = size, Height = size, Stroke = Paint("#1D2846"), StrokeThickness = 4 });
            center.Children.Add(new System.Windows.Shapes.Ellipse { Width = size, Height = size, Stroke = Paint(color), StrokeThickness = 4, StrokeDashArray = new DoubleCollection { dash, 400 }, StrokeDashCap = PenLineCap.Round, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = rotate });
            rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360 * direction, TimeSpan.FromSeconds(seconds)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        Ring(224, "#3B6EF6", 45, 1.4, 1);
        Ring(188, "#22D3EE", 30, 1.0, -1);
        var source = new BitmapImage(new Uri("pack://application:,,,/logo.png"));
        int w = source.PixelWidth, h = source.PixelHeight;
        var logo = new Image { Width = 112, Height = 112, Source = new CroppedBitmap(source, new Int32Rect((int)(w * 0.0646), (int)(h * 0.0574), (int)(w * 0.8708), (int)(h * 0.874))), Clip = new RectangleGeometry(new Rect(0, 0, 112, 112), 26, 26) };
        center.Children.Add(logo);

        var status = new TextBlock { Text = "Oberfläche wird geladen", Foreground = Paint("#93A0C0"), HorizontalAlignment = HorizontalAlignment.Center };
        var box = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        box.Children.Add(center);
        box.Children.Add(new TextBlock { Text = "W  DEFENDER", FontSize = 32, FontWeight = FontWeights.Bold, Foreground = Paint("#FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 28, 0, 8) });
        box.Children.Add(status);
        overlay.Children.Add(box);
        root.Children.Add(overlay);

        var step = 0;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        timer.Tick += (_, _) =>
        {
            step++;
            if (step == 1) status.Text = "Überwachung wird gestartet";
            else if (step == 2) status.Text = "Bereit";
            else
            {
                timer.Stop();
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(350));
                fade.Completed += (_, _) => root.Children.Remove(overlay);
                overlay.BeginAnimation(OpacityProperty, fade);
            }
        };
        timer.Start();
    }
}
