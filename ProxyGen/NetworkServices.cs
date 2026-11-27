using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace ProxyGen;

internal static class PublicAddressService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(8) };

    public static async Task<string?> GetPublicIpAsync()
    {
        try
        {
            var value = (await Client.GetStringAsync("https://api.ipify.org")).Trim();
            return IPAddress.TryParse(value, out var address) ? address.ToString() : null;
        }
        catch { return null; }
    }
}

internal static class NetworkInfo
{
    public static string GetLanAddress()
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect("1.1.1.1", 53);
            return ((IPEndPoint)socket.LocalEndPoint!).Address.ToString();
        }
        catch { return "127.0.0.1"; }
    }
}

internal sealed class UpnpPortMapper : IDisposable
{
    private int? _openedPort;

    public Task<(bool Success, string Message)> TryOpenAsync(int port) => Task.Run(() =>
    {
        try
        {
            var type = Type.GetTypeFromProgID("HNetCfg.NATUPnP")
                       ?? throw new InvalidOperationException("UPnP não está disponível no Windows.");
            dynamic nat = Activator.CreateInstance(type)!;
            dynamic mappings = nat.StaticPortMappingCollection;
            if (mappings is null) throw new InvalidOperationException("O roteador não respondeu ao UPnP.");
            mappings.Add(port, "TCP", port, NetworkInfo.GetLanAddress(), true, "ProxyGen SOCKS5");
            _openedPort = port;
            return (true, $"Porta {port}/TCP aberta no roteador via UPnP.");
        }
        catch (Exception ex)
        {
            return (false, "UPnP falhou: " + ex.Message + " Abra a porta manualmente no roteador.");
        }
    });

    public Task TryCloseAsync() => Task.Run(() =>
    {
        if (_openedPort is not int port) return;
        try
        {
            var type = Type.GetTypeFromProgID("HNetCfg.NATUPnP");
            dynamic nat = Activator.CreateInstance(type!)!;
            nat.StaticPortMappingCollection?.Remove(port, "TCP");
        }
        catch { }
        _openedPort = null;
    });

    public void Dispose() => TryCloseAsync().GetAwaiter().GetResult();
}

internal static class FirewallManager
{
    public static void AllowPort(int port, IWin32Window owner)
    {
        try
        {
            Process.Start(new ProcessStartInfo("netsh.exe")
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = $"advfirewall firewall add rule name=\"ProxyGen SOCKS5 {port}\" dir=in action=allow protocol=TCP localport={port}",
                WindowStyle = ProcessWindowStyle.Hidden
            })?.WaitForExit();
            MessageBox.Show(owner, "Regra solicitada ao Firewall do Windows.", "ProxyGen",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Não foi possível alterar o firewall: " + ex.Message, "ProxyGen",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
