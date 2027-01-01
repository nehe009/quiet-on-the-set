using System.ComponentModel;
using System.ServiceProcess;

namespace QuietOnTheSetUI;

internal sealed class ManagedServiceDialog : Form
{
    private readonly UiText strings;
    private readonly ManagedAudioPolicy snapshot;
    private readonly DiagnosticLog diagnostics;
    private readonly Label status = new() { AutoSize = true };
    private readonly Label applied = new() { AutoSize = true };
    private readonly Button installation = new() { AutoSize = true };
    private readonly Button operation = new() { AutoSize = true };
    private readonly Button apply = new() { AutoSize = true };
    private readonly System.Windows.Forms.Timer statusTimer = new() { Interval = 1000 };
    private ServiceControllerStatus? serviceState;
    private bool busy;

    public ManagedServiceDialog(UiText strings, AppTheme theme, ManagedAudioPolicy snapshot, bool useTwelveHours,
        DiagnosticLog diagnostics)
    {
        this.strings = strings;
        this.snapshot = snapshot;
        this.diagnostics = diagnostics;
        Text = strings["ManagedService"];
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

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(16) };
        layout.Controls.Add(status);
        layout.Controls.Add(applied);
        var preview = new Label { AutoSize = true, MaximumSize = new Size(480, 0), UseMnemonic = false };
        preview.Text = strings.Format("ManagedSnapshot", strings.Percent(snapshot.MaximumPercent / 100d), snapshot.DeviceMaximums?.Count ?? 0);
        if (snapshot.Schedule is { } schedule)
        {
            foreach (var (name, period) in new[] { ("Morning", schedule.Morning), ("Afternoon", schedule.Afternoon), ("Night", schedule.Night) })
            {
                if (period is { Enabled: true })
                {
                    preview.Text += "\n" + strings.Format("ManagedPeriod", strings[name], strings.Clock(period.Start, useTwelveHours),
                        strings.Clock(period.End, useTwelveHours), strings.Percent(period.Maximum / 100d));
                }
            }
        }

        layout.Controls.Add(preview);
        string diagnosticLevel = strings[snapshot.Diagnostics switch
        {
            DiagnosticLevel.Events => "DiagnosticsEvents",
            DiagnosticLevel.Detailed => "DiagnosticsDetailed",
            _ => "DiagnosticsOff"
        }];
        layout.Controls.Add(new Label { Text = strings.Format("ServiceDiagnosticsLevel", diagnosticLevel), AutoSize = true });
        var copyLog = new Button { Text = strings["CopyServiceLogPath"], AutoSize = true };
        copyLog.Click += (_, _) =>
        {
            string path = ManagedPolicyStore.ServiceLogPath;
            try
            {
                Clipboard.SetText(path);
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                MessageBox.Show(this, path, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        };
        theme.StyleButton(copyLog);
        layout.Controls.Add(copyLog);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(500, 0) };
        installation.Click += async (_, _) =>
        {
            bool install = serviceState is null;
            string question = strings[install ? "ConfirmServiceInstall" : "ConfirmServiceRemove"];
            if (MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                await RunAsync(install ? ManagedAction.Install : ManagedAction.Uninstall, install ? snapshot : null);
            }
        };
        operation.Click += async (_, _) => await RunAsync(serviceState switch
        {
            ServiceControllerStatus.Running => ManagedAction.Pause,
            ServiceControllerStatus.Paused => ManagedAction.Resume,
            _ => ManagedAction.Start
        });
        apply.Text = strings["ApplyServicePolicy"];
        apply.Click += async (_, _) => await RunAsync(ManagedAction.Apply, snapshot);
        var close = new Button { Text = strings["Close"], DialogResult = DialogResult.Cancel, AutoSize = true };
        foreach (Button button in new[] { installation, operation, apply, close })
        {
            theme.StyleButton(button);
            actions.Controls.Add(button);
        }

        layout.Controls.Add(actions);
        Controls.Add(layout);
        CancelButton = close;
        FormClosing += (_, e) => e.Cancel = busy && e.CloseReason == CloseReason.UserClosing;
        RefreshState();
        statusTimer.Tick += (_, _) => RefreshState();
        statusTimer.Start();
    }

    public static string StatusKey(ServiceControllerStatus? state) => state switch
    {
        null => "ServiceNotInstalled",
        ServiceControllerStatus.Running => "ServiceRunning",
        ServiceControllerStatus.Paused => "ServicePaused",
        ServiceControllerStatus.Stopped => "ServiceStopped",
        _ => "ServiceChanging"
    };

    private void RefreshState()
    {
        try
        {
            serviceState = ManagedServiceControl.QueryState();
            int? maximum = serviceState == ServiceControllerStatus.Running ? ManagedServiceControl.QueryAppliedMaximum() : null;
            status.Text = strings[busy ? "ServiceChanging" : StatusKey(serviceState)];
            applied.Text = maximum is int cap ? strings.Format("ServiceApplied", strings.Percent(cap / 100d))
                : serviceState == ServiceControllerStatus.Running ? strings["ServiceNoAppliedLimit"] : string.Empty;
            installation.Text = strings[serviceState is null ? "InstallService" : "RemoveService"];
            installation.Enabled = !busy && (serviceState is null or ServiceControllerStatus.Running or ServiceControllerStatus.Stopped or ServiceControllerStatus.Paused);
            operation.Text = strings[serviceState switch
            {
                ServiceControllerStatus.Running => "PauseService",
                ServiceControllerStatus.Paused => "ResumeService",
                _ => "StartService"
            }];
            operation.Enabled = !busy && (serviceState is ServiceControllerStatus.Running or ServiceControllerStatus.Paused or ServiceControllerStatus.Stopped);
            apply.Enabled = operation.Enabled;
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or UnauthorizedAccessException or IOException)
        {
            status.Text = strings["ServiceStatusUnavailable"];
            applied.Text = string.Empty;
            installation.Enabled = operation.Enabled = apply.Enabled = false;
        }
    }

    private async Task RunAsync(ManagedAction action, ManagedAudioPolicy? policy = null)
    {
        busy = true;
        RefreshState();
        try
        {
            diagnostics.Write("serviceActionRequested", new { action = action.ToString() });
            int result = await ManagedServiceControl.RequestAsync(action, policy);
            diagnostics.Write("serviceActionCompleted", new { action = action.ToString(), result });
            if (result is not (0 or ManagedServiceControl.Cancelled))
            {
                string message = result == ManagedServiceControl.ProtectedInstallRequired
                    ? strings["ServiceProtectedInstall"] : strings.Format("ServiceCommandError", result);
                MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            busy = false;
            RefreshState();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) statusTimer.Dispose();
        base.Dispose(disposing);
    }
}
