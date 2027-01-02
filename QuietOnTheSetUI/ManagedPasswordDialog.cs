namespace QuietOnTheSetUI;

internal sealed class ManagedPasswordDialog : Form
{
    private readonly TextBox passwordTextBox = new() { UseSystemPasswordChar = true, MaxLength = 256, Dock = DockStyle.Top };
    private readonly TextBox confirmPasswordTextBox = new() { UseSystemPasswordChar = true, MaxLength = 256, Dock = DockStyle.Top };

    public ManagedPasswordDialog(UiText strings, AppTheme theme, PasswordVerifier? current = null)
    {
        bool reset = current is null;
        Name = nameof(ManagedPasswordDialog);
        Text = strings[reset ? "ResetManagedPasswordTitle" : "ManagedPasswordTitle"];
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        theme.StyleWindow(this, dialog: true);

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 1 };
        layout.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(385, 0),
            Text = strings[reset ? "ResetManagedPasswordHelp" : "ManagedPasswordHelp"]
        });
        AddPasswordBox(layout, passwordTextBox, strings[reset ? "NewManagedPassword" : "Password"], theme);
        if (reset) AddPasswordBox(layout, confirmPasswordTextBox, strings["ConfirmPassword"], theme);

        var submitPasswordButton = new Button { AutoSize = true, Text = strings[reset ? "Save" : "Continue"], Enabled = false };
        var cancelButton = new Button { AutoSize = true, Text = strings["Cancel"], DialogResult = DialogResult.Cancel };
        theme.StyleButton(submitPasswordButton);
        theme.StyleButton(cancelButton);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        buttons.Controls.AddRange([submitPasswordButton, cancelButton]);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
        AcceptButton = submitPasswordButton;
        CancelButton = cancelButton;
        ActiveControl = passwordTextBox;

        void UpdateSubmit() => submitPasswordButton.Enabled = passwordTextBox.TextLength > 0 && (!reset || confirmPasswordTextBox.TextLength > 0);
        passwordTextBox.TextChanged += (_, _) => UpdateSubmit();
        confirmPasswordTextBox.TextChanged += (_, _) => UpdateSubmit();
        submitPasswordButton.Click += (_, _) =>
        {
            if (reset && !string.Equals(passwordTextBox.Text, confirmPasswordTextBox.Text, StringComparison.Ordinal))
            {
                MessageBox.Show(this, strings["ManagedPasswordsDiffer"], Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                confirmPasswordTextBox.SelectAll();
                confirmPasswordTextBox.Focus();
                return;
            }

            if (current is not null && current.Verify(passwordTextBox.Text) is not true)
            {
                MessageBox.Show(this, strings["ManagedPasswordIncorrect"], Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                passwordTextBox.SelectAll();
                passwordTextBox.Focus();
                return;
            }

            if (reset) NewVerifier = PasswordVerifier.Create(passwordTextBox.Text);
            passwordTextBox.Clear();
            confirmPasswordTextBox.Clear();
            DialogResult = DialogResult.OK;
        };
    }

    public PasswordVerifier? NewVerifier { get; private set; }

    private static void AddPasswordBox(TableLayoutPanel layout, TextBox box, string text, AppTheme theme)
    {
        layout.Controls.Add(new Label { Text = text, AutoSize = true });
        box.AccessibleName = text;
        theme.StyleInput(box);
        layout.Controls.Add(box);
    }
}
