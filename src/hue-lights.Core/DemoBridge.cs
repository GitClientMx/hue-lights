namespace hue_lights.Core;

/// <summary>
/// Een nagebootste bridge met verzonnen kamers en lampen in het geheugen, om de app zonder Hue Bridge te proberen.
/// Er gaat niets over het netwerk. De stand blijft bewaard zolang de app open is.
/// </summary>
public sealed class DemoBridge : IBridge
{
    // Een korte wachttijd, zodat opdrachten aanvoelen zoals bij een echte bridge.
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(150);

    private readonly List<Light> lights;

    /// <summary>Maakt de verzonnen kamers en lampen, in de taal van de app.</summary>
    public DemoBridge(Texts texts)
    {
        Room living = CreateRoom("living");
        Room kitchen = CreateRoom("kitchen");
        Room bedroom = CreateRoom("bedroom");
        Room garden = CreateRoom("garden");

        lights =
        [
            CreateLight("ceiling", living, true, 80),
            CreateLight("sofa", living, true, 45),
            CreateLight("dining", living, false, 100),
            CreateLight("counter", kitchen, true, 100),
            CreateLight("island", kitchen, false, 60),
            CreateLight("bedside_left", bedroom, false, 30),
            CreateLight("bedside_right", bedroom, false, 30),
            // Eén lamp zonder stroom, zodat je ook ziet hoe de app met een onbereikbare lamp omgaat.
            CreateLight("garden", garden, false, 100) with { Reachable = false },
        ];

        Room CreateRoom(string key) => new($"demo-room-{key}", texts[$"demo_room_{key}"], $"demo-group-{key}");

        Light CreateLight(string key, Room room, bool on, double brightness) =>
            new($"demo-light-{key}", texts[$"demo_light_{key}"], room, true, on, brightness);
    }

    public async Task<IReadOnlyList<Light>> GetLightsAsync()
    {
        await Task.Delay(Delay);

        return [.. lights.OrderBy(light => light.Name, NameOrder.Comparer)];
    }

    public Task SetLightAsync(string id, bool on) => ChangeAsync(id, light => light with { On = on });

    public Task SetBrightnessAsync(string id, double brightness) => ChangeAsync(id, light => light with { Brightness = brightness });

    public async Task SetRoomAsync(string groupId, bool on)
    {
        await Task.Delay(Delay);

        for (int i = 0; i < lights.Count; i++)
        {
            if (lights[i].Room?.GroupId == groupId && lights[i].Reachable)
            {
                lights[i] = lights[i] with { On = on };
            }
        }
    }

    public async Task WatchAsync(Action onChange, CancellationToken cancellation)
    {
        onChange();

        await Task.Delay(Timeout.InfiniteTimeSpan, cancellation);
    }

    private async Task ChangeAsync(string id, Func<Light, Light> change)
    {
        await Task.Delay(Delay);

        int index = lights.FindIndex(light => light.Id == id);

        // Dezelfde fout als de echte bridge.
        if (!lights[index].Reachable)
        {
            throw new HueException("error_light_unreachable");
        }

        lights[index] = change(lights[index]);
    }
}
