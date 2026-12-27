using System.Collections.Concurrent;
using System.IO;

namespace Windows11Defender.Core;

public sealed class DownloadMonitor : IDisposable
{
    readonly List<FileSystemWatcher> _watchers = new();
    readonly ConcurrentDictionary<string, bool> _pending = new(StringComparer.OrdinalIgnoreCase);
    readonly Func<string, Task> _onFile;

    public DownloadMonitor(Func<string, Task> onFile)
    {
        _onFile = onFile;
        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] folders =
        {
            Path.Combine(user, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        foreach (var folder in folders.Where(Directory.Exists))
        {
            var watcher = new FileSystemWatcher(folder) { InternalBufferSize = 65536 };
            watcher.Created += (_, e) => _ = HandleAsync(e.FullPath);
            watcher.Renamed += (_, e) => _ = HandleAsync(e.FullPath);
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
    }

    async Task HandleAsync(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".tmp" or ".part" or ".crdownload" || !_pending.TryAdd(path, true)) return;
        var released = false;
        try
        {
            // warten, bis der Download fertig und die Datei nicht mehr gesperrt ist
            for (var i = 0; i < 1800 && File.Exists(path); i++)
            {
                await Task.Delay(1000);
                try
                {
                    using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
                    // leere Platzhalter (z. B. von Browsern) sind noch kein fertiger Download
                    if (stream.Length == 0) continue;
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                // vor dem Melden freigeben: ein offenes Warnfenster darf neue Downloads nicht verschlucken
                released = _pending.TryRemove(path, out _);
                await _onFile(path);
                break;
            }
        }
        finally { if (!released) _pending.TryRemove(path, out _); }
    }

    public void Dispose() => _watchers.ForEach(w => w.Dispose());
}
