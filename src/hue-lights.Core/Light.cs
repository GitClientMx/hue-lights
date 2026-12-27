using System.Globalization;

namespace hue_lights.Core;

/// <summary>Een kamer. GroupId is de groep waarmee alle lampen in één keer schakelen.</summary>
public sealed record Room(string Id, string Name, string? GroupId);

/// <summary>Een lamp. Brightness is null bij lampen en stekkers zonder dimfunctie.</summary>
public sealed record Light(string Id, string Name, Room? Room, bool Reachable, bool On, double? Brightness);

public static class NameOrder
{
    /// <summary>Sorteert namen zoals mensen ze lezen: Lamp 2 komt vóór Lamp 10.</summary>
    public static readonly StringComparer Comparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("nl"), CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
}
