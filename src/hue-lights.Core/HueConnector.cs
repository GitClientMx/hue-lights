using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace hue_lights.Core;

/// <summary>Zoekt bridges, koppelt ermee en maakt er verbinding mee.</summary>
public sealed class HueConnector(Func<CertificatePin?, HttpMessageHandler>? createHandler = null)
{
    // Foutcode van de bridge zolang de ronde knop niet is ingedrukt.
    private const int LinkButtonNotPressed = 101;

    private readonly Func<CertificatePin?, HttpMessageHandler> createHandler = createHandler ?? BridgeHttp.CreateHandler;

    /// <summary>Vraagt de zoekdienst van Philips welke bridges er op dit netwerk zijn.</summary>
    public async Task<IReadOnlyList<string>> DiscoverAsync()
    {
        var http = new BridgeHttp(createHandler(null), null);
        using HttpResponseMessage response = await http.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://discovery.meethue.com/"));

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new HueException("error_discovery_rate");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new HueException("error_discovery_status", (int)response.StatusCode);
        }

        JsonElement bridges = await response.Content.ReadFromJsonAsync<JsonElement>();

        return [.. bridges.EnumerateArray()
            .Select(bridge => BridgeAddress.Normalize(bridge.GetProperty("internalipaddress").GetString() ?? ""))
            .OfType<string>()];
    }

    /// <summary>Vraagt de bridge om een application key. Geeft null zolang de knop op de bridge niet is ingedrukt.</summary>
    public async Task<string?> CreateKeyAsync(string address, CertificatePin pin)
    {
        var http = new BridgeHttp(createHandler(pin), pin);
        using HttpResponseMessage response = await http.SendAsync(new HttpRequestMessage(HttpMethod.Post, $"{address}/api")
        {
            Content = JsonContent.Create(new { devicetype = "hue_lights#windows" }),
        });

        if (!response.IsSuccessStatusCode)
        {
            throw new HueException("error_bridge_status", (int)response.StatusCode);
        }

        JsonElement result = (await response.Content.ReadFromJsonAsync<JsonElement>())[0];

        if (result.TryGetProperty("success", out JsonElement success))
        {
            return success.GetProperty("username").GetString();
        }

        JsonElement error = result.GetProperty("error");

        return error.GetProperty("type").GetInt32() == LinkButtonNotPressed
            ? null
            : throw new HueException("error_bridge_message", error.GetProperty("description").GetString() ?? "");
    }

    public IBridge Connect(string address, string key, CertificatePin pin) =>
        new HueBridge(new BridgeHttp(createHandler(pin), pin), address, key);
}
