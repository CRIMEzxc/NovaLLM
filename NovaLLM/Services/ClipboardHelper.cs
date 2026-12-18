using System.Runtime.InteropServices;
using System.Windows;

namespace Nova.Services;

public static class ClipboardHelper
{
    /// <summary>Vágólapra másol. Hamis, ha épp egy másik program foglalja a vágólapot.</summary>
    public static bool Copy(string text)
    {
        try { Clipboard.SetDataObject(text, true); return true; }
        catch (ExternalException) { return false; }
    }
}
