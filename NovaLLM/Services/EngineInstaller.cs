using System.Diagnostics;
using System.IO;
using System.Net.Http;

namespace Nova.Services;

/// <summary>
/// Helps install the engine (Ollama). There are two ways:
///   1. NovaLLM downloads the official installer and starts it,
///   2. it shows a command you paste into PowerShell or Terminal.
/// The commands and addresses come from the ollama.com download page (December 2026).
/// </summary>
public static class EngineInstaller
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };

    public static bool IsMac => OperatingSystem.IsMacOS();

    /// <summary>The command to paste, or empty if this engine has none.</summary>
    public static string Command(string provider) => provider switch
    {
        "ollama" when !OperatingSystem.IsWindows() => "curl -fsSL https://ollama.com/install.sh | sh", // Mac and Linux
        "ollama" => "irm https://ollama.com/install.ps1 | iex",
        _ => ""
    };

    /// <summary>Where to paste it: "PowerShell" or "Terminal".</summary>
    public static string Shell => OperatingSystem.IsWindows() ? "PowerShell" : "Terminal";

    /// <summary>Direct address of the official installer.</summary>
    public static string InstallerUrl(string provider) => provider switch
    {
        "ollama" when IsMac => "https://ollama.com/download/Ollama.dmg",
        "ollama" when OperatingSystem.IsLinux() => "", // on Linux only the command
        "ollama" => "https://ollama.com/download/OllamaSetup.exe",
        _ => ""
    };

    /// <summary>Downloads the official installer to the temp folder and starts it (on Mac it opens the disk image).</summary>
    public static async Task Install(string provider, IProgress<(double Percent, string Detail)> progress, CancellationToken ct)
    {
        var url = InstallerUrl(provider);
        if (url.Length == 0) throw new InvalidOperationException("NovaLLM can't install this engine by itself.");
        var file = Path.Combine(Path.GetTempPath(), Path.GetFileName(new Uri(url).LocalPath));
        using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? 0;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(file);
            var buf = new byte[1 << 16];
            long done = 0, last = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (Environment.TickCount64 - last < 150) continue;
                last = Environment.TickCount64;
                progress.Report((total > 0 ? done * 100.0 / total : 0, total > 0 ? $"{done / 1e6:0} of {total / 1e6:0} MB" : $"{done / 1e6:0} MB"));
            }
        }
        progress.Report((100, IsMac ? "Opening the installer..." : "Starting the installer..."));
        // On Windows the installer runs in its own window; on Mac the disk image opens, and you drag it into Applications from there.
        var info = IsMac ? new ProcessStartInfo("open") : new ProcessStartInfo(file) { UseShellExecute = true };
        if (IsMac) info.ArgumentList.Add(file);
        Process.Start(info)?.Dispose();
    }

    /// <summary>Opens a PowerShell or Terminal window, so you can paste the command there.</summary>
    public static void OpenShell()
    {
        if (OperatingSystem.IsLinux())
        {
            // the first terminal program this Linux has
            foreach (var t in new[] { "x-terminal-emulator", "gnome-terminal", "konsole", "xfce4-terminal", "kitty", "alacritty", "xterm" })
            {
                try { Process.Start(new ProcessStartInfo(t) { UseShellExecute = false })?.Dispose(); return; }
                catch (System.ComponentModel.Win32Exception) { }
            }
            return;
        }
        var info = IsMac ? new ProcessStartInfo("open") { ArgumentList = { "-a", "Terminal" } } : new ProcessStartInfo("powershell.exe") { UseShellExecute = true };
        Process.Start(info)?.Dispose();
    }

}
