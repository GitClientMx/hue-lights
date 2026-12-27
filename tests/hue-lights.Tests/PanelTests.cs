using hue_lights.Core;
using hue_lights.Core.ViewModels;

namespace hue_lights.Tests;

/// <summary>Een paneel op een nagebootste bridge, met instellingen in een tijdelijke map.</summary>
public abstract class PanelTests : IDisposable
{
    protected const string Ok = """{"errors":[],"data":[{"rid":"x","rtype":"light"}]}""";

    private readonly string folder = Directory.CreateTempSubdirectory("hue-lights-").FullName;

    protected PanelTests() => Store = new SettingsStore(SettingsPath);

    protected string SettingsPath => Path.Combine(folder, "map", "settings.json");

    protected SettingsStore Store { get; }

    internal FakeBridge Fake { get; } = new();

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Wacht op een toestand, met een ruime grens zodat een fout de suite niet laat hangen.</summary>
    protected static async Task Until(Func<bool> condition)
    {
        for (int i = 0; i < 1000 && !condition(); i++)
        {
            await Task.Delay(5);
        }

        Assert.True(condition(), "duurde te lang");
    }

    protected MainViewModel CreatePanel() => new(Store, new Texts("nl"), Fake.Connector());

    protected async Task<MainViewModel> LoadPanel()
    {
        Store.Current.Address = FakeBridge.Address;
        Store.Current.Key = "test-key";
        MainViewModel panel = CreatePanel();
        await panel.LoadAsync();

        return panel;
    }

    protected int CountRequests(string request)
    {
        lock (Fake.Requests)
        {
            return Fake.Requests.Count(sent => sent.Request == request);
        }
    }

    protected string[] BodiesOf(string request)
    {
        lock (Fake.Requests)
        {
            return [.. Fake.Requests.Where(sent => sent.Request == request).Select(sent => sent.Body)];
        }
    }
}
