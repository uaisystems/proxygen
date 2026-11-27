using System.Text.Json;
using Microsoft.Win32;

namespace ProxyGen;

internal static class SettingsStore
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static ProxySettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsPath))
                return JsonSerializer.Deserialize<ProxySettings>(File.ReadAllText(AppPaths.SettingsPath))
                       ?? new ProxySettings();
        }
        catch
        {
            // A damaged settings file should not prevent the UI from opening.
        }

        return new ProxySettings();
    }

    public static void Save(ProxySettings settings)
    {
        Directory.CreateDirectory(AppPaths.DataDirectory);
        File.WriteAllText(AppPaths.SettingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions
        {
            WriteIndented = true
        }));

        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (settings.StartWithWindows)
            key.SetValue("ProxyGen", $"\"{Environment.ProcessPath}\" --autostart");
        else
            key.DeleteValue("ProxyGen", throwOnMissingValue: false);
    }
}
