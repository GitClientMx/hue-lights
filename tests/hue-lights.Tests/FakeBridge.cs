using System.Collections.Concurrent;
using System.Net;
using System.Text;
using hue_lights.Core;

namespace hue_lights.Tests;

/// <summary>Een nagebootste bridge: geeft vaste antwoorden per pad en onthoudt de verzoeken.</summary>
internal sealed class FakeBridge : HttpMessageHandler
{
    public const string Address = "https://192.168.1.10";

    public Dictionary<string, Func<HttpResponseMessage>> Answers { get; } = new()
    {
        ["GET /clip/v2/resource/light"] = () => Json("""
            {"errors":[],"data":[
              {"id":"l10","owner":{"rid":"d1","rtype":"device"},"metadata":{"name":"Lamp 10"},"on":{"on":true},"dimming":{"brightness":45.06}},
              {"id":"l2","owner":{"rid":"d2","rtype":"device"},"metadata":{"name":"Lamp 2"},"on":{"on":true},"dimming":{"brightness":80}},
              {"id":"plug","owner":{"rid":"d3","rtype":"device"},"metadata":{"name":"Stekker"},"on":{"on":true}}]}
            """),
        ["GET /clip/v2/resource/zigbee_connectivity"] = () => Json("""
            {"errors":[],"data":[
              {"id":"z1","owner":{"rid":"d1","rtype":"device"},"status":"connected"},
              {"id":"z2","owner":{"rid":"d2","rtype":"device"},"status":"connectivity_issue"}]}
            """),
        ["GET /clip/v2/resource/room"] = () => Json("""
            {"errors":[],"data":[
              {"id":"r1","metadata":{"name":"Woonkamer"},"children":[{"rid":"d1","rtype":"device"},{"rid":"d2","rtype":"device"}],
               "services":[{"rid":"g1","rtype":"grouped_light"}]}]}
            """),
    };

    public List<(string Request, string Body, string? Key)> Requests { get; } = [];

    /// <summary>Een verzoek op dit pad krijgt pas antwoord als de taak klaar is.</summary>
    public ConcurrentDictionary<string, Task> Gates { get; } = new();

    /// <summary>Hoeveel verbindingen zijn opgeruimd.</summary>
    public int Closed { get; private set; }

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public HueConnector Connector() => new(_ => this);

    public IBridge Connect() => Connector().Connect(Address, "test-key", new CertificatePin());

    protected override void Dispose(bool disposing)
    {
        Closed++;
        base.Dispose(disposing);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string name = $"{request.Method} {request.RequestUri!.AbsolutePath}";
        string body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        string? key = request.Headers.TryGetValues("hue-application-key", out IEnumerable<string>? values) ? values.Single() : null;

        lock (Requests)
        {
            Requests.Add((name, body, key));
        }

        if (Gates.TryGetValue(name, out Task? gate))
        {
            await gate.WaitAsync(cancellationToken);
        }

        return Answers.TryGetValue(name, out Func<HttpResponseMessage>? answer) ? answer() : throw new HttpRequestException("onbereikbaar");
    }
}
