namespace ProxyGen;

internal sealed class ProxySettings
{
    public int Port { get; set; } = 1080;
    public string Username { get; set; } = "proxy";
    public string Password { get; set; } = "";
    public bool UseUpnp { get; set; } = true;
    public bool StartWithWindows { get; set; } = true;
    public bool AutoStartProxy { get; set; } = true;
    /// <summary>Chave do túnel do PromoGen (pgt1...). Vazia: túnel desligado.</summary>
    public string PromoGenKey { get; set; } = "";
}

internal static class AppPaths
{
    public static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProxyGen");
    public static readonly string SettingsPath = Path.Combine(DataDirectory, "settings.json");
}
