namespace QuietOnTheSetUI;

[Flags]
internal enum ShortcutModifiers
{
    Alt = 1,
    Control = 2,
    Shift = 4
}

internal readonly record struct KeyboardShortcut(ShortcutModifiers Modifiers, int Key)
{
    public static KeyboardShortcut Default { get; } = new(ShortcutModifiers.Control | ShortcutModifiers.Alt |
        ShortcutModifiers.Shift, 'Q');

    public static IReadOnlyList<ShortcutModifiers> SupportedModifiers { get; } = Array.AsReadOnly<ShortcutModifiers>(
    [
        ShortcutModifiers.Control | ShortcutModifiers.Alt,
        ShortcutModifiers.Control | ShortcutModifiers.Shift,
        ShortcutModifiers.Alt | ShortcutModifiers.Shift,
        ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift
    ]);

    public static IEnumerable<int> SupportedKeys =>
        Enumerable.Range('A', 26).Concat(Enumerable.Range('0', 10)).Concat(Enumerable.Range(0x70, 11));

    public bool IsValid() =>
        SupportedModifiers.Contains(Modifiers) && (Key is >= 'A' and <= 'Z' or >= '0' and <= '9' or >= 0x70 and <= 0x7A);

    public static string KeyText(int key) => key < 0x70 ? ((char)key).ToString() : $"F{key - 0x6F}";
}
