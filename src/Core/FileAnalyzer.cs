using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Windows11Defender.Core;

public enum Verdict { Unauffaellig, Verdaechtig, Bedrohung }

public record ScanResult(string Path, Verdict Verdict, string Sha256, List<string> Findings);

public static class FileAnalyzer
{
    // SHA-256 der harmlosen EICAR-Testdatei
    const string Eicar = "275a021bbfb6489e54d471899f7db9d1663fc695ec2fe2a2c4538aabf651fd0f";
    static readonly string[] Runnable = { ".exe", ".dll", ".scr", ".com", ".msi", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".jse", ".wsf", ".hta", ".lnk" };
    static readonly string[] Harmless = { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt", ".jpg", ".jpeg", ".png", ".mp4" };
    // reine Medien- und Textdateien brauchen keinen eigenen Defender-Aufruf
    static readonly HashSet<string> Inert = new() { ".txt", ".log", ".md", ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".mp3", ".wav", ".mp4", ".mkv", ".mov" };
    // schon geprüfte, unveränderte Dateien nicht erneut prüfen (bis zum Beenden der App)
    static readonly ConcurrentDictionary<string, (long Length, DateTime Changed, ScanResult Result)> Cache = new(StringComparer.OrdinalIgnoreCase);

    const string NoDefender = "Defender-Scan nicht verfügbar";

    public static async Task<ScanResult> AnalyzeAsync(string path)
    {
        var info = new FileInfo(path);
        // Stand VOR der Prüfung festhalten, sonst landet eine währenddessen geänderte Datei als sauber im Speicher
        var exists = info.Exists;
        var length = exists ? info.Length : 0;
        var changed = info.LastWriteTimeUtc;
        if (Cache.TryGetValue(path, out var known) && exists && known.Length == info.Length && known.Changed == info.LastWriteTimeUtc)
            return known.Result with { Findings = new(known.Result.Findings) };

        var result = await CheckAsync(path);
        var after = new FileInfo(path);
        var untouched = exists && after.Exists && after.Length == length && after.LastWriteTimeUtc == changed;
        // ohne Defender-Ergebnis nicht merken, damit es beim nächsten Mal erneut versucht wird
        if (result.Verdict == Verdict.Unauffaellig && untouched && !result.Findings.Contains(NoDefender))
            Cache[path] = (length, changed, result with { Findings = new(result.Findings) });
        return result;
    }

    static async Task<ScanResult> CheckAsync(string path)
    {
        var findings = new List<string>();
        string hash;
        var head = new byte[2];
        await using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            var read = await stream.ReadAsync(head);
            stream.Position = 0;
            hash = Convert.ToHexString(await SHA256.HashDataAsync(stream)).ToLowerInvariant();
            if (read < 2) head = new byte[2];
        }

        if (hash == Eicar)
            return new(path, Verdict.Bedrohung, hash, new() { "EICAR-Testsignatur erkannt" });

        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        var inner = System.IO.Path.GetExtension(System.IO.Path.GetFileNameWithoutExtension(path)).ToLowerInvariant();
        var isProgram = head[0] == 'M' && head[1] == 'Z';
        var suspicious = false;

        if (isProgram && ext is not (".exe" or ".dll" or ".scr" or ".com" or ".sys" or ".cpl" or ".ocx"))
        {
            findings.Add($"Ist ein Windows-Programm, trägt aber die Endung '{ext}'");
            suspicious = true;
        }
        if (Runnable.Contains(ext) && Harmless.Contains(inner))
        {
            findings.Add($"Doppelte Dateiendung ({inner}{ext})");
            suspicious = true;
        }

        var fromInternet = IsFromInternet(path);
        if (fromInternet) findings.Add("Aus dem Internet heruntergeladen");

        if (Runnable.Contains(ext) || isProgram)
        {
            var publisher = Publisher(path);
            findings.Add(publisher is null ? "Kein eingebetteter Herausgeber gefunden" : $"Herausgeber: {publisher}");
            if (publisher is null && fromInternet) suspicious = true;
            // gültig signierte Programme ohne andere Auffälligkeit: kein zusätzlicher Defender-Lauf
            if (publisher is not null && !suspicious && Signature.Check(path).Text == "Signatur gültig")
                return new(path, Verdict.Unauffaellig, hash, findings);
        }
        else if (Inert.Contains(ext) && !suspicious)
            return new(path, Verdict.Unauffaellig, hash, findings);

        var defender = await DefenderDetectsAsync(path);
        if (defender == true)
        {
            findings.Add("Microsoft Defender meldet eine Bedrohung");
            return new(path, Verdict.Bedrohung, hash, findings);
        }
        if (defender is null) findings.Add(NoDefender);

        return new(path, suspicious ? Verdict.Verdaechtig : Verdict.Unauffaellig, hash, findings);
    }

    static bool IsFromInternet(string path)
    {
        try { return File.ReadAllText(path + ":Zone.Identifier").Contains("ZoneId=3"); }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    static string? Publisher(string path)
    {
        try { return X509Certificate.CreateFromSignedFile(path).Subject; }
        catch (CryptographicException) { return null; }
    }

    // true = Fund, false = kein Fund, null = Scan nicht möglich
    static async Task<bool?> DefenderDetectsAsync(string path)
    {
        var exe = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
        if (!File.Exists(exe)) return null;

        var info = new ProcessStartInfo(exe) { RedirectStandardOutput = true, CreateNoWindow = true, UseShellExecute = false };
        foreach (var arg in new[] { "-Scan", "-ScanType", "3", "-File", path, "-DisableRemediation" }) info.ArgumentList.Add(arg);

        using var process = Process.Start(info);
        if (process is null) return null;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode == 0) return false;
        return process.ExitCode == 2 && output.Contains("Threat") ? true : null;
    }
}
