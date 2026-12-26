using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Windows11Defender;

public partial class MainWindow
{
    bool _explained;

    internal void Explain()
    {
        if (_explained) return;
        _explained = true;

        ScanButtons.Children.Clear();
        void Scan(string glyph, string color, string title, string text, Action run) => ScanButtons.Children.Add(Tile(glyph, color, title, text, run));
        Scan("\uE945", "#5B8CFF", "Schnellscan", "Prüft die üblichen Verstecke: Downloads, Desktop, Temp und Autostart. Empfohlen.", () => QuickScan(this, new RoutedEventArgs()));
        Scan("\uEDA2", "#A78BFA", "Ganzer PC", "Prüft Programme und Skripte auf Laufwerk C:. Kann Stunden dauern.", () => FullScan(this, new RoutedEventArgs()));
        Scan("\uE896", "#22D3EE", "Downloads", "Prüft alles, was du heruntergeladen hast.", () => ScanDownloads(this, new RoutedEventArgs()));
        Scan("\uE8B7", "#FBBF24", "Ordner auswählen", "Du bestimmst, welcher Ordner geprüft wird.", () => ScanFolder(this, new RoutedEventArgs()));
        Scan("\uE8A5", "#34D399", "Eine Datei", "Du bist bei einer Datei unsicher? Hier prüfen.", () => ScanFile(this, new RoutedEventArgs()));
        Scan("\uE88E", "#FB923C", "USB-Stick", "Prüft eingesteckte Sticks und Speicherkarten.", () => ScanUsb(this, new RoutedEventArgs()));

        var help = new Dictionary<string, string>
        {
            ["Download-Überwachung"] = "Jede neue Datei in Downloads, Desktop und Dokumente wird sofort geprüft.",
            ["Ransomware-Warnung"] = "Ransomware verschlüsselt deine Dateien und verlangt Geld. Du wirst gewarnt, wenn sich sehr viele auf einmal ändern.",
            ["Täglicher Schnellscan (solange die App läuft)"] = "Scannt einmal am Tag von selbst.",
            ["Mit Windows starten"] = "Der Schutz ist direkt nach dem Anmelden aktiv.",
            ["Versteckt starten"] = "Kein Fenster beim Start, nur das Symbol neben der Uhr.",
            ["Beim Schließen weiterlaufen"] = "Das X versteckt nur das Fenster. Ausgeschaltet beendet es den Schutz.",
            ["Animationen"] = "Seiten werden weich eingeblendet.",
            ["Immer im Vordergrund"] = "Das Fenster bleibt über allen anderen.",
            ["Ladebildschirm beim Öffnen"] = "Zeigt kurz das Logo mit Ladebalken.",
            ["Bei jedem Start einen Schnellscan machen"] = "Prüft die wichtigsten Orte, sobald die App öffnet."
        };
        Describe(_settings, help);
        _settings.Children.Add(InfoCard("\uE897", "#22D3EE", "Was bedeuten die Wartungs-Knöpfe?", "Temp aufräumen: löscht alte Zwischendateien nach Rückfrage.\nGroße Downloads: zeigt, was viel Platz belegt.\nBericht speichern: schreibt Zahlen und Meldungen in eine Textdatei.\nZurücksetzen: stellt die Standardwerte wieder her.\nAusnahmen: Ordner darin werden NICHT geprüft."));

        var dashboard = (Panel)((ScrollViewer)((TabItem)Tabs.Items[0]).Content).Content;
        dashboard.Children.Add(InfoCard("\uE897", "#22D3EE", "So liest du diese Seite", "Grün heißt: Überwachung läuft, nichts gefunden. Gelb: etwas ansehen. Rot: Bedrohung isoliert oder Schutz aus.\nBedrohung = sicher erkannt. Warnung = nur verdächtig. Quarantäne = eingesperrte Dateien. Ausnahmen = ungeprüfte Ordner."));

        var quarantine = (DockPanel)TabNamed("Quarantäne").Content;
        var buttons = Line("Details: warum eingesperrt. Wiederherstellen: zurücklegen, nur wenn du der Datei sicher vertraust. Löschen: für immer weg.", "#93A0C0");
        DockPanel.SetDock(buttons, Dock.Bottom);
        quarantine.Children.Insert(1, buttons);

        foreach (TabItem tab in Tabs.Items) NameTiles((DependencyObject)tab.Content);
    }

    // schreibt die Erklärung sichtbar unter jeden Schalter
    static void Describe(Panel panel, Dictionary<string, string> help)
    {
        for (var i = panel.Children.Count - 1; i >= 0; i--)
        {
            var child = panel.Children[i];
            if (child is CheckBox { Content: string name } && help.TryGetValue(name, out var text) && !(i + 1 < panel.Children.Count && panel.Children[i + 1] is TextBlock))
                panel.Children.Insert(i + 1, Line(text, "#93A0C0"));
            else if (child is Border { Child: Panel inner }) Describe(inner, help);
            else if (child is Panel nested) Describe(nested, help);
        }
    }

    // Kacheln bekommen einen Namen für Vorlesefunktionen
    static void NameTiles(DependencyObject node)
    {
        if (node is Button { Content: StackPanel panel } button && panel.Children.OfType<TextBlock>().ElementAtOrDefault(1) is { } title)
            AutomationProperties.SetName(button, title.Text);
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()) NameTiles(child);
    }
}
