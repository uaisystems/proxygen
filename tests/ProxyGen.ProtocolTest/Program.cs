using System.Net;
using System.Net.Sockets;
using System.Text;
using ProxyGen;

var target = new TcpListener(IPAddress.Loopback, 0);
target.Start();
var targetPort = ((IPEndPoint)target.LocalEndpoint).Port;
var proxyPort = FreePort();
using var proxy = new Socks5Server();
proxy.Start(proxyPort, "teste", "segredo");

var echoTask = Task.Run(async () =>
{
    using var accepted = await target.AcceptTcpClientAsync();
    var stream = accepted.GetStream();
    var buffer = new byte[4];
    await stream.ReadExactlyAsync(buffer);
    await stream.WriteAsync(buffer);
});

using var client = new TcpClient();
await client.ConnectAsync(args.Contains("--ipv6") ? IPAddress.IPv6Loopback : IPAddress.Loopback, proxyPort);
var proxyStream = client.GetStream();
await proxyStream.WriteAsync(new byte[] { 5, 1, 2 });
Assert(await Read(proxyStream, 2), new byte[] { 5, 2 }, "negociação");

var user = Encoding.UTF8.GetBytes("teste");
var password = Encoding.UTF8.GetBytes("segredo");
await proxyStream.WriteAsync(new byte[] { 1, (byte)user.Length }.Concat(user)
    .Concat(new byte[] { (byte)password.Length }).Concat(password).ToArray());
Assert(await Read(proxyStream, 2), new byte[] { 1, 0 }, "autenticação");

var port = new byte[] { (byte)(targetPort >> 8), (byte)targetPort };
await proxyStream.WriteAsync(new byte[] { 5, 1, 0, 1, 127, 0, 0, 1 }.Concat(port).ToArray());
var reply = await Read(proxyStream, 10);
if (reply[1] != 0) throw new Exception($"CONNECT retornou código {reply[1]}.");

var ping = Encoding.ASCII.GetBytes("PING");
await proxyStream.WriteAsync(ping);
Assert(await Read(proxyStream, 4), ping, "tráfego bidirecional");
await echoTask;
target.Stop();
Console.WriteLine("SOCKS5 com autenticação e CONNECT: OK");

static int FreePort()
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    return port;
}

static async Task<byte[]> Read(Stream stream, int length)
{
    var data = new byte[length];
    await stream.ReadExactlyAsync(data);
    return data;
}

static void Assert(byte[] actual, byte[] expected, string step)
{
    if (!actual.SequenceEqual(expected))
        throw new Exception($"Falha em {step}: {Convert.ToHexString(actual)}.");
}
