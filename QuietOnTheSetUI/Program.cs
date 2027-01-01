using System.ComponentModel;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text.Json;

namespace QuietOnTheSetUI;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == ManagedServiceControl.Command)
        {
            return ManagedServiceControl.Execute(args);
        }

        if (args is ["--managed-service"])
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (!identity.IsSystem)
            {
                return 5;
            }

            using var service = new ManagedAudioService();
            ServiceBase.Run(service);
            return service.ExitCode;
        }

        if (args is ["--initialize-managed-policy"])
        {
            return InitializeManagedPolicy();
        }

        if (DiagnosticOptions.FindSwitch(args) >= 0)
        {
            return DiagnosticOptions.Parse(args) is { } diagnostic ? AudioDiagnostics.Run(diagnostic) : 2;
        }

        var settings = new SettingsStore();
        using var instance = new Mutex(false, @"Local\QuietOnTheSetUI", out bool firstInstance);
        Preferences? preferences = null;
        try
        {
            preferences = settings.Load();
        }
        catch (Exception exception) when (SettingsStore.IsSettingsError(exception))
        {
            // The normal window can still open with defaults.
        }

        AppTheme theme = AppTheme.Configure(preferences?.Appearance);
        ApplicationConfiguration.Initialize();
        var strings = new UiText(preferences?.InterfaceLanguage);
        if (!firstInstance)
        {
            MessageBox.Show(strings["AlreadyRunning"], "Quiet on the Set",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        if (preferences is null)
        {
            MessageBox.Show(strings["LoadError"], "Quiet on the Set", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            preferences = new Preferences();
        }

        var options = LaunchOptions.Parse(args);
        using var audio = new WindowsAudio();
        using var form = new Form1(settings, audio, options, preferences, theme);
        using var context = new ApplicationContext();

        form.FormClosed += (_, _) => context.ExitThread();
        _ = form.Handle;
        form.Start();
        Application.Run(context);
        return 0;
    }

    private static int InitializeManagedPolicy()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
        {
            return 5;
        }

        try
        {
            ManagedPolicyStore.Initialize();
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception or JsonException)
        {
            if (Environment.UserInteractive)
            {
                var strings = new UiText();
                MessageBox.Show(strings.Format("ManagedPolicyError", exception.Message), strings["ManagedPolicyTitle"],
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return 1;
        }
    }
}
