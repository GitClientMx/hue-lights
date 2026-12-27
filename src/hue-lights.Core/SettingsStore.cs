using System.Text.Json;

namespace hue_lights.Core;

/// <summary>Wat de app onthoudt. Het adres en de key blijven op deze computer.</summary>
public sealed class AppSettings
{
    public string? Address { get; set; }

    public string? Key { get; set; }

    /// <summary>De vingerafdruk van het certificaat van de bridge; zie CertificatePin.</summary>
    public string? Fingerprint { get; set; }

    /// <summary>De gekozen taal (en of nl), of null voor de taal van Windows.</summary>
    public string? Language { get; set; }

    /// <summary>Het gekozen thema (light of dark), of null voor het thema van Windows.</summary>
    public string? Theme { get; set; }

    // In een zelf aangepast bestand kan null staan; dan geldt een lege lijst.
    public List<string> RoomOrder { get; set => field = value ?? []; } = [];

    public List<string> HiddenRooms { get; set => field = value ?? []; } = [];
}

/// <summary>Leest en bewaart de instellingen in een JSON-bestand.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string path;

    public SettingsStore(string path)
    {
        this.path = path;
        Current = Load(path);
    }

    /// <summary>De map van de gebruiker, buiten de map van de app en buiten de repository.</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hue-lights", "settings.json");

    public AppSettings Current { get; }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Eerst een los bestand, zodat een afgebroken opslag de oude instellingen niet beschadigt.
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(Current, Json));
        File.Move(temporary, path, overwrite: true);
    }

    private static AppSettings Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }
}
