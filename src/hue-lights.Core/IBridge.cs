namespace hue_lights.Core;

/// <summary>Wat het paneel van een bridge nodig heeft.</summary>
public interface IBridge : IDisposable
{
    /// <summary>Haalt alle lampen op, gesorteerd op naam.</summary>
    Task<IReadOnlyList<Light>> GetLightsAsync();

    /// <summary>Zet één lamp aan of uit.</summary>
    Task SetLightAsync(string id, bool on);

    /// <summary>Zet een lamp aan op deze helderheid, een percentage van 1 tot 100.</summary>
    Task SetBrightnessAsync(string id, double brightness);

    /// <summary>Zet alle lampen van een kamer in één keer aan of uit.</summary>
    Task SetRoomAsync(string groupId, bool on);

    /// <summary>
    /// Roept onChange aan zodra er iets kan zijn veranderd, ook direct na het verbinden.
    /// Eindigt als de bridge de verbinding sluit of het token wordt afgebroken.
    /// </summary>
    Task WatchAsync(Action onChange, CancellationToken cancellation);
}
