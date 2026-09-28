using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace NightBloom.Interop;

internal static class WindowTheme
{
    private const int UseImmersiveDarkModeBefore20H1 = 19;
    private const int UseImmersiveDarkMode = 20;
    private const int CaptionColor = 35;
    // COLORREF (0x00BBGGRR) de la barre latérale #1F1E1C.
    private const int DarkCaption = 0x001C1E1F;

    internal static void EnableDarkTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        var enabled = 1;
        var darkModeResult = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref enabled, sizeof(int));
        if (darkModeResult != 0)
            darkModeResult = DwmSetWindowAttribute(handle, UseImmersiveDarkModeBefore20H1, ref enabled, sizeof(int));
        var caption = DarkCaption;
        var captionResult = DwmSetWindowAttribute(handle, CaptionColor, ref caption, sizeof(int));
        _ = darkModeResult;
        _ = captionResult;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);
}
