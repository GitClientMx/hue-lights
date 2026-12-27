namespace hue_lights.Core;

public static class BridgeAddress
{
    /// <summary>Maakt van '192.168.2.3' of 'http://192.168.2.3/' steeds 'https://192.168.2.3', of null als het geen adres is.</summary>
    public static string? Normalize(string input)
    {
        string host = input.Trim();
        int scheme = host.IndexOf("://", StringComparison.Ordinal);

        if (scheme >= 0)
        {
            if (host[..scheme].ToLowerInvariant() is not ("http" or "https"))
            {
                return null;
            }

            host = host[(scheme + 3)..];
        }

        if (!Uri.TryCreate($"https://{host}", UriKind.Absolute, out Uri? uri) || uri.Host.Length == 0)
        {
            return null;
        }

        // Uri vult een half IP-adres aan: '5' wordt 0.0.0.5. Dat is een tikfout en geen adres.
        if (uri.HostNameType == UriHostNameType.IPv4 && !host.StartsWith(uri.Host, StringComparison.Ordinal))
        {
            return null;
        }

        // Poort 80 hoort bij http, en we verbinden altijd via https.
        return $"https://{(uri.Port == 80 ? uri.Host : uri.Authority)}";
    }
}
