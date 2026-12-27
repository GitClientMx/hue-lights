using System.ComponentModel;
using System.Globalization;

namespace hue_lights.Core;

/// <summary>
/// Alle teksten van de app, in het Engels en het Nederlands; {0}, {1}, … zijn invulwaarden.
/// XAML bindt aan Texts[sleutel] en wordt vanzelf bijgewerkt als de taal verandert.
/// Een telwoord heeft twee sleutels, sleutel_one en sleutel_other; zie Count.
/// </summary>
public sealed class Texts : INotifyPropertyChanged
{
    private bool dutch;

    public Texts(string? language = null) => SetLanguage(language);

    public event PropertyChangedEventHandler? PropertyChanged;

    public static IReadOnlyDictionary<string, (string English, string Dutch)> All { get; } = new Dictionary<string, (string, string)>
    {
        ["app_name"] = ("Lights with Kaas", "Lampen met Kaas"),

        // Kop van het venster
        ["title_lights"] = ("Lights", "Lampen"),
        ["title_settings"] = ("Settings", "Instellingen"),
        ["refresh"] = ("Refresh", "Vernieuwen"),
        ["settings"] = ("Settings", "Instellingen"),
        ["back"] = ("Back", "Terug"),
        ["loading"] = ("Loading…", "Laden…"),

        // Aantallen bovenaan en bij een kamer
        ["count_lights_one"] = ("{0} light", "{0} lamp"),
        ["count_lights_other"] = ("{0} lights", "{0} lampen"),
        ["count_on"] = ("{0} on", "{0} aan"),
        ["count_unreachable"] = ("{0} unreachable", "{0} niet bereikbaar"),
        ["room_all_off"] = ("all off", "alles uit"),
        ["room_unreachable"] = ("unreachable", "niet bereikbaar"),
        ["no_room"] = ("No room", "Zonder kamer"),

        // Stand van een lamp
        ["state_off"] = ("Off", "Uit"),
        ["state_on"] = ("On", "Aan"),
        ["state_on_percent"] = ("On · {0}%", "Aan · {0}%"),
        ["state_unreachable"] = ("Unreachable", "Niet bereikbaar"),

        // Bediening
        ["brightness_label"] = ("Brightness of {0}", "Helderheid van {0}"),
        ["room_switch_label"] = ("All lights in {0}", "Alle lampen in {0}"),
        ["grip_label"] = ("Move {0} with the up or down arrow", "{0} verplaatsen met pijl omhoog of omlaag"),
        ["grip_title"] = ("Drag to move", "Sleep om te verplaatsen"),
        ["hide_room"] = ("Hide room", "Kamer verbergen"),
        ["hide_room_label"] = ("Hide {0}", "{0} verbergen"),
        ["hidden_rooms"] = ("Hidden rooms ({0})", "Verborgen kamers ({0})"),
        ["show"] = ("Show", "Tonen"),
        ["show_label"] = ("Show {0} again", "{0} weer tonen"),

        // Meldingen boven de lampen
        ["need_pairing"] = ("Pair your bridge first in Settings.", "Koppel eerst je bridge bij Instellingen."),
        ["stream_interrupted"] = (
            "Automatic updating was interrupted. Reconnecting…",
            "Automatisch bijwerken is onderbroken. Er wordt opnieuw verbonden…"),

        // Fouten van de bridge en de zoekdienst
        ["error_timeout"] = (
            "The bridge does not respond. Are you on the same network?",
            "De bridge geeft geen antwoord. Zit je op hetzelfde netwerk?"),
        ["error_no_connection"] = (
            "No connection to the bridge. Is the address correct, and are you on the same network?",
            "Geen verbinding met de bridge. Klopt het adres en zit je op hetzelfde netwerk?"),
        ["error_certificate_changed"] = (
            "The certificate of the bridge has changed. If you trust this network, pair again in Settings.",
            "Het certificaat van de bridge is veranderd. Vertrouw je dit netwerk, koppel dan opnieuw bij Instellingen."),
        ["error_key_rejected"] = (
            "The bridge rejects the application key. Check the settings.",
            "De bridge weigert de application key. Controleer de instellingen."),
        ["error_light_unreachable"] = (
            "The bridge cannot reach this light. Is it powered on?",
            "De bridge kan deze lamp niet bereiken. Staat er stroom op?"),
        ["error_bridge_status"] = ("The bridge answered with status {0}.", "De bridge antwoordde met status {0}."),
        ["error_bridge_message"] = ("The bridge reports: {0}", "De bridge meldt: {0}"),
        ["error_discovery_rate"] = (
            "The search service has been used too often. Try again later or enter the address yourself.",
            "De zoekdienst is even te vaak gebruikt. Probeer het later of vul het adres zelf in."),
        ["error_discovery_status"] = ("The search service answered with status {0}.", "De zoekdienst antwoordde met status {0}."),

        // Instellingen: stap 1
        ["step_bridge"] = ("Bridge", "Bridge"),
        ["bridge_hint"] = (
            "The address of your Hue Bridge on your network. Let it search, or enter it yourself.",
            "Het adres van je Hue Bridge in je netwerk. Laat het zoeken, of vul het zelf in."),
        ["address_label"] = ("Address", "Adres"),
        ["search"] = ("Search", "Zoek"),
        ["searching"] = ("Searching…", "Zoeken…"),
        ["invalid_address"] = ("Enter a valid address, or click Search.", "Vul een geldig adres in, of klik op Zoek."),
        ["bridge_found"] = ("Bridge found. Now click Pair.", "Bridge gevonden. Klik nu op Koppel."),
        ["bridges_found"] = ("More bridges found: {0}. Choose the right address.", "Meer bridges gevonden: {0}. Kies het juiste adres."),
        ["no_bridge_found"] = (
            "No bridge found. Is it on, and are you on the same network? Otherwise enter the address yourself.",
            "Geen bridge gevonden. Staat hij aan en zit je op hetzelfde netwerk? Anders vul je het adres zelf in."),
        ["discovery_unreachable"] = (
            "The search service cannot be reached. Enter the address yourself.",
            "De zoekdienst is niet bereikbaar. Vul het adres zelf in."),

        // Instellingen: stap 2
        ["step_pair"] = ("Pairing", "Koppelen"),
        ["pair_hint"] = (
            "Click Pair, then press the round button on the bridge within 30 seconds.",
            "Klik op Koppel en druk daarna binnen 30 seconden op de ronde knop op de bridge."),
        ["pair"] = ("Pair", "Koppel"),
        ["pair_waiting"] = ("Now press the round button on the bridge. Waiting…", "Druk nu op de ronde knop op de bridge. Ik wacht…"),
        ["pair_timeout"] = ("The button was not pressed. Click Pair to try again.", "De knop is niet ingedrukt. Klik op Koppel om het opnieuw te proberen."),
        ["pair_no_answer"] = ("The bridge does not respond. Is the address correct?", "De bridge geeft geen antwoord. Klopt het adres?"),

        // Demomodus
        ["demo_hint"] = ("No bridge? Try it with made-up lights.", "Geen bridge? Probeer het met verzonnen lampen."),
        ["demo_try"] = ("Try the demo", "Probeer de demo"),
        ["demo_banner"] = ("Demo: these lights are made up.", "Demo: deze lampen zijn verzonnen."),
        ["demo_leave"] = ("Leave demo", "Demo verlaten"),
        ["demo_room_living"] = ("Living room", "Woonkamer"),
        ["demo_room_kitchen"] = ("Kitchen", "Keuken"),
        ["demo_room_bedroom"] = ("Bedroom", "Slaapkamer"),
        ["demo_room_garden"] = ("Garden", "Tuin"),
        ["demo_light_ceiling"] = ("Ceiling light", "Plafondlamp"),
        ["demo_light_sofa"] = ("Sofa", "Bank"),
        ["demo_light_dining"] = ("Dining table", "Eettafel"),
        ["demo_light_counter"] = ("Counter", "Aanrecht"),
        ["demo_light_island"] = ("Island", "Kookeiland"),
        ["demo_light_bedside_left"] = ("Bedside left", "Nachtlampje links"),
        ["demo_light_bedside_right"] = ("Bedside right", "Nachtlampje rechts"),
        ["demo_light_garden"] = ("Garden light", "Tuinlamp"),

        // Instellingen: handmatig en taal
        ["manual"] = ("Set up manually", "Handmatig instellen"),
        ["manual_hint"] = (
            "Do you already have an application key, or did only the address change?",
            "Heb je al een application key, of is alleen het adres veranderd?"),
        ["key_label"] = ("Application key", "Application key"),
        ["save"] = ("Save", "Opslaan"),
        ["key_missing"] = ("Click Pair, or enter a key under Set up manually.", "Klik op Koppel, of vul bij Handmatig instellen een key in."),
        ["language_label"] = ("Language", "Taal"),
        ["language_auto"] = ("Automatic (Windows)", "Automatisch (Windows)"),
    };

    /// <summary>De tekst bij een sleutel. Een ontbrekende sleutel valt op door zichzelf terug te geven.</summary>
    public string this[string key] => All.TryGetValue(key, out var text) ? (dutch ? text.Dutch : text.English) : key;

    public string Format(string key, params object[] values) => string.Format(CultureInfo.InvariantCulture, this[key], values);

    /// <summary>De tekst voor een aantal: sleutel_one bij precies één, anders sleutel_other.</summary>
    public string Count(string key, int count) => Format($"{key}_{(count == 1 ? "one" : "other")}", count);

    /// <summary>Kiest en of nl. Bij null volgt de app de taal van Windows.</summary>
    public void SetLanguage(string? language)
    {
        dutch = (language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "nl";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }
}
