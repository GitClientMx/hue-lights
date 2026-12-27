using System.Windows;
using Microsoft.Win32;

namespace hue_lights;

/// <summary>Het thema: de eigen kleuren van de app, samen met ThemeMode voor de onderdelen van WPF zelf.</summary>
public static class Palette
{
    private static ResourceDictionary? current;

    /// <summary>Of Windows apps donker wil tonen. Ontbreekt de instelling, dan is het licht.</summary>
    private static bool IsWindowsDark =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    /// <summary>Kiest light of dark. Bij null volgt de app het thema van Windows.</summary>
    public static void Apply(string? theme)
    {
        bool dark = theme switch
        {
            "light" => false,
            "dark" => true,
            _ => IsWindowsDark,
        };

        // ThemeMode is in code nog experimenteel, maar wisselen tijdens het draaien kan alleen hier.
#pragma warning disable WPF0001
        Application.Current.ThemeMode = theme switch
        {
            "light" => ThemeMode.Light,
            "dark" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
#pragma warning restore WPF0001

        var palette = new ResourceDictionary { Source = new Uri($"/hue-lights;component/Palettes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative) };
        var merged = Application.Current.Resources.MergedDictionaries;

        // Eerst toevoegen: zo ontbreekt er geen moment een kleur.
        merged.Add(palette);

        if (current is not null)
        {
            merged.Remove(current);
        }

        current = palette;
    }
}
