using System.Windows;
using Microsoft.Win32;

namespace hue_lights;

/// <summary>De eigen kleuren van de app, licht of donker. Het thema van WPF zelf volgt Windows via ThemeMode.</summary>
public static class Palette
{
    private static ResourceDictionary? current;

    /// <summary>Of Windows apps donker wil tonen. Ontbreekt de instelling, dan is het licht.</summary>
    public static bool IsDark =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    public static void Apply(bool dark)
    {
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
