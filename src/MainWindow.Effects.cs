using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow
{
    static readonly string AmbientOff = Path.Combine(Quarantine.Root, "hintergrund.aus");
    static readonly string SpeedFile = Path.Combine(Quarantine.Root, "tempo.txt");
    static readonly string SpotOff = Path.Combine(Quarantine.Root, "mauslicht.aus");
    static readonly string StyleFile = Path.Combine(Quarantine.Root, "einblendstil.txt");
    static readonly string[] Styles = { "Abwechselnd", "Aufsteigen", "Von links", "Von rechts", "Zoom", "Fallen", "Drehen" };
    readonly Canvas _fx = new() { IsHitTestVisible = false, ClipToBounds = true };
    double _speed = 1;
    int _style, _turn, _threatsSeen;
    bool _effectsBuilt;

    internal void BuildEffects()
    {
        if (_effectsBuilt) return;
        _effectsBuilt = true;
        if (File.Exists(SpeedFile) && double.TryParse(File.ReadAllText(SpeedFile), CultureInfo.InvariantCulture, out var saved)) _speed = saved;
        if (File.Exists(StyleFile) && int.TryParse(File.ReadAllText(StyleFile), out var style) && style >= 0 && style < Styles.Length) _style = style;

        if (Content is not Grid root)
        {
            var content = (UIElement)Content;
            Content = null;
            root = new Grid();
            root.Children.Add(content);
            Content = root;
        }
        var ambient = Ambient();
        ambient.Visibility = File.Exists(AmbientOff) ? Visibility.Collapsed : Visibility.Visible;
        AddDesignSettings(ambient);
        SplashParticles(root);
        root.Children.Insert(0, ambient);
        root.Children.Add(_fx);

        // Knöpfe: wachsen federnd, Symbol wackelt, beim Drücken kleiner
        Hook<Button>(MouseEnterEvent, b => { Grow(b, 1.05); Wiggle(b); });
        Hook<Button>(MouseLeaveEvent, b => Grow(b, 1));
        Hook<Button>(PreviewMouseLeftButtonDownEvent, b => Grow(b, 0.93));
        Hook<Button>(PreviewMouseLeftButtonUpEvent, b => Grow(b, 1.05));
        // Schalter hüpfen, Menüpunkte rutschen, Listeneinträge schieben sich vor
        Hook<CheckBox>(PreviewMouseLeftButtonUpEvent, c => Pop(c, 1.08));
        Hook<TabItem>(MouseEnterEvent, t => { if (t.Header is FrameworkElement h) Animate(Parts(h).Move, TranslateTransform.XProperty, 7, 220, Back()); });
        Hook<TabItem>(MouseLeaveEvent, t => { if (t.Header is FrameworkElement h) Animate(Parts(h).Move, TranslateTransform.XProperty, 0, 220, new CubicEase()); });
        Hook<ListBoxItem>(MouseEnterEvent, i => Animate(Parts(i).Move, TranslateTransform.XProperty, 6, 160, new CubicEase()));
        Hook<ListBoxItem>(MouseLeaveEvent, i => Animate(Parts(i).Move, TranslateTransform.XProperty, 0, 160, new CubicEase()));

        foreach (TabItem tab in Tabs.Items) HoverCards((DependencyObject)tab.Content);
        Tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != Tabs || Tabs.SelectedContent is not DependencyObject page) return;
            Enter(page);
            if (Tabs.SelectedItem is TabItem { Header: StackPanel header } && header.Children.Count > 0) Pop((FrameworkElement)header.Children[0], 1.7);
            if (Tabs.SelectedIndex == 2) Shake(Items);
        };

        // Mausklick zieht Kreise, weiches Licht folgt der Maus
        PreviewMouseDown += (_, e) => Burst(e.GetPosition(_fx), "#5B8CFF", 1, 0);
        var spot = new System.Windows.Shapes.Ellipse { Width = 360, Height = 360, Fill = new RadialGradientBrush(Color.FromArgb(34, 91, 140, 255), Color.FromArgb(0, 91, 140, 255)), Visibility = File.Exists(SpotOff) ? Visibility.Collapsed : Visibility.Visible };
        _fx.Children.Add(spot);
        PreviewMouseMove += (_, e) =>
        {
            var p = e.GetPosition(_fx);
            Canvas.SetLeft(spot, p.X - 180);
            Canvas.SetTop(spot, p.Y - 180);
        };
        AddSpotSetting(spot);

        ScanEffects();
        // neue Bedrohung: roter Rand blitzt, Statustext blendet bei jeder Änderung neu ein
        _threatsSeen = _threats;
        var text = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
        text.AddValueChanged(Stats, (_, _) => { if (_threats > _threatsSeen) Flash("#F87171"); _threatsSeen = _threats; });
        text.AddValueChanged(Status, (_, _) => { Fade(Status, 0.1, 500); Pop(Status, 1.08); });
        text.AddValueChanged(ScanInfo, (_, _) => { if (_scan is null) Fade(ScanInfo, 0.2, 350); });

        PulseShield();
        Logo();
        // Fenster öffnet mit sanftem Heranzoomen
        var window = Parts(root);
        foreach (var axis in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
            window.Scale.BeginAnimation(axis, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(500)) { EasingFunction = new CubicEase() });
        if (Tabs.SelectedContent is DependencyObject first) Enter(first);
    }

    static void Hook<T>(RoutedEvent routed, Action<T> action) where T : UIElement =>
        EventManager.RegisterClassHandler(typeof(T), routed, new RoutedEventHandler((s, _) => { if (s is T element) action(element); }), true);

    // jedes Element bekommt feste Teile für Größe, Drehung und Position, damit sich Effekte nicht gegenseitig überschreiben
    static (ScaleTransform Scale, RotateTransform Turn, TranslateTransform Move) Parts(FrameworkElement element)
    {
        if (element.RenderTransform is TransformGroup { IsFrozen: false } group && group.Children.Count == 3
            && group.Children[0] is ScaleTransform s && group.Children[1] is RotateTransform r && group.Children[2] is TranslateTransform m) return (s, r, m);
        var scale = new ScaleTransform();
        var turn = new RotateTransform();
        var move = new TranslateTransform();
        element.RenderTransform = new TransformGroup { Children = { scale, turn, move } };
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        return (scale, turn, move);
    }

    static IEasingFunction Back() => new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut };

    void Animate(Animatable target, DependencyProperty property, double to, double milliseconds, IEasingFunction ease)
    {
        if (_prefs.Animations) target.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds * _speed)) { EasingFunction = ease });
    }

    void Grow(FrameworkElement element, double to)
    {
        var scale = Parts(element).Scale;
        Animate(scale, ScaleTransform.ScaleXProperty, to, 220, Back());
        Animate(scale, ScaleTransform.ScaleYProperty, to, 220, Back());
    }

    void Pop(FrameworkElement element, double peak)
    {
        if (!_prefs.Animations) return;
        var scale = Parts(element).Scale;
        foreach (var axis in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
            scale.BeginAnimation(axis, new DoubleAnimation(peak, 1, TimeSpan.FromMilliseconds(600 * _speed)) { EasingFunction = new ElasticEase { Oscillations = 2, Springiness = 4 } });
    }

    void Swing(FrameworkElement element, double angle, double milliseconds)
    {
        if (!_prefs.Animations) return;
        Parts(element).Turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, 0, TimeSpan.FromMilliseconds(milliseconds * _speed)) { EasingFunction = new ElasticEase { Oscillations = 3, Springiness = 3 } });
    }

    void Wiggle(Button button)
    {
        if (button.Content is StackPanel panel && panel.Children.OfType<TextBlock>().FirstOrDefault() is { } icon) Swing(icon, -18, 700);
    }

    void Shake(FrameworkElement element)
    {
        if (!_prefs.Animations) return;
        Parts(element).Move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(650 * _speed)) { EasingFunction = new ElasticEase { Oscillations = 4, Springiness = 3 } });
    }

    void Fade(UIElement element, double from, double milliseconds)
    {
        if (_prefs.Animations) element.BeginAnimation(OpacityProperty, new DoubleAnimation(from, 1, TimeSpan.FromMilliseconds(milliseconds * _speed)));
    }

    // Ringe (Klick) oder Funken (Scan ohne Fund) an einer Stelle
    void Burst(Point center, string color, int count, double spread)
    {
        if (!_prefs.Animations) return;
        var random = new Random();
        for (var i = 0; i < count; i++)
        {
            var dot = new System.Windows.Shapes.Ellipse { Width = count == 1 ? 46 : 9, Height = count == 1 ? 46 : 9 };
            if (count == 1) { dot.Stroke = Paint(color); dot.StrokeThickness = 2; }
            else dot.Fill = Paint(new[] { "#22D3EE", "#34D399", "#A78BFA", "#FBBF24" }[i % 4]);
            Canvas.SetLeft(dot, center.X - dot.Width / 2);
            Canvas.SetTop(dot, center.Y - dot.Height / 2);
            _fx.Children.Add(dot);
            var time = TimeSpan.FromMilliseconds((count == 1 ? 450 : 1100) * _speed);
            var parts = Parts(dot);
            parts.Move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, spread * (random.NextDouble() - 0.5), time) { EasingFunction = new CubicEase() });
            parts.Move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, spread * (random.NextDouble() - 0.6), time) { EasingFunction = new CubicEase() });
            foreach (var axis in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
                parts.Scale.BeginAnimation(axis, new DoubleAnimation(count == 1 ? 0.2 : 1.4, count == 1 ? 1.6 : 0.3, time));
            var fade = new DoubleAnimation(1, 0, time);
            fade.Completed += (_, _) => _fx.Children.Remove(dot);
            dot.BeginAnimation(OpacityProperty, fade);
        }
    }

    void Flash(string color)
    {
        if (!_prefs.Animations) return;
        var frame = new Border { Width = ActualWidth, Height = ActualHeight, BorderBrush = Paint(color), BorderThickness = new Thickness(14), Opacity = 0 };
        _fx.Children.Add(frame);
        var blink = new DoubleAnimation(0, 0.9, TimeSpan.FromMilliseconds(220)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(3) };
        blink.Completed += (_, _) => _fx.Children.Remove(frame);
        frame.BeginAnimation(OpacityProperty, blink);
    }

    // während des Scans: Radar und pulsierender Balken; danach Funkenregen, wenn nichts gefunden wurde
    void ScanEffects()
    {
        var radar = new System.Windows.Shapes.Ellipse { Width = 70, Height = 70, StrokeThickness = 6, Stroke = Paint("#22D3EE"), StrokeDashArray = new DoubleCollection { 9, 100 }, StrokeDashCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
        _fx.Children.Add(radar);
        var before = 0;
        ScanButtons.IsEnabledChanged += (_, _) =>
        {
            if (!_prefs.Animations) return;
            if (!ScanButtons.IsEnabled)
            {
                before = _threats;
                Canvas.SetLeft(radar, ActualWidth - 130);
                Canvas.SetTop(radar, 24);
                radar.Visibility = Visibility.Visible;
                Parts(radar).Turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1)) { RepeatBehavior = RepeatBehavior.Forever });
                Progress.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.45, TimeSpan.FromMilliseconds(600)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
                return;
            }
            radar.Visibility = Visibility.Collapsed;
            Progress.BeginAnimation(OpacityProperty, null);
            if (_threats == before) Burst(new Point(ActualWidth * 0.6, ActualHeight * 0.45), "#22A866", 60, 620);
        };
    }

    // Karten heben sich an und leuchten am Rand
    void HoverCards(DependencyObject node)
    {
        if (node is Border card && card.Style == (Style)FindResource("Card"))
        {
            var glow = new SolidColorBrush(Color.FromRgb(0x26, 0x31, 0x4F));
            card.BorderBrush = glow;
            void To(Color color, double lift)
            {
                if (!_prefs.Animations) return;
                glow.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(color, TimeSpan.FromMilliseconds(220 * _speed)));
                Animate(Parts(card).Move, TranslateTransform.YProperty, lift, 220, Back());
            }
            card.MouseEnter += (_, _) => To(Color.FromRgb(0x3B, 0x8E, 0xF6), -4);
            card.MouseLeave += (_, _) => To(Color.FromRgb(0x26, 0x31, 0x4F), 0);
        }
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()) HoverCards(child);
    }

    // Inhalte einer Seite kommen nacheinander herein, in sechs verschiedenen Stilen
    void Enter(DependencyObject page)
    {
        if (!_prefs.Animations) return;
        if ((page is ScrollViewer viewer ? viewer.Content : page) is not Panel panel) return;
        var style = _style > 0 ? _style : 1 + _turn++ % 6;
        var items = panel.Children.OfType<FrameworkElement>()
            .SelectMany(c => c is System.Windows.Controls.Primitives.UniformGrid or WrapPanel ? ((Panel)c).Children.OfType<FrameworkElement>() : new[] { c }).ToList();
        for (var i = 0; i < items.Count; i++)
        {
            var parts = Parts(items[i]);
            var delay = TimeSpan.FromMilliseconds(Math.Min(i, 12) * 60 * _speed);
            var time = TimeSpan.FromMilliseconds(550 * _speed);
            void From(Animatable target, DependencyProperty property, double from, double to, IEasingFunction ease) =>
                target.BeginAnimation(property, new DoubleAnimation(from, to, time) { BeginTime = delay, EasingFunction = ease });
            if (style == 1) From(parts.Move, TranslateTransform.YProperty, 34, 0, Back());
            else if (style == 2) From(parts.Move, TranslateTransform.XProperty, -80, 0, Back());
            else if (style == 3) From(parts.Move, TranslateTransform.XProperty, 80, 0, Back());
            else if (style == 4) { From(parts.Scale, ScaleTransform.ScaleXProperty, 0.7, 1, Back()); From(parts.Scale, ScaleTransform.ScaleYProperty, 0.7, 1, Back()); }
            else if (style == 5) From(parts.Move, TranslateTransform.YProperty, -60, 0, new BounceEase { Bounces = 2, Bounciness = 3 });
            else From(parts.Turn, RotateTransform.AngleProperty, i % 2 == 0 ? -6 : 6, 0, new ElasticEase { Oscillations = 1, Springiness = 4 });
            items[i].Opacity = 0;
            items[i].BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { BeginTime = delay });
        }
    }

    void PulseShield()
    {
        var page = (Panel)((ScrollViewer)((TabItem)Tabs.Items[0]).Content).Content;
        var shield = page.Children.OfType<Border>().Select(b => b.Child).OfType<DockPanel>().SelectMany(d => d.Children.OfType<TextBlock>()).FirstOrDefault();
        if (shield is not null) Breathe(shield, 1.1, 1.3);
    }

    void Breathe(FrameworkElement element, double peak, double seconds)
    {
        if (!_prefs.Animations) return;
        var scale = Parts(element).Scale;
        foreach (var axis in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
            scale.BeginAnimation(axis, new DoubleAnimation(1, peak, TimeSpan.FromSeconds(seconds)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
    }

    // Logo in der Seitenleiste atmet und dreht sich beim Überfahren
    void Logo()
    {
        static Image? Find(DependencyObject node)
        {
            if (node is Image image) return image;
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                if (Find(VisualTreeHelper.GetChild(node, i)) is { } found) return found;
            return null;
        }
        if (Find(Tabs) is not { } logo) return;
        Breathe(logo, 1.06, 2.2);
        logo.MouseEnter += (_, _) =>
        {
            if (_prefs.Animations) Parts(logo).Turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(800 * _speed)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        };
    }

    // drei weiche Lichtflecken, die langsam hinter dem Inhalt wandern
    Canvas Ambient()
    {
        var canvas = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
        void Blob(Color color, double x, double y, double dx, double dy, double seconds)
        {
            var blob = new System.Windows.Shapes.Ellipse { Width = 620, Height = 620, Fill = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B)) };
            Canvas.SetLeft(blob, x);
            Canvas.SetTop(blob, y);
            canvas.Children.Add(blob);
            if (!_prefs.Animations) return;
            blob.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(x, x + dx, TimeSpan.FromSeconds(seconds)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            blob.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(y, y + dy, TimeSpan.FromSeconds(seconds * 1.3)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        }
        Blob(Color.FromArgb(60, 59, 110, 246), 200, -260, 420, 180, 16);
        Blob(Color.FromArgb(45, 34, 211, 238), 700, 320, -360, -160, 21);
        Blob(Color.FromArgb(40, 139, 92, 246), 120, 420, 300, -220, 26);
        return canvas;
    }

    // aufsteigende Lichtpunkte im Ladebildschirm
    void SplashParticles(Grid root)
    {
        if (File.Exists(NoSplash) || root.Children.Count < 2 || root.Children[^1] is not Grid splash) return;
        var canvas = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
        var random = new Random();
        for (var i = 0; i < 70; i++)
        {
            var size = random.Next(2, 7);
            var dot = new System.Windows.Shapes.Ellipse { Width = size, Height = size, Fill = Paint(i % 3 == 0 ? "#22D3EE" : "#5B8CFF"), Opacity = 0.7 };
            Canvas.SetLeft(dot, random.Next(0, 1100));
            canvas.Children.Add(dot);
            var start = random.Next(150, 900);
            dot.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(start, start - random.Next(160, 420), TimeSpan.FromSeconds(2.6)));
            dot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.8, TimeSpan.FromSeconds(0.8)) { AutoReverse = true });
        }
        splash.Children.Insert(0, canvas);
    }

    void Remember(string file, string value)
    {
        Directory.CreateDirectory(Quarantine.Root);
        File.WriteAllText(file, value);
    }

    CheckBox Option(string title, string offFile, UIElement target)
    {
        var box = new CheckBox { Content = title, IsChecked = !File.Exists(offFile), Margin = new Thickness(0, 4, 0, 8) };
        box.Click += (_, _) =>
        {
            if (box.IsChecked == true) File.Delete(offFile);
            else Remember(offFile, "");
            target.Visibility = box.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        };
        return box;
    }

    StackPanel? _design;

    void AddSpotSetting(UIElement spot) => _design?.Children.Insert(1, Option("Licht folgt der Maus", SpotOff, spot));

    void AddDesignSettings(Canvas ambient)
    {
        _design = new StackPanel();
        _design.Children.Add(Option("Bewegter Hintergrund", AmbientOff, ambient));
        void Choices(string title, IEnumerable<(string Name, Action Pick)> choices)
        {
            _design.Children.Add(Line(title, "#93A0C0"));
            var row = new WrapPanel();
            foreach (var (name, pick) in choices)
            {
                var button = new Button { Content = name, Style = (Style)FindResource("Ghost") };
                button.Click += (_, _) => pick();
                row.Children.Add(button);
            }
            _design.Children.Add(row);
        }
        Choices("Animationstempo", new[] { ("Ruhig", 1.8), ("Normal", 1.0), ("Schnell", 0.5) }
            .Select(s => (s.Item1, (Action)(() => { _speed = s.Item2; Remember(SpeedFile, s.Item2.ToString(CultureInfo.InvariantCulture)); }))));
        Choices("Einblend-Stil (beim nächsten Seitenwechsel)", Styles
            .Select((name, i) => (name, (Action)(() => { _style = i; Remember(StyleFile, i.ToString()); }))));
        _settings.Children.Insert(2, Card("Animationen und Design", _design));
    }
}
