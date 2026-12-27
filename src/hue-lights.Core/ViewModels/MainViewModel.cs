using System.Collections.ObjectModel;
using System.Windows.Input;

namespace hue_lights.Core.ViewModels;

/// <summary>Het venster: de lampen per kamer, de meldingen en het instellingenscherm.</summary>
public sealed class MainViewModel : ObservableObject
{
    private static readonly TimeSpan RefreshDelay = TimeSpan.FromMilliseconds(300);

    private readonly SettingsStore store;
    private readonly HueConnector connector;

    private IBridge? bridge;
    private CancellationTokenSource? stream;
    private bool refreshing;
    private bool outdated;

    // Alleen het antwoord op de laatste aanvraag mag het paneel bijwerken.
    private int latestRequest;

    private string status = "";
    private string error = "";
    private bool settingsOpen;

    public MainViewModel(SettingsStore store, Texts texts, HueConnector connector)
    {
        this.store = store;
        this.connector = connector;
        Texts = texts;
        Settings = new SettingsViewModel(store, texts, connector);

        Settings.Saved += () =>
        {
            CloseSettings();
            _ = LoadAsync();
        };

        Settings.LanguageChanged += () =>
        {
            Raise(nameof(Title));
            _ = LoadAsync();
        };

        RefreshCommand = new RelayCommand(() => _ = LoadAsync());
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        CloseSettingsCommand = new RelayCommand(CloseSettings);
    }

    public Texts Texts { get; }

    public TimeSpan ReconnectDelay { get; set; } = TimeSpan.FromSeconds(5);

    public SettingsViewModel Settings { get; }

    /// <summary>Alle kamers in de gekozen volgorde, ook de verborgen kamers.</summary>
    public ObservableCollection<RoomViewModel> Rooms { get; } = [];

    public string Title => Texts[SettingsOpen ? "title_settings" : "title_lights"];

    public string Status { get => status; private set => Set(ref status, value); }

    /// <summary>Staat los van Status, zodat automatisch bijwerken een fout niet meteen wist.</summary>
    public string Error { get => error; private set => Set(ref error, value); }

    public bool SettingsOpen
    {
        get => settingsOpen;
        private set
        {
            Set(ref settingsOpen, value);
            Raise(nameof(Title));
        }
    }

    public bool HasHiddenRooms => Rooms.Any(room => room.IsHidden);

    /// <summary>De kop boven de verborgen kamers, met het aantal lampen dat daar nog brandt.</summary>
    public string HiddenTitle
    {
        get
        {
            int on = Rooms.Where(room => room.IsHidden).Sum(room => room.OnCount);
            string title = Texts.Format("hidden_rooms", Rooms.Count(room => room.IsHidden));

            return on > 0 ? $"{title} · {Texts.Format("count_on", on)}" : title;
        }
    }

    public ICommand RefreshCommand { get; }

    public ICommand OpenSettingsCommand { get; }

    public ICommand CloseSettingsCommand { get; }

    /// <summary>Verbindt met de bewaarde bridge en toont de lampen.</summary>
    public Task LoadAsync() => LoadAsync(retry: false);

    private async Task LoadAsync(bool retry)
    {
        int request = ++latestRequest;
        AppSettings settings = store.Current;

        stream?.Cancel();
        bridge = null;

        // Bij opnieuw proberen blijft de fout staan tot het lukt.
        if (!retry)
        {
            ClearError();
            Status = Texts["loading"];
        }

        if (settings.Address is null || settings.Key is null)
        {
            ClearRooms();
            Status = Texts["need_pairing"];

            // Bij een eerste start meteen naar het instellingenscherm.
            if (!SettingsOpen)
            {
                OpenSettings();
            }

            return;
        }

        var pin = new CertificatePin(settings.Fingerprint);
        IBridge connection = connector.Connect(settings.Address, settings.Key, pin);

        try
        {
            IReadOnlyList<Light> lights = await connection.GetLightsAsync();

            if (request != latestRequest)
            {
                connection.Dispose();

                return;
            }

            if (settings.Fingerprint != pin.Fingerprint)
            {
                settings.Fingerprint = pin.Fingerprint;
                store.Save();
            }

            bridge = connection;
            ClearError();
            Render(lights);
            stream = new CancellationTokenSource();
            _ = WatchAsync(connection, stream.Token);
        }
        catch (Exception failure)
        {
            connection.Dispose();

            if (request != latestRequest)
            {
                return;
            }

            bridge = null;
            ClearRooms();
            Status = "";
            ShowError(failure);

            if (IsTemporary(failure))
            {
                _ = RetryAsync(request);
            }
        }
    }

    /// <summary>Verplaatst een kamer tijdens het slepen. De volgorde is pas bewaard na SaveOrder.</summary>
    public void DragRoom(RoomViewModel room, RoomViewModel target, bool below)
    {
        int from = Rooms.IndexOf(room);
        int to = Rooms.IndexOf(target);

        // De lijst kan tijdens het slepen opnieuw zijn opgebouwd.
        if (from < 0 || to < 0 || from == to)
        {
            return;
        }

        if (below)
        {
            to++;
        }

        if (from < to)
        {
            to--;
        }

        if (from != to)
        {
            Rooms.Move(from, to);
        }
    }

    /// <summary>Verplaatst een kamer één plek langs de zichtbare kamers.</summary>
    public void MoveRoom(RoomViewModel room, bool up)
    {
        int index = Rooms.IndexOf(room);
        int step = up ? -1 : 1;
        int neighbour = index + step;

        while (neighbour >= 0 && neighbour < Rooms.Count && Rooms[neighbour].IsHidden)
        {
            neighbour += step;
        }

        if (index >= 0 && neighbour >= 0 && neighbour < Rooms.Count)
        {
            // De buurman verplaatsen in plaats van deze kamer, zodat de focus op de greep blijft.
            Rooms.Move(neighbour, index);
            SaveOrder();
        }
    }

    public void SaveOrder()
    {
        List<string> order = [.. Rooms.Select(room => room.Key)];
        string? previous = null;

        // Een kamer die nu ontbreekt, houdt zijn plek achter de kamer die er al voor stond.
        foreach (string key in store.Current.RoomOrder)
        {
            if (!order.Contains(key))
            {
                order.Insert(previous is null ? 0 : order.IndexOf(previous) + 1, key);
            }

            previous = key;
        }

        store.Current.RoomOrder = order;
        store.Save();
    }

    /// <summary>Zet de kamers terug in de bewaarde volgorde, na afgebroken slepen.</summary>
    public void RestoreOrder()
    {
        RoomViewModel[] sorted = [.. Rooms.OrderBy(room => Rank(room.Key)).ThenBy(room => room.Key == RoomViewModel.KeyOf(null)).ThenBy(room => room.Name, NameOrder.Comparer)];

        for (int i = 0; i < sorted.Length; i++)
        {
            Rooms.Move(Rooms.IndexOf(sorted[i]), i);
        }
    }

    internal static string Describe(Exception error, Texts texts) => error switch
    {
        HueException hue => texts.Format(hue.Key, hue.Values),
        TimeoutException => texts["error_timeout"],
        HttpRequestException => texts["error_no_connection"],
        _ => error.Message,
    };

    internal void SetHidden(RoomViewModel room, bool hidden)
    {
        room.IsHidden = hidden;
        store.Current.HiddenRooms.Remove(room.Key);

        if (hidden)
        {
            store.Current.HiddenRooms.Add(room.Key);
        }

        store.Save();
        RaiseHidden();
    }

    internal void ClearError() => Error = "";

    internal void ShowError(Exception failure, string? name = null) =>
        Error = (name is null ? "" : $"{name}: ") + Describe(failure, Texts);

    internal void UpdateSummary()
    {
        foreach (RoomViewModel room in Rooms)
        {
            room.ShowState();
        }

        RaiseHidden();

        Light[] lights = [.. AllLights().Select(light => light.Light)];
        int unreachable = lights.Count(light => !light.Reachable);
        List<string> parts = [Texts.Count("count_lights", lights.Length), Texts.Format("count_on", lights.Count(light => light.On))];

        if (unreachable > 0)
        {
            parts.Add(Texts.Format("count_unreachable", unreachable));
        }

        Status = string.Join(", ", parts);
    }

    // Een geweigerde key of een ander certificaat gaat niet vanzelf over; een bridge die nog opstart wel.
    private static bool IsTemporary(Exception failure) =>
        failure is HttpRequestException or TimeoutException or HueException { Key: "error_bridge_status" };

    // Alles waarvoor de regels opnieuw opgebouwd moeten worden, in plaats van alleen bijgewerkt.
    private static IEnumerable<object> LayoutOf(IEnumerable<Light> lights) =>
        lights.OrderBy(light => light.Id, StringComparer.Ordinal).Select(light => (object)(light.Id, light.Name, light.Room, light.Brightness is null));

    private IEnumerable<LightViewModel> AllLights() => Rooms.SelectMany(room => room.Lights);

    private void RaiseHidden()
    {
        Raise(nameof(HasHiddenRooms));
        Raise(nameof(HiddenTitle));
    }

    private void OpenSettings()
    {
        Settings.Open();
        SettingsOpen = true;
    }

    private void CloseSettings()
    {
        Settings.StopPairing();
        SettingsOpen = false;
    }

    private void ClearRooms()
    {
        Rooms.Clear();
        RaiseHidden();
    }

    // Eerst je eigen volgorde. Nieuwe kamers volgen op naam, met de lampen zonder kamer onderaan.
    private int Rank(string key)
    {
        int index = store.Current.RoomOrder.IndexOf(key);

        return index < 0 ? int.MaxValue : index;
    }

    private void Render(IReadOnlyList<Light> lights)
    {
        Rooms.Clear();

        foreach (IGrouping<string, Light> group in lights.GroupBy(light => RoomViewModel.KeyOf(light.Room)))
        {
            Rooms.Add(new RoomViewModel(this, bridge!, group.First().Room, group) { IsHidden = store.Current.HiddenRooms.Contains(group.Key) });
        }

        RestoreOrder();
        UpdateSummary();
    }

    private void Update(IReadOnlyList<Light> fresh)
    {
        if (!LayoutOf(fresh).SequenceEqual(LayoutOf(AllLights().Select(light => light.Light))))
        {
            Render(fresh);

            return;
        }

        Dictionary<string, Light> byId = fresh.ToDictionary(light => light.Id);

        foreach (LightViewModel light in AllLights())
        {
            light.Update(byId[light.Light.Id]);
        }

        UpdateSummary();
    }

    // Veel gebeurtenissen vlak na elkaar leiden samen tot één keer ophalen.
    private async Task RefreshAsync()
    {
        outdated = true;

        if (refreshing)
        {
            return;
        }

        refreshing = true;

        while (outdated)
        {
            await Task.Delay(RefreshDelay);
            outdated = false;

            if (bridge is not { } source)
            {
                continue;
            }

            try
            {
                IReadOnlyList<Light> fresh = await source.GetLightsAsync();

                // Een laat antwoord van een vorige verbinding telt niet meer.
                if (source == bridge)
                {
                    Update(fresh);
                }
            }
            catch (Exception failure)
            {
                if (source == bridge)
                {
                    ShowError(failure);
                }
            }
        }

        refreshing = false;
    }

    private async Task RetryAsync(int request)
    {
        await Task.Delay(ReconnectDelay);

        if (request == latestRequest)
        {
            await LoadAsync(retry: true);
        }
    }

    private async Task WatchAsync(IBridge connection, CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await connection.WatchAsync(OnChange, cancellation);
            }
            catch (Exception)
            {
                // De melding hieronder is voor een verbroken en een geweigerde verbinding hetzelfde.
            }

            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            Error = Texts["stream_interrupted"];
            await Task.Delay(ReconnectDelay, CancellationToken.None);
        }

        void OnChange()
        {
            if (!cancellation.IsCancellationRequested)
            {
                ClearError();
                _ = RefreshAsync();
            }
        }
    }
}
