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
    public static async Task<(bool Success, string Message)> EnsurePortAllowedAsync(int port, IWin32Window owner)
    {
        var ruleName = $"ProxyGen SOCKS5 {port}";
        try
        {
            if (RuleExists(ruleName))
                return (true, "Regra do Firewall do Windows já está configurada.");

            var process = Process.Start(new ProcessStartInfo("netsh.exe")
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = $"advfirewall firewall add rule name=\"{ruleName}\" dir=in action=allow protocol=TCP localport={port}",
                WindowStyle = ProcessWindowStyle.Hidden
            });
            if (process is null)
                return (false, "Não foi possível iniciar a configuração do firewall.");
            await process.WaitForExitAsync();
            return process.ExitCode == 0
                ? (true, "Acesso criado no Firewall do Windows.")
                : (false, $"O Firewall do Windows retornou o código {process.ExitCode}.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (false, "A confirmação do Firewall do Windows foi cancelada.");
        }
        catch (Exception ex)
        {
            return (false, "Não foi possível configurar o firewall: " + ex.Message);
        }
    }

    private static bool RuleExists(string ruleName)
    {
        try
        {
            var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (type is null) return false;
            dynamic policy = Activator.CreateInstance(type)!;
            var rule = policy.Rules.Item(ruleName);
            return rule is not null;
        }
        catch { return false; }
    }
}
