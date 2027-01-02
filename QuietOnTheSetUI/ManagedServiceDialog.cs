using System.ComponentModel;
using System.Security;
using System.ServiceProcess;

namespace QuietOnTheSetUI;

internal sealed class ManagedServiceDialog : Form
{
    private readonly UiText strings;
    private readonly ManagedAudioPolicy snapshot;
    private readonly DiagnosticLog diagnostics;
    private readonly Action<bool> setInstallationActive;
    private readonly Label serviceStatusLabel = new() { AutoSize = true };
    private readonly Label appliedLimitLabel = new() { AutoSize = true };
    private readonly Button installOrRemoveServiceButton = new() { AutoSize = true };
    private readonly Button serviceStateActionButton = new() { AutoSize = true };
    private readonly Button applyPolicyButton = new() { AutoSize = true };
    private readonly Button resetPasswordButton = new() { AutoSize = true };
    private readonly Button closeButton = new() { AutoSize = true, DialogResult = DialogResult.Cancel };
    private readonly System.Windows.Forms.Timer statusTimer = new() { Interval = 1000 };
    private ServiceControllerStatus? serviceState;
    private bool busy;

    public ManagedServiceDialog(UiText strings, AppTheme theme, ManagedAudioPolicy snapshot, bool useTwelveHours,
        DiagnosticLog diagnostics, Action<bool> setInstallationActive)
    {
        this.strings = strings;
        this.snapshot = snapshot;
        this.diagnostics = diagnostics;
        this.setInstallationActive = setInstallationActive;
        Name = nameof(ManagedServiceDialog);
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
        layout.Controls.Add(serviceStatusLabel);
        layout.Controls.Add(appliedLimitLabel);
        var policyPreviewLabel = new Label { AutoSize = true, MaximumSize = new Size(480, 0), UseMnemonic = false };
        policyPreviewLabel.Text = strings.Format("ManagedSnapshot", strings.Percent(snapshot.MaximumPercent / 100d), snapshot.DeviceMaximums?.Count ?? 0);
        if (snapshot.Schedule is { } schedule)
        {
            foreach (var (name, period) in new[] { ("Morning", schedule.Morning), ("Afternoon", schedule.Afternoon), ("Night", schedule.Night) })
            {
                if (period is { Enabled: true })
                {
                    policyPreviewLabel.Text += "\n" + strings.Format("ManagedPeriod", strings[name], strings.Clock(period.Start, useTwelveHours),
                        strings.Clock(period.End, useTwelveHours), strings.Percent(period.Maximum / 100d));
                }
            }
        }

        layout.Controls.Add(policyPreviewLabel);
        string diagnosticLevel = strings[snapshot.Diagnostics switch
        {
            DiagnosticLevel.Events => "DiagnosticsEvents",
            DiagnosticLevel.Detailed => "DiagnosticsDetailed",
            _ => "DiagnosticsOff"
        }];
        layout.Controls.Add(new Label
        {
            Text = strings.Format("ServiceDiagnosticsLevel", diagnosticLevel), AutoSize = true, MaximumSize = new Size(480, 0)
        });
        var copyServiceLogPathButton = new Button { Text = strings["CopyServiceLogPath"], AutoSize = true };
        copyServiceLogPathButton.Click += (_, _) =>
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
        theme.StyleButton(copyServiceLogPathButton);
        layout.Controls.Add(copyServiceLogPathButton);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(500, 0) };
        installOrRemoveServiceButton.Click += async (_, _) =>
        {
            bool install = serviceState is null;
            string question = strings[install ? "ConfirmServiceInstall" : "ConfirmServiceRemove"];
            if (MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                await RunAsync(install ? ManagedAction.Install : ManagedAction.Uninstall, install ? snapshot : null);
            }
        };
        serviceStateActionButton.Click += async (_, _) => await RunAsync(serviceState switch
        {
            ServiceControllerStatus.Running => ManagedAction.Pause,
            ServiceControllerStatus.Paused => ManagedAction.Resume,
            _ => ManagedAction.Start
        });
        applyPolicyButton.Text = strings["ApplyServicePolicy"];
        applyPolicyButton.Click += async (_, _) => await RunAsync(ManagedAction.Apply, snapshot);
        resetPasswordButton.Text = strings["ResetManagedPassword"];
        resetPasswordButton.Click += async (_, _) => await RunAsync(ManagedAction.ResetPassword);
        closeButton.Text = strings["Close"];
        foreach (Button button in new[] { installOrRemoveServiceButton, serviceStateActionButton, applyPolicyButton, resetPasswordButton, closeButton })
        {
            theme.StyleButton(button);
            actions.Controls.Add(button);
        }

        layout.Controls.Add(actions);
        Controls.Add(layout);
        CancelButton = closeButton;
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
        closeButton.Enabled = !busy;
        try
        {
            serviceState = ManagedServiceControl.QueryState();
            int? maximum = serviceState == ServiceControllerStatus.Running ? ManagedServiceControl.QueryAppliedMaximum() : null;
            serviceStatusLabel.Text = strings[busy ? "ServiceChanging" : StatusKey(serviceState)];
            appliedLimitLabel.Text = maximum is int cap ? strings.Format("ServiceApplied", strings.Percent(cap / 100d))
                : serviceState == ServiceControllerStatus.Running ? strings["ServiceNoAppliedLimit"] : string.Empty;
            installOrRemoveServiceButton.Text = strings[serviceState is null ? "InstallService" : "RemoveService"];
            installOrRemoveServiceButton.Enabled = !busy && (serviceState is null or ServiceControllerStatus.Running or ServiceControllerStatus.Stopped or ServiceControllerStatus.Paused);
            serviceStateActionButton.Text = strings[serviceState switch
            {
                ServiceControllerStatus.Running => "PauseService",
                ServiceControllerStatus.Paused => "ResumeService",
                _ => "StartService"
            }];
            serviceStateActionButton.Enabled = !busy && (serviceState is ServiceControllerStatus.Running or ServiceControllerStatus.Paused or ServiceControllerStatus.Stopped);
            applyPolicyButton.Enabled = serviceStateActionButton.Enabled;
            resetPasswordButton.Enabled = serviceStateActionButton.Enabled;
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or UnauthorizedAccessException or
            IOException or SecurityException)
        {
            serviceStatusLabel.Text = strings["ServiceStatusUnavailable"];
            appliedLimitLabel.Text = string.Empty;
            installOrRemoveServiceButton.Enabled = serviceStateActionButton.Enabled = applyPolicyButton.Enabled = resetPasswordButton.Enabled = false;
        }
    }

    private async Task RunAsync(ManagedAction action, ManagedAudioPolicy? policy = null)
    {
        busy = true;
        RefreshState();
        try
        {
            if (action == ManagedAction.Install) setInstallationActive(true);
            diagnostics.Write("serviceActionRequested", new { action = action.ToString() });
            int result = await ManagedServiceControl.RequestAsync(action, policy, strings.Language);
            diagnostics.Write("serviceActionCompleted", new { action = action.ToString(), result });
            if (result is not (0 or ManagedServiceControl.Cancelled))
            {
                string message = result switch
                {
                    ManagedServiceControl.ProtectedInstallRequired => strings["ServiceProtectedInstall"],
                    ManagedServiceControl.PolicyNotAcknowledged when action == ManagedAction.Apply => strings["ServicePolicyUnconfirmed"],
                    ManagedServiceControl.CredentialUnavailable => strings["ManagedPasswordUnavailable"],
                    _ => strings.Format("ServiceCommandError", result)
                };
                MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (result == 0 && action == ManagedAction.ResetPassword)
            {
                MessageBox.Show(this, strings["ManagedPasswordUpdated"], Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        finally
        {
            busy = false;
            if (action == ManagedAction.Install) setInstallationActive(false);
            RefreshState();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) statusTimer.Dispose();
        base.Dispose(disposing);
    }
}
