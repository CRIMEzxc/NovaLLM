using System.Net.Http;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using Nova.Models;
using Nova.Remote;
using Nova.Services;

namespace Nova;

/// <summary>What the main window does on Windows: saving, settings, downloads, devices. The local page asks for it.</summary>
public sealed class Desk
{
    private readonly Dispatcher _ui;
    private readonly AppState _state = StateStore.Load();
    private readonly ChatEngine _engine;
    private readonly RemoteApi _api;
    private readonly RemoteHub _hub;
    private readonly Downloader _pull;
    private readonly List<Action<JsonObject>> _pages = [];
    private readonly TaskCompletionSource<string> _quit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource<bool>? _ask;
    private string _asking = "", _installing = "";
    private DateTime _lastPage = DateTime.Now;
    private bool _dirty;

    public Desk(Dispatcher ui)
    {
        _ui = ui;
        _engine = new ChatEngine(_state);
        _pull = new Downloader(_engine);
        _api = new RemoteApi(_engine, ui, _pull);
        // A new device only has to be approved here if you asked for that: typing the code shown here is proof enough.
        _hub = new RemoteHub(_api) { Approve = (name, kind) => _state.Settings.AskNewDevices ? Ask(name, kind) : Task.FromResult(true) };
        _engine.SaveNeeded += () => _dirty = true;
        _api.SettingsEdited += () => _dirty = true;
        _hub.Changed += () => ui.InvokeAsync(() => { Push("setup"); return true; });
        _ = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Normal, (_, _) => Tick(), ui);
        _ = new DispatcherTimer(TimeSpan.FromSeconds(4), DispatcherPriority.Normal, async (_, _) => { if (_state.Settings.Provider.Length > 0) await _engine.Refresh(); }, ui);
        _ = Begin();
    }

    private async Task Begin()
    {
        if (_state.Settings.Remote) await _hub.Start();
        if (_state.Settings.Provider.Length == 0) return;
        await _engine.Refresh();
        if (!_engine.Status.Running && _engine.Status.Installed && _engine.Provider.CanStart && _state.Settings.Autostart) await _engine.Start();
    }

    private void Tick()
    {
        if (_dirty) { _dirty = false; StateStore.Save(_state); }
        if (_pages.Count > 0 || _engine.AnyBusy || _pull.Active || _hub.Enabled) _lastPage = DateTime.Now;
        // If nobody is looking and there is nothing to do, it quits by itself after five minutes.
        if (DateTime.Now - _lastPage > TimeSpan.FromMinutes(5)) _quit.TrySetResult("nobody used it for 5 minutes");
    }

    public async Task<string> WaitForQuit()
    {
        using var term = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, c => { c.Cancel = true; _quit.TrySetResult("asked to stop"); });
        using var stop = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGINT, c => { c.Cancel = true; _quit.TrySetResult("asked to stop"); });
        var why = await _quit.Task;
        await _ui.InvokeAsync(() => { _engine.StopAll(); _pull.Cancel(); return true; }).Task;
        await Task.Delay(200);
        await _ui.InvokeAsync(() => { StateStore.Save(_state); _hub.Stop(); return true; }).Task;
        return why;
    }

    // ==================== events for the page ====================

    private void Push(string kind) { foreach (var p in _pages.ToList()) p(new JsonObject { ["e"] = kind }); }

    private sealed class Leave(Action a) : IDisposable { public void Dispose() => a(); }

    public IDisposable Watch(Func<JsonObject, bool> send)
    {
        void Page(JsonObject o) => send(o);
        _ui.Invoke(() => _pages.Add(Page));
        var off = _api.Watch(o => { send(o); return Task.CompletedTask; });
        return new Leave(() => { off(); _ui.InvokeAsync(() => _pages.Remove(Page)); });
    }

    private async Task<bool> Ask(string name, string kind)
    {
        var mine = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await _ui.InvokeAsync(() => { _ask?.TrySetResult(false); _ask = mine; _asking = name; Push("setup"); return true; }).Task;
        var done = await Task.WhenAny(mine.Task, Task.Delay(TimeSpan.FromSeconds(60)));
        await _ui.InvokeAsync(() => { if (_ask == mine) { _ask = null; _asking = ""; Push("setup"); } return true; }).Task;
        return done == mine.Task && mine.Task.Result;
    }

    // ==================== requests ====================

    public async Task<JsonNode?> Call(string method, JsonObject p)
    {
        if (!method.StartsWith("my.")) return await _api.Call(method, p);
        var work = await _ui.InvokeAsync(() => Handle(method, p)).Task;
        return await work;
    }

    private async Task<JsonNode?> Handle(string method, JsonObject p)
    {
        string Text(string key) => p[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        bool on = p["on"] is JsonValue b && b.TryGetValue<bool>(out var f) && f;
        var s = _state.Settings;
        switch (method)
        {
            case "my.install":
                if (_installing.Length > 0) break;
                _installing = "Starting the download...";
                _ = InstallEngine(s.Provider);
                break;
            case "my.shell": EngineInstaller.OpenShell(); break;
            case "my.remote":
                s.Remote = on;
                _dirty = true;
                if (!on) _hub.Stop();
                else { if (await _hub.Start() is { } p2) throw new LlmException(p2); await _hub.NewCode(); }
                break;
            case "my.code": if (_hub.Enabled) await _hub.NewCode(); break;
            case "my.codeend": _hub.EndPairing(); break;
            case "my.allow": _ask?.TrySetResult(on); break;
            case "my.quit": _quit.TrySetResult("Quit was pressed"); return true;
            // everything else is shared with connected phones (Remote/Control.cs)
            default:
                var r = await _api.Control.Handle(method[3..], p);
                if (r is not JsonObject || method == "my.run") return r;
                break;
        }
        return Setup();
    }

    /// <summary>Downloads and opens the engine's official installer, showing the progress.</summary>
    private async Task InstallEngine(string provider)
    {
        var progress = new Progress<(double Percent, string Detail)>(x => { _installing = $"{x.Detail}"; Push("setup"); });
        try { await EngineInstaller.Install(provider, progress, CancellationToken.None); _installing = "The installer is open. Finish it, and NovaLLM finds the engine by itself."; }
        catch (Exception e) when (e is HttpRequestException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { _installing = "Could not download it: " + e.Message; }
        Push("setup");
    }

    private JsonObject Setup()
    {
        var o = _api.Control.State();
        o["local"] = true;
        o["cmd"] = EngineInstaller.Command(_state.Settings.Provider);
        o["shell"] = EngineInstaller.Shell;
        o["installer"] = EngineInstaller.InstallerUrl(_state.Settings.Provider);
        o["installing"] = _installing;
        o["remote"] = _hub.Enabled;
        o["relay"] = _hub.RelayOnline;
        o["lan"] = _hub.LanUrl;
        o["code"] = _hub.Code;
        o["asking"] = _asking;
        o["until"] = _hub.CodeExpires is { } t ? (t - DateTime.Now).TotalSeconds : 0;
        return o;
    }
}
