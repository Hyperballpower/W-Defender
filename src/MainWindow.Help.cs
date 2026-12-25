using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Windows11Defender;

public partial class MainWindow
{
    bool _helpBuilt;

    // Erklärungen stehen als Hinweis am Button, nicht mehr als Textblöcke auf den Seiten
    void BuildHelp()
    {
        if (_helpBuilt) return;
        _helpBuilt = true;

        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock { Text = "\uE90F", Style = (Style)FindResource("Icon") });
        header.Children.Add(new TextBlock { Text = "Werkzeuge" });
        ((TabItem)Tabs.Items[5]).Header = header;

        var tips = new Dictionary<string, string>
        {
            ["Schnellscan"] = "Programme und Skripte in Downloads, Temp, Desktop und Autostart",
            ["Vollständig (C:)"] = "Programme, Skripte und Archive auf ganz C:, dauert lange",
            ["Netzwerkverbindungen"] = "Welches Programm ist womit verbunden?",
            ["Autostart prüfen"] = "Programme, die mit Windows starten",
            ["Prozesse prüfen"] = "Markiert unsignierte Programme aus Temp und AppData",
            ["Datei bei VirusTotal nachschlagen"] = "Nur die Prüfsumme, die Datei bleibt auf dem PC"
        };
        foreach (TabItem tab in Tabs.Items) AddTips((DependencyObject)tab.Content, tips);
    }

    static Brush Paint(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;

    static void AddTips(DependencyObject node, Dictionary<string, string> tips)
    {
        if (node is Button { Content: string name } button && tips.TryGetValue(name, out var tip)) button.ToolTip = tip;
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()) AddTips(child, tips);
    }
}
