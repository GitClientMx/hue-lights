using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using hue_lights.Core;

namespace hue_lights.Tests;

public class HueBridgeTests
{
    private readonly FakeBridge fake = new();

    [Theory]
    [InlineData("192.168.2.3", "https://192.168.2.3")]
    [InlineData(" http://192.168.2.3/ ", "https://192.168.2.3")]
    [InlineData("https://bridge.local:8443/pad", "https://bridge.local:8443")]
    [InlineData("", null)]
    [InlineData("geen adres", null)]
    public void NormalizesAddresses(string input, string? expected) => Assert.Equal(expected, BridgeAddress.Normalize(input));

    [Fact]
    public async Task CombinesLightsRoomsAndConnectivity()
    {
        IReadOnlyList<Light> lights = await fake.Connect().GetLightsAsync();

        var room = new Room("r1", "Woonkamer", "g1");
        Assert.Equal(
            [
                // Niet bereikbaar telt niet als aan, ook al onthoudt de bridge die stand.
                new Light("l2", "Lamp 2", room, false, false, 80),
                new Light("l10", "Lamp 10", room, true, true, 45.06),
                new Light("plug", "Stekker", null, true, true, null),
            ],
            lights);
        Assert.All(fake.Requests, request => Assert.Equal("test-key", request.Key));
    }

    [Fact]
    public async Task SendsCommands()
    {
        foreach (string path in new[] { "light/l10", "grouped_light/g1" })
        {
            fake.Answers[$"PUT /clip/v2/resource/{path}"] = () => FakeBridge.Json("""{"errors":[],"data":[{"rid":"x","rtype":"light"}]}""");
        }

        IBridge bridge = fake.Connect();
        await bridge.SetLightAsync("l10", false);
        await bridge.SetBrightnessAsync("l10", 25);
        await bridge.SetRoomAsync("g1", true);

        Assert.Equal(["""{"on":{"on":false}}""", """{"on":{"on":true},"dimming":{"brightness":25}}""", """{"on":{"on":true}}"""], fake.Requests.Select(request => request.Body));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "", "error_key_rejected")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "<html>", "error_bridge_status")]
    [InlineData(HttpStatusCode.OK, """{"errors":[{"description":"device (light) has communication issues, command may not have effect"}],"data":[]}""", "error_light_unreachable")]
    [InlineData(HttpStatusCode.OK, """{"errors":[{"description":"iets anders"}],"data":[]}""", "error_bridge_message")]
    public async Task TranslatesErrors(HttpStatusCode status, string body, string key)
    {
        fake.Answers["PUT /clip/v2/resource/light/l10"] = () => FakeBridge.Json(body, status);

        HueException error = await Assert.ThrowsAsync<HueException>(() => fake.Connect().SetLightAsync("l10", true));

        Assert.Equal(key, error.Key);
    }

    [Fact]
    public async Task ReportsOnlyRelevantEvents()
    {
        fake.Answers["GET /eventstream/clip/v2"] = () => FakeBridge.Json("""
            : hi

            id: 1:0
            data: [{"type":"update","data":[{"type":"motion"}]}]

            id: 2:0
            data: [{"type":"update","data":[{"type":"motion"},{"type":"light"}]}]

            """);
        int changes = 0;

        await fake.Connect().WatchAsync(() => changes++, CancellationToken.None);

        // Eén keer bij het verbinden en één keer voor de lamp; de bewegingssensor telt niet mee.
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task CreatesKeyAfterButtonPress()
    {
        fake.Answers["POST /api"] = () => FakeBridge.Json("""[{"error":{"type":101,"address":"","description":"link button not pressed"}}]""");
        Assert.Null(await fake.Connector().CreateKeyAsync(FakeBridge.Address, new CertificatePin()));

        fake.Answers["POST /api"] = () => FakeBridge.Json("""[{"success":{"username":"nieuwe-key"}}]""");
        Assert.Equal("nieuwe-key", await fake.Connector().CreateKeyAsync(FakeBridge.Address, new CertificatePin()));
    }

    [Fact]
    public async Task DiscoversBridges()
    {
        fake.Answers["GET /"] = () => FakeBridge.Json("""[{"id":"a","internalipaddress":"192.168.1.10","port":443}]""");
        Assert.Equal([FakeBridge.Address], await fake.Connector().DiscoverAsync());

        fake.Answers["GET /"] = () => FakeBridge.Json("", HttpStatusCode.TooManyRequests);
        Assert.Equal("error_discovery_rate", (await Assert.ThrowsAsync<HueException>(fake.Connector().DiscoverAsync)).Key);
    }

    [Fact]
    public void PinsFirstCertificate()
    {
        using X509Certificate2 first = CreateCertificate();
        using X509Certificate2 other = CreateCertificate();
        var pin = new CertificatePin();

        Assert.True(pin.Accept(first));
        Assert.True(pin.Accept(first));
        Assert.False(pin.Accept(other));
        Assert.True(pin.Rejected);
        Assert.False(new CertificatePin(pin.Fingerprint).Accept(other));
        Assert.False(pin.Accept(null));
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        return new CertificateRequest("CN=test", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
    }
}
