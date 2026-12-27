using hue_lights.Core;

namespace hue_lights.Tests;

public class DemoBridgeTests
{
    private readonly DemoBridge demo = new(new Texts("en"));

    [Fact]
    public async Task HasLightsInEveryRoom()
    {
        IReadOnlyList<Light> lights = await demo.GetLightsAsync();

        Assert.Equal(8, lights.Count);
        Assert.All(lights, light => Assert.NotNull(light.Room?.GroupId));
        Assert.Equal(["Bedroom", "Garden", "Kitchen", "Living room"], lights.Select(light => light.Room!.Name).Distinct().Order());
    }

    [Fact]
    public async Task RemembersCommands()
    {
        await demo.SetLightAsync((await Named("Sofa")).Id, false);
        await demo.SetBrightnessAsync((await Named("Island")).Id, 25);

        Assert.False((await Named("Sofa")).On);
        Assert.Equal(25, (await Named("Island")).Brightness);
    }

    [Fact]
    public async Task UnreachableLightRefusesCommands()
    {
        Light garden = await Named("Garden light");

        Assert.Equal("error_light_unreachable", (await Assert.ThrowsAsync<HueException>(() => demo.SetLightAsync(garden.Id, true))).Key);
        Assert.Equal("error_light_unreachable", (await Assert.ThrowsAsync<HueException>(() => demo.SetBrightnessAsync(garden.Id, 10))).Key);

        await demo.SetRoomAsync(garden.Room!.GroupId!, true);
        Assert.False((await Named("Garden light")).On);
    }

    private async Task<Light> Named(string name) => (await demo.GetLightsAsync()).Single(light => light.Name == name);
}
