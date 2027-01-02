namespace QuietOnTheSetUI;

internal sealed class ShortcutDialog : Form
{
    public ShortcutDialog(UiText strings, AppTheme theme, KeyboardShortcut current, Func<KeyboardShortcut, bool> trySave)
    {
        Name = nameof(ShortcutDialog);
        Text = strings["ShortcutTitle"];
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

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 2 };
        var modifierKeysComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 164,
            AccessibleName = strings["ShortcutModifiers"] };
        var shortcutKeyComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 88,
            AccessibleName = strings["ShortcutKey"] };
        ShortcutModifiers[] modifierOptions = KeyboardShortcut.SupportedModifiers.ToArray();
        int[] keyOptions = KeyboardShortcut.SupportedKeys.ToArray();
        modifierKeysComboBox.Items.AddRange(Array.ConvertAll(modifierOptions, strings.ModifierKeys));
        shortcutKeyComboBox.Items.AddRange(Array.ConvertAll(keyOptions, KeyboardShortcut.KeyText));
        theme.StyleInput(modifierKeysComboBox);
        theme.StyleInput(shortcutKeyComboBox);
        layout.Controls.Add(new Label { Text = modifierKeysComboBox.AccessibleName, AutoSize = true }, 0, 0);
        layout.Controls.Add(new Label { Text = shortcutKeyComboBox.AccessibleName, AutoSize = true }, 1, 0);
        layout.Controls.Add(modifierKeysComboBox, 0, 1);
        layout.Controls.Add(shortcutKeyComboBox, 1, 1);

        void SelectShortcut(KeyboardShortcut shortcut)
        {
            modifierKeysComboBox.SelectedIndex = Array.IndexOf(modifierOptions, shortcut.Modifiers);
            shortcutKeyComboBox.SelectedIndex = Array.IndexOf(keyOptions, shortcut.Key);
        }

        var restoreDefaultShortcutButton = new Button { Text = strings["ShortcutDefault"], AutoSize = true };
        restoreDefaultShortcutButton.Click += (_, _) => SelectShortcut(KeyboardShortcut.Default);
        var saveShortcutButton = new Button { Text = strings["Save"], AutoSize = true };
        saveShortcutButton.Click += (_, _) =>
        {
            var selected = new KeyboardShortcut(modifierOptions[modifierKeysComboBox.SelectedIndex], keyOptions[shortcutKeyComboBox.SelectedIndex]);
            if (trySave(selected)) DialogResult = DialogResult.OK;
        };
        var cancelButton = new Button { Text = strings["Cancel"], DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        foreach (var button in new[] { restoreDefaultShortcutButton, saveShortcutButton, cancelButton })
        {
            theme.StyleButton(button);
            buttons.Controls.Add(button);
        }
        layout.Controls.Add(buttons, 0, 2);
        layout.SetColumnSpan(buttons, 2);
        Controls.Add(layout);
        AcceptButton = saveShortcutButton;
        CancelButton = cancelButton;
        SelectShortcut(current);
    }
}
