using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class MainWindow
{
    static readonly string AmbientOff = Path.Combine(Quarantine.Root, "hintergrund.aus");
    static readonly string SpeedFile = Path.Combine(Quarantine.Root, "tempo.txt");
    double _speed = 1;
    bool _effectsBuilt;

    internal void BuildEffects()
    {
        if (_effectsBuilt) return;
        _effectsBuilt = true;
        if (File.Exists(SpeedFile) && double.TryParse(File.ReadAllText(SpeedFile), CultureInfo.InvariantCulture, out var saved)) _speed = saved;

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

        // gilt auch für Knöpfe, die später neu entstehen
        EventManager.RegisterClassHandler(typeof(Button), MouseEnterEvent, new RoutedEventHandler((s, _) => Grow((FrameworkElement)s, 1.04)));
        EventManager.RegisterClassHandler(typeof(Button), MouseLeaveEvent, new RoutedEventHandler((s, _) => Grow((FrameworkElement)s, 1)));
        EventManager.RegisterClassHandler(typeof(Button), PreviewMouseLeftButtonDownEvent, new RoutedEventHandler((s, _) => Grow((FrameworkElement)s, 0.95)));
        EventManager.RegisterClassHandler(typeof(Button), PreviewMouseLeftButtonUpEvent, new RoutedEventHandler((s, _) => Grow((FrameworkElement)s, 1.04)));
        EventManager.RegisterClassHandler(typeof(TabItem), MouseEnterEvent, new RoutedEventHandler((s, _) => Slide((TabItem)s, 6)));
        EventManager.RegisterClassHandler(typeof(TabItem), MouseLeaveEvent, new RoutedEventHandler((s, _) => Slide((TabItem)s, 0)));
        foreach (TabItem tab in Tabs.Items) HoverCards((DependencyObject)tab.Content);
        Tabs.SelectionChanged += (_, e) => { if (e.Source == Tabs && Tabs.SelectedContent is DependencyObject page) Enter(page); };
        PulseShield();
        if (Tabs.SelectedContent is DependencyObject first) Enter(first);
    }

    DoubleAnimation Move(double to, double milliseconds) =>
        new(to, TimeSpan.FromMilliseconds(milliseconds * _speed)) { EasingFunction = new CubicEase() };

    void Grow(FrameworkElement element, double to)
    {
        if (!_prefs.Animations) return;
        if (element.RenderTransform is not ScaleTransform scale || scale.IsFrozen)
        {
            element.RenderTransform = scale = new ScaleTransform();
            element.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Move(to, 140));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Move(to, 140));
    }

    void Slide(TabItem tab, double to)
    {
        if (!_prefs.Animations || tab.Header is not FrameworkElement header) return;
        if (header.RenderTransform is not TranslateTransform move || move.IsFrozen) header.RenderTransform = move = new TranslateTransform();
        move.BeginAnimation(TranslateTransform.XProperty, Move(to, 180));
    }

    // Karten leuchten beim Überfahren am Rand auf
    void HoverCards(DependencyObject node)
    {
        if (node is Border card && card.Style == (Style)FindResource("Card"))
        {
            var glow = new SolidColorBrush(Color.FromRgb(0x26, 0x31, 0x4F));
            card.BorderBrush = glow;
            void To(Color color) => glow.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(color, TimeSpan.FromMilliseconds(220 * _speed)));
            card.MouseEnter += (_, _) => { if (_prefs.Animations) To(Color.FromRgb(0x3B, 0x8E, 0xF6)); };
            card.MouseLeave += (_, _) => To(Color.FromRgb(0x26, 0x31, 0x4F));
        }
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()) HoverCards(child);
    }

    // Inhalte einer Seite kommen nacheinander von unten herein
    void Enter(DependencyObject page)
    {
        if (!_prefs.Animations) return;
        if ((page is ScrollViewer viewer ? viewer.Content : page) is not Panel panel) return;
        var items = panel.Children.OfType<FrameworkElement>()
            .SelectMany(c => c is System.Windows.Controls.Primitives.UniformGrid or WrapPanel ? ((Panel)c).Children.OfType<FrameworkElement>() : new[] { c }).ToList();
        for (var i = 0; i < items.Count; i++)
        {
            var move = new TranslateTransform(0, 22);
            items[i].RenderTransform = move;
            var delay = TimeSpan.FromMilliseconds(Math.Min(i, 12) * 55 * _speed);
            var up = Move(0, 380); up.BeginTime = delay;
            var show = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(380 * _speed)) { BeginTime = delay };
            items[i].Opacity = 0;
            items[i].BeginAnimation(OpacityProperty, show);
            move.BeginAnimation(TranslateTransform.YProperty, up);
        }
    }

    void PulseShield()
    {
        var page = (Panel)((ScrollViewer)((TabItem)Tabs.Items[0]).Content).Content;
        var shield = page.Children.OfType<Border>().Select(b => b.Child).OfType<DockPanel>().SelectMany(d => d.Children.OfType<TextBlock>()).FirstOrDefault();
        if (shield is null || !_prefs.Animations) return;
        var scale = new ScaleTransform();
        shield.RenderTransform = scale;
        shield.RenderTransformOrigin = new Point(0.5, 0.5);
        var beat = new DoubleAnimation(1, 1.09, TimeSpan.FromSeconds(1.3)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, beat);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, beat);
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
        for (var i = 0; i < 45; i++)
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

    void AddDesignSettings(Canvas ambient)
    {
        var panel = new StackPanel();
        var background = new CheckBox { Content = "Bewegter Hintergrund", IsChecked = !File.Exists(AmbientOff), Margin = new Thickness(0, 4, 0, 2) };
        background.Click += (_, _) =>
        {
            Directory.CreateDirectory(Quarantine.Root);
            if (background.IsChecked == true) File.Delete(AmbientOff);
            else File.WriteAllText(AmbientOff, "");
            ambient.Visibility = background.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        };
        panel.Children.Add(background);
        panel.Children.Add(Line("Animationstempo", "#93A0C0"));
        var speeds = new WrapPanel();
        foreach (var (name, value) in new[] { ("Ruhig", 1.8), ("Normal", 1.0), ("Schnell", 0.5) })
        {
            var button = new Button { Content = name, Style = (Style)FindResource("Ghost") };
            button.Click += (_, _) =>
            {
                _speed = value;
                Directory.CreateDirectory(Quarantine.Root);
                File.WriteAllText(SpeedFile, value.ToString(CultureInfo.InvariantCulture));
            };
            speeds.Children.Add(button);
        }
        panel.Children.Add(speeds);
        _settings.Children.Insert(2, Card("Animationen und Design", panel));
    }
}
