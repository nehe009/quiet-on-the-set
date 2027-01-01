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

        using var instance = new Mutex(false, @"Local\QuietOnTheSetUI", out bool firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("Quiet on the Set is already running.", "Quiet on the Set",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        var options = LaunchOptions.Parse(args);
        using var audio = new WindowsAudio();
        using var form = new Form1(new SettingsStore(), audio, options);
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
                MessageBox.Show(exception.Message, "Quiet on the Set managed policy", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return 1;
        }
    }
}
