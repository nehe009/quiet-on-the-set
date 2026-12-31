namespace QuietOnTheSetUI;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], DiagnosticOptions.Switch, StringComparison.OrdinalIgnoreCase))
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
}
