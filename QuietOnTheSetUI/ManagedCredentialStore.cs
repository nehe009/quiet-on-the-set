using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;

namespace QuietOnTheSetUI;

internal static class ManagedCredentialStore
{
    private const string Subkey = "Credentials";
    private const string ValueName = "Verifier";
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier SystemAccount = new(WellKnownSidType.LocalSystemSid, null);

    public static PasswordVerifier? Read()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = machine.OpenSubKey($@"{ManagedServiceControl.StatusKey}\{Subkey}");
        if (key is null) return null;

        RequireProtectedKey(key);
        object? value = key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value is null) return null;

        return value is string json && key.GetValueKind(ValueName) == RegistryValueKind.String
            ? JsonSerializer.Deserialize<PasswordVerifier>(json) ?? throw new InvalidDataException("Missing managed verifier.")
            : throw new InvalidDataException("Invalid managed verifier type.");
    }

    public static void Save(PasswordVerifier verifier)
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var parent = machine.CreateSubKey(ManagedServiceControl.StatusKey);
        var security = new RegistrySecurity();
        security.SetOwner(Administrators);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (SecurityIdentifier identity in new[] { Administrators, SystemAccount })
        {
            security.AddAccessRule(new RegistryAccessRule(identity, RegistryRights.FullControl, AccessControlType.Allow));
        }

        // Supply the private ACL at creation time and check it again if the key already existed.
        using var key = parent.CreateSubKey(Subkey, RegistryKeyPermissionCheck.ReadWriteSubTree, security);
        RequireProtectedKey(key);
        key.SetValue(ValueName, JsonSerializer.Serialize(verifier), RegistryValueKind.String);
    }

    private static void RequireProtectedKey(RegistryKey key)
    {
        var security = key.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
        var descriptor = new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(), 0);
        if (!security.AreAccessRulesProtected || !IsTrusted(descriptor.Owner) ||
            descriptor.DiscretionaryAcl is not { } acl ||
            acl.Cast<GenericAce>().Any(ace => ace is not QualifiedAce rule ||
                (rule.AceQualifier != AceQualifier.AccessDenied && !IsTrusted(rule.SecurityIdentifier))))
        {
            throw new UnauthorizedAccessException("The managed credential registry key is not private.");
        }
    }

    private static bool IsTrusted(SecurityIdentifier? identity) =>
        identity is not null && (Administrators.Equals(identity) || SystemAccount.Equals(identity));
}
