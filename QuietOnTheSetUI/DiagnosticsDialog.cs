using System.ComponentModel;
using System.Diagnostics;

namespace QuietOnTheSetUI;

internal sealed class DiagnosticsDialog : Form
{
    private readonly ComboBox diagnosticLevelComboBox;

    public DiagnosticsDialog(UiText strings, AppTheme theme, string logsDirectory, DiagnosticLevel currentLevel, bool hasWriteError)
    {
        Name = nameof(DiagnosticsDialog);
        Text = strings["DiagnosticsTitle"];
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

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 1 };
        diagnosticLevelComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, AccessibleName = strings["DiagnosticsTitle"] };
        diagnosticLevelComboBox.Items.AddRange([strings["DiagnosticsOff"], strings["DiagnosticsEvents"], strings["DiagnosticsDetailed"]]);
        diagnosticLevelComboBox.SelectedIndex = Enum.IsDefined(currentLevel) ? (int)currentLevel : 0;
        theme.StyleInput(diagnosticLevelComboBox);
        layout.Controls.Add(diagnosticLevelComboBox);
        layout.Controls.Add(new Label
        {
            Text = strings["DiagnosticsDetails"], AutoSize = true, MaximumSize = new Size(400, 0)
        });
        if (hasWriteError && currentLevel != DiagnosticLevel.Off)
        {
            layout.Controls.Add(new Label { Text = strings["DiagnosticsWriteError"], AutoSize = true });
        }

        var openLogsFolderButton = new Button { Text = strings["OpenLogsFolder"], AutoSize = true };
        openLogsFolderButton.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(logsDirectory);
                using var explorer = Process.Start(new ProcessStartInfo(logsDirectory) { UseShellExecute = true });
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
            {
                MessageBox.Show(this, strings["DiagnosticsFolderError"], Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        var saveButton = new Button { Text = strings["Save"], DialogResult = DialogResult.OK, AutoSize = true };
        var cancelButton = new Button { Text = strings["Cancel"], DialogResult = DialogResult.Cancel, AutoSize = true };
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        foreach (Button button in new[] { openLogsFolderButton, saveButton, cancelButton })
        {
            theme.StyleButton(button);
            actions.Controls.Add(button);
        }

        layout.Controls.Add(actions);
        Controls.Add(layout);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    public DiagnosticLevel SelectedLevel => (DiagnosticLevel)diagnosticLevelComboBox.SelectedIndex;
}
