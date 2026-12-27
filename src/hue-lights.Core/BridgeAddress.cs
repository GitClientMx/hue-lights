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
            host = host[(scheme + 3)..];
        }

        return Uri.TryCreate($"https://{host}", UriKind.Absolute, out Uri? uri) && uri.Host.Length > 0
            ? $"https://{uri.Authority}"
            : null;
    }
}
