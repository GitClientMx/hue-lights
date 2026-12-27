using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace hue_lights.Core;

/// <summary>Een echte bridge, via de Hue API v2.</summary>
internal sealed class HueBridge(BridgeHttp http, string address, string key) : IBridge
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    // Wijzigingen aan deze resources veranderen wat het paneel toont; sensoren en knoppen niet.
    private static readonly HashSet<string> WatchedTypes = ["light", "zigbee_connectivity", "room"];

    public async Task<IReadOnlyList<Light>> GetLightsAsync()
    {
        Task<List<LightResource>> lightsTask = GetAsync<LightResource>("light");
        Task<List<ConnectivityResource>> connectionsTask = GetAsync<ConnectivityResource>("zigbee_connectivity");
        Task<List<RoomResource>> roomsTask = GetAsync<RoomResource>("room");
        await Task.WhenAll(lightsTask, connectionsTask, roomsTask);

        // Een kamer bevat apparaten, dus ook deze koppeling loopt via de eigenaar van de lamp.
        var roomByDevice = new Dictionary<string, Room>();

        foreach (RoomResource resource in await roomsTask)
        {
            var room = new Room(resource.Id, resource.Metadata.Name, resource.Services.FirstOrDefault(service => service.Rtype == "grouped_light")?.Rid);

            foreach (Reference child in resource.Children)
            {
                roomByDevice[child.Rid] = room;
            }
        }

        // Bereikbaarheid hoort bij het apparaat waar de lamp deel van is, niet bij de lamp zelf.
        HashSet<string> unreachable = [.. (await connectionsTask)
            .Where(connection => connection.Status is "disconnected" or "connectivity_issue")
            .Select(connection => connection.Owner.Rid)];

        return [.. (await lightsTask)
            .Select(light =>
            {
                bool reachable = !unreachable.Contains(light.Owner.Rid);

                // De bridge onthoudt de laatste stand, ook als de lamp al lang geen stroom meer heeft.
                return new Light(light.Id, light.Metadata.Name, roomByDevice.GetValueOrDefault(light.Owner.Rid), reachable,
                    light.On.On && reachable, light.Dimming?.Brightness);
            })
            .OrderBy(light => light.Name, NameOrder.Comparer)];
    }

    public Task SetLightAsync(string id, bool on) => PutAsync($"light/{id}", new { on = new { on } });

    public Task SetBrightnessAsync(string id, double brightness) => PutAsync($"light/{id}", new { on = new { on = true }, dimming = new { brightness } });

    public Task SetRoomAsync(string groupId, bool on) => PutAsync($"grouped_light/{groupId}", new { on = new { on } });

    public async Task WatchAsync(Action onChange, CancellationToken cancellation)
    {
        HttpRequestMessage request = CreateRequest(HttpMethod.Get, "eventstream/clip/v2");
        request.Headers.Accept.ParseAdd("text/event-stream");

        using HttpResponseMessage response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);

        if (!response.IsSuccessStatusCode)
        {
            throw new HueException("error_bridge_status", (int)response.StatusCode);
        }

        onChange();

        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellation));

        while (await reader.ReadLineAsync(cancellation) is { } line)
        {
            if (IsRelevant(line))
            {
                onChange();
            }
        }
    }

    public void Dispose() => http.Dispose();

    private static bool IsRelevant(string line)
    {
        if (!line.StartsWith("data:", StringComparison.Ordinal))
        {
            return false;
        }

        using JsonDocument events = JsonDocument.Parse(line.AsMemory(5));

        return events.RootElement.EnumerateArray()
            .SelectMany(item => item.GetProperty("data").EnumerateArray())
            .Any(resource => WatchedTypes.Contains(resource.GetProperty("type").GetString() ?? ""));
    }

    private Task<List<T>> GetAsync<T>(string path) => ReadAsync<T>(CreateRequest(HttpMethod.Get, $"clip/v2/resource/{path}"));

    private Task PutAsync(string path, object body)
    {
        HttpRequestMessage request = CreateRequest(HttpMethod.Put, $"clip/v2/resource/{path}");
        request.Content = JsonContent.Create(body);

        return ReadAsync<Reference>(request);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, $"{address}/{path}");

        // Zonder controle: een verkeerd geplakte key geeft zo een nette weigering van de bridge in plaats van een FormatException.
        request.Headers.TryAddWithoutValidation("hue-application-key", key);

        return request;
    }

    private async Task<List<T>> ReadAsync<T>(HttpRequestMessage request)
    {
        using HttpResponseMessage response = await http.SendAsync(request);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new HueException("error_key_rejected");
        }

        Envelope<T>? body = null;

        try
        {
            body = await response.Content.ReadFromJsonAsync<Envelope<T>>(Json);
        }
        catch (JsonException)
        {
            // Geen leesbaar antwoord; hieronder volgt dan de melding met de status.
        }

        // De bridge kan ook bij een geslaagde status fouten melden, bijvoorbeeld voor een lamp zonder stroom.
        if (body?.Errors is { Count: > 0 } errors)
        {
            string description = string.Join(' ', errors.Select(error => error.Description));

            throw description.Contains("communication issues", StringComparison.Ordinal)
                ? new HueException("error_light_unreachable")
                : new HueException("error_bridge_message", description);
        }

        if (!response.IsSuccessStatusCode || body?.Data is null)
        {
            throw new HueException("error_bridge_status", (int)response.StatusCode);
        }

        return body.Data;
    }

    private sealed record Envelope<T>(List<BridgeError>? Errors, List<T>? Data);

    private sealed record BridgeError(string Description);

    private sealed record Reference(string Rid, string Rtype);

    private sealed record NameData(string Name);

    private sealed record OnData(bool On);

    private sealed record DimmingData(double Brightness);

    private sealed record LightResource(string Id, Reference Owner, NameData Metadata, OnData On, DimmingData? Dimming);

    private sealed record ConnectivityResource(Reference Owner, string Status);

    private sealed record RoomResource(string Id, NameData Metadata, List<Reference> Children, List<Reference> Services);
}
