using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using NightBloom.Localization;

namespace NightBloom.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x484452;
    private const int WmHotkey = 0x0312;
    private HwndSource? _source;
    private Action? _callback;

    public bool Register(Window window, string shortcut, Action callback, out string? error)
    {
        Unregister();
        if (!TryParse(shortcut, out var modifiers, out var key, out error)) return false;
        var handle = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(WndProc);
        if (!RegisterHotKey(handle, HotkeyId, modifiers | 0x4000u, key))
        {
            _source?.RemoveHook(WndProc);
            _source = null;
            error = Loc.T("Hotkey.InUse");
            return false;
        }
        _callback = callback;
        error = null;
        return true;
    }

    public void Unregister()
    {
        if (_source is null) return;
        UnregisterHotKey(_source.Handle, HotkeyId);
        _source.RemoveHook(WndProc);
        _source = null;
        _callback = null;
    }

    public void Dispose() => Unregister();

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            _callback?.Invoke();
        }
        return IntPtr.Zero;
    }

    private static bool TryParse(string text, out uint modifiers, out uint virtualKey, out string? error)
    {
        modifiers = 0;
        virtualKey = 0;
        error = null;
        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) { error = Loc.T("Hotkey.Format"); return false; }
        foreach (var part in parts[..^1])
        {
            if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0001;
            else if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0002;
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0004;
            else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase) || part.Equals("Windows", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0008;
            else { error = Loc.F("Hotkey.UnknownModifier", part); return false; }
        }
        if (!Enum.TryParse<Key>(parts[^1], true, out var key) || key == Key.None)
        {
            error = Loc.F("Hotkey.UnknownKey", parts[^1]);
            return false;
        }
        virtualKey = checked((uint)KeyInterop.VirtualKeyFromKey(key));
        if (modifiers == 0) { error = Loc.T("Hotkey.NeedModifier"); return false; }
        return true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
