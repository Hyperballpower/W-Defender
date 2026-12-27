using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Windows11Defender.Core;

public record QuarantineItem(string Id, string OriginalPath, DateTime Date, string Reason, string Sha256)
{
    public override string ToString() => $"{Date:g}  {OriginalPath}  ({Reason})";
}

public static class Quarantine
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Windows11Defender");
    static readonly string Store = Path.Combine(Root, "Quarantine");

    static byte[] Key()
    {
        Directory.CreateDirectory(Store);
        var file = Path.Combine(Root, "quarantine.key");
        if (!File.Exists(file))
            File.WriteAllBytes(file, ProtectedData.Protect(RandomNumberGenerator.GetBytes(32), null, DataProtectionScope.CurrentUser));
        return ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser);
    }

    // meldet Bedrohungen, die NICHT isoliert werden konnten
    public static event Action<string, string>? Failed;

    public static void Add(ScanResult result)
    {
        try { Store_(result); }
        catch (Exception ex)
        {
            if (result.Verdict == Verdict.Bedrohung) Failed?.Invoke(result.Path, ex.Message);
            throw;
        }
    }

    static void Store_(ScanResult result)
    {
        if (new FileInfo(result.Path).Length > 500_000_000)
            throw new IOException("Datei ist größer als 500 MB");

        var key = Key();
        var plain = File.ReadAllBytes(result.Path);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(key, 16)) aes.Encrypt(nonce, plain, cipher, tag);

        var item = new QuarantineItem(Guid.NewGuid().ToString("N"), result.Path, DateTime.Now, string.Join("; ", result.Findings), result.Sha256);
        File.WriteAllBytes(Path.Combine(Store, item.Id + ".bin"), nonce.Concat(tag).Concat(cipher).ToArray());
        File.WriteAllText(Path.Combine(Store, item.Id + ".json"), JsonSerializer.Serialize(item));
        try
        {
            // schreibgeschützte Dateien ließen sich sonst nicht entfernen
            File.SetAttributes(result.Path, FileAttributes.Normal);
            File.Delete(result.Path);
        }
        catch
        {
            // Original bleibt: keinen falschen Quarantäne-Eintrag behalten
            Delete(item);
            throw;
        }
    }

    public static IEnumerable<QuarantineItem> List()
    {
        Directory.CreateDirectory(Store);
        var items = new List<QuarantineItem>();
        foreach (var file in Directory.GetFiles(Store, "*.json"))
        {
            // eine beschädigte Datei darf den Programmstart nicht verhindern
            try
            {
                if (JsonSerializer.Deserialize<QuarantineItem>(File.ReadAllText(file)) is { } item) items.Add(item);
            }
            catch (JsonException) { }
            catch (IOException) { }
        }
        return items.OrderByDescending(i => i.Date);
    }

    public static void Restore(QuarantineItem item)
    {
        var data = File.ReadAllBytes(Path.Combine(Store, item.Id + ".bin"));
        var plain = new byte[data.Length - 28];
        using (var aes = new AesGcm(Key(), 16)) aes.Decrypt(data.AsSpan(0, 12), data.AsSpan(28), data.AsSpan(12, 16), plain);
        Directory.CreateDirectory(Path.GetDirectoryName(item.OriginalPath)!);
        using (var target = new FileStream(item.OriginalPath, FileMode.CreateNew)) target.Write(plain);
        Delete(item);
    }

    public static void Delete(QuarantineItem item)
    {
        File.Delete(Path.Combine(Store, item.Id + ".bin"));
        File.Delete(Path.Combine(Store, item.Id + ".json"));
    }
}
