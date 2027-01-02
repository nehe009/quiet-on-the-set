using System.Globalization;
using System.Resources;

namespace QuietOnTheSetUI;

internal sealed class UiText
{
    private static readonly ResourceManager Strings = new("QuietOnTheSetUI.Resources.Strings", typeof(UiText).Assembly);

    public UiText(string? language = null)
    {
        CultureInfo windowsCulture = CultureInfo.CurrentUICulture;
        string selected = language is "en" or "es" ? language : windowsCulture.TwoLetterISOLanguageName;
        Culture = selected == windowsCulture.TwoLetterISOLanguageName && (selected is "en" or "es")
            ? windowsCulture
            : CultureInfo.GetCultureInfo(selected == "es" ? "es-ES" : "en-US");
    }

    private CultureInfo Culture { get; }
    public string Language => Culture.TwoLetterISOLanguageName;

    public string this[string key] => Strings.GetString(key, Culture) ?? key;

    public string Format(string key, params object[] arguments) => string.Format(Culture, this[key], arguments);

    public string Percent(double ratio) => ratio.ToString("P0", Culture);

    public string Clock(TimeOnly time, bool twelveHours) => time.ToString(twelveHours ? "hh:mm tt" : "HH:mm", Culture);

    public string Shortcut(KeyboardShortcut shortcut) => $"{ModifierKeys(shortcut.Modifiers)}+{KeyboardShortcut.KeyText(shortcut.Key)}";

    public string ModifierKeys(ShortcutModifiers modifiers)
    {
        var keys = new List<string>(3);
        if ((modifiers & ShortcutModifiers.Control) != 0) keys.Add("Ctrl");
        if ((modifiers & ShortcutModifiers.Alt) != 0) keys.Add("Alt");
        if ((modifiers & ShortcutModifiers.Shift) != 0) keys.Add(this["ShortcutShift"]);
        return string.Join("+", keys);
    }
}
