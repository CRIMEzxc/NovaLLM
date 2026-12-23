using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

namespace Nova.Services;

/// <summary>
/// Updates NovaLLM itself (Windows, Mac, Linux): looks at the newest release on GitHub, downloads the file for this
/// computer with progress, then installs it and starts the new version:
/// Windows: the .msi (it replaces the old version, your chats stay); Mac: the new NovaLLM.app in place of the old one;
/// Linux: the new folder in place of the old one. If something goes wrong while replacing, the old version is put back.
/// </summary>
public sealed class AppUpdater
{
    private const string Latest = "https://api.github.com/repos/CRIMEzxc/NovaLLM/releases/latest";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };
    private string? _url;
    private CancellationTokenSource? _cts;

    static AppUpdater() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("NovaLLM-updater");

    /// <summary>This version, e.g. "3.7.1".</summary>
    public static string Current
    {
        get
        {
            var v = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0);
            return $"{v.Major}.{v.Minor}.{Math.Max(v.Build, 0)}";
        }
    }

    /// <summary>The newer version on GitHub ("3.7.2"), or null.</summary>
    public string? Available { get; private set; }
    public string Notes { get; private set; } = "";
    /// <summary>"", "downloading", "installing", "error".</summary>
    public string Phase { get; private set; } = "";
    public long Got { get; private set; }
    public long Total { get; private set; }
    public string Error { get; private set; } = "";

    /// <summary>Something changed (found an update, progress...). May come from a background thread.</summary>
    public event Action? Changed;
    /// <summary>The installer is ready to take over: NovaLLM should quit now (it starts again by itself).</summary>
    public event Action? Quit;

    /// <summary>The release file for this computer.</summary>
    public static string Asset =>
        OperatingSystem.IsWindows() ? "NovaLLM-Setup.msi"
        : OperatingSystem.IsMacOS() ? "NovaLLM-Mac.zip"
        : RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "NovaLLM-Linux-arm64.tar.gz" : "NovaLLM-Linux-x64.tar.gz";

    /// <summary>Looks for a newer version. True if there is one.</summary>
    public async Task<bool> Check()
    {
        if (Phase is "downloading" or "installing") return Available is not null;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            // NOVALLM_UPDATE_FEED: another address with the same answer (for testing the updater)
            var feed = Environment.GetEnvironmentVariable("NOVALLM_UPDATE_FEED") is { Length: > 0 } f ? f : Latest;
            var release = JsonNode.Parse(await Http.GetStringAsync(feed, cts.Token)) as JsonObject;
            var tag = ((string?)release?["tag_name"] ?? "").TrimStart('v');
            var url = (release?["assets"] as JsonArray ?? []).FirstOrDefault(a => (string?)a?["name"] == Asset)?["browser_download_url"]?.GetValue<string>();
            if (tag.Length == 0 || url is null || Compare(tag, Current) <= 0) { Available = null; Changed?.Invoke(); return false; }
            var body = (string?)release?["body"] ?? "";
            var cut = body.IndexOf("### ", StringComparison.Ordinal);
            var notes = (cut > 0 ? body[..cut] : body).Trim();
            Notes = notes.Length > 700 ? notes[..700] + "…" : notes;
            Available = tag;
            _url = url;
            Changed?.Invoke();
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Downloads and installs the new version, then asks NovaLLM to quit (see <see cref="Quit"/>).</summary>
    public async Task Update()
    {
        if (_url is null || Available is null || Phase is "downloading" or "installing") return;
        _cts = new CancellationTokenSource();
        Phase = "downloading"; Error = ""; Got = 0; Total = 0;
        Changed?.Invoke();
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "novallm-update-" + Available);
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, Asset);
            using (var response = await Http.GetAsync(_url, HttpCompletionOption.ResponseHeadersRead, _cts.Token))
            {
                response.EnsureSuccessStatusCode();
                Total = response.Content.Headers.ContentLength ?? 0;
                await using var input = await response.Content.ReadAsStreamAsync(_cts.Token);
                await using var output = File.Create(file);
                var buffer = new byte[1 << 16];
                var shown = DateTime.MinValue;
                int n;
                while ((n = await input.ReadAsync(buffer, _cts.Token)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, n), _cts.Token);
                    Got += n;
                    if (DateTime.UtcNow - shown > TimeSpan.FromMilliseconds(250)) { shown = DateTime.UtcNow; Changed?.Invoke(); }
                }
            }
            if (Total > 0 && Got != Total) throw new IOException("the download was cut off");
            Phase = "installing";
            Changed?.Invoke();
            await Install(file, dir);
            Quit?.Invoke();
        }
        catch (OperationCanceledException) { Phase = ""; Changed?.Invoke(); }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Phase = "error";
            Error = e.Message;
            Changed?.Invoke();
        }
    }

    public void Cancel() => _cts?.Cancel();

    private static async Task Install(string file, string dir)
    {
        var me = Environment.ProcessId;
        if (OperatingSystem.IsWindows())
        {
            // a moment for NovaLLM to close, then the installer (it replaces the old version), then the new NovaLLM
            var exe = Environment.ProcessPath ?? "";
            Start("cmd.exe", $"/c ping -n 3 127.0.0.1 >nul & start \"\" /wait msiexec /i \"{file}\" /passive /norestart & start \"\" \"{exe}\"");
            return;
        }
        string script;
        if (OperatingSystem.IsMacOS())
        {
            // NovaLLM.app/Contents/Resources/app/ is where this program runs
            var at = AppContext.BaseDirectory.IndexOf(".app/Contents/", StringComparison.Ordinal);
            if (at < 0) throw new InvalidOperationException("NovaLLM isn't running from NovaLLM.app, so it can't update itself here. Download the new version from the website.");
            var bundle = AppContext.BaseDirectory[..(at + 4)];
            var unpacked = Path.Combine(dir, "unpacked");
            if (Directory.Exists(unpacked)) Directory.Delete(unpacked, true);
            await Run("/usr/bin/ditto", "-x", "-k", file, unpacked);
            var app = Path.Combine(unpacked, "NovaLLM.app");
            if (!Directory.Exists(app)) throw new IOException("the download has no NovaLLM.app in it");
            script = $$"""
                #!/bin/bash
                app={{Q(bundle)}}; new={{Q(app)}}
                for i in $(seq 1 75); do kill -0 {{me}} 2>/dev/null || break; sleep 0.2; done
                pkill -f "$app/Contents/MacOS/NovaLLM" 2>/dev/null; sleep 0.5
                rm -rf "$app.old"
                if mv "$app" "$app.old" && /usr/bin/ditto "$new" "$app"; then rm -rf "$app.old"; else rm -rf "$app"; mv "$app.old" "$app"; fi
                /usr/bin/xattr -dr com.apple.quarantine "$app" 2>/dev/null
                open "$app"
                """;
        }
        else
        {
            // Linux: ~/.local/share/novallm (the folder of this program) is replaced by the new one
            var folder = AppContext.BaseDirectory.TrimEnd('/');
            if (!File.Exists(Path.Combine(folder, "novallm"))) throw new InvalidOperationException("NovaLLM wasn't installed with its installer, so it can't update itself here. Install the new version with the command on the website.");
            var unpacked = Path.Combine(dir, "unpacked");
            if (Directory.Exists(unpacked)) Directory.Delete(unpacked, true);
            Directory.CreateDirectory(unpacked);
            await Run("tar", "-xzf", file, "-C", unpacked);
            var fresh = Path.Combine(unpacked, "novallm");
            if (!File.Exists(Path.Combine(fresh, "novallm"))) throw new IOException("the download has no novallm folder in it");
            script = $$"""
                #!/bin/bash
                dir={{Q(folder)}}; new={{Q(fresh)}}
                for i in $(seq 1 75); do kill -0 {{me}} 2>/dev/null || break; sleep 0.2; done
                pkill -f "$dir/novallm-window" 2>/dev/null; sleep 0.5
                rm -rf "$dir.old"
                if mv "$dir" "$dir.old" && mv "$new" "$dir"; then rm -rf "$dir.old"; else rm -rf "$dir"; mv "$dir.old" "$dir"; fi
                setsid "$dir/novallm" >/dev/null 2>&1 </dev/null &
                """;
        }
        var path = Path.Combine(dir, "install.sh");
        await File.WriteAllTextAsync(path, script.Replace("\r\n", "\n"));
        // on its own, so it keeps going when NovaLLM quits
        Start("/bin/bash", "-c", $"nohup /bin/bash {Q(path)} >/dev/null 2>&1 &");
    }

    private static string Q(string s) => "'" + s.Replace("'", "'\\''") + "'";

    private static void Start(string program, string args) =>
        Start(new ProcessStartInfo(program, args) { UseShellExecute = false, CreateNoWindow = true });

    private static void Start(string program, params string[] args)
    {
        var info = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        Start(info);
    }

    private static void Start(ProcessStartInfo info)
    {
        using var p = Process.Start(info) ?? throw new InvalidOperationException("couldn't start " + info.FileName);
        // a moment, so it is surely running before NovaLLM quits
        p.WaitForExit(1500);
    }

    private static async Task Run(string program, params string[] args)
    {
        var info = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var p = Process.Start(info) ?? throw new InvalidOperationException("couldn't start " + program);
        var err = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        if (p.ExitCode != 0) throw new IOException($"{Path.GetFileName(program)}: {err.Trim()}");
    }

    /// <summary>3.10.0 &gt; 3.9.2</summary>
    public static int Compare(string a, string b)
    {
        var x = a.Split('.'); var y = b.Split('.');
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int p = i < x.Length && int.TryParse(new string(x[i].TakeWhile(char.IsDigit).ToArray()), out var u) ? u : 0;
            int q = i < y.Length && int.TryParse(new string(y[i].TakeWhile(char.IsDigit).ToArray()), out var w) ? w : 0;
            if (p != q) return p.CompareTo(q);
        }
        return 0;
    }
}
