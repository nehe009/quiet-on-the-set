using System.Reflection;
using Microsoft.Win32;

namespace QuietOnTheSetUI;

internal static class StartupRegistration
{
    private const string KeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "QuietOnTheSet";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        var (executable, managedEntryPoint) = GetLaunchPaths();
        return StartupCommand.Matches(key?.GetValue(ValueName) as string, executable, managedEntryPoint)
            && File.Exists(executable) && (managedEntryPoint is null || File.Exists(managedEntryPoint));
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        var (executable, managedEntryPoint) = GetLaunchPaths();
        if (enabled)
        {
            key.SetValue(ValueName, StartupCommand.Format(executable, managedEntryPoint));
        }
        else if (StartupCommand.Matches(key.GetValue(ValueName) as string, executable, managedEntryPoint))
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    private static (string Executable, string? ManagedEntryPoint) GetLaunchPaths()
    {
        string executable = Environment.ProcessPath ?? Application.ExecutablePath;
        string? managedEntryPoint = string.Equals(Path.GetFileName(executable), "dotnet.exe", StringComparison.OrdinalIgnoreCase)
            ? Assembly.GetEntryAssembly()!.Location
            : null;
        return (executable, managedEntryPoint);
    }
}
