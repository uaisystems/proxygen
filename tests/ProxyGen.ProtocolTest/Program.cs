using System.Net;
using System.Net.Sockets;
using System.Text;
using ProxyGen;

// Modo usado pelo teste de ponta a ponta do PromoGen: liga o túnel e fica conectado.
var tunnelArg = Array.IndexOf(args, "--tunnel");
if (tunnelArg >= 0)
{
    using var tunnel = new TunnelClient { AllowPrivateTargets = true };
    tunnel.Log += Console.WriteLine;
    tunnel.StateChanged += state => Console.WriteLine("estado: " + state);
    tunnel.Start(args[tunnelArg + 1]);
    await Task.Delay(TimeSpan.FromSeconds(int.Parse(args.ElementAtOrDefault(tunnelArg + 2) ?? "20")));
    return;
}

// Túnel: só destinos públicos e chave bem formada.
foreach (var (ip, expected) in new[]
{
    ("157.240.12.53", true), ("2a03:2880:f20d::1", true), ("2804:7508:303d:5500::1", true),
    ("127.0.0.1", false), ("10.1.2.3", false), ("192.168.0.1", false), ("172.20.0.1", false),
    ("100.64.0.1", false), ("169.254.1.1", false), ("::1", false), ("fe80::1", false),
    ("fd00::1", false), ("::ffff:192.168.0.1", false), ("2001:db8::1", false), ("224.0.0.1", false)
})
{
    if (TunnelClient.IsPublic(IPAddress.Parse(ip)) != expected)
        throw new Exception($"IsPublic({ip}) deveria ser {expected}.");
}
var parsed = TunnelKey.Parse("pgt1.d3NzOi8vcHJvbW9nZW4uZXhhbXBsZS5jb20vdHVubmVs.loja.segredo");
if (parsed.Url != "wss://promogen.example.com/tunnel" || parsed.Secret != "loja.segredo")
    throw new Exception("Chave do PromoGen lida errado.");
foreach (var bad in new[] { "", "pgt2.x.y", "pgt1.!!!.a.b", "pgt1.aHR0cDovL3guY29t.a.b" })
{
    try { TunnelKey.Parse(bad); throw new Exception($"Chave inválida aceita: {bad}"); }
    catch (FormatException) { }
}
// ws:// sem TLS fora do próprio PC é recusado.
try
{
    TunnelKey.Parse("pgt1." + Convert.ToBase64String(Encoding.UTF8.GetBytes("ws://exemplo.com/tunnel")) + ".a.b");
    throw new Exception("ws:// externo aceito");
}
catch (FormatException) { }
Console.WriteLine("Túnel: filtro de destinos e chave: OK");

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
