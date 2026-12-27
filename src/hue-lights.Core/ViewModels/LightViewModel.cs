namespace hue_lights.Core.ViewModels;

/// <summary>Een lamp in de lijst, met een schakelaar en soms een lichtbalk om te dimmen.</summary>
public sealed class LightViewModel : ObservableObject
{
    private readonly MainViewModel panel;
    private readonly IBridge bridge;

    private bool isOn;
    private bool busy;
    private bool dragging;
    private bool dimming;
    private double sliderValue;

    internal LightViewModel(MainViewModel panel, IBridge bridge, Light light)
    {
        this.panel = panel;
        this.bridge = bridge;
        Light = light;
        ShowState();
    }

    /// <summary>De laatst bekende stand op de bridge.</summary>
    public Light Light { get; private set; }

    public string Name => Light.Name;

    public bool Reachable => Light.Reachable;

    public bool CanSwitch => Light.Reachable && !busy && !dimming;

    public bool ShowSlider => Light.Reachable && Light.Brightness is not null;

    public bool CanDim => ShowSlider && !busy;

    /// <summary>Of de balk licht toont. Ook tijdens het slepen over een lamp die nog uit staat.</summary>
    public bool IsLit => Light.On || Held;

    public string BrightnessLabel => panel.Texts.Format("brightness_label", Name);

    /// <summary>De stand van de schakelaar. Omzetten stuurt een opdracht; bij een fout springt hij terug.</summary>
    public bool IsOn
    {
        get => isOn;
        set
        {
            if (value != isOn && CanSwitch)
            {
                isOn = value;
                _ = ToggleAsync(value);
            }
        }
    }

    /// <summary>De stand van de schuif. Tijdens het slepen verandert alleen de tekst; bij loslaten gaat de opdracht weg.</summary>
    public double SliderValue
    {
        get => sliderValue;
        set
        {
            double rounded = ToSlider(value);

            if (rounded == sliderValue)
            {
                return;
            }

            sliderValue = rounded;
            Raise();
            Raise(nameof(State));

            if (!dragging)
            {
                _ = DimAsync();
            }
        }
    }

    public string State
    {
        get
        {
            if (!Light.Reachable)
            {
                return panel.Texts["state_unreachable"];
            }

            if (!IsLit)
            {
                return panel.Texts["state_off"];
            }

            return Light.Brightness is null ? panel.Texts["state_on"] : panel.Texts.Format("state_on_percent", sliderValue);
        }
    }

    // Een schuif die je vasthoudt of die nog verstuurd wordt, verspringt niet onder je handen.
    private bool Held => dragging || dimming;

    public void StartDrag()
    {
        dragging = true;
        Raise("");
    }

    public void EndDrag()
    {
        dragging = false;
        _ = DimAsync();
    }

    /// <summary>Neemt een verse stand van de bridge over, behalve tijdens een eigen opdracht.</summary>
    internal void Update(Light fresh)
    {
        if (!busy && !dimming)
        {
            Light = fresh;
            ShowState();
        }
    }

    /// <summary>Volgt de schakelaar van de kamer.</summary>
    internal void FollowRoom(bool on)
    {
        Light = Light with { On = on && Light.Reachable };
        ShowState();
    }

    private static double ToSlider(double value) => Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 1, 100);

    private void ShowState()
    {
        if (!busy)
        {
            isOn = Light.On;
        }

        if (!Held && Light.Brightness is { } brightness)
        {
            sliderValue = ToSlider(brightness);
        }

        Raise("");
    }

    private async Task ToggleAsync(bool on)
    {
        busy = true;
        Raise("");

        try
        {
            await bridge.SetLightAsync(Light.Id, on);
            Light = Light with { On = on };
            panel.ClearError();
            panel.UpdateSummary();
        }
        catch (Exception error)
        {
            panel.ShowError(error, Name);
        }

        busy = false;
        ShowState();
    }

    // Er loopt per lamp één opdracht tegelijk; daarna gaat alleen de nieuwste stand van de schuif nog mee.
    private async Task DimAsync()
    {
        if (dimming || Light.Brightness is not { } known || (Light.On && ToSlider(known) == sliderValue))
        {
            return;
        }

        dimming = true;
        Raise("");

        try
        {
            do
            {
                double brightness = sliderValue;
                await bridge.SetBrightnessAsync(Light.Id, brightness);
                Light = Light with { On = true, Brightness = brightness };
            }
            while (Light.Brightness != sliderValue);

            panel.ClearError();
            panel.UpdateSummary();
        }
        catch (Exception error)
        {
            panel.ShowError(error, Name);
        }

        dimming = false;
        ShowState();
    }
}
