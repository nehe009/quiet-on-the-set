namespace QuietOnTheSetUI;

internal sealed class DeviceLimitDialog : Form
{
    private readonly CheckBox useDeviceLimit;
    private readonly NumericUpDown maximum;

    public DeviceLimitDialog(string outputName, int generalMaximum, int? deviceMaximum)
    {
        Text = "Output Limit";
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        var output = new Label { Text = outputName, AutoSize = true, MaximumSize = new Size(360, 0) };
        useDeviceLimit = new CheckBox
        {
            Text = "Use a separate limit for this output",
            Checked = deviceMaximum.HasValue,
            AutoSize = true
        };
        maximum = new NumericUpDown
        {
            AccessibleName = "Maximum volume percentage",
            Minimum = 0,
            Maximum = 100,
            Value = deviceMaximum ?? generalMaximum,
            Enabled = useDeviceLimit.Checked,
            Width = 70
        };
        useDeviceLimit.CheckedChanged += (_, _) => maximum.Enabled = useDeviceLimit.Checked;

        var valueRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        valueRow.Controls.Add(new Label { Text = "Maximum volume (%)", AutoSize = true, Anchor = AnchorStyles.Left });
        valueRow.Controls.Add(maximum);

        var save = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        actions.Controls.AddRange([save, cancel]);

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 1 };
        layout.Controls.Add(output);
        layout.Controls.Add(useDeviceLimit);
        layout.Controls.Add(valueRow);
        layout.Controls.Add(actions);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public int? DeviceMaximum => useDeviceLimit.Checked ? decimal.ToInt32(maximum.Value) : null;
}
