using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Windows11Defender;

public partial class MainWindow
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var dark = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int));
        // Symbol neben der Uhr = Icon der exe
        _tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(Stats, (_, _) => UpdateCards());
        UpdateCards();
        BuildTools();
        BuildHelp();
        BuildMore();
        BuildGuard();
        // TabItems erben sonst schwarze Systemschrift
        foreach (TabItem tab in Tabs.Items) tab.Foreground = Paint("#E8ECF6");
        // Status erst jetzt richtig: die Überwachung läuft bereits
        Refresh();
        ColorIcons();
        ShowLogo();
        Title = "W Defender";
        _tray.Text = "W Defender";
        SharpenText();
        DependencyPropertyDescriptor.FromProperty(FrameworkElement.LayoutTransformProperty, typeof(TabControl)).AddValueChanged(Tabs, (_, _) => SharpenText());
        // so hoch wie möglich, damit das Dashboard ohne Scrollen passt
        var area = SystemParameters.WorkArea;
        Height = Math.Min(940, area.Height - 16);
        Top = area.Top + (area.Height - Height) / 2;
    }

    // scharfe Schrift; bei geänderter Anzeigegröße ist der Ideal-Modus besser
    void SharpenText()
    {
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        TextOptions.SetTextFormattingMode(this, _prefs.Zoom == 1 ? TextFormattingMode.Display : TextFormattingMode.Ideal);
    }

    void ColorIcons()
    {
        string[] colors = { "#5B8CFF", "#22D3EE", "#A78BFA", "#FBBF24", "#34D399", "#FB923C", "#F472B6", "#CBD5E1" };
        for (var i = 0; i < Tabs.Items.Count && i < colors.Length; i++)
        {
            if (((TabItem)Tabs.Items[i]).Header is not StackPanel { Children.Count: > 0 } header || header.Children[0] is not TextBlock icon) continue;
            icon.Foreground = Paint(colors[i]);
            icon.FontSize = 18;
            if (i == 4) icon.Text = "\uE7F4";
        }
    }

    // Name und eigenes Logo oben in der Seitenleiste
    void ShowLogo()
    {
        Tabs.ApplyTemplate();
        if (Find(Tabs, "Defender") is not { Parent: StackPanel brand } name) return;
        name.Text = "W Defender";
        try
        {
            var source = new BitmapImage(new Uri("pack://application:,,,/logo.png"));
            int w = source.PixelWidth, h = source.PixelHeight;
            var cropped = new CroppedBitmap(source, new Int32Rect((int)(w * 0.0646), (int)(h * 0.0574), (int)(w * 0.8708), (int)(h * 0.874)));
            var image = new Image { Source = cropped, Width = 44, Height = 44, Margin = new Thickness(0, 0, 12, 0), Clip = new RectangleGeometry(new Rect(0, 0, 44, 44), 10, 10) };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            brand.Children.RemoveAt(0);
            brand.Children.Insert(0, image);
        }
        catch (IOException) { } // ohne Logo bleibt das Schild-Symbol
    }

    static TextBlock? Find(DependencyObject node, string text)
    {
        if (node is TextBlock block && block.Text == text) return block;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (Find(VisualTreeHelper.GetChild(node, i), text) is { } found) return found;
        return null;
    }

    // macht aus den Zeilen "Name: Wert" farbige Karten mit Symbol
    void UpdateCards() => Cards.ItemsSource = Stats.Text.Split('\n')
        .Select(line => line.Split(": ", 2))
        .Where(p => p.Length == 2)
        .Select(p => StatCard(p[0], p[1]))
        .ToList();

    Border StatCard(string label, string value)
    {
        var (glyph, color) = label switch
        {
            "Bedrohungen" => ("\uE7BA", "#F87171"),
            "Warnungen" => ("\uE783", "#FBBF24"),
            "In Quarantäne" => ("\uE72E", "#A78BFA"),
            "Letzter Scan" => ("\uE823", "#34D399"),
            "Ausnahmen" => ("\uE738", "#93A0C0"),
            _ => ("\uE8A5", "#5B8CFF")
        };
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 24, Foreground = Paint(color) });
        // lange Werte (Datum) kleiner, damit nichts unschön umbricht
        panel.Children.Add(new TextBlock { Text = value, FontSize = value.Length > 8 ? 16 : 30, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 2) });
        panel.Children.Add(new TextBlock { Text = label, Foreground = Paint("#93A0C0"), TextWrapping = TextWrapping.Wrap });
        var accent = new Border { BorderBrush = Paint(color), BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(14, 0, 0, 0), Child = panel };
        return new Border { Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(18), Child = accent };
    }
}
