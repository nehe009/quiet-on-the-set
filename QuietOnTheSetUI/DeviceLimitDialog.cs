namespace QuietOnTheSetUI;

internal sealed class DeviceLimitDialog : Form
{
    private readonly CheckBox useDeviceLimitCheckBox;
    private readonly NumericUpDown deviceLimitInput;

    public DeviceLimitDialog(UiText strings, AppTheme theme, string outputName, int generalMaximum, int? deviceMaximum)
    {
        Name = nameof(DeviceLimitDialog);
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

        var outputNameLabel = new Label { Text = outputName, AutoSize = true, MaximumSize = new Size(380, 0), UseMnemonic = false };
        useDeviceLimitCheckBox = new CheckBox
        {
            Text = strings["SeparateOutputLimit"],
            Checked = deviceMaximum.HasValue,
            AutoSize = true
        };
        deviceLimitInput = new NumericUpDown
        {
            AccessibleName = strings["MaximumPercent"],
            Minimum = 0,
            Maximum = 100,
            Value = deviceMaximum ?? generalMaximum,
            Enabled = useDeviceLimitCheckBox.Checked,
            Width = 70
        };
        useDeviceLimitCheckBox.CheckedChanged += (_, _) => deviceLimitInput.Enabled = useDeviceLimitCheckBox.Checked;
        theme.StyleCheckBox(useDeviceLimitCheckBox);
        theme.StyleInput(deviceLimitInput);

        var valueRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        valueRow.Controls.Add(new Label { Text = strings["MaximumPercent"], AutoSize = true, Anchor = AnchorStyles.Left });
        valueRow.Controls.Add(deviceLimitInput);

        var saveButton = new Button { Text = strings["Save"], DialogResult = DialogResult.OK, AutoSize = true };
        var cancelButton = new Button { Text = strings["Cancel"], DialogResult = DialogResult.Cancel, AutoSize = true };
        theme.StyleButton(saveButton);
        theme.StyleButton(cancelButton);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        actions.Controls.AddRange([saveButton, cancelButton]);

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 1 };
        layout.Controls.Add(outputNameLabel);
        layout.Controls.Add(useDeviceLimitCheckBox);
        layout.Controls.Add(valueRow);
        layout.Controls.Add(actions);
        Controls.Add(layout);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    public int? DeviceMaximum => useDeviceLimitCheckBox.Checked ? decimal.ToInt32(deviceLimitInput.Value) : null;
}
