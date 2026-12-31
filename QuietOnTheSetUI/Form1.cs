using System.Reflection;
using System.Security;

namespace QuietOnTheSetUI;

public partial class Form1 : Form
{
    private readonly SettingsStore settingsStore;
    private readonly WindowsAudio audio;
    private readonly System.Windows.Forms.Timer audioTimer;
    private readonly ContextMenuStrip trayMenu;
    private readonly ToolStripLabel trayOutput;
    private readonly ToolStripLabel trayStatus;
    private readonly ToolStripMenuItem trayLock;
    private readonly ToolStripMenuItem trayExit;
    private readonly Icon unlockedIcon;
    private readonly Icon lockedIcon;
    private readonly bool startHidden;
    private readonly bool quietForSession;
    private readonly Func<string, VolumeSetting?> resolveActiveLimit;
    private Preferences preferences;
    private AudioOutput? activeOutput;
    private RestoreHotkey? restoreHotkey;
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
        resolveActiveLimit = ResolveActiveLimit;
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
        trayOutput = new ToolStripLabel();
        trayStatus = new ToolStripLabel();
        trayMenu.Items.AddRange([trayOutput, trayStatus, new ToolStripSeparator()]);
        trayMenu.Items.Add("Show", null, (_, _) => ShowWindow());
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
                HideWindow(showNotification: true);
            }
        };

        audioTimer = new System.Windows.Forms.Timer(components!) { Interval = 100 };
        audioTimer.Tick += (_, _) => RefreshVolume();
        RenderState();
    }

    internal void Start()
    {
        if (preferences.HideTrayIcon)
        {
            restoreHotkey = RestoreHotkey.TryRegister(ShowWindow);
            RenderState();
        }

        audio.DefaultOutputChanged += QueueAudioRefresh;
        RefreshVolume();
        audioTimer.Start();
        if (startHidden)
        {
            HideWindow(showNotification: false);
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
        AudioReading? reading = audio.ReadVolume(resolveActiveLimit);
        activeOutput = reading?.Output;
        string displayed = reading is { } sample ? $"{sample.Volume:P0}" : "—";
        if (currentVolumeLabel.Text != displayed)
        {
            currentVolumeLabel.Text = displayed;
        }

        bool hasOutput = activeOutput is not null;
        label4.Text = hasOutput ? "Current Volume" : "No audio output";
        configureOutputButton.Enabled = hasOutput && !locked;

        string outputName = activeOutput?.Name ?? "No audio output";
        VolumeSetting selected = reading?.AppliedLimit ?? ResolveSelectedLimit(activeOutput?.Id);
        outputStatusLabel.Text = hasOutput ? $"{DescribeLimit(selected)} · {outputName}" : outputName;

        trayOutput.Text = ShortenStatus(outputName, 75);
        trayStatus.Text = reading?.AppliedLimit is { } limit
            ? $"Locked · {DescribeLimit(limit)}"
            : locked ? "Locked" : "Unlocked";
        notifyIcon1.Text = ShortenStatus($"{trayStatus.Text} · {outputName}", 63);
    }

    private static string ShortenStatus(string text, int maximumLength)
    {
        int length = maximumLength - 1;
        return text.Length <= maximumLength ? text
            : text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)] + "…";
    }

    private VolumeSetting? ResolveActiveLimit(string deviceId) =>
        locked ? ResolveSelectedLimit(deviceId) : null;

    private VolumeSetting ResolveSelectedLimit(string? deviceId) => preferences.ResolveLimit(deviceId,
        volumeTrackBar.Value, usingLaunchMaximum, TimeOnly.FromDateTime(DateTime.Now));

    private static string DescribeLimit(VolumeSetting limit) => limit.Source switch
    {
        LimitSource.Device => $"Device limit {limit.Maximum}%",
        LimitSource.Session => $"Session limit {limit.Maximum}%",
        LimitSource.Schedule => $"{limit.Period} limit {limit.Maximum}%",
        _ => $"General limit {limit.Maximum}%"
    };

    private void ScheduleButton_Click(object? sender, EventArgs e)
    {
        if (locked)
        {
            return;
        }

        using var dialog = new ScheduleDialog(preferences.Schedule);
        if (dialog.ShowDialog(this) == DialogResult.OK && !locked &&
            SavePreferences(preferences with { Schedule = dialog.Schedule }))
        {
            RefreshVolume();
        }
    }

    private void ConfigureOutputButton_Click(object? sender, EventArgs e)
    {
        RefreshVolume();
        if (locked || activeOutput is not { } output)
        {
            return;
        }

        using var dialog = new DeviceLimitDialog(output.Name, volumeTrackBar.Value, preferences.GetDeviceMaximum(output.Id));
        if (dialog.ShowDialog(this) == DialogResult.OK && !locked &&
            SavePreferences(preferences.WithDeviceMaximum(output.Id, dialog.DeviceMaximum)))
        {
            RefreshVolume();
        }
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
        hideTrayIconCheckBox.Enabled = canChangePreferences;
        hideTrayIconCheckBox.Checked = restoreHotkey is not null;
        restoreShortcutLabel.Text = preferences.HideTrayIcon && restoreHotkey is null
            ? "Shortcut unavailable"
            : RestoreHotkey.Shortcut;
        scheduleButton.Enabled = !locked;
        checkBox1.Checked = startAutomatically;
        checkBox2.Checked = preferences.StartMinimized;
        checkBox3.Checked = preferences.HideNotifications;
        Icon = locked ? lockedIcon : unlockedIcon;
        notifyIcon1.Icon = Icon;
        UpdateLockButton();
        rendering = false;
    }

    private void HideWindow(bool showNotification)
    {
        notifyIcon1.Visible = restoreHotkey is null;
        Hide();
        if (notifyIcon1.Visible && showNotification && !quietForSession && !preferences.HideNotifications)
        {
            notifyIcon1.BalloonTipText = $"{trayStatus.Text}\n{trayOutput.Text}";
            notifyIcon1.ShowBalloonTip(1000);
        }
    }

    private void ShowWindow()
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
            HideWindow(showNotification: true);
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
    private void NotifyIcon1_MouseDoubleClick(object? sender, MouseEventArgs e) => ShowWindow();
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

    private void HideTrayIconCheckBox_CheckedChanged(object? sender, EventArgs e)
    {
        if (rendering)
        {
            return;
        }

        bool hideIcon = hideTrayIconCheckBox.Checked;
        if (hideIcon)
        {
            RestoreHotkey? candidate = RestoreHotkey.TryRegister(ShowWindow);
            if (candidate is null)
            {
                RenderState();
                MessageBox.Show(this, $"{RestoreHotkey.Shortcut} is unavailable. The tray icon will stay enabled.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (SavePreferences(preferences with { HideTrayIcon = true }))
            {
                restoreHotkey = candidate;
            }
            else
            {
                candidate.Dispose();
            }
        }
        else if (SavePreferences(preferences with { HideTrayIcon = false }))
        {
            restoreHotkey?.Dispose();
            restoreHotkey = null;
        }

        RenderState();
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
