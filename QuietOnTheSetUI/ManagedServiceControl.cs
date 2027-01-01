using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace QuietOnTheSetUI;

internal enum ManagedAction { Install, Uninstall, Apply, Start, Pause, Resume }

internal static class ManagedServiceControl
{
    public const string Command = "--manage-audio-service";
    public const int Cancelled = 1223;
    public const int ProtectedInstallRequired = 3;
    public const int ReloadPolicyCommand = 128;
    private const int MaxEncodedPolicy = 24000;
    private const string StatusKey = @"SOFTWARE\QuietOnTheSet\ManagedAudio";
    private const string LimitValue = "AppliedMaximum";
    private const string ServicePermissions = "D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;CCLCSWLORC;;;AU)";
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(25);

    public static ServiceControllerStatus? QueryState()
    {
        using var service = new ServiceController(ManagedAudioService.Name);
        try
        {
            return service.Status;
        }
        catch (InvalidOperationException exception) when (exception.InnerException is Win32Exception { NativeErrorCode: 1060 })
        {
            return null;
        }
    }

    public static int? QueryAppliedMaximum()
    {
        using var status = Registry.LocalMachine.OpenSubKey(StatusKey);
        return status?.GetValue(LimitValue) is int value && value is >= 0 and <= 100 ? value : null;
    }

    public static void PublishMaximum(int? maximum)
    {
        using var status = Registry.LocalMachine.CreateSubKey(StatusKey);
        status.SetValue(LimitValue, maximum ?? -1, RegistryValueKind.DWord);
    }

    public static async Task<int> RequestAsync(ManagedAction action, ManagedAudioPolicy? policy)
    {
        string executable = Application.ExecutablePath;
        if (!await Task.Run(() => IsProtectedInstallation(executable)))
        {
            return ProtectedInstallRequired;
        }

        var request = new ProcessStartInfo(executable) { UseShellExecute = true };
        if (!IsAdministrator())
        {
            request.Verb = "runas";
        }

        request.ArgumentList.Add(Command);
        request.ArgumentList.Add(action.ToString());
        if (policy is not null)
        {
            string payload = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(policy));
            if (payload.Length > MaxEncodedPolicy)
            {
                return 2;
            }

            request.ArgumentList.Add(payload);
        }

        try
        {
            using Process? process = await Task.Run(() => Process.Start(request));
            if (process is null)
            {
                return 1;
            }

            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        catch (Win32Exception exception)
        {
            return exception.NativeErrorCode;
        }
    }

    public static int Execute(string[] args)
    {
        if (!IsAdministrator())
        {
            return 5;
        }

        string executable = Application.ExecutablePath;
        if (!IsProtectedInstallation(executable))
        {
            return ProtectedInstallRequired;
        }

        if (args.Length is < 2 or > 3 || !Enum.TryParse(args[1], out ManagedAction action) || !Enum.IsDefined(action))
        {
            return 2;
        }

        bool needsPolicy = action is ManagedAction.Install or ManagedAction.Apply;
        if (args.Length != (needsPolicy ? 3 : 2) || (needsPolicy && args[2].Length > MaxEncodedPolicy))
        {
            return 2;
        }

        try
        {
            ManagedAudioPolicy? policy = needsPolicy
                ? ManagedAudioPolicy.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(args[2]))) : null;
            if (action == ManagedAction.Install)
            {
                Install(executable, policy!);
                return 0;
            }

            using var entry = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{ManagedAudioService.Name}");
            if (!string.Equals(entry?.GetValue("ImagePath") as string, ServiceImage(executable), StringComparison.OrdinalIgnoreCase))
            {
                return ProtectedInstallRequired;
            }

            using var service = new ServiceController(ManagedAudioService.Name);
            switch (action)
            {
                case ManagedAction.Uninstall:
                    Stop(service);
                    RunSc("delete", ManagedAudioService.Name);
                    break;
                case ManagedAction.Apply:
                    ManagedPolicyStore.Save(policy!);
                    if (service.Status is ServiceControllerStatus.Running or ServiceControllerStatus.Paused)
                    {
                        service.ExecuteCommand(ReloadPolicyCommand);
                    }
                    break;
                case ManagedAction.Start:
                    service.Start();
                    service.WaitForStatus(ServiceControllerStatus.Running, WaitTimeout);
                    break;
                case ManagedAction.Pause:
                    service.Pause();
                    service.WaitForStatus(ServiceControllerStatus.Paused, WaitTimeout);
                    break;
                case ManagedAction.Resume:
                    service.Continue();
                    service.WaitForStatus(ServiceControllerStatus.Running, WaitTimeout);
                    break;
            }

            return 0;
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            return exception is Win32Exception native ? native.NativeErrorCode : 1;
        }
    }

    private static void Install(string executable, ManagedAudioPolicy policy)
    {
        string name = ManagedAudioService.Name;
        RunSc("create", name, "binPath=", ServiceImage(executable), "start=", "demand", "obj=", "LocalSystem",
            "depend=", "Audiosrv", "DisplayName=", "Quiet on the Set Managed Audio");
        using var service = new ServiceController(name);
        try
        {
            RunSc("sdset", name, ServicePermissions);
            RunSc("failure", name, "reset=", "86400", "actions=", "restart/5000/restart/15000/restart/60000");
            RunSc("failureflag", name, "1");
            ManagedPolicyStore.Save(policy);
            service.Start();
            service.WaitForStatus(ServiceControllerStatus.Running, WaitTimeout);
            RunSc("config", name, "start=", "auto");
        }
        catch
        {
            try { Stop(service); }
            finally { RunSc("delete", name); }
            throw;
        }
    }

    private static void Stop(ServiceController service)
    {
        service.Refresh();
        if (service.Status == ServiceControllerStatus.StartPending)
        {
            service.WaitForStatus(ServiceControllerStatus.Running, WaitTimeout);
        }

        if (service.Status is ServiceControllerStatus.Running or ServiceControllerStatus.Paused)
        {
            service.Stop();
        }

        service.WaitForStatus(ServiceControllerStatus.Stopped, WaitTimeout);
    }

    private static void RunSc(params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new IOException("Could not start the Service Control Manager client.");
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new Win32Exception(process.ExitCode, $"Service operation {arguments[0]} failed.");
        }
    }

    private static string ServiceImage(string executable) => $"\"{executable}\" --managed-service";

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static bool IsProtectedInstallation(string executable)
    {
        string? folder = Path.GetDirectoryName(executable);
        string[] programRoots = [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)];
        string? parent = programRoots.FirstOrDefault(root => Path.IsPathFullyQualified(root) &&
            (SamePath(folder, Path.Combine(root, "Quiet on the Set")) ||
             SamePath(folder, Path.Combine(root, "QuietOnTheSetManaged", "Quiet on the Set"))));
        if (parent is null || folder is null || !File.Exists(executable))
        {
            return false;
        }

        try
        {
            // Cover the executable and its side-by-side runtime, plus any intermediate pilot directory.
            for (var directory = new DirectoryInfo(folder).Parent; directory is not null && !SamePath(directory.FullName, parent);
                 directory = directory.Parent)
            {
                if (!IsTrustedEntry(directory)) return false;
            }

            return IsTrustedTree(new DirectoryInfo(folder));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static bool SamePath(string? first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private static bool IsTrustedTree(DirectoryInfo directory) => IsTrustedEntry(directory) &&
        directory.EnumerateFileSystemInfos().All(entry => entry is DirectoryInfo child ? IsTrustedTree(child) : IsTrustedEntry(entry));

    private static bool IsTrustedEntry(FileSystemInfo entry)
    {
        if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) return false;

        FileSystemSecurity security = entry is DirectoryInfo directory ? directory.GetAccessControl() : ((FileInfo)entry).GetAccessControl();
        var descriptor = new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(), 0);
        const FileSystemRights modification = FileSystemRights.Write | FileSystemRights.DeleteSubdirectoriesAndFiles |
            FileSystemRights.Delete | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        const uint genericWriteOrAll = 0x50000000;
        return TrustedIdentity(descriptor.Owner) && descriptor.DiscretionaryAcl is { } permissions &&
            permissions.Cast<GenericAce>().All(ace => ace is QualifiedAce rule &&
                ((rule.AceFlags & AceFlags.InheritOnly) != 0 || rule.AceQualifier == AceQualifier.AccessDenied ||
                 TrustedIdentity(rule.SecurityIdentifier) || ((uint)rule.AccessMask & ((uint)modification | genericWriteOrAll)) == 0));
    }

    private static bool TrustedIdentity(SecurityIdentifier? sid) => sid?.Value is "S-1-5-18" or "S-1-5-32-544"
        or "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
}
