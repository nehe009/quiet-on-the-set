namespace QuietOnTheSetUI;

internal sealed class ScheduleDialog : Form
{
    private readonly PeriodEditor morning;
    private readonly PeriodEditor afternoon;
    private readonly PeriodEditor night;

    public ScheduleDialog(DailySchedule? schedule)
    {
        Text = "Volume Schedule";
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 4 };
        layout.Controls.Add(new Label { Text = "Period", AutoSize = true }, 0, 0);
        layout.Controls.Add(new Label { Text = "Start (24h)", AutoSize = true }, 1, 0);
        layout.Controls.Add(new Label { Text = "End (24h)", AutoSize = true }, 2, 0);
        layout.Controls.Add(new Label { Text = "Maximum (%)", AutoSize = true }, 3, 0);

        morning = new PeriodEditor(layout, 1, "Morning", schedule?.Morning ?? DailySchedule.Default.Morning!);
        afternoon = new PeriodEditor(layout, 2, "Afternoon", schedule?.Afternoon ?? DailySchedule.Default.Afternoon!);
        night = new PeriodEditor(layout, 3, "Night", schedule?.Night ?? DailySchedule.Default.Night!);

        var guidance = new Label { Text = "An end time before the start continues into the next day.", AutoSize = true };
        layout.Controls.Add(guidance, 0, 4);
        layout.SetColumnSpan(guidance, 4);

        var save = new Button { Text = "Save", AutoSize = true };
        save.Click += (_, _) => SaveSchedule();
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        actions.Controls.AddRange([save, cancel]);
        layout.Controls.Add(actions, 0, 5);
        layout.SetColumnSpan(actions, 4);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public DailySchedule? Schedule { get; private set; }

    private void SaveSchedule()
    {
        ScheduledPeriod first = morning.Read();
        ScheduledPeriod second = afternoon.Read();
        ScheduledPeriod third = night.Read();
        ScheduledPeriod[] periods = [first, second, third];
        if (periods.Any(period => period.Enabled && period.Start == period.End))
        {
            MessageBox.Show(this, "Choose different start and end times for each enabled period.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (first.Overlaps(second) || first.Overlaps(third) || second.Overlaps(third))
        {
            MessageBox.Show(this, "Choose times that do not overlap between enabled periods.", Text,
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

        public PeriodEditor(TableLayoutPanel layout, int row, string name, ScheduledPeriod period)
        {
            enabled = new CheckBox { Text = name, Checked = period.Enabled, AutoSize = true };
            start = CreateTimePicker($"{name} start", period.Start);
            end = CreateTimePicker($"{name} end", period.End);
            maximum = new NumericUpDown
            {
                AccessibleName = $"{name} maximum volume percentage",
                Minimum = 0,
                Maximum = 100,
                Value = Math.Clamp(period.Maximum, 0, 100),
                Width = 82
            };
            enabled.CheckedChanged += (_, _) => UpdateEnabled();
            UpdateEnabled();
            layout.Controls.Add(enabled, 0, row);
            layout.Controls.Add(start, 1, row);
            layout.Controls.Add(end, 2, row);
            layout.Controls.Add(maximum, 3, row);
        }

        public ScheduledPeriod Read() => new(enabled.Checked, new TimeOnly(start.Value.Hour, start.Value.Minute),
            new TimeOnly(end.Value.Hour, end.Value.Minute), decimal.ToInt32(maximum.Value));

        private void UpdateEnabled() => start.Enabled = end.Enabled = maximum.Enabled = enabled.Checked;

        private static DateTimePicker CreateTimePicker(string name, TimeOnly time) => new()
        {
            AccessibleName = name,
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today.Add(time.ToTimeSpan()),
            Width = 82
        };
    }
}
