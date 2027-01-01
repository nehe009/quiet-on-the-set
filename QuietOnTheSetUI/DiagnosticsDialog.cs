using System.ComponentModel;
using System.Diagnostics;

namespace QuietOnTheSetUI;

internal sealed class DiagnosticsDialog : Form
{
    private readonly ComboBox level;

    public DiagnosticsDialog(UiText strings, AppTheme theme, string logsDirectory, DiagnosticLevel currentLevel, bool hasWriteError)
    {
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
        level = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, AccessibleName = strings["DiagnosticsTitle"] };
        level.Items.AddRange([strings["DiagnosticsOff"], strings["DiagnosticsEvents"], strings["DiagnosticsDetailed"]]);
        level.SelectedIndex = Enum.IsDefined(currentLevel) ? (int)currentLevel : 0;
        theme.StyleInput(level);
        layout.Controls.Add(level);
        layout.Controls.Add(new Label
        {
            Text = strings["DiagnosticsDetails"], AutoSize = true, MaximumSize = new Size(400, 0)
        });
        if (hasWriteError && currentLevel != DiagnosticLevel.Off)
        {
            layout.Controls.Add(new Label { Text = strings["DiagnosticsWriteError"], AutoSize = true });
        }

        var folder = new Button { Text = strings["OpenLogsFolder"], AutoSize = true };
        folder.Click += (_, _) =>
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
        var save = new Button { Text = strings["Save"], DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = strings["Cancel"], DialogResult = DialogResult.Cancel, AutoSize = true };
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        foreach (Button button in new[] { folder, save, cancel })
        {
            theme.StyleButton(button);
            actions.Controls.Add(button);
        }

        layout.Controls.Add(actions);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public DiagnosticLevel SelectedLevel => (DiagnosticLevel)level.SelectedIndex;
}
