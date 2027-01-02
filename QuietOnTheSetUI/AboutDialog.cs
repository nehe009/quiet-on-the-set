using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace QuietOnTheSetUI;

internal sealed class AboutDialog : Form
{
    private const string WhatsApp = "@nehemias.velasquez.2077";
    private const string Website = "https://ofertastecnologicas.com.co/";

    public AboutDialog(UiText strings, AppTheme theme, string version)
    {
        Name = nameof(AboutDialog);
        Text = strings["AboutTitle"];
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

        var layout = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Padding = new Padding(16)
        };
        var applicationTitleLabel = TextLabel($"Quiet on the Set {version}", new Padding(3, 0, 3, 11));
        layout.Controls.Add(applicationTitleLabel, 0, 0);
        layout.SetColumnSpan(applicationTitleLabel, 2);
        layout.Controls.Add(TextLabel(strings["AboutAuthor"]), 0, 1);
        layout.Controls.Add(TextLabel("Nehemias Velasquez"), 1, 1);
        layout.Controls.Add(TextLabel("WhatsApp"), 0, 2);
        var whatsAppContactRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        whatsAppContactRow.Controls.Add(TextLabel(WhatsApp));
        var copyWhatsAppButton = new Button { Text = strings["Copy"], AutoSize = true, Margin = new Padding(5, 0, 0, 3) };
        theme.StyleButton(copyWhatsAppButton);
        copyWhatsAppButton.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(WhatsApp);
                copyWhatsAppButton.Text = strings["Copied"];
            }
            catch (ExternalException)
            {
                MessageBox.Show(this, WhatsApp, "WhatsApp", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        };
        whatsAppContactRow.Controls.Add(copyWhatsAppButton);
        layout.Controls.Add(whatsAppContactRow, 1, 2);
        layout.Controls.Add(TextLabel("Web"), 0, 3);
        layout.Controls.Add(WebsiteLink(Website, Website), 1, 3);

        var repositoriesHeadingLabel = TextLabel(strings["AboutRepositories"], new Padding(3, 10, 3, 5));
        layout.Controls.Add(repositoriesHeadingLabel, 0, 4);
        layout.SetColumnSpan(repositoriesHeadingLabel, 2);
        AddRepository(5, strings["AboutOriginalProject"], "https://github.com/troylar/quiet-on-the-set");
        AddRepository(6, strings["AboutUpstreamFork"], "https://github.com/RenOfHeavens/quiet-on-the-set");
        AddRepository(7, strings["AboutCurrentFork"], "https://github.com/nehe009/quiet-on-the-set");

        var closeButton = new Button { Text = strings["Close"], DialogResult = DialogResult.Cancel, AutoSize = true,
            Anchor = AnchorStyles.Right, Margin = new Padding(3, 10, 3, 3) };
        theme.StyleButton(closeButton);
        layout.Controls.Add(closeButton, 1, 8);
        Controls.Add(layout);
        CancelButton = closeButton;

        void AddRepository(int row, string label, string address)
        {
            var link = WebsiteLink(label, address);
            layout.Controls.Add(link, 0, row);
            layout.SetColumnSpan(link, 2);
        }

        LinkLabel WebsiteLink(string label, string address)
        {
            var link = new LinkLabel
            {
                Text = label, AutoSize = true, UseMnemonic = false, Margin = new Padding(3, 4, 3, 5),
                LinkColor = theme.Dark ? Color.FromArgb(137, 196, 255) : SystemColors.HotTrack,
                ActiveLinkColor = theme.Text, AccessibleDescription = address
            };
            link.LinkClicked += (_, _) =>
            {
                try
                {
                    using var process = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
                {
                    MessageBox.Show(this, strings.Format("AboutLinkError", address), Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            return link;
        }
    }

    private static Label TextLabel(string text, Padding? margin = null) => new()
    {
        Text = text, AutoSize = true, UseMnemonic = false, Margin = margin ?? new Padding(3, 4, 8, 5)
    };
}
