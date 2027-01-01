using System.ComponentModel;

namespace QuietOnTheSetUI;

public partial class Form1
{
    private readonly IContainer components = new Container();
    private readonly List<Font> layoutFonts = [];
    private readonly Label outputCaption = new();
    private readonly Label outputStatusLabel = new();
    private readonly Label lockStatusLabel = new();
    private readonly Label currentVolumeCaption = new();
    private readonly Label currentVolumeLabel = new();
    private readonly Label effectiveLimitCaption = new();
    private readonly Label effectiveLimitLabel = new();
    private readonly Label limitSourceLabel = new();
    private readonly Label generalLimitCaption = new();
    private readonly Label maxVolumeLabel = new();
    private readonly TrackBar volumeTrackBar = new();
    private readonly Button configureOutputButton = new();
    private readonly Button scheduleButton = new();
    private readonly Button managedServiceButton = new();
    private readonly Label lockSectionLabel = new();
    private readonly Label passwordLabel = new();
    private readonly TextBox passwordTextBox = new();
    private readonly Label confirmPasswordLabel = new();
    private readonly TextBox confirmPasswordTextBox = new();
    private readonly CheckBox showPasswordCheckbox = new();
    private readonly Button lockButton = new();
    private readonly Button exitButton = new();
    private readonly Label settingsSectionLabel = new();
    private readonly CheckBox startupCheckBox = new();
    private readonly CheckBox startMinimizedCheckBox = new();
    private readonly CheckBox hideNotificationsCheckBox = new();
    private readonly CheckBox hideTrayIconCheckBox = new();
    private readonly Label restoreShortcutLabel = new();
    private readonly Label languageLabel = new();
    private readonly ComboBox languagePicker = new();
    private readonly Label appearanceLabel = new();
    private readonly ComboBox appearancePicker = new();
    private readonly Label appearanceNote = new();
    private readonly Button diagnosticsButton = new();
    private readonly Label footerLabel = new();
    private NotifyIcon trayIcon = null!;

    private void InitializeComponent()
    {
        SuspendLayout();
        Text = "Quiet on the Set";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScroll = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(726, 625);
        MinimumSize = new Size(610, 480);
        theme.StyleWindow(this);

        trayIcon = new NotifyIcon(components);
        trayIcon.MouseDoubleClick += NotifyIcon_MouseDoubleClick;

        var root = NewTable(1);
        root.Dock = DockStyle.Top;
        root.Padding = new Padding(22, 18, 22, 14);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var header = NewTable(2);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Margin = new Padding(0, 0, 0, 10);
        var output = NewTable(1);
        SetLabel(outputCaption, 9, FontStyle.Bold);
        SetLabel(outputStatusLabel, 14, FontStyle.Bold);
        outputStatusLabel.AutoSize = false;
        outputStatusLabel.AutoEllipsis = true;
        outputStatusLabel.Dock = DockStyle.Fill;
        outputStatusLabel.MinimumSize = new Size(0, 30);
        output.Controls.Add(outputCaption);
        output.Controls.Add(outputStatusLabel);
        ConfigureStatusBadge();
        header.Controls.Add(output, 0, 0);
        header.Controls.Add(lockStatusLabel, 1, 0);
        root.Controls.Add(header);

        var metrics = NewTable(2);
        SetEqualColumns(metrics);
        var current = MakeMetric(currentVolumeCaption, currentVolumeLabel);
        current.Margin = new Padding(0, 0, 6, 10);
        var effective = MakeMetric(effectiveLimitCaption, effectiveLimitLabel);
        effective.Margin = new Padding(6, 0, 0, 10);
        SetLabel(limitSourceLabel);
        effective.Controls.Add(limitSourceLabel);
        metrics.Controls.Add(current, 0, 0);
        metrics.Controls.Add(effective, 1, 0);
        root.Controls.Add(metrics);

        root.Controls.Add(CreateLimitCard());

        var controls = NewTable(2);
        SetEqualColumns(controls);
        var security = CreateLockCard();
        security.Margin = new Padding(0, 0, 6, 0);
        var settings = CreateSettingsCard();
        settings.Margin = new Padding(6, 0, 0, 0);
        controls.Controls.Add(security, 0, 0);
        controls.Controls.Add(settings, 1, 0);
        root.Controls.Add(controls);

        SetLabel(footerLabel, 8);
        footerLabel.Anchor = AnchorStyles.Right;
        footerLabel.Margin = new Padding(0, 8, 0, 0);
        root.Controls.Add(footerLabel);
        Controls.Add(root);
        ResumeLayout(performLayout: true);
    }

    private TableLayoutPanel CreateLimitCard()
    {
        var card = NewCard();
        var heading = NewTable(2);
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        SetLabel(generalLimitCaption, 11, FontStyle.Bold);
        SetLabel(maxVolumeLabel, 12, FontStyle.Bold);
        heading.Controls.Add(generalLimitCaption, 0, 0);
        heading.Controls.Add(maxVolumeLabel, 1, 0);
        card.Controls.Add(heading);

        volumeTrackBar.Dock = DockStyle.Top;
        volumeTrackBar.AutoSize = false;
        volumeTrackBar.Height = 32;
        volumeTrackBar.Maximum = 100;
        volumeTrackBar.TickStyle = TickStyle.None;
        volumeTrackBar.Margin = new Padding(0, 4, 0, 7);
        card.Controls.Add(volumeTrackBar);

        var actions = NewActions();
        PrepareButton(configureOutputButton);
        configureOutputButton.Click += ConfigureOutputButton_Click;
        PrepareButton(scheduleButton);
        scheduleButton.Click += ScheduleButton_Click;
        PrepareButton(managedServiceButton);
        managedServiceButton.Click += ManagedServiceButton_Click;
        actions.Controls.AddRange([configureOutputButton, scheduleButton, managedServiceButton]);
        card.Controls.Add(actions);
        return card;
    }

    private TableLayoutPanel CreateLockCard()
    {
        var card = NewCard();
        SetLabel(lockSectionLabel, 11, FontStyle.Bold);
        card.Controls.Add(lockSectionLabel);
        SetLabel(passwordLabel);
        SetLabel(confirmPasswordLabel);
        PreparePasswordBox(passwordTextBox);
        PreparePasswordBox(confirmPasswordTextBox);
        showPasswordCheckbox.AutoSize = true;
        showPasswordCheckbox.Margin = new Padding(0, 5, 0, 5);
        theme.StyleCheckBox(showPasswordCheckbox);
        showPasswordCheckbox.CheckedChanged += ShowPasswordCheckbox_CheckedChanged;
        card.Controls.Add(passwordLabel);
        card.Controls.Add(passwordTextBox);
        card.Controls.Add(confirmPasswordLabel);
        card.Controls.Add(confirmPasswordTextBox);
        card.Controls.Add(showPasswordCheckbox);

        var actions = NewActions();
        PrepareButton(lockButton);
        lockButton.Click += LockButton_Click;
        PrepareButton(exitButton);
        exitButton.Click += ExitButton_Click;
        actions.Controls.AddRange([lockButton, exitButton]);
        card.Controls.Add(actions);
        return card;
    }

    private TableLayoutPanel CreateSettingsCard()
    {
        var card = NewCard();
        SetLabel(settingsSectionLabel, 11, FontStyle.Bold);
        card.Controls.Add(settingsSectionLabel);
        AddPreference(card, startupCheckBox, StartupCheckBox_CheckedChanged);
        AddPreference(card, startMinimizedCheckBox, StartMinimizedCheckBox_CheckedChanged);
        AddPreference(card, hideNotificationsCheckBox, HideNotificationsCheckBox_CheckedChanged);
        AddPreference(card, hideTrayIconCheckBox, HideTrayIconCheckBox_CheckedChanged);

        SetLabel(restoreShortcutLabel, 8);
        restoreShortcutLabel.Margin = new Padding(18, 0, 0, 6);
        card.Controls.Add(restoreShortcutLabel);

        SetLabel(languageLabel);
        card.Controls.Add(languageLabel);
        PreparePicker(languagePicker, LanguagePicker_SelectedIndexChanged);
        card.Controls.Add(languagePicker);
        SetLabel(appearanceLabel);
        card.Controls.Add(appearanceLabel);
        PreparePicker(appearancePicker, AppearancePicker_SelectedIndexChanged);
        card.Controls.Add(appearancePicker);
        SetLabel(appearanceNote, 8);
        appearanceNote.ForeColor = theme.SecondaryText;
        appearanceNote.Visible = false;
        card.Controls.Add(appearanceNote);
        PrepareButton(diagnosticsButton);
        diagnosticsButton.Click += DiagnosticsButton_Click;
        card.Controls.Add(diagnosticsButton);
        return card;
    }

    private TableLayoutPanel MakeMetric(Label heading, Label value)
    {
        var card = NewCard();
        card.MinimumSize = new Size(0, 99);
        SetLabel(heading, 9, FontStyle.Bold);
        SetLabel(value, 23, FontStyle.Bold);
        card.Controls.Add(heading);
        card.Controls.Add(value);
        return card;
    }

    private void ConfigureStatusBadge()
    {
        SetLabel(lockStatusLabel, 9, FontStyle.Bold);
        lockStatusLabel.Padding = new Padding(10, 5, 10, 5);
        lockStatusLabel.Anchor = AnchorStyles.Right;
        lockStatusLabel.Margin = new Padding(12, 0, 0, 0);
    }

    private TableLayoutPanel NewCard()
    {
        var card = NewTable(1);
        card.Padding = new Padding(14, 11, 14, 12);
        card.Margin = new Padding(0, 0, 0, 10);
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
        box.TextChanged += PasswordTextChanged;
    }

    private void PreparePicker(ComboBox picker, EventHandler changed)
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
