using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Windows11Defender.Core;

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
            if (!ScanButtons.IsEnabled) return;
            if (!IsActive) Notify(ScanInfo.Text);
            // Erfolgsfunken nur nach vollständigem Scan ohne Warnung, nicht nach Abbruch
            var clean = ScanInfo.Text.StartsWith("Scan beendet") && ScanInfo.Text.Contains("Warnungen: 0") && ScanInfo.Text.EndsWith("nicht prüfbar: 0.");
            if (!clean) Dispatcher.BeginInvoke(() =>
            {
                foreach (var spark in _fx.Children.OfType<System.Windows.Shapes.Ellipse>().Where(d => d.Width == 9).ToList()) _fx.Children.Remove(spark);
            });
        };

        // was noch in Quarantäne liegt, ist nicht erlaubt (z. B. nach fehlgeschlagenem Wiederherstellen)
        ((INotifyCollectionChanged)Items.Items).CollectionChanged += (_, _) => _allowed.ExceptWith(Items.Items.OfType<QuarantineItem>().Select(i => i.Sha256));

        // eine erkannte, aber nicht isolierte Bedrohung darf nie still bleiben
        Quarantine.Failed += (path, reason) => Dispatcher.BeginInvoke(() =>
        {
            if (!File.Exists(path))
            {
                Write($"Bedrohung wurde bereits von anderer Stelle entfernt: {path}");
                return;
            }
            Write($"WARNUNG: Bedrohung NICHT isoliert: {path} ({reason})");
            Status.Text = "Bedrohung nicht isoliert!";
            Status.Foreground = Paint("#F87171");
            Notify("Bedrohung NICHT isoliert: " + Path.GetFileName(path));
            Open();
            MessageBox.Show(this, $"Diese Datei ist eine Bedrohung und konnte NICHT isoliert werden. Öffne sie nicht.\n\n{path}\n\n{reason}\n\nPrüfe den PC mit Microsoft Defender oder deinem Virenschutz.", "SICHERHEITSWARNUNG", MessageBoxButton.OK, MessageBoxImage.Error);
        });

        void ShowState() => _tray.Text = "W Defender: " + Status.Text;
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(Status, (_, _) => ShowState());
        ShowState();
    }
}
