using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace QuietOnTheSetUI;

internal static class ManagedPolicyStore
{
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier SystemAccount = new(WellKnownSidType.LocalSystemSid, null);
    private const AccessControlSections RequiredSections = AccessControlSections.Owner | AccessControlSections.Access;
    private const uint GenericRead = 0x80000000;
    private const uint OpenExisting = 3;
    private const uint OpenReparsePoint = 0x00200000;
    private const uint BackupSemantics = 0x02000000;

    private static string DirectoryPath
    {
        get
        {
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return Path.IsPathFullyQualified(programData)
                ? Path.Combine(programData, "QuietOnTheSet.Managed")
                : throw new IOException("Windows did not provide a ProgramData directory.");
        }
    }
    private static string PolicyPath => Path.Combine(DirectoryPath, "policy.json");
    public static string ServiceLogPath => Path.Combine(DirectoryPath, "audio-service.jsonl");

    public static IDisposable ProtectLogDirectory() => OpenProtectedDirectory(new DirectoryInfo(DirectoryPath));

    public static void Initialize()
    {
        using var directoryHandle = EnsureProtectedDirectory();
        if (!File.Exists(PolicyPath))
        {
            WritePolicy(new ManagedAudioPolicy(ManagedAudioPolicy.InitialMaximum), overwrite: false);
        }

        _ = ReadPolicyFile();
    }

    private static SafeFileHandle EnsureProtectedDirectory()
    {
        var directory = new DirectoryInfo(DirectoryPath);
        if (!directory.Exists)
        {
            var security = new DirectorySecurity();
            RestrictAccess(security, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit);
            directory.Create(security);
        }

        return OpenProtectedDirectory(directory);
    }

    public static void Save(ManagedAudioPolicy policy)
    {
        using var directoryHandle = EnsureProtectedDirectory();
        bool exists = File.Exists(PolicyPath);
        if (exists)
        {
            using var policyHandle = OpenProtectedFile(new FileInfo(PolicyPath));
        }

        WritePolicy(policy, overwrite: exists);
    }

    private static void WritePolicy(ManagedAudioPolicy policy, bool overwrite)
    {
        var temporary = new FileInfo(PolicyPath + $".{Guid.NewGuid():N}.tmp");
        var security = new FileSecurity();
        RestrictAccess(security, InheritanceFlags.None);
        try
        {
            using (var stream = temporary.Create(FileMode.CreateNew, FileSystemRights.Write, FileShare.None,
                       4096, FileOptions.None, security))
            {
                JsonSerializer.Serialize(stream, policy);
            }

            File.Move(temporary.FullName, PolicyPath, overwrite);
        }
        finally
        {
            temporary.Delete();
        }
    }

    public static ManagedAudioPolicy Read()
    {
        using var directoryHandle = OpenProtectedDirectory(new DirectoryInfo(DirectoryPath));
        return ReadPolicyFile();
    }

    private static ManagedAudioPolicy ReadPolicyFile()
    {
        var policy = new FileInfo(PolicyPath);
        using var fileHandle = OpenProtectedFile(policy);
        return ManagedAudioPolicy.Parse(File.ReadAllText(policy.FullName));
    }

    private static SafeFileHandle OpenProtectedFile(FileInfo policy)
    {
        var handle = PinOrdinaryPath(policy);
        try
        {
            RequireTrustedAccess(policy.GetAccessControl(RequiredSections));
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static SafeFileHandle OpenProtectedDirectory(DirectoryInfo directory)
    {
        var handle = PinOrdinaryPath(directory);
        try
        {
            DirectorySecurity security = directory.GetAccessControl(RequiredSections);
            if (!security.AreAccessRulesProtected)
            {
                throw new UnauthorizedAccessException("The managed policy directory must have a protected access list.");
            }

            RequireTrustedAccess(security);
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static SafeFileHandle PinOrdinaryPath(FileSystemInfo path)
    {
        // Open the entry itself and deny deletion or renaming while its access list is checked.
        var handle = CreateFileW(path.FullName, GenericRead, FileShare.Read, IntPtr.Zero, OpenExisting,
            OpenReparsePoint | BackupSemantics, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new Win32Exception(error, $"Could not open the managed policy path: {path.FullName}");
        }

        try
        {
            if ((File.GetAttributes(path.FullName) & FileAttributes.ReparsePoint) != 0)
            {
                throw new UnauthorizedAccessException("The managed policy cannot be stored in a redirected path.");
            }

            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static void RequireTrustedAccess(FileSystemSecurity security)
    {
        var descriptor = new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(), 0);
        if (!IsTrusted(descriptor.Owner) || descriptor.DiscretionaryAcl is not { } permissions ||
            permissions.Cast<GenericAce>().Any(ace => ace is not QualifiedAce rule ||
                (rule.AceQualifier != AceQualifier.AccessDenied && !IsTrusted(rule.SecurityIdentifier))))
        {
            throw new UnauthorizedAccessException("The managed policy must be owned and accessible only by Administrators and SYSTEM.");
        }
    }

    private static void RestrictAccess(FileSystemSecurity security, InheritanceFlags inheritance)
    {
        security.SetOwner(Administrators);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(Administrators, FileSystemRights.FullControl,
            inheritance, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(SystemAccount, FileSystemRights.FullControl,
            inheritance, PropagationFlags.None, AccessControlType.Allow));
    }

    private static bool IsTrusted(IdentityReference? identity) => Administrators.Equals(identity) || SystemAccount.Equals(identity);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, FileShare share, IntPtr security,
        uint disposition, uint flags, IntPtr template);
}
