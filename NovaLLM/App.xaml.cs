using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace Nova;

public partial class App : Application
{
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Két NovaLLM egyszerre felülírná egymás beszélgetéseit, ezért csak egy futhat.
        _single = new Mutex(true, "NOVA.LocalChat.Wpf", out bool first);
        if (!first)
        {
            BringOtherToFront();
            Environment.Exit(0);
        }
        // Váratlan hiba ne zárja be a programot: naplózzuk, és szólunk.
        DispatcherUnhandledException += (_, a) =>
        {
            a.Handled = true;
            try { File.AppendAllText(Path.Combine(Services.StateStore.Folder, "error.log"), $"{DateTime.Now:u}\n{a.Exception}\n\n"); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException) { /* napló nélkül is megyünk tovább */ }
            (MainWindow as MainWindow)?.ShowToast("Something went wrong. The details are in error.log, in %APPDATA%\\NOVA.");
        };
        base.OnStartup(e);
    }

    private static void BringOtherToFront()
    {
        using var me = Process.GetCurrentProcess();
        var other = Process.GetProcessesByName(me.ProcessName).FirstOrDefault(p => p.Id != me.Id && p.MainWindowHandle != 0);
        if (other is null) return;
        ShowWindow(other.MainWindowHandle, 9); // SW_RESTORE
        SetForegroundWindow(other.MainWindowHandle);
    }

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hwnd, int cmd);
}
