using System.ComponentModel;

namespace QuietOnTheSetUI;

public partial class MainWindow
{
    private const int MainWindowWidth = 648;
    private const int PreferencesWindowWidth = 364;
    private readonly IContainer components = new Container();
    private readonly List<Font> layoutFonts = [];
    private readonly Label audioOutputCaptionLabel = new() { Name = nameof(audioOutputCaptionLabel) };
    private readonly Label audioOutputNameLabel = new() { Name = nameof(audioOutputNameLabel) };
    private readonly Label volumeControlStatusLabel = new() { Name = nameof(volumeControlStatusLabel) };
    private readonly Label currentVolumeCaptionLabel = new() { Name = nameof(currentVolumeCaptionLabel) };
    private readonly Label currentVolumeValueLabel = new() { Name = nameof(currentVolumeValueLabel) };
    private readonly Label activeLimitCaptionLabel = new() { Name = nameof(activeLimitCaptionLabel) };
    private readonly Label activeLimitValueLabel = new() { Name = nameof(activeLimitValueLabel) };
    private readonly Label activeLimitSourceLabel = new() { Name = nameof(activeLimitSourceLabel) };
    private readonly Label generalLimitCaptionLabel = new() { Name = nameof(generalLimitCaptionLabel) };
    private readonly Label generalLimitValueLabel = new() { Name = nameof(generalLimitValueLabel) };
    private readonly TrackBar generalLimitTrackBar = new() { Name = nameof(generalLimitTrackBar) };
    private readonly Button configureOutputLimitButton = new() { Name = nameof(configureOutputLimitButton) };
    private readonly Button configureScheduleButton = new() { Name = nameof(configureScheduleButton) };
    private readonly Button openManagedServiceButton = new() { Name = nameof(openManagedServiceButton) };
    private readonly Label volumeLockSectionLabel = new() { Name = nameof(volumeLockSectionLabel) };
    private readonly Label lockPasswordLabel = new() { Name = nameof(lockPasswordLabel) };
    private readonly TextBox lockPasswordTextBox = new() { Name = nameof(lockPasswordTextBox) };
    private readonly Label confirmLockPasswordLabel = new() { Name = nameof(confirmLockPasswordLabel) };
    private readonly TextBox confirmLockPasswordTextBox = new() { Name = nameof(confirmLockPasswordTextBox) };
    private readonly CheckBox showPasswordCheckBox = new() { Name = nameof(showPasswordCheckBox) };
    private readonly Button toggleVolumeLockButton = new() { Name = nameof(toggleVolumeLockButton) };
    private readonly Button exitApplicationButton = new() { Name = nameof(exitApplicationButton) };
    private readonly Button openPreferencesButton = new() { Name = nameof(openPreferencesButton) };
    private readonly Button openAboutButton = new() { Name = nameof(openAboutButton) };
    private readonly Button closePreferencesButton = new() { Name = nameof(closePreferencesButton) };
    private TableLayoutPanel mainWindowContent = null!;
    private TableLayoutPanel preferencesContent = null!;
    private Form preferencesDialog = null!;
    private readonly CheckBox startAtSignInCheckBox = new() { Name = nameof(startAtSignInCheckBox) };
    private readonly CheckBox startInBackgroundCheckBox = new() { Name = nameof(startInBackgroundCheckBox) };
    private readonly CheckBox hideTrayNotificationsCheckBox = new() { Name = nameof(hideTrayNotificationsCheckBox) };
    private readonly CheckBox hideTrayIconCheckBox = new() { Name = nameof(hideTrayIconCheckBox) };
    private readonly Label restoreShortcutLabel = new() { Name = nameof(restoreShortcutLabel) };
    private readonly Button changeShortcutButton = new() { Name = nameof(changeShortcutButton) };
    private readonly Label interfaceLanguageLabel = new() { Name = nameof(interfaceLanguageLabel) };
    private readonly ComboBox interfaceLanguageComboBox = new() { Name = nameof(interfaceLanguageComboBox) };
    private readonly Label appearanceLabel = new() { Name = nameof(appearanceLabel) };
    private readonly ComboBox appearanceComboBox = new() { Name = nameof(appearanceComboBox) };
    private readonly Label appearanceRestartNoteLabel = new() { Name = nameof(appearanceRestartNoteLabel) };
    private readonly Button openDiagnosticsButton = new() { Name = nameof(openDiagnosticsButton) };
    private readonly Label applicationVersionLabel = new() { Name = nameof(applicationVersionLabel) };
    private NotifyIcon trayNotifyIcon = null!;
    private ToolTip audioOutputToolTip = null!;

    private void InitializeLayout()
    {
        SuspendLayout();
        Name = nameof(MainWindow);
        Text = "Quiet on the Set";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoSize = false;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(MainWindowWidth, 410);
        theme.StyleWindow(this);

        trayNotifyIcon = new NotifyIcon(components);
        trayNotifyIcon.MouseDoubleClick += OnTrayIconDoubleClick;
        audioOutputToolTip = new ToolTip(components);

        var root = NewTable(1);
        root.Dock = DockStyle.Top;
        mainWindowContent = root;
        root.Padding = new Padding(16, 12, 16, 8);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var header = NewTable(2);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Margin = new Padding(0, 0, 0, 8);
        var output = NewTable(1);
        SetLabel(audioOutputCaptionLabel, 9, FontStyle.Bold);
        SetLabel(audioOutputNameLabel, 14, FontStyle.Bold);
        audioOutputNameLabel.AutoSize = false;
        audioOutputNameLabel.AutoEllipsis = true;
        audioOutputNameLabel.Dock = DockStyle.Fill;
        audioOutputNameLabel.MinimumSize = new Size(0, 25);
        output.Controls.Add(audioOutputCaptionLabel);
        output.Controls.Add(audioOutputNameLabel);
        ConfigureStatusBadge();
        header.Controls.Add(output, 0, 0);
        header.Controls.Add(volumeControlStatusLabel, 1, 0);
        root.Controls.Add(header);

        var metrics = NewTable(2);
        SetEqualColumns(metrics);
        var current = MakeMetric(currentVolumeCaptionLabel, currentVolumeValueLabel);
        current.Margin = new Padding(0, 0, 4, 8);
        var effective = MakeMetric(activeLimitCaptionLabel, activeLimitValueLabel);
        effective.Margin = new Padding(4, 0, 0, 8);
        SetLabel(activeLimitSourceLabel);
        effective.Controls.Add(activeLimitSourceLabel);
        metrics.Controls.Add(current, 0, 0);
        metrics.Controls.Add(effective, 1, 0);
        root.Controls.Add(metrics);

        root.Controls.Add(CreateLimitCard());
        root.Controls.Add(CreateVolumeLockCard());
        root.Controls.Add(CreateFooter());
        preferencesDialog = CreatePreferencesDialog();
        Controls.Add(root);
        Shown += (_, _) => FitMainWindow();
        DpiChanged += (_, _) => BeginInvoke((Action)FitMainWindow);
        ResizeEnd += (_, _) => FitMainWindow();
        ResumeLayout(performLayout: true);
    }

    private TableLayoutPanel CreateFooter()
    {
        var footer = NewTable(2);
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var actions = NewActions();
        PrepareButton(openPreferencesButton);
        openPreferencesButton.Click += OnOpenPreferencesClick;
        PrepareButton(openAboutButton);
        openAboutButton.Click += OnOpenAboutClick;
        actions.Controls.AddRange([openPreferencesButton, openAboutButton]);
        SetLabel(applicationVersionLabel, 8);
        applicationVersionLabel.Anchor = AnchorStyles.Right;
        applicationVersionLabel.Margin = new Padding(8, 0, 0, 4);
        footer.Controls.Add(actions, 0, 0);
        footer.Controls.Add(applicationVersionLabel, 1, 0);
        return footer;
    }

    private TableLayoutPanel CreateLimitCard()
    {
        var card = NewCard();
        var heading = NewTable(2);
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        SetLabel(generalLimitCaptionLabel, 11, FontStyle.Bold);
        SetLabel(generalLimitValueLabel, 12, FontStyle.Bold);
        heading.Controls.Add(generalLimitCaptionLabel, 0, 0);
        heading.Controls.Add(generalLimitValueLabel, 1, 0);
        card.Controls.Add(heading);

        generalLimitTrackBar.Dock = DockStyle.Top;
        generalLimitTrackBar.AutoSize = false;
        generalLimitTrackBar.Height = 32;
        generalLimitTrackBar.Maximum = 100;
        generalLimitTrackBar.TickStyle = TickStyle.None;
        generalLimitTrackBar.Margin = new Padding(0, 0, 0, 3);
        card.Controls.Add(generalLimitTrackBar);

        var actions = NewActions();
        PrepareButton(configureOutputLimitButton);
        configureOutputLimitButton.Click += OnConfigureOutputLimitClick;
        PrepareButton(configureScheduleButton);
        configureScheduleButton.Click += OnConfigureScheduleClick;
        PrepareButton(openManagedServiceButton);
        openManagedServiceButton.Click += OnOpenManagedServiceClick;
        actions.Controls.AddRange([configureOutputLimitButton, configureScheduleButton, openManagedServiceButton]);
        card.Controls.Add(actions);
        return card;
    }

    private TableLayoutPanel CreateVolumeLockCard()
    {
        var card = NewCard();
        SetLabel(volumeLockSectionLabel, 11, FontStyle.Bold);
        card.Controls.Add(volumeLockSectionLabel);
        var fields = NewTable(2);
        SetEqualColumns(fields);
        var passwordField = NewTable(1);
        passwordField.Margin = new Padding(0, 0, 6, 0);
        var confirmField = NewTable(1);
        confirmField.Margin = new Padding(6, 0, 0, 0);
        SetLabel(lockPasswordLabel);
        SetLabel(confirmLockPasswordLabel);
        PreparePasswordBox(lockPasswordTextBox);
        PreparePasswordBox(confirmLockPasswordTextBox);
        passwordField.Controls.Add(lockPasswordLabel);
        passwordField.Controls.Add(lockPasswordTextBox);
        confirmField.Controls.Add(confirmLockPasswordLabel);
        confirmField.Controls.Add(confirmLockPasswordTextBox);
        fields.Controls.Add(passwordField, 0, 0);
        fields.Controls.Add(confirmField, 1, 0);
        card.Controls.Add(fields);

        var actions = NewActions();
        showPasswordCheckBox.AutoSize = true;
        showPasswordCheckBox.Margin = new Padding(8, 8, 0, 4);
        theme.StyleCheckBox(showPasswordCheckBox);
        showPasswordCheckBox.CheckedChanged += OnShowPasswordChanged;
        PrepareButton(toggleVolumeLockButton);
        toggleVolumeLockButton.Click += OnToggleVolumeLockClick;
        PrepareButton(exitApplicationButton);
        exitApplicationButton.Click += OnExitApplicationClick;
        actions.Controls.AddRange([toggleVolumeLockButton, exitApplicationButton, showPasswordCheckBox]);
        card.Controls.Add(actions);
        return card;
    }

    private Form CreatePreferencesDialog()
    {
        var dialog = new Form
        {
            Name = "PreferencesDialog",
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96, 96),
            AutoSize = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(PreferencesWindowWidth, 354)
        };
        theme.StyleWindow(dialog, dialog: true);
        var card = NewCard();
        card.Dock = DockStyle.Top;
        card.Margin = Padding.Empty;
        preferencesContent = card;
        AddPreference(card, startAtSignInCheckBox, OnStartAtSignInChanged);
        AddPreference(card, startInBackgroundCheckBox, OnStartInBackgroundChanged);
        AddPreference(card, hideTrayNotificationsCheckBox, OnHideTrayNotificationsChanged);
        AddPreference(card, hideTrayIconCheckBox, OnHideTrayIconChanged);

        SetLabel(restoreShortcutLabel, 8);
        restoreShortcutLabel.Margin = new Padding(18, 0, 0, 6);
        restoreShortcutLabel.MaximumSize = new Size(300, 0);
        card.Controls.Add(restoreShortcutLabel);
        PrepareButton(changeShortcutButton);
        changeShortcutButton.Click += OnChangeShortcutClick;
        card.Controls.Add(changeShortcutButton);

        SetLabel(interfaceLanguageLabel);
        card.Controls.Add(interfaceLanguageLabel);
        PreparePreferenceComboBox(interfaceLanguageComboBox, OnInterfaceLanguageChanged);
        card.Controls.Add(interfaceLanguageComboBox);
        SetLabel(appearanceLabel);
        card.Controls.Add(appearanceLabel);
        PreparePreferenceComboBox(appearanceComboBox, OnAppearanceChanged);
        card.Controls.Add(appearanceComboBox);
        SetLabel(appearanceRestartNoteLabel, 8);
        appearanceRestartNoteLabel.ForeColor = theme.SecondaryText;
        appearanceRestartNoteLabel.MaximumSize = new Size(300, 0);
        appearanceRestartNoteLabel.Visible = false;
        card.Controls.Add(appearanceRestartNoteLabel);
        var actions = NewActions();
        PrepareButton(openDiagnosticsButton);
        openDiagnosticsButton.Click += OnOpenDiagnosticsClick;
        PrepareButton(closePreferencesButton);
        closePreferencesButton.DialogResult = DialogResult.Cancel;
        actions.Controls.AddRange([openDiagnosticsButton, closePreferencesButton]);
        card.Controls.Add(actions);
        dialog.Controls.Add(card);
        dialog.CancelButton = closePreferencesButton;
        dialog.Activated += (_, _) => FitPreferencesWindow();
        dialog.DpiChanged += (_, _) => dialog.BeginInvoke((Action)FitPreferencesWindow);
        dialog.Activated += (_, _) => RefreshStartupRegistration();
        return dialog;
    }

    private void FitMainWindow() => FitWindowToContent(this, mainWindowContent, MainWindowWidth);

    private void FitPreferencesWindow() => FitWindowToContent(preferencesDialog, preferencesContent, PreferencesWindowWidth);

    private static void FitWindowToContent(Form window, TableLayoutPanel content, int preferredWidth)
    {
        if (window.IsDisposed || !window.IsHandleCreated || window.WindowState != FormWindowState.Normal) return;

        Rectangle workingArea = Screen.FromControl(window).WorkingArea;
        Size frame = window.Size - window.ClientSize;
        int screenInset = window.LogicalToDeviceUnits(8);
        int availableWidth = Math.Max(1, workingArea.Width - frame.Width - 2 * screenInset);
        int availableHeight = Math.Max(1, workingArea.Height - frame.Height - 2 * screenInset);
        int width = Math.Min(window.LogicalToDeviceUnits(preferredWidth), availableWidth);

        // Measure the contents at the window's actual width. The form owns the width, so a docked
        // table cannot make Windows shrink the form to its minimum caption size.
        int contentHeight = content.GetPreferredSize(new Size(width, 0)).Height;
        bool needsScroll = contentHeight > availableHeight;
        Size clientSize = new(width, Math.Clamp(contentHeight, 1, availableHeight));
        Size minimumSize = new(width + frame.Width, 0);
        if (window.ClientSize != clientSize || window.MinimumSize != minimumSize || window.AutoScroll != needsScroll)
        {
            window.SuspendLayout();
            window.MinimumSize = minimumSize;
            window.AutoScroll = needsScroll;
            window.ClientSize = clientSize;
            window.ResumeLayout(performLayout: true);
        }

        // Wrapped action rows can grow when laid out with their final column widths.
        if (!needsScroll && content.Height > window.ClientSize.Height)
        {
            window.AutoScroll = content.Height > availableHeight;
            window.ClientSize = new Size(width, Math.Min(content.Height, availableHeight));
        }

        if (window.Visible)
        {
            int left = Math.Clamp(window.Left, workingArea.Left, Math.Max(workingArea.Left, workingArea.Right - window.Width));
            int top = Math.Clamp(window.Top, workingArea.Top, Math.Max(workingArea.Top, workingArea.Bottom - window.Height));
            if (window.Location != new Point(left, top)) window.Location = new Point(left, top);
        }
    }

    private TableLayoutPanel MakeMetric(Label heading, Label value)
    {
        var card = NewCard();
        card.MinimumSize = new Size(0, 76);
        SetLabel(heading, 9, FontStyle.Bold);
        SetLabel(value, 23, FontStyle.Bold);
        card.Controls.Add(heading);
        card.Controls.Add(value);
        return card;
    }

    private void ConfigureStatusBadge()
    {
        SetLabel(volumeControlStatusLabel, 9, FontStyle.Bold);
        volumeControlStatusLabel.Padding = new Padding(10, 5, 10, 5);
        volumeControlStatusLabel.Anchor = AnchorStyles.Right;
        volumeControlStatusLabel.Margin = new Padding(12, 0, 0, 0);
    }

    private TableLayoutPanel NewCard()
    {
        var card = NewTable(1);
        card.Padding = new Padding(12, 8, 12, 8);
        card.Margin = new Padding(0, 0, 0, 8);
        card.BackColor = theme.Surface;
        card.ForeColor = theme.Text;
        return card;
    }

    private static TableLayoutPanel NewTable(int columns) => new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Fill,
        ColumnCount = columns,
        Margin = Padding.Empty
    };

    private static void SetEqualColumns(TableLayoutPanel layout)
    {
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
    }

    private static FlowLayoutPanel NewActions() => new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Top,
        Margin = Padding.Empty
    };

    private void SetLabel(Label label, float size = 9, FontStyle style = FontStyle.Regular)
    {
        var font = new Font(Font.FontFamily, size, style);
        layoutFonts.Add(font);
        label.Font = font;
        label.AutoSize = true;
        label.UseMnemonic = false;
        label.Margin = new Padding(0, 0, 0, 3);
    }

    private void PrepareButton(Button button)
    {
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(90, 32);
        button.Padding = new Padding(9, 0, 9, 0);
        button.Margin = new Padding(0, 0, 8, 4);
        theme.StyleButton(button);
    }

    private void PreparePasswordBox(TextBox box)
    {
        box.Dock = DockStyle.Top;
        box.Margin = new Padding(0, 0, 0, 6);
        box.UseSystemPasswordChar = true;
        theme.StyleInput(box);
        box.TextChanged += OnLockPasswordTextChanged;
    }

    private void PreparePreferenceComboBox(ComboBox picker, EventHandler changed)
    {
        picker.Dock = DockStyle.Top;
        picker.DropDownStyle = ComboBoxStyle.DropDownList;
        picker.Margin = new Padding(0, 0, 0, 4);
        theme.StyleInput(picker);
        picker.SelectedIndexChanged += changed;
    }

    private void AddPreference(TableLayoutPanel card, CheckBox checkBox, EventHandler changed)
    {
        checkBox.AutoSize = true;
        checkBox.Margin = new Padding(0, 1, 0, 3);
        theme.StyleCheckBox(checkBox);
        checkBox.CheckedChanged += changed;
        card.Controls.Add(checkBox);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            restoreHotkey?.Dispose();
            preferencesDialog?.Dispose();
            components.Dispose();
            diagnostics?.Dispose();
        }

        base.Dispose(disposing);
        if (disposing)
        {
            unlockedIcon?.Dispose();
            lockedIcon?.Dispose();
            foreach (Font font in layoutFonts)
            {
                font.Dispose();
            }
        }
    }
}
