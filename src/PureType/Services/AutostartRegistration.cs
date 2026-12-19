using Microsoft.Win32;
using Serilog;

namespace PureType.Services;

/// <summary>Registers PureType in HKCU\...\Run so it starts with Windows.</summary>
public static class AutostartRegistration
{
    public const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "PureType";

#if DEBUG
    public static readonly bool IsDebugBuild = true;
#else
    public static readonly bool IsDebugBuild = false;
#endif

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) != null;
        }
        catch
        {
            return false;
        }
    }

    public static void Set(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null) return;

            var exePath = Environment.ProcessPath ?? System.Reflection.Assembly.GetExecutingAssembly().Location;
            Apply(key, enable, exePath, IsDebugBuild);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Autostart registration failed");
        }
    }

    /// <remarks>
    /// Debug builds leave the entry alone. Otherwise every settings save from a
    /// debug session would point autostart at the build output folder, or remove
    /// the entry of the installed release build.
    /// </remarks>
    internal static void Apply(RegistryKey runKey, bool enable, string exePath, bool isDebugBuild)
    {
        if (isDebugBuild)
        {
            Log.Information("Debug build: autostart entry left unchanged");
            return;
        }

        if (enable)
            runKey.SetValue(ValueName, $"\"{exePath}\"");
        else
            runKey.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
