using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Nova.Services;

/// <summary>The Windows title bar gets the theme colors, so it blends into the window.</summary>
public static class TitleBar
{
    public static void Style(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == 0) return;
        Set(hwnd, 20, Themes.ThemeManager.IsLight ? 0 : 1); // dark title bar
        Set(hwnd, 35, ToBgr(window, "SideColor"));          // background (Windows 11)
        Set(hwnd, 34, ToBgr(window, "LineColor"));          // keret
        Set(hwnd, 36, ToBgr(window, "TextColor"));          // text
    }

    private static int ToBgr(Window w, string key) =>
        w.TryFindResource(key) is Color c ? c.R | c.G << 8 | c.B << 16 : 0;

    // Older Windows simply ignores a setting it doesn't know.
    private static void Set(nint hwnd, int attribute, int value) => DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
