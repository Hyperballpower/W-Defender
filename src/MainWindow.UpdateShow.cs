using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Windows11Defender;

// Download-Schau: ein Schild füllt sich mit Wellen, Datentropfen fallen hinein, Satelliten kreisen
public partial class MainWindow
{
    bool _showBuilt;

    [ModuleInitializer]
    internal static void HookDownloadShow() => EventManager.RegisterClassHandler(typeof(MainWindow), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
    {
        var window = (MainWindow)sender;
        window.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(window.BuildDownloadShow));
    }));

    static ProgressBar? FindBar(DependencyObject node) =>
        node as ProgressBar ?? LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>().Select(FindBar).FirstOrDefault(b => b is not null);

    static Geometry Wave(double height)
    {
        var wave = new StreamGeometry();
        using (var pen = wave.Open())
        {
            pen.BeginFigure(new Point(0, 0), true, true);
            for (var x = 0; x <= 480; x += 8) pen.LineTo(new Point(x, height * Math.Sin(x * 2 * Math.PI / 120)), true, true);
            pen.LineTo(new Point(480, 340), false, false);
            pen.LineTo(new Point(0, 340), false, false);
        }
        wave.Freeze();
        return wave;
    }

    static void Loop(Animatable target, DependencyProperty property, double from, double to, double seconds, double delay = 0) =>
        target.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { BeginTime = TimeSpan.FromSeconds(delay), RepeatBehavior = RepeatBehavior.Forever });

    void BuildDownloadShow()
    {
        if (_showBuilt || Content is not Grid root || _settings.Children.Count < 2 || FindBar(_settings.Children[1]) is not { } bar) return;
        _showBuilt = true;

        var shape = Geometry.Parse("M 120,0 L 240,45 C 240,170 190,240 120,285 C 50,240 0,170 0,45 Z");
        var liquid = new Canvas { Width = 240, Height = 290, Clip = shape, Background = Paint("#141C33") };
        var level = new TranslateTransform(0, 290);
        void AddWave(string color, double height, double seconds, double opacity)
        {
            var move = new TranslateTransform();
            liquid.Children.Add(new System.Windows.Shapes.Path { Data = Wave(height), Fill = Paint(color), Opacity = opacity, RenderTransform = new TransformGroup { Children = { move, level } } });
            Loop(move, TranslateTransform.XProperty, 0, -120, seconds);
        }
        AddWave("#22D3EE", 11, 1.7, 0.55);
        AddWave("#3B6EF6", 8, 1.1, 0.95);

        var outline = new System.Windows.Shapes.Path { Data = shape, Stroke = Paint("#8FB4FF"), StrokeThickness = 5 };
        var check = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 68,150 L 106,188 L 176,108"), Stroke = Paint("#FFFFFF"), StrokeThickness = 16, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeDashArray = new DoubleCollection { 12, 14 }, StrokeDashOffset = 12, Visibility = Visibility.Collapsed };
        var percent = new TextBlock { FontSize = 54, FontWeight = FontWeights.Bold, Foreground = Paint("#FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 30) };
        var shield = new Grid { Width = 240, Height = 290, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in new UIElement[] { liquid, outline, percent, check }) shield.Children.Add(part);

        var stage = new Grid { Width = 460, Height = 460 };
        // drei Bahnen mit je einem leuchtenden Satelliten
        foreach (var (size, color, seconds) in new[] { (340.0, "#22D3EE", 2.4), (390.0, "#A78BFA", -3.6), (440.0, "#34D399", 5.2) })
        {
            var spin = new RotateTransform();
            var orbit = new Grid { Width = size, Height = size, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = spin };
            orbit.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = Paint("#26345C"), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 2, 6 } });
            orbit.Children.Add(new System.Windows.Shapes.Ellipse { Width = 13, Height = 13, Fill = Paint(color), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -6, 0, 0) });
            Loop(spin, RotateTransform.AngleProperty, 0, seconds > 0 ? 360 : -360, Math.Abs(seconds));
            stage.Children.Add(orbit);
        }
        stage.Children.Add(shield);

        // Datentropfen fallen von oben in das Schild
        var random = new Random(7);
        var rain = new Canvas { Width = 240, Height = 90, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        for (var i = 0; i < 16; i++)
        {
            var fall = new TranslateTransform();
            var drop = new System.Windows.Shapes.Rectangle { Width = 4, Height = 14, RadiusX = 2, RadiusY = 2, Fill = Paint(i % 2 == 0 ? "#22D3EE" : "#5B8CFF"), RenderTransform = fall, Opacity = 0 };
            Canvas.SetLeft(drop, random.Next(20, 216));
            rain.Children.Add(drop);
            var delay = i * 0.11;
            Loop(fall, TranslateTransform.YProperty, -30, 100, 1.1, delay);
            Loop(drop, OpacityProperty, 1, 0, 1.1, delay);
        }
        stage.Children.Add(rain);

        var title = new TextBlock { FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Paint("#FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center };
        var box = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        box.Children.Add(stage);
        box.Children.Add(title);
        var overlay = new Grid { Background = Paint("#F2070A14"), Visibility = Visibility.Collapsed };
        overlay.Children.Add(box);
        root.Children.Insert(root.Children.Count - 1, overlay);

        var done = false;
        bar.ValueChanged += (_, e) =>
        {
            var value = e.NewValue;
            level.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(285 - value * 3.05, TimeSpan.FromMilliseconds(250)));
            percent.Text = $"{value:0} %";
            if (value < 100 || done) return;
            done = true;
            title.Text = "Geladen! Datei wird geprüft";
            percent.Visibility = rain.Visibility = Visibility.Collapsed;
            check.Visibility = Visibility.Visible;
            outline.Stroke = Paint("#34D399");
            check.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(600)));
            Burst(new Point(ActualWidth / 2, ActualHeight * 0.4), "#34D399", 70, 560);
        };
        bar.IsVisibleChanged += (_, _) => { };
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(UIElement.VisibilityProperty, typeof(ProgressBar)).AddValueChanged(bar, (_, _) =>
        {
            if (bar.Visibility != Visibility.Visible) { overlay.Visibility = Visibility.Collapsed; return; }
            done = false;
            title.Text = "Neue Version wird geladen";
            percent.Text = "0 %";
            percent.Visibility = rain.Visibility = Visibility.Visible;
            check.Visibility = Visibility.Collapsed;
            outline.Stroke = Paint("#8FB4FF");
            level.BeginAnimation(TranslateTransform.YProperty, null);
            level.Y = 290;
            bar.Value = 0;
            overlay.Visibility = Visibility.Visible;
            overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)));
        });
    }
}
