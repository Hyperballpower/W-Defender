using System.Windows;
using System.Windows.Media.Animation;

namespace Windows11Defender;

public partial class MainWindow
{
    // wie Loop für Transformationen, hier für sichtbare Elemente (z. B. die fallenden Tropfen)
    static void Loop(UIElement target, DependencyProperty property, double from, double to, double seconds, double delay = 0) =>
        target.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { BeginTime = TimeSpan.FromSeconds(delay), RepeatBehavior = RepeatBehavior.Forever });
}
