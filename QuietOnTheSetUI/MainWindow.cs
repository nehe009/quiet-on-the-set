using System.Reflection;
using System.Security;
using System.ServiceProcess;
using System.ComponentModel;

namespace QuietOnTheSetUI;

public partial class MainWindow : Form
{
    private readonly SettingsStore settingsStore;
    private readonly WindowsAudio audio;
    private readonly AppTheme theme;
    private readonly DiagnosticLog diagnostics;
    private readonly AudioTrace audioTrace;
    private readonly System.Windows.Forms.Timer audioTimer;
    private readonly ContextMenuStrip trayMenu;
    private readonly ToolStripLabel trayAudioOutputLabel;
    private readonly ToolStripLabel trayVolumeStatusLabel;
    private readonly ToolStripMenuItem openWindowMenuItem;
    private readonly ToolStripMenuItem toggleVolumeLockMenuItem;
    private readonly ToolStripMenuItem exitApplicationMenuItem;
    private readonly Icon unlockedIcon;
    private readonly Icon lockedIcon;
    private readonly bool startHidden;
    private readonly bool quietForSession;
    private readonly Func<string, VolumeSetting?> resolveActiveLimit;
    private readonly Func<bool> canCorrectVolume;
    private Preferences preferences;
    private UiText strings;
    private AudioOutput? activeOutput;
    private RestoreHotkey? restoreHotkey;
    private ServiceControllerStatus? managedState;
    private bool managedStateKnown;
    private bool installingService;
    private int? managedMaximum;
    private long nextManagedCheck;
    private bool locked;
    private bool usingLaunchMaximum;
    private bool startAutomatically;
    private bool startupSettingAvailable = true;
    private bool rendering;
    private bool exiting;

    internal MainWindow(SettingsStore settingsStore, WindowsAudio audio, LaunchOptions options, Preferences initialPreferences,
        AppTheme theme)
    {
        this.theme = theme;
        InitializeLayout();
        this.settingsStore = settingsStore;
        this.audio = audio;
        diagnostics = new DiagnosticLog(Path.Combine(settingsStore.LogsDirectory, "audio.jsonl"), "desktop");
        audioTrace = new AudioTrace(diagnostics);
        resolveActiveLimit = ResolveActiveLimit;
        canCorrectVolume = ConfirmDesktopAuthority;
        preferences = initialPreferences;
        diagnostics.Configure(preferences.Diagnostics);
        strings = new UiText(preferences.InterfaceLanguage);
        locked = preferences.Locked || options.Lock;
        startHidden = preferences.StartMinimized || options.Minimize;
        quietForSession = options.Quiet;

        unlockedIcon = LoadIcon("VolumeLimit");
        lockedIcon = LoadIcon("VolumeLimitLocked");
        trayMenu = new ContextMenuStrip(components);
        trayAudioOutputLabel = new ToolStripLabel();
        trayVolumeStatusLabel = new ToolStripLabel();
        trayMenu.Items.AddRange([trayAudioOutputLabel, trayVolumeStatusLabel, new ToolStripSeparator()]);
        openWindowMenuItem = new ToolStripMenuItem();
        openWindowMenuItem.Click += (_, _) => ShowWindow();
        toggleVolumeLockMenuItem = new ToolStripMenuItem();
        toggleVolumeLockMenuItem.Click += (_, _) => ToggleLock();
        exitApplicationMenuItem = new ToolStripMenuItem();
        exitApplicationMenuItem.Click += (_, _) => ExitIfUnlocked();
        trayMenu.Items.AddRange([openWindowMenuItem, toggleVolumeLockMenuItem, exitApplicationMenuItem]);
        theme.StyleMenu(trayMenu);
        trayNotifyIcon.ContextMenuStrip = trayMenu;
        trayNotifyIcon.BalloonTipTitle = Text;
        generalLimitTrackBar.Value = options.Maximum ?? preferences.Maximum;
        usingLaunchMaximum = options.Maximum.HasValue;
        generalLimitTrackBar.ValueChanged += (_, _) =>
        {
            usingLaunchMaximum = false;
            UpdateGeneralLimitLabel();
        };
        currentVolumeValueLabel.Text = "—";
        applicationVersionLabel.Text = $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";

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
        audioTimer.Tick += (_, _) => RefreshVolume(forceSample: false);
        Activated += (_, _) => RefreshStartupRegistration();
        ApplyLanguage();
        RenderState();
    }

    internal void Start()
    {
        if (preferences.HideTrayIcon)
        {
            restoreHotkey = RestoreHotkey.TryRegister(preferences.GetRestoreShortcut(), ShowWindow);
            RenderState();
        }

        audio.DefaultOutputChanged += QueueAudioRefresh;
        RefreshVolume();
        FitMainWindow();
        if (startHidden)
        {
            HideWindow(showNotification: false);
        }
        else
        {
            Show();
        }
        UpdatePollingInterval();
        audioTimer.Start();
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
            MessageBox.Show(ActiveForm ?? this, strings["SaveError"], Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    private void RefreshVolume(bool forceSample = true)
    {
        var previousManagedStatus = (managedStateKnown, managedState, managedMaximum);
        WatchManagedService();
        UpdatePollingInterval();
        if (!forceSample && !Visible && !(locked && DesktopControlsVolume) && diagnostics.Level == DiagnosticLevel.Off &&
            previousManagedStatus == (managedStateKnown, managedState, managedMaximum))
        {
            return;
        }

        AudioReading? reading = audio.ReadVolume(resolveActiveLimit, canCorrectVolume);
        audioTrace.Observe(reading, audio.LastFailure);
        activeOutput = reading?.Output;
        string displayed = reading is { } sample ? strings.Percent(sample.Volume) : "—";
        if (currentVolumeValueLabel.Text != displayed)
        {
            currentVolumeValueLabel.Text = displayed;
        }

        bool hasOutput = activeOutput is not null;
        configureOutputLimitButton.Enabled = hasOutput && !locked;

        string outputName = activeOutput is { } output ? GetOutputName(output) : strings["NoOutput"];
        VolumeSetting selected = reading?.AppliedLimit ?? ResolveSelectedLimit(activeOutput?.Id);
        if (audioOutputNameLabel.Text != outputName)
        {
            audioOutputNameLabel.Text = outputName;
            audioOutputToolTip.SetToolTip(audioOutputNameLabel, outputName);
        }
        trayAudioOutputLabel.Text = ShortenStatus(outputName, 75);
        if (!DesktopControlsVolume)
        {
            activeLimitValueLabel.Text = managedMaximum is int cap ? strings.Percent(cap / 100d) : "—";
            activeLimitSourceLabel.Text = strings["ManagedService"];
            trayVolumeStatusLabel.Text = managedMaximum is int maximum
                ? $"{strings[ManagedStatusKey]} · {strings.Percent(maximum / 100d)}"
                : strings[ManagedStatusKey];
            trayNotifyIcon.Text = ShortenStatus($"{trayVolumeStatusLabel.Text} · {outputName}", 63);
            return;
        }

        activeLimitValueLabel.Text = hasOutput ? strings.Percent(selected.Maximum / 100d) : "—";
        activeLimitSourceLabel.Text = hasOutput ? DescribeLimit(selected) : string.Empty;

        trayVolumeStatusLabel.Text = reading?.AppliedLimit is { } limit
            ? $"{strings["Locked"]} · {strings.Percent(limit.Maximum / 100d)} · {DescribeLimit(limit)}"
            : strings[locked ? "Locked" : "Unlocked"];
        trayNotifyIcon.Text = ShortenStatus($"{trayVolumeStatusLabel.Text} · {outputName}", 63);
    }

    private void UpdatePollingInterval()
    {
        int interval = (locked && DesktopControlsVolume) || diagnostics.Level == DiagnosticLevel.Detailed ? 100
            : Visible || diagnostics.Level == DiagnosticLevel.Events ? 500 : 1000;
        if (audioTimer.Interval != interval) audioTimer.Interval = interval;
    }

    private static string ShortenStatus(string text, int maximumLength)
    {
        int length = maximumLength - 1;
        return text.Length <= maximumLength ? text
            : text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)] + "…";
    }

    private bool DesktopControlsVolume => !installingService && managedStateKnown && managedState is null;

    private bool ConfirmDesktopAuthority()
    {
        if (!DesktopControlsVolume) return false;
        try
        {
            if (ManagedServiceControl.QueryState() is null) return true;
        }
        catch (Exception exception) when (IsServiceStateError(exception))
        {
            // If ownership cannot be determined, the desktop does not change the volume.
        }

        nextManagedCheck = 0;
        return false;
    }

    private static bool IsServiceStateError(Exception exception) => exception is InvalidOperationException or
        Win32Exception or UnauthorizedAccessException or IOException or SecurityException;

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
        catch (Exception exception) when (IsServiceStateError(exception))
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
            managedMaximum = ManagedServiceControl.QueryAppliedMaximum();
        }
    }

    private VolumeSetting ResolveSelectedLimit(string? deviceId) => preferences.ResolveLimit(deviceId,
        generalLimitTrackBar.Value, usingLaunchMaximum, TimeOnly.FromDateTime(DateTime.Now));

    private string GetOutputName(AudioOutput output) => output.Name ?? strings["DefaultOutput"];

    private string DescribeLimit(VolumeSetting limit) => limit.Source switch
    {
        LimitSource.Device => strings["DeviceLimit"],
        LimitSource.Session => strings["SessionLimit"],
        LimitSource.Schedule when limit.Period is { } period => strings.Format("ScheduleLimit", strings[period.ToString()]),
        _ => strings["GeneralLimit"]
    };

    private void OnConfigureScheduleClick(object? sender, EventArgs e)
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

    private void OnOpenManagedServiceClick(object? sender, EventArgs e)
    {
        var snapshot = new ManagedAudioPolicy(generalLimitTrackBar.Value, preferences.DeviceMaximums, preferences.Schedule,
            preferences.Diagnostics);
        using var dialog = new ManagedServiceDialog(strings, theme, snapshot, preferences.UseTwelveHourClock, diagnostics,
            SetServiceInstallationActive);
        dialog.ShowDialog(this);
        nextManagedCheck = 0;
        RefreshVolume();
    }

    private void SetServiceInstallationActive(bool active)
    {
        installingService = active;
        nextManagedCheck = 0;
        RefreshVolume();
    }

    private void OnOpenDiagnosticsClick(object? sender, EventArgs e)
    {
        using var dialog = new DiagnosticsDialog(strings, theme, settingsStore.LogsDirectory, preferences.Diagnostics,
            diagnostics.HasWriteError);
        if (dialog.ShowDialog(preferencesDialog) == DialogResult.OK && dialog.SelectedLevel != preferences.Diagnostics &&
            SavePreferences(preferences with { Diagnostics = dialog.SelectedLevel }))
        {
            diagnostics.Configure(preferences.Diagnostics);
            audioTrace.Reset();
            RefreshVolume();
        }
    }

    private void OnOpenPreferencesClick(object? sender, EventArgs e)
    {
        RefreshStartupRegistration();
        preferencesDialog.ShowDialog(this);
    }

    private void OnOpenAboutClick(object? sender, EventArgs e)
    {
        using var dialog = new AboutDialog(strings, theme, applicationVersionLabel.Text);
        dialog.ShowDialog(this);
    }

    private void OnConfigureOutputLimitClick(object? sender, EventArgs e)
    {
        RefreshVolume();
        if (locked || activeOutput is not { } output)
        {
            return;
        }

        using var dialog = new DeviceLimitDialog(strings, theme, GetOutputName(output), generalLimitTrackBar.Value,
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
            BeginInvoke((Action)(() => RefreshVolume()));
        }
        catch (InvalidOperationException) when (!IsHandleCreated || Disposing || IsDisposed)
        {
            // The notification can arrive while the window handle is being destroyed.
        }
    }

    private void ToggleLock()
    {
        string password = lockPasswordTextBox.Text;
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
        var updated = preferences.WithVolumeLock(locking, generalLimitTrackBar.Value, usingLaunchMaximum,
            locking ? PasswordVerifier.Create(password) : null);
        if (!SavePreferences(updated))
        {
            return;
        }

        locked = locking;
        diagnostics.Write("lockChanged", new { locked });
        lockPasswordTextBox.Clear();
        confirmLockPasswordTextBox.Clear();
        RenderState();
        RefreshVolume();
    }

    private void RenderState()
    {
        rendering = true;
        generalLimitTrackBar.Enabled = !locked;
        bool canEnterPassword = !locked || preferences.Password is not null;
        lockPasswordTextBox.Enabled = canEnterPassword;
        confirmLockPasswordTextBox.Enabled = canEnterPassword;
        showPasswordCheckBox.Enabled = canEnterPassword;
        toggleVolumeLockButton.Text = strings[locked ? "Unlock" : "Lock"];
        lockPasswordLabel.Text = strings[locked ? "Password" : "PasswordOptional"];
        lockPasswordTextBox.AccessibleName = lockPasswordLabel.Text;
        volumeControlStatusLabel.Text = strings[DesktopControlsVolume ? locked ? "Locked" : "Unlocked" : ManagedStatusKey];
        theme.StyleBadge(volumeControlStatusLabel, managedStateKnown && (managedState == ServiceControllerStatus.Running ||
            (DesktopControlsVolume && locked)));
        activeLimitCaptionLabel.Text = strings[locked || !DesktopControlsVolume ? "EffectiveLimit" : "SelectedLimit"];
        exitApplicationButton.Enabled = !locked || managedState is not null;
        exitApplicationMenuItem.Enabled = exitApplicationButton.Enabled;
        toggleVolumeLockMenuItem.Text = toggleVolumeLockButton.Text;
        toggleVolumeLockMenuItem.Enabled = !locked || preferences.Password is null;
        bool canChangePreferences = !locked || preferences.Password is null;
        startAtSignInCheckBox.Enabled = canChangePreferences && startupSettingAvailable;
        startInBackgroundCheckBox.Enabled = canChangePreferences;
        hideTrayNotificationsCheckBox.Enabled = canChangePreferences;
        hideTrayIconCheckBox.Enabled = canChangePreferences;
        changeShortcutButton.Enabled = canChangePreferences;
        hideTrayIconCheckBox.Checked = restoreHotkey is not null;
        restoreShortcutLabel.Visible = preferences.HideTrayIcon || restoreHotkey is not null;
        restoreShortcutLabel.Text = preferences.HideTrayIcon && restoreHotkey is null
            ? strings["ShortcutUnavailable"]
            : strings.Format("RestoreShortcut", strings.Shortcut(preferences.GetRestoreShortcut()));
        configureScheduleButton.Enabled = !locked;
        startAtSignInCheckBox.Checked = startAutomatically;
        startInBackgroundCheckBox.Checked = preferences.StartMinimized;
        hideTrayNotificationsCheckBox.Checked = preferences.HideNotifications;
        interfaceLanguageComboBox.SelectedIndex = preferences.InterfaceLanguage switch { "en" => 1, "es" => 2, _ => 0 };
        appearanceComboBox.SelectedIndex = preferences.Appearance switch { "light" => 1, "dark" => 2, _ => 0 };
        appearanceRestartNoteLabel.Visible = (appearanceComboBox.SelectedIndex switch { 1 => "light", 2 => "dark", _ => null }) != theme.Preference;
        Icon = locked ? lockedIcon : unlockedIcon;
        trayNotifyIcon.Icon = Icon;
        UpdateVolumeLockButton();
        rendering = false;
        if (preferencesDialog.Visible) FitPreferencesWindow();
    }

    private void ApplyLanguage()
    {
        rendering = true;
        SuspendLayout();
        preferencesDialog.SuspendLayout();
        try
        {
            audioOutputCaptionLabel.Text = strings["Output"];
            currentVolumeCaptionLabel.Text = strings["CurrentVolume"];
            generalLimitCaptionLabel.Text = strings["GeneralLimit"];
            generalLimitTrackBar.AccessibleName = generalLimitCaptionLabel.Text;
            configureOutputLimitButton.Text = strings["ConfigureOutput"];
            configureScheduleButton.Text = strings["ConfigureSchedule"];
            openManagedServiceButton.Text = strings["ManagedService"] + "…";
            volumeLockSectionLabel.Text = strings["LockControls"];
            confirmLockPasswordLabel.Text = strings["ConfirmPassword"];
            confirmLockPasswordTextBox.AccessibleName = confirmLockPasswordLabel.Text;
            showPasswordCheckBox.Text = strings["ShowPassword"];
            exitApplicationButton.Text = strings["Exit"];
            openPreferencesButton.Text = strings["Settings"] + "…";
            openAboutButton.Text = strings["AboutTitle"] + "…";
            preferencesDialog.Text = strings["Settings"];
            closePreferencesButton.Text = strings["Close"];
            startAtSignInCheckBox.Text = strings["AutoStart"];
            startInBackgroundCheckBox.Text = strings["StartInBackground"];
            hideTrayNotificationsCheckBox.Text = strings["HideNotifications"];
            hideTrayIconCheckBox.Text = strings["HideTrayIcon"];
            changeShortcutButton.Text = strings["ChangeShortcut"];
            interfaceLanguageLabel.Text = strings["Language"];
            interfaceLanguageComboBox.AccessibleName = interfaceLanguageLabel.Text;
            interfaceLanguageComboBox.Items.Clear();
            interfaceLanguageComboBox.Items.AddRange([strings["SystemLanguage"], "English", "Español"]);
            appearanceLabel.Text = strings["Appearance"];
            appearanceComboBox.AccessibleName = appearanceLabel.Text;
            appearanceComboBox.Items.Clear();
            appearanceComboBox.Items.AddRange([strings["SystemAppearance"], strings["LightAppearance"], strings["DarkAppearance"]]);
            appearanceRestartNoteLabel.Text = strings["AppearanceRestart"];
            openDiagnosticsButton.Text = strings["DiagnosticsButton"];
            openWindowMenuItem.Text = strings["Show"];
            exitApplicationMenuItem.Text = strings["Exit"];
            UpdateGeneralLimitLabel();
        }
        finally
        {
            preferencesDialog.ResumeLayout(performLayout: true);
            ResumeLayout(performLayout: true);
            rendering = false;
        }
    }

    private void OnInterfaceLanguageChanged(object? sender, EventArgs e)
    {
        if (rendering || interfaceLanguageComboBox.SelectedIndex < 0)
        {
            return;
        }

        string? selected = interfaceLanguageComboBox.SelectedIndex switch { 1 => "en", 2 => "es", _ => null };
        if (SavePreferences(preferences with { InterfaceLanguage = selected }))
        {
            strings = new UiText(selected);
            ApplyLanguage();
            RefreshVolume();
        }

        RenderState();
        FitMainWindow();
    }

    private void OnAppearanceChanged(object? sender, EventArgs e)
    {
        if (rendering || appearanceComboBox.SelectedIndex < 0)
        {
            return;
        }

        string? selected = appearanceComboBox.SelectedIndex switch { 1 => "light", 2 => "dark", _ => null };
        SavePreferences(preferences with { Appearance = selected });
        RenderState();
    }

    private void HideWindow(bool showNotification)
    {
        trayNotifyIcon.Visible = restoreHotkey is null;
        Hide();
        UpdatePollingInterval();
        if (trayNotifyIcon.Visible && showNotification && !quietForSession && !preferences.HideNotifications)
        {
            trayNotifyIcon.BalloonTipText = $"{trayVolumeStatusLabel.Text}\n{trayAudioOutputLabel.Text}";
            trayNotifyIcon.ShowBalloonTip(1000);
        }
    }

    private void ShowWindow()
    {
        WindowState = FormWindowState.Normal;
        FitMainWindow();
        Show();
        Activate();
        trayNotifyIcon.Visible = false;
        RefreshVolume();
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
        string.Equals(lockPasswordTextBox.Text, confirmLockPasswordTextBox.Text, StringComparison.Ordinal);

    private void UpdateVolumeLockButton()
    {
        toggleVolumeLockButton.Enabled = PasswordsAgree() &&
            (!locked || preferences.Password is null || lockPasswordTextBox.TextLength > 0);
    }

    private void ShowPasswordError(string message)
    {
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        lockPasswordTextBox.SelectAll();
        lockPasswordTextBox.Focus();
    }

    private void UpdateGeneralLimitLabel() => generalLimitValueLabel.Text = strings.Percent(generalLimitTrackBar.Value / 100d);

    private void OnToggleVolumeLockClick(object? sender, EventArgs e) => ToggleLock();
    private void OnExitApplicationClick(object? sender, EventArgs e) => ExitIfUnlocked();
    private void OnTrayIconDoubleClick(object? sender, MouseEventArgs e) => ShowWindow();
    private void OnLockPasswordTextChanged(object? sender, EventArgs e) => UpdateVolumeLockButton();

    private void OnShowPasswordChanged(object? sender, EventArgs e)
    {
        lockPasswordTextBox.UseSystemPasswordChar = !showPasswordCheckBox.Checked;
        confirmLockPasswordTextBox.UseSystemPasswordChar = !showPasswordCheckBox.Checked;
    }

    private void OnStartAtSignInChanged(object? sender, EventArgs e)
    {
        if (rendering)
        {
            return;
        }

        try
        {
            StartupRegistration.SetEnabled(startAtSignInCheckBox.Checked);
        }
        catch (Exception exception) when (IsRegistryError(exception))
        {
            MessageBox.Show(this, strings["StartupError"], Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        RefreshStartupRegistration();
    }

    private void RefreshStartupRegistration()
    {
        bool available = true;
        bool enabled = false;
        try
        {
            enabled = StartupRegistration.IsEnabled();
        }
        catch (Exception exception) when (IsRegistryError(exception))
        {
            available = false;
        }

        if (startAutomatically != enabled || startupSettingAvailable != available || startAtSignInCheckBox.Checked != enabled)
        {
            startAutomatically = enabled;
            startupSettingAvailable = available;
            RenderState();
        }
    }

    private void OnStartInBackgroundChanged(object? sender, EventArgs e)
    {
        if (!rendering && !SavePreferences(preferences with { StartMinimized = startInBackgroundCheckBox.Checked }))
        {
            RenderState();
        }
    }

    private void OnHideTrayNotificationsChanged(object? sender, EventArgs e)
    {
        if (!rendering && !SavePreferences(preferences with { HideNotifications = hideTrayNotificationsCheckBox.Checked }))
        {
            RenderState();
        }
    }

    private void OnHideTrayIconChanged(object? sender, EventArgs e)
    {
        if (rendering)
        {
            return;
        }

        bool hideIcon = hideTrayIconCheckBox.Checked;
        if (hideIcon)
        {
            KeyboardShortcut shortcut = preferences.GetRestoreShortcut();
            RestoreHotkey? candidate = RestoreHotkey.TryRegister(shortcut, ShowWindow);
            if (candidate is null)
            {
                RenderState();
                MessageBox.Show(preferencesDialog, strings.Format("ShortcutError", strings.Shortcut(shortcut)),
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

    private void OnChangeShortcutClick(object? sender, EventArgs e)
    {
        using var dialog = new ShortcutDialog(strings, theme, preferences.GetRestoreShortcut(), SaveRestoreShortcut);
        if (dialog.ShowDialog(preferencesDialog) == DialogResult.OK) RenderState();
    }

    private bool SaveRestoreShortcut(KeyboardShortcut shortcut)
    {
        if (restoreHotkey is not null && shortcut == preferences.GetRestoreShortcut()) return true;

        RestoreHotkey? candidate = RestoreHotkey.TryRegister(shortcut, ShowWindow);
        if (candidate is null)
        {
            MessageBox.Show(Form.ActiveForm ?? this, strings.Format("ShortcutConflict", strings.Shortcut(shortcut)),
                strings["ShortcutTitle"], MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        KeyboardShortcut? custom = shortcut == KeyboardShortcut.Default ? null : shortcut;
        if (!SavePreferences(preferences with { RestoreShortcut = custom }))
        {
            candidate.Dispose();
            return false;
        }

        restoreHotkey?.Dispose();
        if (preferences.HideTrayIcon)
        {
            restoreHotkey = candidate;
        }
        else
        {
            candidate.Dispose();
            restoreHotkey = null;
        }

        return true;
    }

    private static bool IsRegistryError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException;

    private static Icon LoadIcon(string name)
    {
        using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream($"QuietOnTheSetUI.Resources.{name}.ico")!;
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }
}
