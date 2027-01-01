using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace QuietOnTheSetUI;

internal sealed class AppTheme
{
    private const int ImmersiveDarkCaption = 20;
    private const int LegacyImmersiveDarkCaption = 19;

    private AppTheme(string? preference, bool dark, bool highContrast)
    {
        Preference = preference;
        Dark = dark;
        HighContrast = highContrast;
    }

    public string? Preference { get; }
    public bool Dark { get; }
    private bool HighContrast { get; }

    public Color Background => HighContrast ? SystemColors.Control : Dark ? Color.FromArgb(16, 23, 35) : Color.FromArgb(241, 245, 250);
    public Color Surface => Dark ? Color.FromArgb(27, 37, 54) : SystemColors.Window;
    public Color Text => Dark ? Color.FromArgb(232, 239, 249) : SystemColors.WindowText;
    public Color SecondaryText => Dark ? Color.FromArgb(172, 191, 215) : SystemColors.ControlText;
    private Color Input => Color.FromArgb(19, 28, 43);
    private Color ButtonFace => Color.FromArgb(42, 58, 81);
    private Color Highlight => Color.FromArgb(55, 75, 105);
    private Color Outline => Color.FromArgb(99, 123, 155);

    public static AppTheme Configure(string? preference)
    {
        string? selected = preference is "light" or "dark" ? preference : null;
        bool highContrast = SystemInformation.HighContrast;
        bool dark = !highContrast && (selected switch
        {
            "light" => false,
            "dark" => true,
            _ => WindowsPrefersDark()
        });

        // Native dark control styling is supported on Windows 11. The application palette also works on Windows 10.
        Application.SetColorMode(dark && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
            ? SystemColorMode.Dark : SystemColorMode.Classic);
        return new AppTheme(selected, dark, highContrast);
    }

    public void StyleWindow(Form window, bool dialog = false)
    {
        window.BackColor = dialog ? Surface : Background;
        window.ForeColor = HighContrast && !dialog ? SystemColors.ControlText : Text;
        if (Dark)
        {
            window.HandleCreated += (_, _) => SetDarkCaption(window);
            if (window.IsHandleCreated)
            {
                SetDarkCaption(window);
            }
        }
    }

    public void StyleInput(Control input)
    {
        if (!Dark)
        {
            return;
        }

        input.BackColor = Input;
        input.ForeColor = Text;
        if (input is ComboBox combo)
        {
            combo.FlatStyle = FlatStyle.Flat;
        }
    }

    public void StyleButton(Button button)
    {
        button.UseVisualStyleBackColor = !Dark;
        if (Dark)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = ButtonFace;
            button.ForeColor = Text;
            button.FlatAppearance.BorderColor = Outline;
            button.FlatAppearance.MouseOverBackColor = Highlight;
            button.FlatAppearance.MouseDownBackColor = Surface;
        }
    }

    public void StyleCheckBox(CheckBox checkBox)
    {
        checkBox.UseVisualStyleBackColor = !Dark;
    }

    public void StyleBadge(Label badge, bool locked)
    {
        if (HighContrast)
        {
            badge.BackColor = SystemColors.Highlight;
            badge.ForeColor = SystemColors.HighlightText;
        }
        else if (Dark)
        {
            badge.BackColor = locked ? Color.FromArgb(24, 63, 55) : ButtonFace;
            badge.ForeColor = locked ? Color.FromArgb(158, 233, 200) : Text;
        }
        else
        {
            badge.BackColor = locked ? Color.FromArgb(220, 242, 232) : Color.FromArgb(228, 235, 245);
            badge.ForeColor = locked ? Color.FromArgb(21, 94, 68) : Color.FromArgb(39, 63, 102);
        }
    }

    public void StyleMenu(ContextMenuStrip menu)
    {
        if (Dark)
        {
            menu.BackColor = Surface;
            menu.ForeColor = Text;
            menu.Renderer = new ToolStripProfessionalRenderer(new TrayColors(this)) { RoundedEdges = false };
        }
    }

    private static bool WindowsPrefersDark()
    {
        try
        {
            using var personalization = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return personalization?.GetValue("AppsUseLightTheme") is 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    private static void SetDarkCaption(Form window)
    {
        int enabled = 1;
        if (DwmSetWindowAttribute(window.Handle, ImmersiveDarkCaption, ref enabled, sizeof(int)) < 0)
        {
            DwmSetWindowAttribute(window.Handle, LegacyImmersiveDarkCaption, ref enabled, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private sealed class TrayColors(AppTheme theme) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => theme.Surface;
        public override Color MenuBorder => theme.Outline;
        public override Color MenuItemSelected => theme.Highlight;
        public override Color MenuItemBorder => theme.Highlight;
        public override Color ImageMarginGradientBegin => theme.Surface;
        public override Color ImageMarginGradientMiddle => theme.Surface;
        public override Color ImageMarginGradientEnd => theme.Surface;
        public override Color SeparatorDark => theme.Outline;
        public override Color SeparatorLight => theme.Surface;
    }
}
