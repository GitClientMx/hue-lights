using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using hue_lights.Core;

namespace hue_lights.Tests;

public partial class TextsTests
{
    [Fact]
    public void BothLanguagesUseTheSameValues()
    {
        Assert.All(Texts.All, entry =>
        {
            Assert.NotEmpty(entry.Value.English);
            Assert.NotEmpty(entry.Value.Dutch);
            Assert.Equal(Values(entry.Value.English), Values(entry.Value.Dutch));
        });

        static IEnumerable<string> Values(string text) => Regex.Matches(text, @"\{\d+\}").Select(match => match.Value).Order();
    }

    /// <summary>Een tikfout in een binding geeft geen bouwfout, dus zoeken we de sleutels in de XAML na.</summary>
    [Fact]
    public void XamlUsesExistingKeys()
    {
        string xaml = File.ReadAllText(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "src", "hue-lights", "MainWindow.xaml"));
        string[] keys = [.. XamlKey().Matches(xaml).Select(match => match.Groups[1].Value)];

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.Contains(key, Texts.All.Keys));
    }

    [Fact]
    public void CountsAndSwitchesLanguage()
    {
        var texts = new Texts("nl");
        Assert.Equal("1 lamp", texts.Count("count_lights", 1));
        Assert.Equal("2 lampen", texts.Count("count_lights", 2));

        texts.SetLanguage("en");
        Assert.Equal("Settings", texts["settings"]);
        Assert.Equal("ontbreekt", texts["ontbreekt"]);
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;

    [GeneratedRegex(@"Texts\[(\w+)\]")]
    private static partial Regex XamlKey();
}
