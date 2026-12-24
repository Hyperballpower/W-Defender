namespace Windows11Defender.Core;

// zählt verschiedene Dateien, die sich kurz hintereinander ändern (nicht einzelne Ereignisse)
public class ChangeCounter
{
    readonly Queue<(DateTime Time, string Path)> _events = new();
    readonly Dictionary<string, int> _files = new(StringComparer.OrdinalIgnoreCase);
    DateTime _lastAlarm = DateTime.MinValue;

    // true = 100 verschiedene Dateien in 10 Sekunden, höchstens ein Alarm in 5 Minuten
    public bool Add(string path, DateTime now)
    {
        _events.Enqueue((now, path));
        _files[path] = _files.GetValueOrDefault(path) + 1;
        while (now - _events.Peek().Time > TimeSpan.FromSeconds(10))
        {
            var old = _events.Dequeue().Path;
            if (--_files[old] == 0) _files.Remove(old);
        }
        if (_files.Count < 100 || now - _lastAlarm < TimeSpan.FromMinutes(5)) return false;
        _lastAlarm = now;
        return true;
    }
}
