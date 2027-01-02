namespace QuietOnTheSetUI;

internal sealed class ScheduleDialog : Form
{
    private readonly PeriodEditor morningPeriodEditor;
    private readonly PeriodEditor afternoonPeriodEditor;
    private readonly PeriodEditor nightPeriodEditor;
    private readonly UiText strings;

    public ScheduleDialog(UiText strings, AppTheme theme, DailySchedule? schedule, bool useTwelveHours)
    {
        this.strings = strings;
        Name = nameof(ScheduleDialog);
        Text = strings["ScheduleTitle"];
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        theme.StyleWindow(this, dialog: true);

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 4 };
        var clocks = new FlowLayoutPanel { AutoSize = true };
        var clockFormatComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 168, AccessibleName = strings["ClockFormat"] };
        clockFormatComboBox.Items.AddRange([strings["Clock24"], strings["Clock12"]]);
        clocks.Controls.Add(new Label { Text = strings["ClockFormat"], AutoSize = true, Anchor = AnchorStyles.Left });
        clocks.Controls.Add(clockFormatComboBox);
        layout.Controls.Add(clocks, 0, 0);
        layout.SetColumnSpan(clocks, 4);
        layout.Controls.Add(new Label { Text = strings["Period"], AutoSize = true }, 0, 1);
        layout.Controls.Add(new Label { Text = strings["StartTime"], AutoSize = true }, 1, 1);
        layout.Controls.Add(new Label { Text = strings["EndTime"], AutoSize = true }, 2, 1);
        layout.Controls.Add(new Label { Text = strings["MaximumPercent"], AutoSize = true }, 3, 1);

        morningPeriodEditor = new PeriodEditor(strings, theme, layout, 2, strings["Morning"], schedule?.Morning ?? DailySchedule.Default.Morning!);
        afternoonPeriodEditor = new PeriodEditor(strings, theme, layout, 3, strings["Afternoon"], schedule?.Afternoon ?? DailySchedule.Default.Afternoon!);
        nightPeriodEditor = new PeriodEditor(strings, theme, layout, 4, strings["Night"], schedule?.Night ?? DailySchedule.Default.Night!);
        theme.StyleInput(clockFormatComboBox);
        clockFormatComboBox.SelectedIndexChanged += (_, _) =>
        {
            UseTwelveHours = clockFormatComboBox.SelectedIndex == 1;
            morningPeriodEditor.SetClockFormat(UseTwelveHours);
            afternoonPeriodEditor.SetClockFormat(UseTwelveHours);
            nightPeriodEditor.SetClockFormat(UseTwelveHours);
        };
        clockFormatComboBox.SelectedIndex = useTwelveHours ? 1 : 0;

        var scheduleGuidanceLabel = new Label { Text = strings["ScheduleGuidance"], AutoSize = true, MaximumSize = new Size(390, 0) };
        layout.Controls.Add(scheduleGuidanceLabel, 0, 5);
        layout.SetColumnSpan(scheduleGuidanceLabel, 4);

        var saveButton = new Button { Text = strings["Save"], AutoSize = true };
        saveButton.Click += (_, _) => SaveSchedule();
        var cancelButton = new Button { Text = strings["Cancel"], DialogResult = DialogResult.Cancel, AutoSize = true };
        theme.StyleButton(saveButton);
        theme.StyleButton(cancelButton);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        actions.Controls.AddRange([saveButton, cancelButton]);
        layout.Controls.Add(actions, 0, 6);
        layout.SetColumnSpan(actions, 4);
        Controls.Add(layout);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    public DailySchedule? Schedule { get; private set; }
    public bool UseTwelveHours { get; private set; }

    private void SaveSchedule()
    {
        ScheduledPeriod first = morningPeriodEditor.Read();
        ScheduledPeriod second = afternoonPeriodEditor.Read();
        ScheduledPeriod third = nightPeriodEditor.Read();
        ScheduledPeriod[] periods = [first, second, third];
        if (periods.Any(period => period.Enabled && period.Start == period.End))
        {
            MessageBox.Show(this, strings["ScheduleSameTime"], Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (first.Overlaps(second) || first.Overlaps(third) || second.Overlaps(third))
        {
            MessageBox.Show(this, strings["ScheduleOverlap"], Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Schedule = new DailySchedule(first, second, third);
        DialogResult = DialogResult.OK;
    }

    private sealed class PeriodEditor
    {
        private readonly CheckBox periodEnabledCheckBox;
        private readonly DateTimePicker startTimePicker;
        private readonly DateTimePicker endTimePicker;
        private readonly NumericUpDown periodLimitInput;

        public PeriodEditor(UiText strings, AppTheme theme, TableLayoutPanel layout, int row, string name, ScheduledPeriod period)
        {
            periodEnabledCheckBox = new CheckBox { Text = name, Checked = period.Enabled, AutoSize = true };
            startTimePicker = CreateTimePicker(strings.Format("PeriodStart", name), period.Start);
            endTimePicker = CreateTimePicker(strings.Format("PeriodEnd", name), period.End);
            periodLimitInput = new NumericUpDown
            {
                AccessibleName = strings.Format("PeriodMaximum", name),
                Minimum = 0,
                Maximum = 100,
                Value = Math.Clamp(period.Maximum, 0, 100),
                Width = 82
            };
            periodEnabledCheckBox.CheckedChanged += (_, _) => UpdateEnabled();
            theme.StyleCheckBox(periodEnabledCheckBox);
            theme.StyleInput(startTimePicker);
            theme.StyleInput(endTimePicker);
            theme.StyleInput(periodLimitInput);
            UpdateEnabled();
            layout.Controls.Add(periodEnabledCheckBox, 0, row);
            layout.Controls.Add(startTimePicker, 1, row);
            layout.Controls.Add(endTimePicker, 2, row);
            layout.Controls.Add(periodLimitInput, 3, row);
        }

        public ScheduledPeriod Read() => new(periodEnabledCheckBox.Checked, new TimeOnly(startTimePicker.Value.Hour, startTimePicker.Value.Minute),
            new TimeOnly(endTimePicker.Value.Hour, endTimePicker.Value.Minute), decimal.ToInt32(periodLimitInput.Value));

        public void SetClockFormat(bool useTwelveHours)
        {
            startTimePicker.CustomFormat = endTimePicker.CustomFormat = useTwelveHours ? "hh:mm tt" : "HH:mm";
        }

        private void UpdateEnabled() => startTimePicker.Enabled = endTimePicker.Enabled = periodLimitInput.Enabled = periodEnabledCheckBox.Checked;

        private static DateTimePicker CreateTimePicker(string name, TimeOnly time) => new()
        {
            AccessibleName = name,
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today.Add(time.ToTimeSpan()),
            Width = 125
        };
    }
}
