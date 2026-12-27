using System.Net;
using hue_lights.Core;
using hue_lights.Core.ViewModels;

namespace hue_lights.Tests;

public sealed class SettingsTests : PanelTests
{
    private const string NotPressed = """[{"error":{"type":101,"description":"link button not pressed"}}]""";

    [Fact]
    public void SavesAndLoadsEverything()
    {
        Store.Current.Address = FakeBridge.Address;
        Store.Current.Key = "test-key";
        Store.Current.Fingerprint = "AA";
        Store.Current.Language = "en";
        Store.Current.Theme = "dark";
        Store.Current.RoomOrder = ["r2", "r1"];
        Store.Current.HiddenRooms = ["r1"];
        Store.Save();

        AppSettings loaded = new SettingsStore(SettingsPath).Current;

        Assert.Equivalent(Store.Current, loaded, strict: true);
        Assert.False(File.Exists(SettingsPath + ".tmp"));
    }

    [Fact]
    public void NullListsInTheFileBecomeEmpty()
    {
        Store.Save();
        File.WriteAllText(SettingsPath, """{"RoomOrder":null,"HiddenRooms":null}""");

        AppSettings loaded = new SettingsStore(SettingsPath).Current;

        Assert.Empty(loaded.RoomOrder);
        Assert.Empty(loaded.HiddenRooms);
    }

    [Fact]
    public void UnreadableFileStartsFresh()
    {
        // Een map op de plek van het bestand geeft dezelfde fout als ontbrekende leesrechten.
        Directory.CreateDirectory(SettingsPath);

        Assert.Null(new SettingsStore(SettingsPath).Current.Address);
    }

    [Fact]
    public void OpenShowsSavedValuesAndDropsEdits()
    {
        Store.Current.Address = FakeBridge.Address;
        Store.Current.Key = "test-key";
        MainViewModel panel = CreatePanel();
        panel.Settings.Address = "iets anders";

        panel.OpenSettingsCommand.Execute(null);

        Assert.True(panel.SettingsOpen);
        Assert.Equal("Instellingen", panel.Title);
        Assert.Equal((FakeBridge.Address, "test-key"), (panel.Settings.Address, panel.Settings.Key));
    }

    [Theory]
    [InlineData("geen adres", "test-key", "Vul een geldig adres in, of klik op Zoek.")]
    [InlineData("192.168.1.10", "  ", "Klik op Koppel, of vul bij Handmatig instellen een key in.")]
    public void SaveRejectsIncompleteInput(string address, string key, string message)
    {
        SettingsViewModel settings = CreatePanel().Settings;
        settings.Address = address;
        settings.Key = key;

        settings.SaveCommand.Execute(null);

        Assert.Equal((message, NoticeState.Error), (settings.Message, settings.MessageState));
        Assert.Null(Store.Current.Address);
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void SaveCleansInputAndForgetsTheCertificate()
    {
        Store.Current.Fingerprint = "AA";
        var settings = new SettingsViewModel(Store, new Texts("nl"), Fake.Connector()) { Address = " http://192.168.1.10/ ", Key = " test-key " };
        int saved = 0;
        settings.Saved += () => saved++;

        settings.SaveCommand.Execute(null);

        AppSettings current = new SettingsStore(SettingsPath).Current;
        Assert.Equal((FakeBridge.Address, "test-key", null), (current.Address, current.Key, current.Fingerprint));
        Assert.Equal(1, saved);
    }

    [Theory]
    [InlineData("[]", "", "Geen bridge gevonden.", NoticeState.Error)]
    [InlineData("""[{"internalipaddress":"192.168.1.10"}]""", FakeBridge.Address, "Bridge gevonden.", NoticeState.Ok)]
    [InlineData("""[{"internalipaddress":"192.168.1.10"},{"internalipaddress":"192.168.1.11"}]""", FakeBridge.Address,
        "Meer bridges gevonden: https://192.168.1.10, https://192.168.1.11.", NoticeState.Info)]
    public async Task SearchReportsWhatItFinds(string answer, string address, string message, NoticeState state)
    {
        Fake.Answers["GET /"] = () => FakeBridge.Json(answer);
        SettingsViewModel settings = CreatePanel().Settings;

        await settings.SearchAsync();

        Assert.Equal((address, state), (settings.Address, settings.MessageState));
        Assert.StartsWith(message, settings.Message);
        Assert.True(settings.CanSearch);
    }

    [Fact]
    public async Task SearchExplainsFailures()
    {
        SettingsViewModel settings = CreatePanel().Settings;

        // Zonder antwoord is de dienst onbereikbaar.
        await settings.SearchAsync();
        Assert.Equal("De zoekdienst is niet bereikbaar. Vul het adres zelf in.", settings.Message);

        Fake.Answers["GET /"] = () => FakeBridge.Json("", HttpStatusCode.BadGateway);
        await settings.SearchAsync();
        Assert.Equal("De zoekdienst antwoordde met status 502.", settings.Message);
        Assert.Equal(NoticeState.Error, settings.MessageState);
    }

    [Fact]
    public async Task SearchButtonIsOffWhileSearching()
    {
        var gate = new TaskCompletionSource();
        Fake.Gates["GET /"] = gate.Task;
        Fake.Answers["GET /"] = () => FakeBridge.Json("[]");
        SettingsViewModel settings = CreatePanel().Settings;

        Task search = settings.SearchAsync();
        Assert.False(settings.CanSearch);
        Assert.Equal(("Zoeken…", NoticeState.Busy), (settings.Message, settings.MessageState));
        gate.SetResult();
        await search;

        Assert.True(settings.CanSearch);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LateSearchResultLeavesPairingAlone(bool found)
    {
        var search = new TaskCompletionSource();
        var pair = new TaskCompletionSource();
        Fake.Gates["GET /"] = search.Task;
        Fake.Gates["POST /api"] = pair.Task;
        Fake.Answers["GET /"] = () => found ? FakeBridge.Json("""[{"internalipaddress":"192.168.1.99"}]""") : throw new HttpRequestException();
        Fake.Answers["POST /api"] = () => FakeBridge.Json("""[{"success":{"username":"test-key"}}]""");
        SettingsViewModel settings = CreatePanel().Settings;
        settings.Address = "192.168.1.10";

        Task searching = settings.SearchAsync();
        Task pairing = settings.PairAsync();
        search.SetResult();
        await searching;

        Assert.Equal(("192.168.1.10", NoticeState.Busy), (settings.Address, settings.MessageState));
        Assert.True(settings.CanSearch);
        Assert.False(settings.CanPair);
        pair.SetResult();
        await pairing;
        Assert.Equal(FakeBridge.Address, Store.Current.Address);
    }

    [Fact]
    public async Task PairingGivesUpAfterTwentyAttempts()
    {
        Fake.Answers["POST /api"] = () => FakeBridge.Json(NotPressed);
        SettingsViewModel settings = CreatePanel().Settings;
        settings.PairInterval = TimeSpan.Zero;
        settings.Address = "192.168.1.10";

        await settings.PairAsync();

        Assert.Equal(20, CountRequests("POST /api"));
        Assert.Equal("De knop is niet ingedrukt. Klik op Koppel om het opnieuw te proberen.", settings.Message);
        Assert.True(settings.CanPair);
    }

    [Fact]
    public async Task PairingStopsAtAnError()
    {
        SettingsViewModel settings = CreatePanel().Settings;
        settings.Address = "geen adres";
        await settings.PairAsync();
        Assert.Equal("Vul een geldig adres in, of klik op Zoek.", settings.Message);
        Assert.Empty(Fake.Requests);

        settings.Address = "192.168.1.10";
        await settings.PairAsync();

        Assert.Equal(1, CountRequests("POST /api"));
        Assert.StartsWith("Geen verbinding met de bridge.", settings.Message);
        Assert.True(settings.CanPair);
    }

    [Fact]
    public async Task KeyThatArrivesAfterLeavingIsDropped()
    {
        var gate = new TaskCompletionSource();
        Fake.Gates["POST /api"] = gate.Task;
        Fake.Answers["POST /api"] = () => FakeBridge.Json("""[{"success":{"username":"test-key"}}]""");
        MainViewModel panel = CreatePanel();
        panel.Settings.Address = "192.168.1.10";

        Task pairing = panel.Settings.PairAsync();
        panel.CloseSettingsCommand.Execute(null);
        gate.SetResult();
        await pairing;

        Assert.Null(Store.Current.Key);
    }

    [Fact]
    public void EmptyLanguageFollowsWindows()
    {
        Store.Current.Language = "nl";
        var settings = new SettingsViewModel(Store, new Texts("nl"), Fake.Connector());
        int changes = 0;
        settings.LanguageChanged += () => changes++;

        settings.Language = "nl";
        Assert.Equal(0, changes);

        settings.Language = "";
        Assert.Null(Store.Current.Language);
        Assert.Equal("", settings.Language);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ThemeIsSavedAndEmptyFollowsWindows()
    {
        SettingsViewModel settings = CreatePanel().Settings;
        int changes = 0;
        settings.ThemeChanged += () => changes++;

        settings.Theme = "";
        Assert.Equal(0, changes);

        settings.Theme = "dark";
        Assert.Equal("dark", new SettingsStore(SettingsPath).Current.Theme);
        Assert.Equal(1, changes);

        settings.Theme = "";
        Assert.Null(new SettingsStore(SettingsPath).Current.Theme);
        Assert.Equal(2, changes);
    }
}
