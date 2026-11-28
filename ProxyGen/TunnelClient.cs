using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ProxyGen;

/// <summary>
/// Túnel reverso para o PromoGen: o PC liga PARA o servidor (wss), então funciona atrás de
/// CGNAT, sem abrir porta no modem. O servidor pede "abra host:porta"; o ProxyGen conecta
/// pela internet de casa e repassa os bytes por um WebSocket de dados.
///
/// Segurança do PC: só aceita portas 80, 443 e 5222 e só destinos públicos na internet
/// (nunca a rede local, o roteador ou o próprio PC).
/// </summary>
internal sealed class TunnelClient : IDisposable
{
    private static readonly HashSet<int> AllowedPorts = [80, 443, 5222];
    private const int MaxStreams = 64;

    private CancellationTokenSource? _lifetime;
    private TunnelKey? _key;
    private int _streams;

    public event Action<string>? Log;
    public event Action<TunnelState>? StateChanged;

    /// <summary>Só para testes: permite destino na rede local.</summary>
    internal bool AllowPrivateTargets { get; init; }

    public bool Running => _lifetime is not null;

    public void Start(string key)
    {
        if (_lifetime is not null) return;
        _key = TunnelKey.Parse(key);
        _lifetime = new CancellationTokenSource();
        _ = RunAsync(_key, _lifetime.Token);
    }

    public void Stop()
    {
        _lifetime?.Cancel();
        _lifetime?.Dispose();
        _lifetime = null;
        StateChanged?.Invoke(TunnelState.Off);
    }

    private async Task RunAsync(TunnelKey key, CancellationToken token)
    {
        var delay = TimeSpan.FromSeconds(2);
        while (!token.IsCancellationRequested)
        {
            StateChanged?.Invoke(TunnelState.Connecting);
            using var control = NewSocket(key);
            try
            {
                await control.ConnectAsync(new Uri(key.Url + "/control"), token);
                StateChanged?.Invoke(TunnelState.Online);
                Log?.Invoke("Conectado ao PromoGen pelo túnel (sem porta aberta).");
                delay = TimeSpan.FromSeconds(2);
                await ControlLoopAsync(control, key, token);
                if (control.CloseStatus is (WebSocketCloseStatus)4001)
                {
                    Log?.Invoke("O PromoGen trocou ou removeu esta chave. Gere outra em Configurações → WhatsApp.");
                    StateChanged?.Invoke(TunnelState.InvalidKey);
                    _lifetime = null;
                    return;
                }
                if (control.CloseStatus is (WebSocketCloseStatus)4002)
                    Log?.Invoke("Outro PC conectou com a mesma chave. Este saiu do túnel.");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (WebSocketException) when (control.HttpStatusCode == HttpStatusCode.Unauthorized)
            {
                Log?.Invoke("Chave do PromoGen recusada. Gere uma nova em Configurações → WhatsApp.");
                StateChanged?.Invoke(TunnelState.InvalidKey);
                _lifetime = null;
                return;
            }
            catch (Exception ex) when (ex is WebSocketException or HttpRequestException or IOException)
            {
                Log?.Invoke($"Sem conexão com o PromoGen. Nova tentativa em {delay.TotalSeconds:0} s.");
            }

            StateChanged?.Invoke(TunnelState.Connecting);
            try { await Task.Delay(delay, token); }
            catch (OperationCanceledException) { return; }
            delay = TimeSpan.FromSeconds(Math.Min(60, delay.TotalSeconds * 2));
        }
    }

    private static ClientWebSocket NewSocket(TunnelKey key)
    {
        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", "Bearer " + key.Secret);
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        socket.Options.CollectHttpResponseDetails = true;
        return socket;
    }

    private async Task ControlLoopAsync(ClientWebSocket control, TunnelKey key, CancellationToken token)
    {
        var sendLock = new SemaphoreSlim(1, 1);
        var buffer = new byte[8192];
        while (control.State == WebSocketState.Open && !token.IsCancellationRequested)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await control.ReceiveAsync(buffer, token);
                if (result.MessageType == WebSocketMessageType.Close) return;
                message.Write(buffer, 0, result.Count);
                if (message.Length > 8192) return; // controle nunca manda mensagem grande
            } while (!result.EndOfMessage);
            if (result.MessageType != WebSocketMessageType.Text) continue;

            OpenRequest? request;
            try { request = JsonSerializer.Deserialize<OpenRequest>(message.ToArray()); }
            catch (JsonException) { continue; }
            if (request is not { op: "open", id: not null, host: not null }) continue;
            Log?.Invoke($"Pedido do PromoGen: {request.host}:{request.port}.");
            _ = HandleOpenAsync(request, control, sendLock, key, token);
        }
    }

    private async Task HandleOpenAsync(
        OpenRequest request, ClientWebSocket control, SemaphoreSlim sendLock, TunnelKey key, CancellationToken token)
    {
        if (Interlocked.Increment(ref _streams) > MaxStreams)
        {
            Interlocked.Decrement(ref _streams);
            await FailAsync("conexões demais");
            return;
        }
        try
        {
            if (!AllowedPorts.Contains(request.port) && !AllowPrivateTargets)
            {
                await FailAsync($"porta {request.port} não permitida");
                return;
            }
            var addresses = IPAddress.TryParse(request.host, out var literal)
                ? [literal]
                : await Dns.GetHostAddressesAsync(request.host!, token);
            var allowed = addresses.Where(a => AllowPrivateTargets || IsPublic(a)).ToArray();
            if (allowed.Length == 0)
            {
                await FailAsync("destino fora da internet pública");
                return;
            }

            using var target = new TcpClient(AddressFamily.InterNetworkV6) { NoDelay = true };
            target.Client.DualMode = true;
            using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                connectTimeout.CancelAfter(TimeSpan.FromSeconds(10));
                await target.ConnectAsync(allowed, request.port, connectTimeout.Token);
            }

            using var data = NewSocket(key);
            try
            {
                await data.ConnectAsync(new Uri($"{key.Url}/data?id={Uri.EscapeDataString(request.id!)}"), token);
            }
            catch (WebSocketException ex)
            {
                var status = data.HttpStatusCode == 0 ? ex.Message : $"HTTP {(int)data.HttpStatusCode}";
                Log?.Invoke($"Falha ao abrir o canal de dados com o PromoGen ({status}).");
                return;
            }
            Log?.Invoke($"PromoGen → {request.host}:{request.port} pela internet desta casa.");
            await PumpAsync(target.GetStream(), data, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (OperationCanceledException)
        {
            Log?.Invoke($"{request.host}:{request.port} não respondeu em 10 s.");
            await FailAsync("tempo esgotado");
        }
        catch (SocketException ex)
        {
            Log?.Invoke($"Não consegui conectar em {request.host}:{request.port}: {ex.SocketErrorCode}.");
            await FailAsync(ex.SocketErrorCode switch
            {
                SocketError.ConnectionRefused => "o destino recusou a conexão",
                SocketError.TimedOut => "o destino não respondeu",
                SocketError.HostNotFound or SocketError.NoData => "endereço não encontrado",
                SocketError.NetworkUnreachable or SocketError.HostUnreachable => "sem rota pela internet desta casa",
                _ => "falha de rede no PC"
            });
        }
        catch (Exception ex) when (ex is WebSocketException or IOException) { }
        catch (Exception ex)
        {
            Log?.Invoke($"Erro no pedido para {request.host}:{request.port}: {ex.Message}");
            await FailAsync("erro no ProxyGen");
        }
        finally { Interlocked.Decrement(ref _streams); }

        async Task FailAsync(string reason)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { op = "fail", request.id, reason });
            await sendLock.WaitAsync(token);
            try
            {
                if (control.State == WebSocketState.Open)
                    await control.SendAsync(payload, WebSocketMessageType.Text, true, token);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
            finally { sendLock.Release(); }
        }
    }

    private static async Task PumpAsync(NetworkStream tcp, ClientWebSocket ws, CancellationToken token)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var upstream = Task.Run(async () =>
        {
            var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
            try
            {
                int read;
                while ((read = await tcp.ReadAsync(buffer, stop.Token)) > 0)
                    await ws.SendAsync(buffer.AsMemory(0, read), WebSocketMessageType.Binary, true, stop.Token);
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
        }, stop.Token);
        var downstream = Task.Run(async () =>
        {
            var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
            try
            {
                while (true)
                {
                    var result = await ws.ReceiveAsync(buffer.AsMemory(), stop.Token);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    await tcp.WriteAsync(buffer.AsMemory(0, result.Count), stop.Token);
                }
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
        }, stop.Token);
        await Task.WhenAny(upstream, downstream);
        stop.Cancel();
        try
        {
            if (ws.State == WebSocketState.Open)
                await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException) { }
    }

    /// <summary>Endereço roteável na internet: nada de rede local, loopback, CGNAT ou multicast.</summary>
    internal static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            return false;
        var b = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return !(b[0] == 10 || b[0] == 0 || b[0] >= 224
                     || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) // CGNAT
                     || (b[0] == 169 && b[1] == 254)
                     || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                     || (b[0] == 192 && b[1] == 168)
                     || (b[0] == 192 && b[1] == 0 && b[2] == 0)
                     || (b[0] == 198 && (b[1] == 18 || b[1] == 19)));
        }
        if (address.AddressFamily != AddressFamily.InterNetworkV6) return false;
        // Só unicast global (2000::/3), fora de documentação (2001:db8::/32).
        return (b[0] & 0xE0) == 0x20 && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8);
    }

    public void Dispose() => Stop();

    private sealed record OpenRequest(string? op, string? id, string? host, int port);
}

internal enum TunnelState { Off, Connecting, Online, InvalidKey }

/// <summary>Chave gerada pelo PromoGen: "pgt1.&lt;endereço em base64url&gt;.&lt;loja&gt;.&lt;segredo&gt;".</summary>
internal sealed record TunnelKey(string Url, string Secret)
{
    public static TunnelKey Parse(string raw)
    {
        var parts = raw.Trim().Split('.', 3);
        if (parts.Length != 3 || parts[0] != "pgt1")
            throw new FormatException("Chave do PromoGen inválida. Copie de novo em Configurações → WhatsApp.");
        string url;
        try
        {
            var encoded = parts[1].Replace('-', '+').Replace('_', '/');
            url = Encoding.UTF8.GetString(Convert.FromBase64String(encoded.PadRight(encoded.Length + (4 - encoded.Length % 4) % 4, '=')));
        }
        catch (FormatException)
        {
            throw new FormatException("Chave do PromoGen inválida. Copie de novo em Configurações → WhatsApp.");
        }
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "wss" && uri.Scheme != "ws"))
            throw new FormatException("Chave do PromoGen inválida: endereço do servidor ausente.");
        // ws:// sem TLS só para testes no próprio PC.
        if (uri.Scheme == "ws" && !uri.IsLoopback)
            throw new FormatException("A chave precisa apontar para um endereço seguro (wss://).");
        return new TunnelKey(url.TrimEnd('/'), parts[2]);
    }
}
