using Microsoft.Win32;

namespace JARVIS.Tools;

/// <summary>Writes one user-level Run entry only after the user enables this setting.</summary>
public sealed class WindowsStartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "JARVIS_V3";

    public void SetEnabled(bool enabled, string executablePath)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows startup settings are only available on Windows.");
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
        {
            if (!Path.IsPathFullyQualified(executablePath) || !File.Exists(executablePath)) throw new FileNotFoundException("JARVIS executable not found.");
            key.SetValue(ValueName, $"\"{executablePath}\"");
        }
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    public bool IsEnabled()
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
    }
}
