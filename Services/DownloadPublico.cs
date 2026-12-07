using System.Net;
using System.Net.Sockets;

namespace ConcursoDev.Services;

public sealed class DownloadPublico : IDisposable
{
    public const int LimitePdf = 25 * 1024 * 1024;

    private readonly HttpClient client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        ConnectCallback = async (context, ct) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
            if (addresses.Length == 0 || addresses.Any(a => !EnderecoPublico(a)))
                throw new HttpRequestException("O endereço não é público.");

            foreach (var address in addresses)
            {
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(address, context.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (SocketException) { socket.Dispose(); }
                catch { socket.Dispose(); throw; }
            }
            throw new HttpRequestException("Não foi possível conectar à fonte pública.");
        }
    });

    public async Task<byte[]> Obter(string url, int limite, CancellationToken ct, string? dominio = null)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new InvalidDataException("Informe uma URL válida.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        for (var i = 0; i < 5; i++)
        {
            if (uri.Scheme is not ("https" or "http") || !uri.IsDefaultPort || uri.UserInfo.Length > 0 ||
                !uri.IdnHost.Contains('.') && uri.HostNameType != UriHostNameType.IPv6 ||
                uri.IdnHost.EndsWith('.') ||
                dominio is not null && !string.Equals(uri.IdnHost, dominio, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Use uma URL pública HTTP ou HTTPS na porta padrão.");

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("ConcursoDev/1.0");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is { } location)
            {
                uri = new Uri(uri, location);
                continue;
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > limite)
                throw new InvalidDataException("O arquivo excede o limite permitido.");
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            return await Ler(stream, limite, timeout.Token);
        }
        throw new InvalidDataException("A fonte excedeu o limite de redirecionamentos.");
    }

    public static async Task<byte[]> Ler(Stream stream, int limite, CancellationToken ct)
    {
        using var result = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (result.Length + count > limite)
                throw new InvalidDataException("O arquivo excede o limite permitido.");
            result.Write(buffer, 0, count);
        }
        return result.ToArray();
    }

    private static bool EnderecoPublico(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var b = address.GetAddressBytes();
        if (b.Length == 16)
            return (b[0] & 0xe0) == 0x20 &&
                !(b[0] == 0x20 && (b[1] == 0x02 || b[1] == 1 && (b[2] < 2 || b[2] == 0x0d && b[3] == 0xb8)));
        return b[0] is not (0 or 10 or 127) && b[0] < 224 &&
            !(b[0] == 169 && b[1] == 254 || b[0] == 172 && b[1] is >= 16 and <= 31 ||
              b[0] == 192 && b[1] is 0 or 168 || b[0] == 100 && b[1] is >= 64 and <= 127 ||
              b[0] == 198 && b[1] is 18 or 19 || b[0] == 198 && b[1] == 51 && b[2] == 100 ||
              b[0] == 203 && b[1] == 0 && b[2] == 113);
    }

    public void Dispose() => client.Dispose();
}
