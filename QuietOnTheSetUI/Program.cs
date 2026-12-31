namespace QuietOnTheSetUI;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var instance = new Mutex(false, @"Local\QuietOnTheSetUI", out bool firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("Quiet on the Set is already running.", "Quiet on the Set",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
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
    }
}
