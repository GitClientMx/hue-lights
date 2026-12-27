using System.Net;
using hue_lights.Core.ViewModels;

namespace hue_lights.Tests;

/// <summary>Laden, fouten bij het laden en automatisch bijwerken via de eventstream.</summary>
public sealed class RefreshTests : PanelTests
{
    private const string GetLights = "GET /clip/v2/resource/light";
    private const string Events = "GET /eventstream/clip/v2";

    [Fact]
    public async Task FailedLoadShowsOnlyTheError()
    {
        Fake.Answers[GetLights] = () => FakeBridge.Json("", HttpStatusCode.Forbidden);

        MainViewModel panel = await LoadPanel();

        Assert.Empty(panel.Rooms);
        Assert.Equal("", panel.Status);
        Assert.Equal("De bridge weigert de application key. Controleer de instellingen.", panel.Error);
        Assert.False(panel.SettingsOpen);
        Assert.Equal(0, CountRequests(Events));
    }

    [Fact]
    public async Task OnlyTheLatestLoadCounts()
    {
        var gate = new TaskCompletionSource();
        Fake.Gates[GetLights] = gate.Task;
        Store.Current.Address = FakeBridge.Address;
        Store.Current.Key = "test-key";
        MainViewModel panel = CreatePanel();
        Task first = panel.LoadAsync();
        Assert.Equal("Laden…", panel.Status);

        // De koppeling verdwijnt terwijl het eerste antwoord nog onderweg is.
        Store.Current.Key = null;
        await panel.LoadAsync();
        gate.SetResult();
        await first;

        Assert.Empty(panel.Rooms);
        Assert.Equal("Koppel eerst je bridge bij Instellingen.", panel.Status);
    }

    [Fact]
    public async Task RefreshUpdatesInPlaceAndKeepsAHeldSlider()
    {
        // Pas na het laden komt de eventstream op gang, met daarna meteen het einde van de verbinding.
        var connected = new TaskCompletionSource();
        Fake.Gates[Events] = connected.Task;
        Fake.Answers[Events] = () => FakeBridge.Json("");
        MainViewModel panel = await LoadPanel();
        RoomViewModel room = panel.Rooms[0];
        LightViewModel lamp = room.Lights[1];
        lamp.StartDrag();
        lamp.SliderValue = 20;

        Fake.Answers[GetLights] = () => FakeBridge.Json(Lights("Lamp 2", """{"on":false}""", 90));
        connected.SetResult();
        await Until(() => panel.Status == "3 lampen, 1 aan, 1 niet bereikbaar");

        Assert.Same(room, panel.Rooms[0]);
        Assert.Same(lamp, room.Lights[1]);
        Assert.Equal(90, lamp.Light.Brightness);
        Assert.Equal(20, lamp.SliderValue);

        // Bijwerken wist de melding over de verbroken verbinding niet.
        Assert.Equal("Automatisch bijwerken is onderbroken. Er wordt opnieuw verbonden…", panel.Error);
    }

    [Fact]
    public async Task ChangedNameRebuildsTheRooms()
    {
        var connected = new TaskCompletionSource();
        Fake.Gates[Events] = connected.Task;
        Fake.Answers[Events] = () => FakeBridge.Json("");
        MainViewModel panel = await LoadPanel();
        RoomViewModel room = panel.Rooms[0];

        Fake.Answers[GetLights] = () => FakeBridge.Json(Lights("Leeslamp", """{"on":true}""", 45));
        connected.SetResult();
        await Until(() => panel.Rooms.Count == 2 && panel.Rooms[0] != room);

        Assert.Equal(["Lamp 10", "Leeslamp"], panel.Rooms[0].Lights.Select(light => light.Name));
    }

    [Fact]
    public async Task TemporaryFailureRetriesUntilTheBridgeAnswers()
    {
        Func<HttpResponseMessage> lights = Fake.Answers[GetLights];
        int attempts = 0;
        Fake.Answers[GetLights] = () => ++attempts < 3 ? FakeBridge.Json("", HttpStatusCode.ServiceUnavailable) : lights();
        var events = new TaskCompletionSource();
        Fake.Gates[Events] = events.Task;
        Store.Current.Address = FakeBridge.Address;
        Store.Current.Key = "test-key";
        MainViewModel panel = CreatePanel();
        panel.ReconnectDelay = TimeSpan.FromMilliseconds(1);
        List<string> errors = [];
        panel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Error))
            {
                errors.Add(panel.Error);
            }
        };

        await panel.LoadAsync();
        await Until(() => panel.Status == "3 lampen, 2 aan, 1 niet bereikbaar");

        // Eén keer getoond en één keer gewist, zonder knipperen; de twee mislukte verbindingen zijn opgeruimd.
        Assert.Equal(["De bridge antwoordde met status 503.", ""], errors);
        Assert.Equal(2, Fake.Closed);
    }

    [Fact]
    public async Task RejectedKeyIsNotRetried()
    {
        Fake.Answers[GetLights] = () => FakeBridge.Json("", HttpStatusCode.Forbidden);
        Store.Current.Address = FakeBridge.Address;
        Store.Current.Key = "test-key";
        MainViewModel panel = CreatePanel();
        panel.ReconnectDelay = TimeSpan.Zero;

        await panel.LoadAsync();

        // Zonder wachttijd zou een nieuwe poging hier al verstuurd zijn.
        Assert.Equal(1, CountRequests(GetLights));
    }

    [Fact]
    public async Task OrderKeepsThePlaceOfMissingRooms()
    {
        Store.Current.RoomOrder = ["weg1", "none", "weg2", "weg3", "r1"];
        MainViewModel panel = await LoadPanel();
        Assert.Equal(["none", "r1"], panel.Rooms.Select(room => room.Key));

        panel.MoveRoom(panel.Rooms[1], up: true);

        Assert.Equal(["weg1", "r1", "none", "weg2", "weg3"], Store.Current.RoomOrder);
    }

    private static string Lights(string secondName, string firstOn, double brightness) => $$$"""
        {"errors":[],"data":[
          {"id":"l10","owner":{"rid":"d1","rtype":"device"},"metadata":{"name":"Lamp 10"},"on":{{{firstOn}}},"dimming":{"brightness":{{{brightness}}}}},
          {"id":"l2","owner":{"rid":"d2","rtype":"device"},"metadata":{"name":"{{{secondName}}}"},"on":{"on":true},"dimming":{"brightness":80}},
          {"id":"plug","owner":{"rid":"d3","rtype":"device"},"metadata":{"name":"Stekker"},"on":{"on":true}}]}
        """;
}
