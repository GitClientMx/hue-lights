using System.Text.Json;

namespace hue_lights.Tests;

/// <summary>Een nagebootste bridge met vier kamers, die opdrachten onthoudt. De tuinlamp heeft geen stroom.</summary>
internal sealed class FakeHouse : HttpMessageHandler
{
    private readonly List<Lamp> lamps =
    [
        new("Plafondlamp", "Woonkamer", true, 80),
        new("Bank", "Woonkamer", true, 45),
        new("Eettafel", "Woonkamer", false, 100),
        new("Aanrecht", "Keuken", true, 100),
        new("Kookeiland", "Keuken", false, 60),
        new("Nachtlampje links", "Slaapkamer", false, 30),
        new("Nachtlampje rechts", "Slaapkamer", false, 30),
        new("Tuinlamp", "Tuin", true, 100),
    ];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath);

        // De eventstream blijft open zonder iets te melden.
        if (path.StartsWith("/eventstream", StringComparison.Ordinal))
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        // Even wachten, zodat een opdracht net als bij een echte bridge niet meteen klaar is.
        await Task.Delay(20, cancellationToken);
        string[] parts = path["/clip/v2/resource/".Length..].Split('/');

        if (request.Method == HttpMethod.Put)
        {
            Change(parts[0], parts[1], JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement);

            return Answer([]);
        }

        return Answer(parts[0] switch
        {
            "light" => lamps.Select(lamp => (object)new
            {
                id = lamp.Name,
                owner = new { rid = lamp.Name, rtype = "device" },
                metadata = new { name = lamp.Name },
                on = new { on = lamp.On },
                dimming = new { brightness = lamp.Brightness },
            }),
            "zigbee_connectivity" => [new { owner = new { rid = "Tuinlamp", rtype = "device" }, status = "connectivity_issue" }],
            _ => lamps.GroupBy(lamp => lamp.Room).Select(room => (object)new
            {
                id = room.Key,
                metadata = new { name = room.Key },
                children = room.Select(lamp => new { rid = lamp.Name, rtype = "device" }),
                services = new[] { new { rid = room.Key, rtype = "grouped_light" } },
            }),
        });
    }

    private static HttpResponseMessage Answer(IEnumerable<object> data) =>
        FakeBridge.Json(JsonSerializer.Serialize(new { errors = Array.Empty<object>(), data }));

    private void Change(string type, string id, JsonElement body)
    {
        foreach (Lamp lamp in lamps.Where(lamp => (type == "light" ? lamp.Name : lamp.Room) == id))
        {
            if (body.TryGetProperty("on", out JsonElement on))
            {
                lamp.On = on.GetProperty("on").GetBoolean();
            }

            if (body.TryGetProperty("dimming", out JsonElement dimming))
            {
                lamp.Brightness = dimming.GetProperty("brightness").GetDouble();
            }
        }
    }

    private sealed class Lamp(string name, string room, bool on, double brightness)
    {
        public string Name { get; } = name;

        public string Room { get; } = room;

        public bool On { get; set; } = on;

        public double Brightness { get; set; } = brightness;
    }
}
