using System.Reflection;
using System.Security;
using System.ServiceProcess;
using System.ComponentModel;

namespace QuietOnTheSetUI;

public partial class Form1 : Form
{
    private readonly SettingsStore settingsStore;
    private readonly WindowsAudio audio;
    private readonly AppTheme theme;
    private readonly DiagnosticLog diagnostics;
    private readonly AudioTrace audioTrace;
    private readonly System.Windows.Forms.Timer audioTimer;
    private readonly ContextMenuStrip trayMenu;
    private readonly ToolStripLabel trayOutput;
    private readonly ToolStripLabel trayStatus;
    private readonly ToolStripMenuItem trayShow;
    private readonly ToolStripMenuItem trayLock;
    private readonly ToolStripMenuItem trayExit;
    private readonly Icon unlockedIcon;
    private readonly Icon lockedIcon;
    private readonly bool startHidden;
    private readonly bool quietForSession;
    private readonly Func<string, VolumeSetting?> resolveActiveLimit;
    private Preferences preferences;
    private UiText strings;
    private AudioOutput? activeOutput;
    private RestoreHotkey? restoreHotkey;
    private ServiceControllerStatus? managedState;
    private bool managedStateKnown;
    private int? managedMaximum;
    private long nextManagedCheck;
    private bool locked;
    private bool usingLaunchMaximum;
    private bool startAutomatically;
    private bool startupSettingAvailable = true;
    private bool rendering;
    private bool exiting;

    internal Form1(SettingsStore settingsStore, WindowsAudio audio, LaunchOptions options, Preferences initialPreferences,
        AppTheme theme)
    {
        this.theme = theme;
        InitializeComponent();
        this.settingsStore = settingsStore;
        this.audio = audio;
        diagnostics = new DiagnosticLog(Path.Combine(settingsStore.LogsDirectory, "audio.jsonl"), "desktop");
        audioTrace = new AudioTrace(diagnostics);
        resolveActiveLimit = ResolveActiveLimit;
        preferences = initialPreferences;
        diagnostics.Configure(preferences.Diagnostics);
        strings = new UiText(preferences.InterfaceLanguage);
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
        trayMenu = new ContextMenuStrip(components);
        trayOutput = new ToolStripLabel();
        trayStatus = new ToolStripLabel();
        trayMenu.Items.AddRange([trayOutput, trayStatus, new ToolStripSeparator()]);
        trayShow = new ToolStripMenuItem();
        trayShow.Click += (_, _) => ShowWindow();
        trayLock = new ToolStripMenuItem();
        trayLock.Click += (_, _) => ToggleLock();
        trayExit = new ToolStripMenuItem();
        trayExit.Click += (_, _) => ExitIfUnlocked();
        trayMenu.Items.AddRange([trayShow, trayLock, trayExit]);
        theme.StyleMenu(trayMenu);
        trayIcon.ContextMenuStrip = trayMenu;
        trayIcon.BalloonTipTitle = Text;
        volumeTrackBar.Value = options.Maximum ?? preferences.Maximum;
        usingLaunchMaximum = options.Maximum.HasValue;
        volumeTrackBar.ValueChanged += (_, _) =>
        {
            usingLaunchMaximum = false;
            UpdateMaximumLabel();
        };
        currentVolumeLabel.Text = "—";
        footerLabel.Text = $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";

        FormClosing += HandleClosing;
        FormClosed += (_, _) =>
        {
            audio.DefaultOutputChanged -= QueueAudioRefresh;
            diagnostics.Write("appClosed");
        };
        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized && Visible)
            {
                HideWindow(showNotification: true);
            }
        };

        audioTimer = new System.Windows.Forms.Timer(components) { Interval = 100 };
        audioTimer.Tick += (_, _) => RefreshVolume();
        ApplyLanguage();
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
            diagnostics.Write("preferencesSaveFailed", new { hresult = $"0x{exception.HResult:X8}" });
            MessageBox.Show(this, strings["SaveError"], Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    private void RefreshVolume()
    {
        WatchManagedService();
        AudioReading? reading = audio.ReadVolume(resolveActiveLimit);
        audioTrace.Observe(reading, audio.LastFailure);
        activeOutput = reading?.Output;
        string displayed = reading is { } sample ? strings.Percent(sample.Volume) : "—";
        if (currentVolumeLabel.Text != displayed)
        {
            currentVolumeLabel.Text = displayed;
        }

        bool hasOutput = activeOutput is not null;
        configureOutputButton.Enabled = hasOutput && !locked;

        string outputName = activeOutput is { } output ? GetOutputName(output) : strings["NoOutput"];
        VolumeSetting selected = reading?.AppliedLimit ?? ResolveSelectedLimit(activeOutput?.Id);
        outputStatusLabel.Text = outputName;
        trayOutput.Text = ShortenStatus(outputName, 75);
        if (!DesktopControlsVolume)
        {
            effectiveLimitLabel.Text = managedMaximum is int cap ? strings.Percent(cap / 100d) : "—";
            limitSourceLabel.Text = strings["ManagedService"];
            trayStatus.Text = managedMaximum is int maximum
                ? $"{strings[ManagedStatusKey]} · {strings.Percent(maximum / 100d)}"
                : strings[ManagedStatusKey];
            trayIcon.Text = ShortenStatus($"{trayStatus.Text} · {outputName}", 63);
            return;
        }

        effectiveLimitLabel.Text = hasOutput ? strings.Percent(selected.Maximum / 100d) : "—";
        limitSourceLabel.Text = hasOutput ? DescribeLimit(selected) : string.Empty;

        trayStatus.Text = reading?.AppliedLimit is { } limit
            ? $"{strings["Locked"]} · {strings.Percent(limit.Maximum / 100d)} · {DescribeLimit(limit)}"
            : strings[locked ? "Locked" : "Unlocked"];
        trayIcon.Text = ShortenStatus($"{trayStatus.Text} · {outputName}", 63);
    }

    private static string ShortenStatus(string text, int maximumLength)
    {
        int length = maximumLength - 1;
        return text.Length <= maximumLength ? text
            : text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)] + "…";
    }

    private bool DesktopControlsVolume => managedStateKnown && managedState is null;

    private string ManagedStatusKey => managedStateKnown
        ? ManagedServiceDialog.StatusKey(managedState)
        : "ServiceStatusUnavailable";

    private VolumeSetting? ResolveActiveLimit(string deviceId) =>
        locked && DesktopControlsVolume ? ResolveSelectedLimit(deviceId) : null;

    private void WatchManagedService()
    {
        long now = Environment.TickCount64;
        if (now < nextManagedCheck) return;
        nextManagedCheck = now + 1000;

        ServiceControllerStatus? state;
        try
        {
            state = ManagedServiceControl.QueryState();
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or UnauthorizedAccessException or IOException or SecurityException)
        {
            managedMaximum = null;
            if (managedStateKnown)
            {
                managedStateKnown = false;
                diagnostics.Write("managedServiceState", new { state = "unavailable" });
                RenderState();
            }

            return;
        }

        if (!managedStateKnown || managedState != state)
        {
            managedStateKnown = true;
            managedState = state;
            diagnostics.Write("managedServiceState", new { state = state?.ToString() ?? "notInstalled" });
            RenderState();
        }

        managedMaximum = null;
        if (state == ServiceControllerStatus.Running)
        {
            try
            {
                managedMaximum = ManagedServiceControl.QueryAppliedMaximum();
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or SecurityException)
            {
                // The service still owns enforcement when its reported limit is unavailable.
            }
        }
    }

    private VolumeSetting ResolveSelectedLimit(string? deviceId) => preferences.ResolveLimit(deviceId,
        volumeTrackBar.Value, usingLaunchMaximum, TimeOnly.FromDateTime(DateTime.Now));

    private string GetOutputName(AudioOutput output) => output.Name ?? strings["DefaultOutput"];

    private string DescribeLimit(VolumeSetting limit) => limit.Source switch
    {
        LimitSource.Device => strings["DeviceLimit"],
        LimitSource.Session => strings["SessionLimit"],
        LimitSource.Schedule when limit.Period is { } period => strings.Format("ScheduleLimit", strings[period.ToString()]),
        _ => strings["GeneralLimit"]
    };

    private void ScheduleButton_Click(object? sender, EventArgs e)
    {
        if (locked)
        {
            return;
        }

        using var dialog = new ScheduleDialog(strings, theme, preferences.Schedule, preferences.UseTwelveHourClock);
        if (dialog.ShowDialog(this) == DialogResult.OK && !locked &&
            SavePreferences(preferences with { Schedule = dialog.Schedule, UseTwelveHourClock = dialog.UseTwelveHours }))
        {
            diagnostics.Write("scheduleSaved");
            RefreshVolume();
        }
    }

    private void ManagedServiceButton_Click(object? sender, EventArgs e)
    {
        var snapshot = new ManagedAudioPolicy(volumeTrackBar.Value, preferences.DeviceMaximums, preferences.Schedule,
            preferences.Diagnostics);
        using var dialog = new ManagedServiceDialog(strings, theme, snapshot, preferences.UseTwelveHourClock, diagnostics);
        dialog.ShowDialog(this);
        nextManagedCheck = 0;
        RefreshVolume();
    }

    private void DiagnosticsButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new DiagnosticsDialog(strings, theme, settingsStore.LogsDirectory, preferences.Diagnostics,
            diagnostics.HasWriteError);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.SelectedLevel != preferences.Diagnostics &&
            SavePreferences(preferences with { Diagnostics = dialog.SelectedLevel }))
        {
            diagnostics.Configure(preferences.Diagnostics);
            audioTrace.Reset();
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

        using var dialog = new DeviceLimitDialog(strings, theme, GetOutputName(output), volumeTrackBar.Value,
            preferences.GetDeviceMaximum(output.Id));
        if (dialog.ShowDialog(this) == DialogResult.OK && !locked &&
            SavePreferences(preferences.WithDeviceMaximum(output.Id, dialog.DeviceMaximum)))
        {
            diagnostics.Write("outputLimitSaved", new
            {
                endpoint = AudioDiagnostics.DeviceReference(output.Id), maximumPercent = dialog.DeviceMaximum
            });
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
                ShowPasswordError(strings[matches is null ? "BadVerifier" : "PasswordMismatch"]);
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
        diagnostics.Write("lockChanged", new { locked });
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
        lockButton.Text = strings[locked ? "Unlock" : "Lock"];
        passwordLabel.Text = strings[locked ? "Password" : "PasswordOptional"];
        passwordTextBox.AccessibleName = passwordLabel.Text;
        lockStatusLabel.Text = strings[DesktopControlsVolume ? locked ? "Locked" : "Unlocked" : ManagedStatusKey];
        theme.StyleBadge(lockStatusLabel, managedStateKnown && (managedState == ServiceControllerStatus.Running ||
            (DesktopControlsVolume && locked)));
        effectiveLimitCaption.Text = strings[locked || !DesktopControlsVolume ? "EffectiveLimit" : "SelectedLimit"];
        exitButton.Enabled = !locked || managedState is not null;
        trayExit.Enabled = exitButton.Enabled;
        trayLock.Text = lockButton.Text;
        trayLock.Enabled = !locked || preferences.Password is null;
        bool canChangePreferences = !locked || preferences.Password is null;
        startupCheckBox.Enabled = canChangePreferences && startupSettingAvailable;
        startMinimizedCheckBox.Enabled = canChangePreferences;
        hideNotificationsCheckBox.Enabled = canChangePreferences;
        hideTrayIconCheckBox.Enabled = canChangePreferences;
        hideTrayIconCheckBox.Checked = restoreHotkey is not null;
        restoreShortcutLabel.Visible = preferences.HideTrayIcon || restoreHotkey is not null;
        restoreShortcutLabel.Text = preferences.HideTrayIcon && restoreHotkey is null
            ? strings["ShortcutUnavailable"]
            : strings.Format("RestoreShortcut", strings["RestoreKeys"]);
        scheduleButton.Enabled = !locked;
        startupCheckBox.Checked = startAutomatically;
        startMinimizedCheckBox.Checked = preferences.StartMinimized;
        hideNotificationsCheckBox.Checked = preferences.HideNotifications;
        languagePicker.SelectedIndex = preferences.InterfaceLanguage switch { "en" => 1, "es" => 2, _ => 0 };
        appearancePicker.SelectedIndex = preferences.Appearance switch { "light" => 1, "dark" => 2, _ => 0 };
        appearanceNote.Visible = (appearancePicker.SelectedIndex switch { 1 => "light", 2 => "dark", _ => null }) != theme.Preference;
        Icon = locked ? lockedIcon : unlockedIcon;
        trayIcon.Icon = Icon;
        UpdateLockButton();
        rendering = false;
    }

    private void ApplyLanguage()
    {
        rendering = true;
        SuspendLayout();
        try
        {
            outputCaption.Text = strings["Output"];
            currentVolumeCaption.Text = strings["CurrentVolume"];
            generalLimitCaption.Text = strings["GeneralLimit"];
            volumeTrackBar.AccessibleName = generalLimitCaption.Text;
            configureOutputButton.Text = strings["ConfigureOutput"];
            scheduleButton.Text = strings["ConfigureSchedule"];
            managedServiceButton.Text = strings["ManagedService"] + "…";
            lockSectionLabel.Text = strings["LockControls"];
            confirmPasswordLabel.Text = strings["ConfirmPassword"];
            confirmPasswordTextBox.AccessibleName = confirmPasswordLabel.Text;
            showPasswordCheckbox.Text = strings["ShowPassword"];
            exitButton.Text = strings["Exit"];
            settingsSectionLabel.Text = strings["Settings"];
            startupCheckBox.Text = strings["AutoStart"];
            startMinimizedCheckBox.Text = strings["StartInBackground"];
            hideNotificationsCheckBox.Text = strings["HideNotifications"];
            hideTrayIconCheckBox.Text = strings["HideTrayIcon"];
            languageLabel.Text = strings["Language"];
            languagePicker.AccessibleName = languageLabel.Text;
            languagePicker.Items.Clear();
            languagePicker.Items.AddRange([strings["SystemLanguage"], "English", "Español"]);
            appearanceLabel.Text = strings["Appearance"];
            appearancePicker.AccessibleName = appearanceLabel.Text;
            appearancePicker.Items.Clear();
            appearancePicker.Items.AddRange([strings["SystemAppearance"], strings["LightAppearance"], strings["DarkAppearance"]]);
            appearanceNote.Text = strings["AppearanceRestart"];
            diagnosticsButton.Text = strings["DiagnosticsButton"];
            trayShow.Text = strings["Show"];
            trayExit.Text = strings["Exit"];
            UpdateMaximumLabel();
        }
        finally
        {
            ResumeLayout(performLayout: true);
            rendering = false;
        }
    }

    private void LanguagePicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (rendering || languagePicker.SelectedIndex < 0)
        {
            return;
        }

        string? selected = languagePicker.SelectedIndex switch { 1 => "en", 2 => "es", _ => null };
        if (SavePreferences(preferences with { InterfaceLanguage = selected }))
        {
            strings = new UiText(selected);
            ApplyLanguage();
            RefreshVolume();
        }

        RenderState();
    }

    private void AppearancePicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (rendering || appearancePicker.SelectedIndex < 0)
        {
            return;
        }

        string? selected = appearancePicker.SelectedIndex switch { 1 => "light", 2 => "dark", _ => null };
        SavePreferences(preferences with { Appearance = selected });
        RenderState();
    }

    private void HideWindow(bool showNotification)
    {
        trayIcon.Visible = restoreHotkey is null;
        Hide();
        if (trayIcon.Visible && showNotification && !quietForSession && !preferences.HideNotifications)
        {
            trayIcon.BalloonTipText = $"{trayStatus.Text}\n{trayOutput.Text}";
            trayIcon.ShowBalloonTip(1000);
        }
    }

    private void ShowWindow()
    {
        WindowState = FormWindowState.Normal;
        Show();
        Activate();
        trayIcon.Visible = false;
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
        if (!locked || managedState is not null)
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

    private void UpdateMaximumLabel() => maxVolumeLabel.Text = strings.Percent(volumeTrackBar.Value / 100d);

    private void LockButton_Click(object? sender, EventArgs e) => ToggleLock();
    private void ExitButton_Click(object? sender, EventArgs e) => ExitIfUnlocked();
    private void NotifyIcon_MouseDoubleClick(object? sender, MouseEventArgs e) => ShowWindow();
    private void PasswordTextChanged(object? sender, EventArgs e) => UpdateLockButton();

    private void ShowPasswordCheckbox_CheckedChanged(object? sender, EventArgs e)
    {
        passwordTextBox.UseSystemPasswordChar = !showPasswordCheckbox.Checked;
        confirmPasswordTextBox.UseSystemPasswordChar = !showPasswordCheckbox.Checked;
    }

    private void StartupCheckBox_CheckedChanged(object? sender, EventArgs e)
    {
        if (rendering)
        {
            return;
        }

        try
        {
            StartupRegistration.SetEnabled(startupCheckBox.Checked);
            startAutomatically = startupCheckBox.Checked;
        }
        catch (Exception exception) when (IsRegistryError(exception))
        {
            MessageBox.Show(this, strings["StartupError"], Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            RenderState();
        }
    }

    private void StartMinimizedCheckBox_CheckedChanged(object? sender, EventArgs e)
    {
        if (!rendering && !SavePreferences(preferences with { StartMinimized = startMinimizedCheckBox.Checked }))
        {
            RenderState();
        }
    }

    private void HideNotificationsCheckBox_CheckedChanged(object? sender, EventArgs e)
    {
        if (!rendering && !SavePreferences(preferences with { HideNotifications = hideNotificationsCheckBox.Checked }))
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
                MessageBox.Show(this, strings.Format("ShortcutError", strings["RestoreKeys"]),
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
