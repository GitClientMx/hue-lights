using System.Net;
using hue_lights.Core;

namespace hue_lights.Tests;

/// <summary>Randgevallen van de verbinding; de gewone gang van zaken staat in HueBridgeTests.</summary>
public class HueConnectorTests
{
    private readonly FakeBridge fake = new();

    [Theory]
    [InlineData("ftp://192.168.2.3", "https://192.168.2.3")]
    [InlineData("http://192.168.2.3:80", "https://192.168.2.3:80")]
    [InlineData("192.168.2.3:443", "https://192.168.2.3")]
    [InlineData("5", "https://0.0.0.5")]
    [InlineData("192.168.2.3:poort", null)]
    public void NormalizesUnusualAddresses(string input, string? expected) => Assert.Equal(expected, BridgeAddress.Normalize(input));

    [Fact]
    public async Task DiscoverySkipsInvalidAddresses()
    {
        fake.Answers["GET /"] = () => FakeBridge.Json("""[{"internalipaddress":""},{"internalipaddress":null},{"internalipaddress":"192.168.1.10"}]""");

        Assert.Equal([FakeBridge.Address], await fake.Connector().DiscoverAsync());
    }

    [Fact]
    public async Task CreateKeyReportsOtherErrors()
    {
        fake.Answers["POST /api"] = () => FakeBridge.Json("""[{"error":{"type":7,"description":"invalid value"}}]""");
        HueException refused = await Assert.ThrowsAsync<HueException>(CreateKey);
        Assert.Equal("error_bridge_message", refused.Key);
        Assert.Equal(["invalid value"], refused.Values);

        fake.Answers["POST /api"] = () => FakeBridge.Json("", HttpStatusCode.NotFound);
        HueException failed = await Assert.ThrowsAsync<HueException>(CreateKey);
        Assert.Equal("error_bridge_status", failed.Key);
        Assert.Equal([404], failed.Values);

        Task CreateKey() => fake.Connector().CreateKeyAsync(FakeBridge.Address, new CertificatePin());
    }

    [Fact]
    public async Task RefusedEventStreamReportsNoChange()
    {
        fake.Answers["GET /eventstream/clip/v2"] = () => FakeBridge.Json("", HttpStatusCode.ServiceUnavailable);
        int changes = 0;

        HueException error = await Assert.ThrowsAsync<HueException>(() => fake.Connect().WatchAsync(() => changes++, CancellationToken.None));

        Assert.Equal("error_bridge_status", error.Key);
        Assert.Equal(0, changes);
    }

    [Fact]
    public async Task MissingDataIsAnError()
    {
        fake.Answers["GET /clip/v2/resource/light"] = () => FakeBridge.Json("""{"errors":[]}""");

        HueException error = await Assert.ThrowsAsync<HueException>(() => fake.Connect().GetLightsAsync());

        Assert.Equal("error_bridge_status", error.Key);
        Assert.Equal([200], error.Values);
    }
}
