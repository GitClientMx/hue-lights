using System.Windows.Input;

namespace hue_lights.Core.ViewModels;

/// <summary>Een kamer in de lijst, met een schakelaar voor alle lampen. Zonder Room zijn het de lampen die in geen kamer zitten.</summary>
public sealed class RoomViewModel : ObservableObject
{
    private readonly MainViewModel panel;
    private readonly IBridge bridge;
    private readonly Room? room;

    private bool isOn;
    private bool busy;
    private bool isHidden;

    internal RoomViewModel(MainViewModel panel, IBridge bridge, Room? room, IEnumerable<Light> lights)
    {
        this.panel = panel;
        this.bridge = bridge;
        this.room = room;
        Lights = [.. lights.Select(light => new LightViewModel(panel, bridge, light))];
        HideCommand = new RelayCommand(() => panel.SetHidden(this, true));
        ShowCommand = new RelayCommand(() => panel.SetHidden(this, false));
    }

    /// <summary>Waaronder de volgorde en het verbergen worden onthouden.</summary>
    public string Key => KeyOf(room);

    public Texts Texts => panel.Texts;

    public string Name => room?.Name ?? Texts["no_room"];

    public IReadOnlyList<LightViewModel> Lights { get; }

    public int OnCount => Lights.Count(light => light.Light.On);

    public bool HasSwitch => room?.GroupId is not null;

    public bool CanSwitch => !busy && Lights.Any(light => light.Reachable);

    public string Counter => OnCount > 0
        ? Texts.Format("room_count_on", OnCount, Lights.Count)
        : Texts[Lights.Any(light => light.Reachable) ? "room_all_off" : "room_unreachable"];

    public string SwitchLabel => Texts.Format("room_switch_label", Name);

    public string GripLabel => Texts.Format("grip_label", Name);

    public string HideLabel => Texts.Format("hide_room_label", Name);

    public string ShowLabel => Texts.Format("show_label", Name);

    public ICommand HideCommand { get; }

    public ICommand ShowCommand { get; }

    public bool IsHidden { get => isHidden; internal set => Set(ref isHidden, value); }

    public bool IsOn
    {
        get => isOn;
        set
        {
            if (value != isOn && CanSwitch && room?.GroupId is { } groupId)
            {
                isOn = value;
                _ = ToggleAsync(groupId, value);
            }
        }
    }

    internal static string KeyOf(Room? room) => room?.Id ?? "none";

    internal void ShowState()
    {
        // Tijdens een eigen opdracht blijft de schakelaar staan zoals je hem zette.
        if (!busy)
        {
            isOn = OnCount > 0;
        }

        Raise("");
    }

    private async Task ToggleAsync(string groupId, bool on)
    {
        busy = true;
        Raise(nameof(CanSwitch));

        try
        {
            await bridge.SetRoomAsync(groupId, on);

            foreach (LightViewModel light in Lights)
            {
                light.FollowRoom(on);
            }

            panel.ClearError();
        }
        catch (Exception error)
        {
            panel.ShowError(error, Name);
        }

        busy = false;
        panel.UpdateSummary();
    }
}
