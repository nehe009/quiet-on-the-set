namespace QuietOnTheSetUI;

internal sealed class ScheduleDialog : Form
{
    private readonly PeriodEditor morning;
    private readonly PeriodEditor afternoon;
    private readonly PeriodEditor night;
    private readonly UiText strings;

    public ScheduleDialog(UiText strings, AppTheme theme, DailySchedule? schedule, bool useTwelveHours)
    {
        this.strings = strings;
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
        var format = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 168, AccessibleName = strings["ClockFormat"] };
        format.Items.AddRange([strings["Clock24"], strings["Clock12"]]);
        clocks.Controls.Add(new Label { Text = strings["ClockFormat"], AutoSize = true, Anchor = AnchorStyles.Left });
        clocks.Controls.Add(format);
        layout.Controls.Add(clocks, 0, 0);
        layout.SetColumnSpan(clocks, 4);
        layout.Controls.Add(new Label { Text = strings["Period"], AutoSize = true }, 0, 1);
        layout.Controls.Add(new Label { Text = strings["StartTime"], AutoSize = true }, 1, 1);
        layout.Controls.Add(new Label { Text = strings["EndTime"], AutoSize = true }, 2, 1);
        layout.Controls.Add(new Label { Text = strings["MaximumPercent"], AutoSize = true }, 3, 1);

        morning = new PeriodEditor(strings, theme, layout, 2, strings["Morning"], schedule?.Morning ?? DailySchedule.Default.Morning!);
        afternoon = new PeriodEditor(strings, theme, layout, 3, strings["Afternoon"], schedule?.Afternoon ?? DailySchedule.Default.Afternoon!);
        night = new PeriodEditor(strings, theme, layout, 4, strings["Night"], schedule?.Night ?? DailySchedule.Default.Night!);
        theme.StyleInput(format);
        format.SelectedIndexChanged += (_, _) =>
        {
            UseTwelveHours = format.SelectedIndex == 1;
            morning.SetClockFormat(UseTwelveHours);
            afternoon.SetClockFormat(UseTwelveHours);
            night.SetClockFormat(UseTwelveHours);
        };
        format.SelectedIndex = useTwelveHours ? 1 : 0;

        var guidance = new Label { Text = strings["ScheduleGuidance"], AutoSize = true, MaximumSize = new Size(390, 0) };
        layout.Controls.Add(guidance, 0, 5);
        layout.SetColumnSpan(guidance, 4);

        var save = new Button { Text = strings["Save"], AutoSize = true };
        save.Click += (_, _) => SaveSchedule();
        var cancel = new Button { Text = strings["Cancel"], DialogResult = DialogResult.Cancel, AutoSize = true };
        theme.StyleButton(save);
        theme.StyleButton(cancel);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        actions.Controls.AddRange([save, cancel]);
        layout.Controls.Add(actions, 0, 6);
        layout.SetColumnSpan(actions, 4);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public DailySchedule? Schedule { get; private set; }
    public bool UseTwelveHours { get; private set; }

    private void SaveSchedule()
    {
        ScheduledPeriod first = morning.Read();
        ScheduledPeriod second = afternoon.Read();
        ScheduledPeriod third = night.Read();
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
        private readonly CheckBox enabled;
        private readonly DateTimePicker start;
        private readonly DateTimePicker end;
        private readonly NumericUpDown maximum;

        public PeriodEditor(UiText strings, AppTheme theme, TableLayoutPanel layout, int row, string name, ScheduledPeriod period)
        {
            enabled = new CheckBox { Text = name, Checked = period.Enabled, AutoSize = true };
            start = CreateTimePicker(strings.Format("PeriodStart", name), period.Start);
            end = CreateTimePicker(strings.Format("PeriodEnd", name), period.End);
            maximum = new NumericUpDown
            {
                AccessibleName = strings.Format("PeriodMaximum", name),
                Minimum = 0,
                Maximum = 100,
                Value = Math.Clamp(period.Maximum, 0, 100),
                Width = 82
            };
            enabled.CheckedChanged += (_, _) => UpdateEnabled();
            theme.StyleCheckBox(enabled);
            theme.StyleInput(start);
            theme.StyleInput(end);
            theme.StyleInput(maximum);
            UpdateEnabled();
            layout.Controls.Add(enabled, 0, row);
            layout.Controls.Add(start, 1, row);
            layout.Controls.Add(end, 2, row);
            layout.Controls.Add(maximum, 3, row);
        }

        public ScheduledPeriod Read() => new(enabled.Checked, new TimeOnly(start.Value.Hour, start.Value.Minute),
            new TimeOnly(end.Value.Hour, end.Value.Minute), decimal.ToInt32(maximum.Value));

        public void SetClockFormat(bool useTwelveHours)
        {
            start.CustomFormat = end.CustomFormat = useTwelveHours ? "hh:mm tt" : "HH:mm";
        }

        private void UpdateEnabled() => start.Enabled = end.Enabled = maximum.Enabled = enabled.Checked;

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
