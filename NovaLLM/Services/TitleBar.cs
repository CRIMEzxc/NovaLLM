using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Nova.Services;

/// <summary>A Windows címsora a téma színeit kapja, így beleolvad az ablakba.</summary>
public static class TitleBar
{
    public static void Style(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == 0) return;
        Set(hwnd, 20, Themes.ThemeManager.IsLight ? 0 : 1); // sötét címsor
        Set(hwnd, 35, ToBgr(window, "SideColor"));          // háttér (Windows 11)
        Set(hwnd, 34, ToBgr(window, "LineColor"));          // keret
        Set(hwnd, 36, ToBgr(window, "TextColor"));          // szöveg
    }

    private static int ToBgr(Window w, string key) =>
        w.TryFindResource(key) is Color c ? c.R | c.G << 8 | c.B << 16 : 0;

    // Régebbi Windows a nem ismert beállítást egyszerűen figyelmen kívül hagyja.
    private static void Set(nint hwnd, int attribute, int value) => DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
