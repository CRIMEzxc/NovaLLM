using System.Runtime.InteropServices;
using System.Windows;

namespace Nova.Services;

public static class ClipboardHelper
{
    /// <summary>Copies to the clipboard. False if another program is holding the clipboard.</summary>
    public static bool Copy(string text)
    {
        try { Clipboard.SetDataObject(text, true); return true; }
        catch (ExternalException) { return false; }
    }
}
