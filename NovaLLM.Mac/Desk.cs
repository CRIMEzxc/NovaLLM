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
    private string _asking = "", _pullResult = "", _installing = "";
    private DateTime _lastPage = DateTime.Now;
    private bool _dirty;

    public Desk(Dispatcher ui)
    {
        _ui = ui;
        _engine = new ChatEngine(_state);
        _api = new RemoteApi(_engine, ui);
        _hub = new RemoteHub(_api) { Approve = Ask };
        _pull = new Downloader(_engine);
        _engine.SaveNeeded += () => _dirty = true;
        _api.SettingsEdited += () => _dirty = true;
        _hub.Changed += () => ui.InvokeAsync(() => { Push("setup"); return true; });
        _pull.PropertyChanged += (_, _) => Push("setup");
        _pull.Finished += (name, problem) => { _pullResult = problem ?? name + " is ready to use"; Push("setup"); };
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
            case "my.setup": break;
            case "my.provider":
                if (Text("id") is not ("ollama" or "lmstudio" or "custom")) throw new LlmException("Unknown engine.");
                if (Text("id") == "custom")
                {
                    var url = Text("url");
                    if (!Uri.TryCreate(url.Contains("://") ? url : "http://" + url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https"))
                        throw new LlmException("This address doesn't look right. Example: http://127.0.0.1:8080");
                    s.CustomUrl = url;
                    if (Text("key").Length > 0) s.CustomKey = StateStore.Protect(Encoding.UTF8.GetBytes(Text("key")));
                }
                s.Provider = Text("id");
                _dirty = true;
                await _engine.UseProvider();
                if (!_engine.Status.Running && _engine.Status.Installed && _engine.Provider.CanStart) _ = _engine.Start();
                break;
            case "my.start": if (await _engine.Start() is { } problem) throw new LlmException(problem); break;
            case "my.catalog":
                var all = s.Provider == "lmstudio" ? ModelCatalog.LmStudio : ModelCatalog.Ollama;
                return new JsonArray([.. all.SelectMany(m => m.Sizes).Select(z => (JsonNode)z.PullName)]);
            case "my.pull":
                if (!_engine.Provider.CanDownload) throw new LlmException("This engine manages its own models.");
                if (_pull.Active) throw new LlmException("One download at a time.");
                if (Text("name").Length == 0) throw new LlmException("Type a model name first.");
                _pullResult = "";
                _ = _pull.Start(Text("name"));
                break;
            case "my.pullstop": _pull.Cancel(); break;
            case "my.install":
                if (_installing.Length > 0) break;
                _installing = "Starting the download...";
                _ = InstallEngine(s.Provider);
                break;
            case "my.shell": EngineInstaller.OpenShell(); break;
            case "my.system": s.System = Text("text"); _dirty = true; break;
            case "my.remember": _engine.Remember(Text("text")); break;
            case "my.forget": _state.Memories.Remove(Text("text")); _dirty = true; break;
            case "my.remote":
                s.Remote = on;
                _dirty = true;
                if (!on) _hub.Stop();
                else { if (await _hub.Start() is { } p2) throw new LlmException(p2); await _hub.NewCode(); }
                break;
            case "my.code": if (_hub.Enabled) await _hub.NewCode(); break;
            case "my.codeend": _hub.EndPairing(); break;
            case "my.answer": _ask?.TrySetResult(on); break;
            case "my.remove": if (_hub.Devices.FirstOrDefault(d => d.Id == Text("id")) is { } device) _hub.RemoveDevice(device); break;
            case "my.quit": _quit.TrySetResult("Quit was pressed"); return true;
            default: throw new LlmException("Unknown request.");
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

    private JsonObject Setup() => new()
    {
        ["provider"] = _state.Settings.Provider, ["name"] = _engine.Provider.Name, ["url"] = _state.Settings.CustomUrl, ["running"] = _engine.Status.Running,
        ["installed"] = _engine.Status.Installed, ["canStart"] = _engine.Provider.CanStart, ["canPull"] = _engine.Provider.CanDownload, ["get"] = _engine.Provider.InstallUrl,
        ["cmd"] = EngineInstaller.Command(_state.Settings.Provider), ["shell"] = EngineInstaller.Shell, ["installer"] = EngineInstaller.InstallerUrl(_state.Settings.Provider), ["installing"] = _installing,
        ["system"] = _state.Settings.System, ["memories"] = new JsonArray([.. _state.Memories.Select(m => (JsonNode)m)]),
        ["pull"] = _pull.Active ? new JsonObject { ["name"] = _pull.Name, ["percent"] = _pull.Percent, ["detail"] = _pull.Detail } : null, ["pulled"] = _pullResult,
        ["remote"] = _hub.Enabled, ["relay"] = _hub.RelayOnline, ["lan"] = _hub.LanUrl, ["code"] = _hub.Code, ["asking"] = _asking,
        ["until"] = _hub.CodeExpires is { } t ? (t - DateTime.Now).TotalSeconds : 0,
        ["devices"] = new JsonArray([.. _hub.Devices.Select(d => new JsonObject { ["id"] = d.Id, ["name"] = d.Name, ["info"] = d.Info })])
    };
}
