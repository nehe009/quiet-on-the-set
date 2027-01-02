using System.ComponentModel;
using System.Runtime.InteropServices;

namespace QuietOnTheSetUI;

internal sealed class RestoreHotkey : NativeWindow, IDisposable
{
    private const int HotkeyId = 1;
    private const int WmHotkey = 0x0312;
    private const uint NoRepeat = 0x4000;
    private static readonly IntPtr MessageOnlyWindow = new(-3);
    private readonly Action restore;

    private RestoreHotkey(Action restore)
    {
        this.restore = restore;
    }

    public static RestoreHotkey? TryRegister(KeyboardShortcut shortcut, Action restore)
    {
        if (!shortcut.IsValid()) return null;

        var window = new RestoreHotkey(restore);
        try
        {
            window.CreateHandle(new CreateParams { Parent = MessageOnlyWindow });
            if (RegisterHotKey(window.Handle, HotkeyId, (uint)shortcut.Modifiers | NoRepeat, (uint)shortcut.Key))
            {
                return window;
            }
        }
        catch (Win32Exception)
        {
            // Keep the tray available if Windows cannot create the hotkey window.
        }

        if (window.Handle != IntPtr.Zero)
        {
            window.DestroyHandle();
        }
        return null;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmHotkey && message.WParam == (IntPtr)HotkeyId)
        {
            restore();
            return;
        }

        base.WndProc(ref message);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            UnregisterHotKey(Handle, HotkeyId);
            DestroyHandle();
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
}
