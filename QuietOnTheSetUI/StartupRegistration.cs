using System.Reflection;
using Microsoft.Win32;

namespace QuietOnTheSetUI;

internal static class StartupRegistration
{
    private const string KeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovalPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "QuietOnTheSet";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        var (executable, managedEntryPoint) = GetLaunchPaths();
        return StartupCommand.Matches(key?.GetValue(ValueName) as string, executable, managedEntryPoint)
            && File.Exists(executable) && (managedEntryPoint is null || File.Exists(managedEntryPoint))
            && IsApproved();
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        var (executable, managedEntryPoint) = GetLaunchPaths();
        if (enabled)
        {
            using var approvals = Registry.CurrentUser.OpenSubKey(ApprovalPath, writable: true);
            object? approval = approvals?.GetValue(ValueName);
            key.SetValue(ValueName, StartupCommand.Format(executable, managedEntryPoint));
            if (approval is not null && !IsEnabledApproval(approval))
            {
                // On explicit re-enable, let Windows evaluate this entry again.
                approvals!.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        else if (StartupCommand.Matches(key.GetValue(ValueName) as string, executable, managedEntryPoint))
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    private static bool IsApproved()
    {
        using var approvals = Registry.CurrentUser.OpenSubKey(ApprovalPath);
        return IsEnabledApproval(approvals?.GetValue(ValueName));
    }

    private static bool IsEnabledApproval(object? approval) =>
        approval is null || approval is byte[] { Length: 12 } record && record[0] is 2 or 6;

    private static (string Executable, string? ManagedEntryPoint) GetLaunchPaths()
    {
        string executable = Environment.ProcessPath ?? Application.ExecutablePath;
        string? managedEntryPoint = string.Equals(Path.GetFileName(executable), "dotnet.exe", StringComparison.OrdinalIgnoreCase)
            ? Assembly.GetEntryAssembly()!.Location
            : null;
        return (executable, managedEntryPoint);
    }
}
