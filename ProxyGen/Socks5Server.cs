using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace ProxyGen;

internal sealed class Socks5Server : IDisposable
{
    private TcpListener? _listener;
    private CancellationTokenSource? _lifetime;
    private string _username = "";
    private string _password = "";
    public event Action<string>? Log;

    public void Start(int port, string username, string password)
    {
        if (_listener is not null) return;
        _username = username;
        _password = password;
        var listener = new TcpListener(Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any, port);
        try
        {
            if (Socket.OSSupportsIPv6)
                listener.Server.DualMode = true;
            listener.Start();
        }
        catch
        {
            listener.Stop();
            throw;
        }
        _listener = listener;
        _lifetime = new CancellationTokenSource();
        Log?.Invoke($"SOCKS5 autenticado escutando neste PC na porta {port}.");
        _ = AcceptLoopAsync(_listener, _lifetime.Token);
    }

    public void Stop()
    {
        _lifetime?.Cancel();
        _listener?.Stop();
        _listener = null;
        _lifetime?.Dispose();
        _lifetime = null;
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(token);
                _ = HandleClientAsync(client, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex) { Log?.Invoke("Erro ao aceitar conexão: " + ex.Message); }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken serverToken)
    {
        var remote = client.Client.RemoteEndPoint?.ToString() ?? "desconhecido";
        using var ownedClient = client;
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
        handshake.CancelAfter(TimeSpan.FromSeconds(20));
        var stream = client.GetStream();

        try
        {
            var greeting = await ReadExactAsync(stream, 2, handshake.Token);
            if (greeting[0] != 5) return;
            var methods = await ReadExactAsync(stream, greeting[1], handshake.Token);
            if (!methods.Contains((byte)2))
            {
                await stream.WriteAsync(new byte[] { 5, 255 }, handshake.Token);
                return;
            }
            await stream.WriteAsync(new byte[] { 5, 2 }, handshake.Token);
            if (!await AuthenticateAsync(stream, handshake.Token))
            {
                Log?.Invoke($"Autenticação recusada para {remote}.");
                return;
            }

            var request = await ReadExactAsync(stream, 4, handshake.Token);
            if (request[0] != 5 || request[1] != 1)
            {
                await ReplyAsync(stream, 7, handshake.Token);
                return;
            }
            var host = request[3] switch
            {
                1 => new IPAddress(await ReadExactAsync(stream, 4, handshake.Token)).ToString(),
                3 => await ReadDomainAsync(stream, handshake.Token),
                4 => new IPAddress(await ReadExactAsync(stream, 16, handshake.Token)).ToString(),
                _ => throw new ProtocolException(8)
            };
            var portBytes = await ReadExactAsync(stream, 2, handshake.Token);
            var port = (portBytes[0] << 8) | portBytes[1];

            using var destination = new TcpClient();
            await destination.ConnectAsync(host, port, handshake.Token);
            await ReplyAsync(stream, 0, handshake.Token);
            Log?.Invoke($"{remote} conectado a {host}:{port}.");

            handshake.CancelAfter(Timeout.InfiniteTimeSpan);
            var target = destination.GetStream();
            await Task.WhenAny(stream.CopyToAsync(target, serverToken), target.CopyToAsync(stream, serverToken));
        }
        catch (ProtocolException ex) { try { await ReplyAsync(stream, ex.Code, serverToken); } catch { } }
        catch (SocketException ex) { try { await ReplyAsync(stream, MapError(ex.SocketErrorCode), serverToken); } catch { } }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        catch (Exception ex) { Log?.Invoke($"Falha na conexão de {remote}: {ex.Message}"); }
    }

    private async Task<bool> AuthenticateAsync(NetworkStream stream, CancellationToken token)
    {
        var header = await ReadExactAsync(stream, 2, token);
        if (header[0] != 1) return false;
        var user = Encoding.UTF8.GetString(await ReadExactAsync(stream, header[1], token));
        var passwordLength = (await ReadExactAsync(stream, 1, token))[0];
        var password = Encoding.UTF8.GetString(await ReadExactAsync(stream, passwordLength, token));
        var valid = FixedEquals(user, _username) && FixedEquals(password, _password);
        await stream.WriteAsync(new byte[] { 1, valid ? (byte)0 : (byte)1 }, token);
        return valid;
    }

    private static bool FixedEquals(string supplied, string expected)
    {
        var left = SHA256.HashData(Encoding.UTF8.GetBytes(supplied));
        var right = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        return CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static async Task<string> ReadDomainAsync(NetworkStream stream, CancellationToken token)
    {
        var length = (await ReadExactAsync(stream, 1, token))[0];
        if (length == 0) throw new ProtocolException(8);
        return Encoding.ASCII.GetString(await ReadExactAsync(stream, length, token));
    }

    private static async Task<byte[]> ReadExactAsync(Stream stream, int length, CancellationToken token)
    {
        var buffer = new byte[length];
        var offset = 0;
        while (offset < length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, length - offset), token);
            if (read == 0) throw new IOException("Conexão encerrada.");
            offset += read;
        }
        return buffer;
    }

    private static Task ReplyAsync(Stream stream, byte reply, CancellationToken token) =>
        stream.WriteAsync(new byte[] { 5, reply, 0, 1, 0, 0, 0, 0, 0, 0 }, token).AsTask();

    private static byte MapError(SocketError error) => error switch
    {
        SocketError.ConnectionRefused => 5, SocketError.HostUnreachable => 4,
        SocketError.NetworkUnreachable => 3, SocketError.TimedOut => 6, _ => 1
    };

    public void Dispose() => Stop();
    private sealed class ProtocolException(byte code) : Exception { public byte Code { get; } = code; }
}
