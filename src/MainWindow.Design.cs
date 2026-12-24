using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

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
    }

    // macht aus den Zeilen "Name: Wert" einzelne Karten
    void UpdateCards() => Cards.ItemsSource = Stats.Text.Split('\n')
        .Select(line => line.Split(": ", 2))
        .Where(p => p.Length == 2)
        .Select(p => new KeyValuePair<string, string>(p[0], p[1]))
        .ToList();
}
