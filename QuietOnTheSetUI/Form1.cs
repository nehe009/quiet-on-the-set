using System.Reflection;
using System.Security;

namespace QuietOnTheSetUI;

public partial class Form1 : Form
{
    private readonly SettingsStore settingsStore;
    private readonly WindowsAudio audio;
    private readonly System.Windows.Forms.Timer audioTimer;
    private readonly ContextMenuStrip trayMenu;
    private readonly ToolStripMenuItem trayLock;
    private readonly ToolStripMenuItem trayExit;
    private readonly Icon unlockedIcon;
    private readonly Icon lockedIcon;
    private readonly bool startHidden;
    private readonly bool quietForSession;
    private Preferences preferences;
    private bool locked;
    private bool usingLaunchMaximum;
    private bool startAutomatically;
    private bool startupSettingAvailable = true;
    private bool rendering;
    private bool exiting;

    internal Form1(SettingsStore settingsStore, WindowsAudio audio, LaunchOptions options)
    {
        InitializeComponent();
        this.settingsStore = settingsStore;
        this.audio = audio;
        preferences = LoadPreferences();
        locked = preferences.Locked || options.Lock;
        startHidden = preferences.StartMinimized || options.Minimize;
        quietForSession = options.Quiet;

        try
        {
            startAutomatically = StartupRegistration.IsEnabled();
        }
        catch (Exception exception) when (IsRegistryError(exception))
        {
            startupSettingAvailable = false;
        }

        unlockedIcon = LoadIcon("CircleNote");
        lockedIcon = LoadIcon("CircleCrossNote");
        trayMenu = new ContextMenuStrip(components!);
        trayMenu.Items.Add("Show", null, (_, _) => ShowFromTray());
        trayLock = new ToolStripMenuItem("Lock", null, (_, _) => ToggleLock());
        trayExit = new ToolStripMenuItem("Exit", null, (_, _) => ExitIfUnlocked());
        trayMenu.Items.AddRange([trayLock, trayExit]);
        notifyIcon1.ContextMenuStrip = trayMenu;
        notifyIcon1.BalloonTipTitle = Text;
        volumeTrackBar.Value = options.Maximum ?? preferences.Maximum;
        usingLaunchMaximum = options.Maximum.HasValue;
        volumeTrackBar.ValueChanged += (_, _) =>
        {
            usingLaunchMaximum = false;
            UpdateMaximumLabel();
        };
        UpdateMaximumLabel();
        currentVolumeLabel.Text = "—";
        footerLabel.Text = $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";

        FormClosing += HandleClosing;
        FormClosed += (_, _) => audio.DefaultOutputChanged -= QueueAudioRefresh;
        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized && Visible)
            {
                HideToTray(showNotification: true);
            }
        };

        audioTimer = new System.Windows.Forms.Timer(components!) { Interval = 100 };
        audioTimer.Tick += (_, _) => RefreshVolume();
        RenderState();
    }

    internal void Start()
    {
        audio.DefaultOutputChanged += QueueAudioRefresh;
        RefreshVolume();
        audioTimer.Start();
        if (startHidden)
        {
            HideToTray(showNotification: false);
        }
        else
        {
            Show();
        }
    }

    private Preferences LoadPreferences()
    {
        try
        {
            return settingsStore.Load();
        }
        catch (Exception exception) when (SettingsStore.IsSettingsError(exception))
        {
            MessageBox.Show("Your preferences could not be loaded. This session will start with the defaults.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return new Preferences();
        }
    }

    private bool SavePreferences(Preferences updated)
    {
        try
        {
            settingsStore.Save(updated);
            preferences = updated;
            return true;
        }
        catch (Exception exception) when (SettingsStore.IsSettingsError(exception))
        {
            MessageBox.Show(this, "Your preferences could not be saved.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    private void RefreshVolume()
    {
        float? volume = audio.ReadVolume(locked ? volumeTrackBar.Value : null);
        string displayed = volume is float level ? $"{level:P0}" : "—";
        if (currentVolumeLabel.Text != displayed)
        {
            currentVolumeLabel.Text = displayed;
        }

        label4.Text = volume.HasValue ? "Current Volume" : "No audio output";
    }

    private void QueueAudioRefresh()
    {
        try
        {
            BeginInvoke((Action)RefreshVolume);
        }
        catch (InvalidOperationException) when (!IsHandleCreated || Disposing || IsDisposed)
        {
            // The notification can arrive while the window handle is being destroyed.
        }
    }

    private void ToggleLock()
    {
        string password = passwordTextBox.Text;
        if (!PasswordsAgree())
        {
            return;
        }

        if (locked && preferences.Password is { } verifier)
        {
            bool? matches = verifier.Verify(password);
            if (matches != true)
            {
                ShowPasswordError(matches is null
                    ? "The saved password verifier is damaged. The volume limit remains locked."
                    : "The password does not match.");
                return;
            }
        }

        bool locking = !locked;
        var updated = preferences.WithVolumeLock(locking, volumeTrackBar.Value, usingLaunchMaximum,
            locking ? PasswordVerifier.Create(password) : null);
        if (!SavePreferences(updated))
        {
            return;
        }

        locked = locking;
        passwordTextBox.Clear();
        confirmPasswordTextBox.Clear();
        RenderState();
        RefreshVolume();
    }

    private void RenderState()
    {
        rendering = true;
        volumeTrackBar.Enabled = !locked;
        bool canEnterPassword = !locked || preferences.Password is not null;
        passwordTextBox.Enabled = canEnterPassword;
        confirmPasswordTextBox.Enabled = canEnterPassword;
        showPasswordCheckbox.Enabled = canEnterPassword;
        lockButton.Text = locked ? "Unlock" : "Lock";
        exitButton.Enabled = !locked;
        trayExit.Enabled = !locked;
        trayLock.Text = lockButton.Text;
        trayLock.Enabled = !locked || preferences.Password is null;
        bool canChangePreferences = !locked || preferences.Password is null;
        checkBox1.Enabled = canChangePreferences && startupSettingAvailable;
        checkBox2.Enabled = canChangePreferences;
        checkBox3.Enabled = canChangePreferences;
        checkBox1.Checked = startAutomatically;
        checkBox2.Checked = preferences.StartMinimized;
        checkBox3.Checked = preferences.HideNotifications;
        Icon = locked ? lockedIcon : unlockedIcon;
        notifyIcon1.Icon = Icon;
        notifyIcon1.Text = locked ? $"Maximum volume locked at {volumeTrackBar.Value}%" : Text;
        UpdateLockButton();
        rendering = false;
    }

    private void HideToTray(bool showNotification)
    {
        notifyIcon1.Visible = true;
        Hide();
        if (showNotification && !quietForSession && !preferences.HideNotifications)
        {
            notifyIcon1.BalloonTipText = locked
                ? $"Maximum volume locked at {volumeTrackBar.Value}%."
                : "No maximum volume is currently set.";
            notifyIcon1.ShowBalloonTip(1000);
        }
    }

    private void ShowFromTray()
    {
        WindowState = FormWindowState.Normal;
        Show();
        Activate();
        notifyIcon1.Visible = false;
    }

    private void HandleClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !exiting)
        {
            e.Cancel = true;
            HideToTray(showNotification: true);
        }
        // Form disposal stops the timer and removes the icon after closing is confirmed.
    }

    private void ExitIfUnlocked()
    {
        if (!locked)
        {
            exiting = true;
            Close();
        }
    }

    private bool PasswordsAgree() =>
        string.Equals(passwordTextBox.Text, confirmPasswordTextBox.Text, StringComparison.Ordinal);

    private void UpdateLockButton()
    {
        lockButton.Enabled = PasswordsAgree() &&
            (!locked || preferences.Password is null || passwordTextBox.TextLength > 0);
    }

    private void ShowPasswordError(string message)
    {
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        passwordTextBox.SelectAll();
        passwordTextBox.Focus();
    }

    private void UpdateMaximumLabel() => maxVolumeLabel.Text = $"{volumeTrackBar.Value}%";

    private void LockButton_Click(object? sender, EventArgs e) => ToggleLock();
    private void ExitButton_Click(object? sender, EventArgs e) => ExitIfUnlocked();
    private void NotifyIcon1_MouseDoubleClick(object? sender, MouseEventArgs e) => ShowFromTray();
    private void PasswordTextBox_TextChanged(object? sender, EventArgs e) => UpdateLockButton();
    private void ConfirmPasswordTextBox_TextChanged(object? sender, EventArgs e) => UpdateLockButton();

    private void ShowPasswordCheckbox_CheckedChanged(object? sender, EventArgs e)
    {
        passwordTextBox.UseSystemPasswordChar = !showPasswordCheckbox.Checked;
        confirmPasswordTextBox.UseSystemPasswordChar = !showPasswordCheckbox.Checked;
    }

    private void CheckBox1_CheckedChanged(object? sender, EventArgs e)
    {
        if (rendering)
        {
            return;
        }

        try
        {
            StartupRegistration.SetEnabled(checkBox1.Checked);
            startAutomatically = checkBox1.Checked;
        }
        catch (Exception exception) when (IsRegistryError(exception))
        {
            MessageBox.Show(this, "Startup registration could not be changed.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            RenderState();
        }
    }

    private void CheckBox2_CheckedChanged(object? sender, EventArgs e)
    {
        if (!rendering && !SavePreferences(preferences with { StartMinimized = checkBox2.Checked }))
        {
            RenderState();
        }
    }

    private void CheckBox3_CheckedChanged(object? sender, EventArgs e)
    {
        if (!rendering && !SavePreferences(preferences with { HideNotifications = checkBox3.Checked }))
        {
            RenderState();
        }
    }

    private static bool IsRegistryError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException;

    private static Icon LoadIcon(string name)
    {
        using var stream = typeof(Form1).Assembly.GetManifestResourceStream($"QuietOnTheSetUI.Resources.{name}.ico")!;
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }
}
