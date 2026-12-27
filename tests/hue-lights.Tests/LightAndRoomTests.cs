using hue_lights.Core.ViewModels;

namespace hue_lights.Tests;

public sealed class LightAndRoomTests : PanelTests
{
    private const string PutLamp = "PUT /clip/v2/resource/light/l10";
    private const string PutPlug = "PUT /clip/v2/resource/light/plug";
    private const string PutRoom = "PUT /clip/v2/resource/grouped_light/g1";

    public LightAndRoomTests()
    {
        foreach (string request in new[] { PutLamp, PutPlug, PutRoom })
        {
            Fake.Answers[request] = () => FakeBridge.Json(Ok);
        }
    }

    [Fact]
    public async Task UnreachableLightIgnoresCommands()
    {
        LightViewModel lamp = (await LoadPanel()).Rooms[0].Lights[0];

        lamp.IsOn = true;

        Assert.False(lamp.IsOn);
        Assert.False(lamp.CanSwitch);
        Assert.False(lamp.ShowSlider);
        Assert.False(lamp.CanDim);
        Assert.Equal("Niet bereikbaar", lamp.State);
        Assert.Equal(0, CountRequests("PUT /clip/v2/resource/light/l2"));
    }

    [Fact]
    public async Task PlugShowsOnOrOffWithoutPercentage()
    {
        LightViewModel plug = (await LoadPanel()).Rooms[1].Lights[0];
        Assert.Equal("Aan", plug.State);

        plug.IsOn = false;
        await Until(() => plug.CanSwitch);

        Assert.Equal("Uit", plug.State);
        Assert.Equal(["""{"on":{"on":false}}"""], BodiesOf(PutPlug));
    }

    [Theory]
    [InlineData(-20, 1)]
    [InlineData(0, 1)]
    [InlineData(1.5, 2)]
    [InlineData(62.5, 63)]
    [InlineData(250, 100)]
    public async Task SliderRoundsAndStaysInRange(double value, double expected)
    {
        LightViewModel lamp = (await LoadPanel()).Rooms[0].Lights[1];

        lamp.StartDrag();
        lamp.SliderValue = value;

        Assert.Equal(expected, lamp.SliderValue);
        Assert.Equal(0, CountRequests(PutLamp));
    }

    [Fact]
    public async Task SliderWithoutDraggingSendsImmediately()
    {
        LightViewModel lamp = (await LoadPanel()).Rooms[0].Lights[1];
        Assert.Equal(45, lamp.SliderValue);

        lamp.SliderValue = 46;
        await Until(() => lamp.CanSwitch);

        Assert.Equal(46, lamp.Light.Brightness);
        Assert.Equal(["""{"on":{"on":true},"dimming":{"brightness":46}}"""], BodiesOf(PutLamp));
    }

    [Fact]
    public async Task ReleasingAtTheSameValueSendsNothing()
    {
        LightViewModel lamp = (await LoadPanel()).Rooms[0].Lights[1];

        lamp.StartDrag();
        lamp.EndDrag();

        Assert.True(lamp.CanSwitch);
        Assert.Equal(0, CountRequests(PutLamp));
    }

    [Fact]
    public async Task ReleasingAtTheSameValueSwitchesOnALightThatIsOff()
    {
        LightViewModel lamp = (await LoadPanel()).Rooms[0].Lights[1];
        lamp.IsOn = false;
        await Until(() => lamp.CanSwitch);

        lamp.StartDrag();
        lamp.EndDrag();
        await Until(() => lamp.CanSwitch);

        Assert.True(lamp.IsOn);
        Assert.Equal("""{"on":{"on":true},"dimming":{"brightness":45}}""", BodiesOf(PutLamp)[^1]);
    }

    [Fact]
    public async Task OnlyTheNewestValueFollowsARunningCommand()
    {
        LightViewModel lamp = (await LoadPanel()).Rooms[0].Lights[1];
        var gate = new TaskCompletionSource();
        Fake.Gates[PutLamp] = gate.Task;

        lamp.SliderValue = 50;
        lamp.SliderValue = 60;
        lamp.SliderValue = 70;
        Assert.False(lamp.CanSwitch);
        gate.SetResult();
        await Until(() => lamp.CanSwitch);

        Assert.Equal(
            ["""{"on":{"on":true},"dimming":{"brightness":50}}""", """{"on":{"on":true},"dimming":{"brightness":70}}"""],
            BodiesOf(PutLamp));
        Assert.Equal("70%", lamp.State);
    }

    [Fact]
    public async Task FailedDimmingRestoresTheSlider()
    {
        MainViewModel panel = await LoadPanel();
        LightViewModel lamp = panel.Rooms[0].Lights[1];
        Fake.Answers[PutLamp] = () => FakeBridge.Json("""{"errors":[{"description":"te druk"}],"data":[]}""");

        lamp.SliderValue = 90;
        await Until(() => lamp.CanSwitch);

        Assert.Equal(45, lamp.SliderValue);
        Assert.Equal("Lamp 10: De bridge meldt: te druk", panel.Error);
    }

    [Fact]
    public async Task RoomSwitchSkipsUnreachableLights()
    {
        RoomViewModel room = (await LoadPanel()).Rooms[0];
        room.IsOn = false;
        await Until(() => room.CanSwitch);
        Assert.Equal("alles uit", room.Counter);

        room.IsOn = true;
        await Until(() => room.CanSwitch);

        Assert.Equal([false, true], room.Lights.Select(light => light.IsOn));
        Assert.Equal("1 van 2 aan", room.Counter);
        Assert.Equal(["""{"on":{"on":false}}""", """{"on":{"on":true}}"""], BodiesOf(PutRoom));
    }

    [Fact]
    public async Task FailedRoomSwitchSpringsBack()
    {
        MainViewModel panel = await LoadPanel();
        RoomViewModel room = panel.Rooms[0];
        Fake.Answers[PutRoom] = () => FakeBridge.Json("", System.Net.HttpStatusCode.Forbidden);

        room.IsOn = false;
        await Until(() => room.CanSwitch);

        Assert.True(room.IsOn);
        Assert.Equal("Woonkamer: De bridge weigert de application key. Controleer de instellingen.", panel.Error);
    }

    [Fact]
    public async Task RoomWithoutGroupHasNoSwitch()
    {
        RoomViewModel room = (await LoadPanel()).Rooms[1];

        room.IsOn = false;

        Assert.True(room.IsOn);
        Assert.False(room.HasSwitch);
        Assert.Equal("none", room.Key);
    }

    [Fact]
    public async Task LabelsNameTheRoomAndTheLight()
    {
        RoomViewModel room = (await LoadPanel()).Rooms[0];

        Assert.Equal("Alle lampen in Woonkamer", room.SwitchLabel);
        Assert.Equal("Woonkamer omhoog verplaatsen, of gebruik pijl omhoog en omlaag", room.GripLabel);
        Assert.Equal("Woonkamer verbergen", room.HideLabel);
        Assert.Equal("Woonkamer weer tonen", room.ShowLabel);
        Assert.Equal("Helderheid van Lamp 2", room.Lights[0].BrightnessLabel);
    }
}
