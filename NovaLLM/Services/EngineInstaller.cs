using System.Diagnostics;
using System.IO;
using System.Net.Http;

namespace Nova.Services;

/// <summary>
/// Segít feltenni a motort (Ollama). Két út van:
///   1. a NovaLLM letölti a hivatalos telepítőt és elindítja,
///   2. kiír egy parancsot, amit bemásolsz a PowerShellbe vagy a Terminálba.
/// A parancsok és címek az ollama.com letöltési oldaláról valók (2026. december).
/// </summary>
public static class EngineInstaller
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };

    public static bool IsMac => OperatingSystem.IsMacOS();

    /// <summary>A bemásolandó parancs, vagy üres, ha ehhez a motorhoz nincs ilyen.</summary>
    public static string Command(string provider) => provider switch
    {
        "ollama" when IsMac => "curl -fsSL https://ollama.com/install.sh | sh",
        "ollama" => "irm https://ollama.com/install.ps1 | iex",
        _ => ""
    };

    /// <summary>Hova kell bemásolni: „PowerShell” vagy „Terminal”.</summary>
    public static string Shell => IsMac ? "Terminal" : "PowerShell";

    /// <summary>A hivatalos telepítő közvetlen címe.</summary>
    public static string InstallerUrl(string provider) => provider switch
    {
        "ollama" when IsMac => "https://ollama.com/download/Ollama.dmg",
        "ollama" => "https://ollama.com/download/OllamaSetup.exe",
        _ => ""
    };

    /// <summary>Letölti a hivatalos telepítőt az ideiglenes mappába, és elindítja (Macen megnyitja a lemezképet).</summary>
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
        // Windowson a telepítő a saját ablakában fut; Macen a lemezkép nyílik meg, onnan kell áthúzni az Alkalmazásokba.
        var info = IsMac ? new ProcessStartInfo("open") : new ProcessStartInfo(file) { UseShellExecute = true };
        if (IsMac) info.ArgumentList.Add(file);
        Process.Start(info)?.Dispose();
    }

    /// <summary>Megnyit egy PowerShell- vagy Terminál-ablakot, hogy oda be tudd másolni a parancsot.</summary>
    public static void OpenShell()
    {
        var info = IsMac ? new ProcessStartInfo("open") { ArgumentList = { "-a", "Terminal" } } : new ProcessStartInfo("powershell.exe") { UseShellExecute = true };
        Process.Start(info)?.Dispose();
    }

}
