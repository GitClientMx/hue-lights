using System.Windows.Input;

namespace hue_lights.Core.ViewModels;

public enum NoticeState
{
    Info,
    Busy,
    Ok,
    Error,
}

/// <summary>Het instellingenscherm: de bridge zoeken en koppelen, een eigen key, de taal en het thema.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    // De bridge geeft na een druk op de knop 30 seconden de tijd; we wachten iets langer.
    private const int PairAttempts = 20;

    private readonly SettingsStore store;
    private readonly HueConnector connector;

    // Weggaan of opnieuw koppelen breekt een lopende koppeling of zoekopdracht af.
    private int pairing;

    private string address = "";
    private string message = "";
    private NoticeState messageState;
    private bool canSearch = true;
    private bool canPair = true;

    public SettingsViewModel(SettingsStore store, Texts texts, HueConnector connector)
    {
        this.store = store;
        this.connector = connector;
        Texts = texts;
        SearchCommand = new RelayCommand(() => _ = SearchAsync());
        PairCommand = new RelayCommand(() => _ = PairAsync());
        SaveCommand = new RelayCommand(Save);
    }

    /// <summary>Er is een andere verbinding gekozen.</summary>
    public event Action? Saved;

    public event Action? LanguageChanged;

    public event Action? ThemeChanged;

    public Texts Texts { get; }

    public TimeSpan PairInterval { get; set; } = TimeSpan.FromSeconds(2);

    public string Address { get => address; set => Set(ref address, value); }

    /// <summary>De key uit het invulveld. Een PasswordBox kan niet binden, dus het venster geeft hem door.</summary>
    public string Key { get; set; } = "";

    public string Message { get => message; private set => Set(ref message, value); }

    public NoticeState MessageState { get => messageState; private set => Set(ref messageState, value); }

    public bool CanSearch { get => canSearch; private set => Set(ref canSearch, value); }

    public bool CanPair { get => canPair; private set => Set(ref canPair, value); }

    /// <summary>De keuze in de lijst: leeg (volgt Windows), en of nl.</summary>
    public string Language
    {
        get => store.Current.Language ?? "";
        set
        {
            if (value == Language)
            {
                return;
            }

            store.Current.Language = value.Length > 0 ? value : null;
            store.Save();
            Texts.SetLanguage(store.Current.Language);
            StopPairing();
            ShowMessage("");
            LanguageChanged?.Invoke();
        }
    }

    /// <summary>De keuze in de lijst: leeg (volgt Windows), light of dark.</summary>
    public string Theme
    {
        get => store.Current.Theme ?? "";
        set
        {
            if (value == Theme)
            {
                return;
            }

            store.Current.Theme = value.Length > 0 ? value : null;
            store.Save();
            ThemeChanged?.Invoke();
        }
    }

    public ICommand SearchCommand { get; }

    public ICommand PairCommand { get; }

    public ICommand SaveCommand { get; }

    /// <summary>Vult het scherm met de bewaarde instellingen.</summary>
    public void Open()
    {
        Address = store.Current.Address ?? "";
        Key = store.Current.Key ?? "";
        ShowMessage("");
    }

    public void StopPairing()
    {
        pairing++;
        CanPair = true;
    }

    public async Task SearchAsync()
    {
        StopPairing();
        int attempt = pairing;
        CanSearch = false;
        ShowMessage(Texts["searching"], NoticeState.Busy);

        try
        {
            IReadOnlyList<string> addresses = await connector.DiscoverAsync();

            if (attempt != pairing)
            {
                // Er loopt intussen iets anders; dat houdt zijn eigen adres en melding.
            }
            else if (addresses.Count == 0)
            {
                ShowMessage(Texts["no_bridge_found"], NoticeState.Error);
            }
            else
            {
                Address = addresses[0];

                if (addresses.Count == 1)
                {
                    ShowMessage(Texts["bridge_found"], NoticeState.Ok);
                }
                else
                {
                    ShowMessage(Texts.Format("bridges_found", string.Join(", ", addresses)));
                }
            }
        }
        catch (Exception error)
        {
            if (attempt == pairing)
            {
                ShowMessage(error is HttpRequestException or TimeoutException ? Texts["discovery_unreachable"] : MainViewModel.Describe(error, Texts), NoticeState.Error);
            }
        }

        CanSearch = true;
    }

    public async Task PairAsync()
    {
        if (ReadAddress() is not { } target)
        {
            return;
        }

        int attempt = ++pairing;
        CanPair = false;
        ShowMessage(Texts["pair_waiting"], NoticeState.Busy);

        try
        {
            // Bij het koppelen sta je naast de bridge, dus dan leggen we het certificaat (opnieuw) vast.
            var pin = new CertificatePin();

            for (int i = 0; i < PairAttempts; i++)
            {
                string? key = await connector.CreateKeyAsync(target, pin);

                if (attempt != pairing)
                {
                    return;
                }

                if (key is not null)
                {
                    Store(target, key, pin.Fingerprint);

                    return;
                }

                await Task.Delay(PairInterval);

                if (attempt != pairing)
                {
                    return;
                }
            }

            ShowMessage(Texts["pair_timeout"], NoticeState.Error);
        }
        catch (Exception error)
        {
            if (attempt != pairing)
            {
                return;
            }

            ShowMessage(error is TimeoutException ? Texts["pair_no_answer"] : MainViewModel.Describe(error, Texts), NoticeState.Error);
        }

        CanPair = true;
    }

    private void Save()
    {
        StopPairing();

        if (ReadAddress() is not { } target)
        {
            return;
        }

        string key = Key.Trim();

        if (key.Length == 0)
        {
            ShowMessage(Texts["key_missing"], NoticeState.Error);

            return;
        }

        // Zonder vingerafdruk: de eerstvolgende verbinding legt het certificaat vast.
        Store(target, key, null);
    }

    private void Store(string target, string key, string? fingerprint)
    {
        store.Current.Address = target;
        store.Current.Key = key;
        store.Current.Fingerprint = fingerprint;
        store.Save();
        Saved?.Invoke();
    }

    private string? ReadAddress()
    {
        string? normalized = BridgeAddress.Normalize(Address);

        if (normalized is null)
        {
            ShowMessage(Texts["invalid_address"], NoticeState.Error);
        }

        return normalized;
    }

    private void ShowMessage(string text, NoticeState state = NoticeState.Info)
    {
        MessageState = state;
        Message = text;
    }
}
