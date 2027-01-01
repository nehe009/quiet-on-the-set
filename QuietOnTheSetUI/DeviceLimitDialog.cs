namespace QuietOnTheSetUI;

internal sealed class DeviceLimitDialog : Form
{
    private readonly CheckBox useDeviceLimit;
    private readonly NumericUpDown maximum;

    public DeviceLimitDialog(UiText strings, AppTheme theme, string outputName, int generalMaximum, int? deviceMaximum)
    {
        Text = strings["OutputDialogTitle"];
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

        var output = new Label { Text = outputName, AutoSize = true, MaximumSize = new Size(380, 0), UseMnemonic = false };
        useDeviceLimit = new CheckBox
        {
            Text = strings["SeparateOutputLimit"],
            Checked = deviceMaximum.HasValue,
            AutoSize = true
        };
        maximum = new NumericUpDown
        {
            AccessibleName = strings["MaximumPercent"],
            Minimum = 0,
            Maximum = 100,
            Value = deviceMaximum ?? generalMaximum,
            Enabled = useDeviceLimit.Checked,
            Width = 70
        };
        useDeviceLimit.CheckedChanged += (_, _) => maximum.Enabled = useDeviceLimit.Checked;
        theme.StyleCheckBox(useDeviceLimit);
        theme.StyleInput(maximum);

        var valueRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        valueRow.Controls.Add(new Label { Text = strings["MaximumPercent"], AutoSize = true, Anchor = AnchorStyles.Left });
        valueRow.Controls.Add(maximum);

        var save = new Button { Text = strings["Save"], DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = strings["Cancel"], DialogResult = DialogResult.Cancel, AutoSize = true };
        theme.StyleButton(save);
        theme.StyleButton(cancel);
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
