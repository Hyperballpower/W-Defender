namespace Windows11Defender.Core;

// einfache Warnzeichen, keine Datenbank bekannter Phishing-Seiten
public static class LinkCheck
{
    static readonly string[] Brands = { "roblox", "discord", "paypal", "amazon", "microsoft", "google", "steam", "apple" };
    static readonly string[] Official = { "roblox", "discord", "discordapp", "discordstatus", "paypal", "paypalobjects", "amazon", "amazonaws", "amazontrust", "microsoft", "microsoftonline", "microsoftedgeinsider", "google", "googleusercontent", "googleapis", "googlevideo", "googletagmanager", "google-analytics", "steam", "steampowered", "steamcommunity", "steamstatic", "steamcontent", "apple" };

    public static List<string> Check(string text)
    {
        var reasons = new List<string>();
        if (!Uri.TryCreate(text.Contains("://") ? text : "https://" + text, UriKind.Absolute, out var uri) || !uri.Host.Contains('.'))
            return new() { "Das ist keine gültige Internetadresse" };
        var host = uri.IdnHost.ToLowerInvariant().TrimEnd('.');
        var parts = host.Split('.');
        // bei Endungen wie co.uk zählt das Feld davor
        var index = parts.Length > 2 && parts[^1].Length == 2 && parts[^2] is "co" or "com" or "org" ? parts.Length - 3 : parts.Length - 2;
        var main = parts[Math.Max(index, 0)];

        if (uri.Scheme == "http") reasons.Add("Verbindung ist unverschlüsselt (http)");
        if (uri.HostNameType != UriHostNameType.Dns) reasons.Add("IP-Adresse statt Name");
        if (host.Contains("xn--")) reasons.Add("Sonderzeichen im Namen, mögliche Nachahmung");
        if (uri.UserInfo != "") reasons.Add("Ein @ verschleiert das wahre Ziel");
        if (parts.Length > 4) reasons.Add("Auffallend viele Unterdomänen");
        if (host is "bit.ly" or "tinyurl.com" or "t.co" or "is.gd") reasons.Add("Kurzlink, das Ziel ist verborgen");
        if (uri.HostNameType == UriHostNameType.Dns && !Official.Contains(main))
            foreach (var brand in Brands)
                if (host.Split('.', '-').Any(word => word.StartsWith(brand))) reasons.Add($"Nennt '{brand}', gehört aber offenbar nicht zur offiziellen Adresse");
        if (new[] { ".exe", ".scr", ".msi", ".bat", ".zip" }.Any(x => uri.AbsolutePath.EndsWith(x, StringComparison.OrdinalIgnoreCase))) reasons.Add("Link lädt direkt ein Programm oder Archiv herunter");
        return reasons;
    }
}
