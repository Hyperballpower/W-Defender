using System.IO;
using System.IO.Enumeration;

namespace Windows11Defender.Core;

public static class FileWalker
{
    // nur online vorhandene Dateien (OneDrive) liegen nicht auf dem PC; Lesen würde sie herunterladen
    const FileAttributes CloudOnly = (FileAttributes)0x400000 | FileAttributes.Offline;

    public static IEnumerable<string> Files(string root) =>
        new FileSystemEnumerable<string>(root, (ref FileSystemEntry e) => e.ToFullPath(),
            new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 })
        {
            ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory && (e.Attributes & CloudOnly) == 0,
            // OneDrive-Ordner betreten, Verknüpfungen (Endlosschleifen) nicht
            ShouldRecursePredicate = (ref FileSystemEntry e) => (e.Attributes & FileAttributes.ReparsePoint) == 0 || !IsLink(e.ToFullPath())
        };

    static bool IsLink(string folder)
    {
        try { return new DirectoryInfo(folder).LinkTarget is not null; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }
}
