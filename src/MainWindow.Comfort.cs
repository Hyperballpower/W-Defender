using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Windows11Defender;

public partial class MainWindow
{
    bool _comfortBuilt;

    // Tastenkürzel, Schnellzugriff im Symbolmenü und Meldung nach Hintergrund-Scans
    internal void BuildComfort()
    {
        if (_comfortBuilt) return;
        _comfortBuilt = true;

        _tray.ContextMenuStrip!.Items.Insert(1, new System.Windows.Forms.ToolStripMenuItem("Schnellscan starten", null, (_, _) =>
        {
            Open();
            QuickScan(this, new RoutedEventArgs());
        }));

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F5) QuickScan(this, new RoutedEventArgs());
            else if (e.Key == Key.Escape && _scan is not null) _scan.Cancel();
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key >= Key.D1 && e.Key - Key.D1 < Tabs.Items.Count) Tabs.SelectedIndex = e.Key - Key.D1;
            else return;
            e.Handled = true;
        };

        ScanButtons.IsEnabledChanged += (_, _) =>
        {
            if (ScanButtons.IsEnabled && !IsActive) Notify(ScanInfo.Text);
        };

        void ShowState() => _tray.Text = "W Defender: " + Status.Text;
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(Status, (_, _) => ShowState());
        ShowState();

        var dashboard = (Panel)((ScrollViewer)((TabItem)Tabs.Items[0]).Content).Content;
        dashboard.Children.Add(Line("Tastenkürzel: F5 Schnellscan, Esc Scan abbrechen, Strg+1 bis Strg+7 Seite wechseln.", "#93A0C0"));
    }
}
