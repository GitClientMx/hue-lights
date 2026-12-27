namespace hue_lights.Core;

/// <summary>Een fout die de gebruiker te zien krijgt, als sleutel in Texts met de invulwaarden.</summary>
public sealed class HueException(string key, params object[] values) : Exception(key)
{
    public string Key { get; } = key;

    public object[] Values { get; } = values;
}
