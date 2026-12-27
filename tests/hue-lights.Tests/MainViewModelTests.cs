using hue_lights.Core;
using hue_lights.Core.ViewModels;

namespace hue_lights.Tests;

public sealed class MainViewModelTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("hue-lights-").FullName;
    private readonly FakeBridge fake = new();
    private readonly FakeHouse house = new();
    private readonly SettingsStore store;

    public MainViewModelTests() => store = new SettingsStore(SettingsPath);

    private string SettingsPath => Path.Combine(folder, "settings.json");

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task OpensSettingsWithoutBridge()
    {
        MainViewModel panel = CreatePanel();
        await panel.LoadAsync();

        Assert.True(panel.SettingsOpen);
        Assert.Empty(panel.Rooms);
    }

    [Fact]
    public async Task ShowsLightsPerRoom()
    {
        MainViewModel panel = await LoadHouse();

        Assert.Equal(["Keuken", "Slaapkamer", "Tuin", "Woonkamer"], panel.Rooms.Select(room => room.Name));
        Assert.Equal("8 lampen, 3 aan, 1 niet bereikbaar", panel.Status);
        Assert.Equal(["1 van 2 aan", "alles uit", "niet bereikbaar", "2 van 3 aan"], panel.Rooms.Select(room => room.Counter));
        Assert.False(panel.Rooms[2].CanSwitch);
    }

    [Fact]
    public async Task SwitchesLightAndRoom()
    {
        MainViewModel panel = await LoadHouse();
        RoomViewModel living = panel.Rooms[3];
        LightViewModel sofa = living.Lights[0];

        sofa.IsOn = false;
        Assert.False(sofa.CanSwitch);
        await Until(() => sofa.CanSwitch);
        Assert.Equal("Uit", sofa.State);
        Assert.Equal("1 van 3 aan", living.Counter);

        living.IsOn = false;
        await Until(() => living.CanSwitch);
        Assert.All(living.Lights, light => Assert.False(light.IsOn));
        Assert.Equal("alles uit", living.Counter);
    }

    [Fact]
    public async Task DimsOnlyAfterRelease()
    {
        MainViewModel panel = await LoadHouse();
        LightViewModel sofa = panel.Rooms[3].Lights[0];

        sofa.StartDrag();
        sofa.SliderValue = 60;
        sofa.SliderValue = 70.4;
        Assert.Equal("70%", sofa.State);
        await Task.Delay(300);
        Assert.Equal(45, sofa.Light.Brightness);

        sofa.EndDrag();
        await Until(() => sofa.Light.Brightness == 70);
    }

    [Fact]
    public async Task DimmingSwitchesOn()
    {
        MainViewModel panel = await LoadHouse();
        RoomViewModel living = panel.Rooms[3];
        LightViewModel table = living.Lights[1];
        Assert.False(table.IsLit);

        table.StartDrag();
        table.SliderValue = 35;
        Assert.True(table.IsLit);
        Assert.Equal("35%", table.State);
        table.EndDrag();
        await Until(() => table.CanSwitch && table.IsOn);

        Assert.Equal(35, table.Light.Brightness);
        Assert.Equal("3 van 3 aan", living.Counter);
    }

    [Fact]
    public async Task FailedCommandSpringsBack()
    {
        MainViewModel panel = await LoadBridge();
        LightViewModel lamp = panel.Rooms[0].Lights[1];

        // Voor opdrachten geeft deze bridge geen antwoord.
        lamp.IsOn = false;
        await Until(() => lamp.CanSwitch);

        Assert.True(lamp.IsOn);
        Assert.StartsWith("Lamp 10: Geen verbinding", panel.Error);
    }

    [Fact]
    public async Task LightsWithoutRoomComeLast()
    {
        MainViewModel panel = await LoadBridge();

        Assert.Equal(["Woonkamer", "Zonder kamer"], panel.Rooms.Select(room => room.Name));
        Assert.False(panel.Rooms[1].HasSwitch);
        Assert.False(panel.Rooms[1].Lights[0].ShowSlider);
    }

    [Fact]
    public async Task RemembersOrderAndHiddenRooms()
    {
        MainViewModel panel = await LoadHouse();

        // Keuken verborgen, dus Slaapkamer omlaag gaat voorbij Tuin en omhoog heeft geen zichtbare buur.
        panel.Rooms[0].HideCommand.Execute(null);
        panel.MoveRoom(panel.Rooms[1], up: false);
        panel.MoveRoom(panel.Rooms[1], up: true);
        Assert.Equal("Verborgen kamers (1) · 1 aan", panel.HiddenTitle);

        panel = await LoadHouse(new SettingsStore(SettingsPath));
        Assert.Equal(["Keuken", "Tuin", "Slaapkamer", "Woonkamer"], panel.Rooms.Select(room => room.Name));
        Assert.True(panel.Rooms[0].IsHidden);

        panel.Rooms[0].ShowCommand.Execute(null);
        Assert.False(panel.HasHiddenRooms);
    }

    [Fact]
    public async Task CancelledDragRestoresOrder()
    {
        MainViewModel panel = await LoadHouse();
        RoomViewModel kitchen = panel.Rooms[0];

        panel.DragRoom(kitchen, panel.Rooms[2], below: true);
        Assert.Equal(["Slaapkamer", "Tuin", "Keuken", "Woonkamer"], panel.Rooms.Select(room => room.Name));
        panel.DragRoom(kitchen, panel.Rooms[0], below: false);
        Assert.Equal("Keuken", panel.Rooms[0].Name);

        panel.DragRoom(kitchen, panel.Rooms[3], below: true);
        panel.RestoreOrder();
        Assert.Equal(["Keuken", "Slaapkamer", "Tuin", "Woonkamer"], panel.Rooms.Select(room => room.Name));
    }

    [Fact]
    public async Task PairsAfterButtonPress()
    {
        int attempts = 0;
        fake.Answers["POST /api"] = () => FakeBridge.Json(++attempts < 3
            ? """[{"error":{"type":101,"description":"link button not pressed"}}]"""
            : """[{"success":{"username":"test-key"}}]""");
        MainViewModel panel = CreatePanel();
        await panel.LoadAsync();
        panel.Settings.PairInterval = TimeSpan.FromMilliseconds(10);
        panel.Settings.Address = "192.168.1.10";

        await panel.Settings.PairAsync();
        await Until(() => panel.Rooms.Count == 2);

        Assert.False(panel.SettingsOpen);
        AppSettings saved = new SettingsStore(SettingsPath).Current;
        Assert.Equal((FakeBridge.Address, "test-key"), (saved.Address, saved.Key));
    }

    [Fact]
    public async Task LeavingSettingsStopsPairing()
    {
        fake.Answers["POST /api"] = () => FakeBridge.Json("""[{"error":{"type":101,"description":"link button not pressed"}}]""");
        MainViewModel panel = CreatePanel();
        await panel.LoadAsync();
        panel.Settings.PairInterval = TimeSpan.FromMilliseconds(50);
        panel.Settings.Address = "192.168.1.10";

        Task pairing = panel.Settings.PairAsync();
        Assert.False(panel.Settings.CanPair);
        panel.CloseSettingsCommand.Execute(null);
        await pairing;

        Assert.True(panel.Settings.CanPair);
        Assert.Null(store.Current.Key);
    }

    [Fact]
    public async Task LanguageAppliesImmediately()
    {
        MainViewModel panel = await LoadHouse();
        panel.Settings.Language = "en";
        await Until(() => panel.Status.StartsWith("8 lights"));

        Assert.Equal("Lights", panel.Title);
        Assert.Equal("en", new SettingsStore(SettingsPath).Current.Language);
    }

    [Fact]
    public void DamagedSettingsStartFresh()
    {
        File.WriteAllText(SettingsPath, "{ kapot");

        Assert.Null(new SettingsStore(SettingsPath).Current.Address);
    }

    private static async Task Until(Func<bool> condition)
    {
        for (int i = 0; i < 250 && !condition(); i++)
        {
            await Task.Delay(20);
        }

        Assert.True(condition(), "duurde te lang");
    }

    private MainViewModel CreatePanel() => new(store, new Texts("nl"), fake.Connector());

    private async Task<MainViewModel> LoadHouse(SettingsStore? settings = null)
    {
        settings ??= store;
        settings.Current.Address = FakeBridge.Address;
        settings.Current.Key = "test-key";
        var panel = new MainViewModel(settings, new Texts("nl"), new HueConnector(_ => house));
        await panel.LoadAsync();

        return panel;
    }

    private async Task<MainViewModel> LoadBridge()
    {
        store.Current.Address = FakeBridge.Address;
        store.Current.Key = "test-key";
        MainViewModel panel = CreatePanel();
        await panel.LoadAsync();

        return panel;
    }
}
