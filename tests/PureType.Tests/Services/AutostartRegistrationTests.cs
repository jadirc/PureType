using Microsoft.Win32;
using PureType.Services;

namespace PureType.Tests.Services;

public sealed class AutostartRegistrationTests : IDisposable
{
    // A throwaway key stands in for HKCU\...\Run so the real autostart is never touched.
    private readonly string _keyPath = $@"Software\PureType.Tests\{Guid.NewGuid():N}";
    private readonly RegistryKey _runKey;

    public AutostartRegistrationTests()
    {
        _runKey = Registry.CurrentUser.CreateSubKey(_keyPath);
    }

    public void Dispose()
    {
        _runKey.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
    }

    [Fact]
    public void Apply_enable_writes_quoted_exe_path()
    {
        AutostartRegistration.Apply(_runKey, enable: true, @"C:\Apps\PureType.exe", isDebugBuild: false);

        Assert.Equal("\"C:\\Apps\\PureType.exe\"", _runKey.GetValue(AutostartRegistration.ValueName));
    }

    [Fact]
    public void Apply_disable_removes_value()
    {
        _runKey.SetValue(AutostartRegistration.ValueName, "\"C:\\Apps\\PureType.exe\"");

        AutostartRegistration.Apply(_runKey, enable: false, @"C:\Apps\PureType.exe", isDebugBuild: false);

        Assert.Null(_runKey.GetValue(AutostartRegistration.ValueName));
    }

    [Fact]
    public void Apply_in_debug_build_does_not_redirect_autostart_to_debug_exe()
    {
        _runKey.SetValue(AutostartRegistration.ValueName, "\"C:\\Apps\\PureType.exe\"");

        AutostartRegistration.Apply(_runKey, enable: true, @"D:\src\bin\Debug\PureType.exe", isDebugBuild: true);

        Assert.Equal("\"C:\\Apps\\PureType.exe\"", _runKey.GetValue(AutostartRegistration.ValueName));
    }

    [Fact]
    public void Apply_in_debug_build_does_not_remove_installed_autostart()
    {
        _runKey.SetValue(AutostartRegistration.ValueName, "\"C:\\Apps\\PureType.exe\"");

        AutostartRegistration.Apply(_runKey, enable: false, @"D:\src\bin\Debug\PureType.exe", isDebugBuild: true);

        Assert.Equal("\"C:\\Apps\\PureType.exe\"", _runKey.GetValue(AutostartRegistration.ValueName));
    }
}
