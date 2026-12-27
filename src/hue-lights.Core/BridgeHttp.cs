using System.Net.Sockets;

namespace hue_lights.Core;

/// <summary>Verzoeken met een tijdslimiet, en met een duidelijke fout bij een onbekend certificaat.</summary>
internal sealed class BridgeHttp(HttpMessageHandler handler, CertificatePin? pin) : IDisposable
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

    // De eventstream blijft open, dus de tijdslimiet zit op losse verzoeken en niet op de client.
    private readonly HttpClient client = new(handler) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>De verbinding met een bridge (met pin) of met internet (zonder pin, met de gewone certificaatcontrole).</summary>
    public static HttpMessageHandler CreateHandler(CertificatePin? pin)
    {
        if (pin is null)
        {
            return new SocketsHttpHandler();
        }

        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, ConnectCallback = ConnectAsync };
        handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, _) => pin.Accept(certificate);

        return handler;
    }

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        using var timeout = new CancellationTokenSource(RequestTimeout);

        try
        {
            return await SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException();
        }
    }

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, HttpCompletionOption completion, CancellationToken cancellation)
    {
        try
        {
            return await client.SendAsync(request, completion, cancellation);
        }
        catch (HttpRequestException) when (pin?.Rejected == true)
        {
            throw new HueException("error_certificate_changed");
        }
    }

    public void Dispose() => client.Dispose();

    // Na de slaapstand kan een verbinding stilletjes dood zijn. Met keep-alive merkt de eventstream dat en verbindt hij opnieuw.
    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellation)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

        try
        {
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 30);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 5);
            await socket.ConnectAsync(context.DnsEndPoint, cancellation);

            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();

            throw;
        }
    }
}
