using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Windows11Defender;

public partial class MainWindow
{
    bool _helpBuilt;

    void BuildHelp()
    {
        if (_helpBuilt) return;
        _helpBuilt = true;

        string[] intros =
        {
            "Hier siehst du auf einen Blick, ob die Überwachung läuft und was in dieser Sitzung gefunden wurde.",
            "Wähle eine Scan-Art. Bedrohungen kommen automatisch in Quarantäne, Verdächtiges steht im Verlauf.",
            "Isolierte Dateien sind verschlüsselt und können so nicht gestartet werden. Stelle nur wieder her, was du sicher kennst.",
            "Alle Meldungen dieser Sitzung, die neueste oben. Ältere stehen in verlauf.log im Protokollordner.",
            "Prüft wichtige Windows-Einstellungen. Ausgeschlossene Ordner werden bei keinem Scan beachtet.",
            "Zusätzliche Prüfwerkzeuge. Eine Markierung heißt „genauer ansehen“, nicht automatisch „Virus“."
        };
        for (var i = 0; i < Tabs.Items.Count && i < intros.Length; i++)
        {
            var content = ((TabItem)Tabs.Items[i]).Content;
            var panel = content is ScrollViewer scroll ? (Panel)scroll.Content : (Panel)content;
            if (panel.Children[0] is StackPanel inner) panel = inner;
            var text = new TextBlock { Text = intros[i], TextWrapping = TextWrapping.Wrap, Foreground = Paint("#93A0C0"), Margin = new Thickness(0, -10, 0, 18) };
            DockPanel.SetDock(text, Dock.Top);
            panel.Children.Insert(1, text);
        }

        AddTiles(0,
            ("\uE896", "#5B8CFF", "Download-Überwachung", "Prüft neue Dateien in Downloads, Desktop und Dokumente, solange die App läuft."),
            ("\uEA18", "#22A866", "Microsoft Defender", "Jede Datei wird zusätzlich an den Defender-Scanner übergeben."),
            ("\uE72E", "#FBBF24", "Quarantäne", "Sperrt Bedrohungen verschlüsselt weg, statt sie direkt zu löschen."),
            ("\uE7BA", "#F87171", "Ransomware-Warnung", "Meldet viele Dateiänderungen in kurzer Zeit. Sie blockiert nichts."));
        AddTiles(1,
            ("\uE945", "#5B8CFF", "Schnellscan", "Downloads, Temp, Desktop und Autostart-Ordner: Programme, Skripte, Archive, Makrodokumente."),
            ("\uEDA2", "#A78BFA", "Vollständig", "Dieselben Dateitypen auf ganz C:. Kann mehrere Stunden dauern."),
            ("\uE8B7", "#FBBF24", "Ordner, Datei, Downloads", "Prüft alle Dateien deiner Auswahl."),
            ("\uE88E", "#22A866", "USB-Laufwerke", "Prüft angeschlossene Sticks, neue automatisch bei aktiver Überwachung."));

        var tools = (TabItem)Tabs.Items[5];
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock { Text = "\uE90F", Style = (Style)FindResource("Icon") });
        header.Children.Add(new TextBlock { Text = "Werkzeuge" });
        tools.Header = header;

        var tips = new Dictionary<string, string>
        {
            ["Netzwerkverbindungen"] = "Zeigt, welches Programm mit welcher Adresse verbunden ist",
            ["Autostart prüfen"] = "Listet Programme aus den Run-Schlüsseln der Registry",
            ["Systemcheck"] = "Defender, Firewall und Benutzerkontensteuerung prüfen",
            ["Prozesse prüfen"] = "Markiert unsignierte Programme aus Temp und AppData",
            ["Prozess beenden"] = "Beendet den ausgewählten Prozess nach Rückfrage",
            ["Datei bei VirusTotal nachschlagen"] = "Es wird nur die Prüfsumme verwendet, die Datei bleibt auf dem PC",
            ["Wiederherstellen"] = "Legt die Datei an ihren alten Ort zurück"
        };
        foreach (TabItem tab in Tabs.Items) AddTips((DependencyObject)tab.Content, tips);
    }

    static Brush Paint(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;

    static void AddTips(DependencyObject node, Dictionary<string, string> tips)
    {
        if (node is Button { Content: string name } button && tips.TryGetValue(name, out var tip)) button.ToolTip = tip;
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()) AddTips(child, tips);
    }

    void AddTiles(int tab, params (string Icon, string Color, string Title, string Text)[] tiles)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (var tile in tiles)
        {
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = tile.Title, FontWeight = FontWeights.SemiBold, FontSize = 16, TextWrapping = TextWrapping.Wrap });
            text.Children.Add(new TextBlock { Text = tile.Text, TextWrapping = TextWrapping.Wrap, Foreground = Paint("#93A0C0"), Margin = new Thickness(0, 6, 0, 0) });
            var icon = new TextBlock { Text = tile.Icon, Style = (Style)FindResource("Icon"), FontSize = 30, Foreground = Paint(tile.Color), Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Top };
            var row = new DockPanel();
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(text);
            grid.Children.Add(new Border { Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 12, 12), Child = row });
        }
        ((Panel)((ScrollViewer)((TabItem)Tabs.Items[tab]).Content).Content).Children.Add(grid);
    }
}
