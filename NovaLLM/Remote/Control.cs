using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Nova.Models;
using Nova.Services;
using Nova.Services.Tools;

namespace Nova.Remote;

/// <summary>
/// Everything the settings panel of the web page can change: engine and models, roles, tools and plugins,
/// memory and devices. The Mac version's own page and every connected phone use it.
/// It also asks for permission when the model wants to run a tool: in the window on the PC and on every
/// open page at the same time, and the first answer counts. So you can allow a tool from your phone too.
/// All of its calls happen on the UI thread.
/// </summary>
public sealed class Control
{
    private readonly ChatEngine _engine;
    private readonly Downloader _pull;
    private readonly Dictionary<string, (Tool Tool, ToolStep Step, TaskCompletionSource<bool> Done)> _asks = [];
    private string _pulled = "";

    public Control(ChatEngine engine, Downloader pull)
    {
        (_engine, _pull) = (engine, pull);
        engine.AskTool = Ask;
        pull.PropertyChanged += (_, _) => Changed();
        pull.Finished += (name, problem) => { _pulled = problem ?? name + " is ready to use"; Changed(); };
        engine.Tools.Changed += Changed;
        engine.StatusChanged += Changed;
        Mail = new MailAssistant(engine);
        Mail.Changed += Save;
        Brief = new Briefing(engine);
        Brief.Changed += Save;
        Update.Changed += () => Push?.Invoke(new JsonObject { ["e"] = "update", ["u"] = UpdateState() });
        Update.Quit += () => (QuitApp ?? (() => Environment.Exit(0)))();
        _ = LookForUpdates();
    }

    /// <summary>A little after starting, then every 6 hours: is there a newer NovaLLM?</summary>
    private async Task LookForUpdates()
    {
        await Task.Delay(TimeSpan.FromSeconds(15));
        while (true)
        {
            if (Environment.GetEnvironmentVariable("NOVALLM_NO_UPDATE_CHECK") is null) await Update.Check();
            await Task.Delay(TimeSpan.FromHours(6));
        }
    }

    /// <summary>Updates NovaLLM itself (downloads the new version with progress, installs it, starts it again).</summary>
    public AppUpdater Update { get; } = new();

    /// <summary>How the app quits for an update (Windows: closes the window too). Default: the process ends.</summary>
    public Action? QuitApp { get; set; }

    public JsonObject UpdateState() => new()
    {
        ["current"] = AppUpdater.Current, ["available"] = Update.Available, ["notes"] = Update.Notes, ["phase"] = Update.Phase,
        ["got"] = Update.Got, ["total"] = Update.Total, ["error"] = Update.Error
    };

    /// <summary>The morning briefing, if you switched it on.</summary>
    public Briefing Brief { get; }

    /// <summary>Answers new e-mail by itself, if you switched it on.</summary>
    public MailAssistant Mail { get; }

    /// <summary>Set by the remote hub, so devices can be listed and removed.</summary>
    public RemoteHub? Hub { get; set; }

    /// <summary>Sends an event to every open page (the PC's own page and connected phones).</summary>
    public event Action<JsonObject>? Push;

    /// <summary>A setting changed: save, and refresh the window on the PC.</summary>
    public event Action? Edited;

    /// <summary>The permission dialog in the window on the PC (Windows). It is cancelled when a phone answers first.</summary>
    public Func<Tool, ToolStep, CancellationToken, Task<bool?>>? LocalAsk { get; set; }

    private void Changed() => Push?.Invoke(new JsonObject { ["e"] = "setup" });

    private void Save()
    {
        Edited?.Invoke();
        Changed();
    }

    // ==================== asking before a tool runs ====================

    private async Task<bool> Ask(Tool tool, ToolStep step)
    {
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _asks[id] = (tool, step, done);
        Push?.Invoke(new JsonObject { ["e"] = "ask", ["id"] = id });
        Changed();
        using var stop = new CancellationTokenSource();
        if (LocalAsk is { } local) _ = Local(local(tool, step, stop.Token));
        var first = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromMinutes(3)));
        stop.Cancel();
        _asks.Remove(id);
        Push?.Invoke(new JsonObject { ["e"] = "asked", ["id"] = id });
        Changed();
        return first == done.Task && done.Task.Result;

        async Task Local(Task<bool?> answer)
        {
            // null: nobody answered there; a phone can still answer
            try { if (await answer is bool yes) done.TrySetResult(yes); }
            catch (OperationCanceledException) { /* a phone answered first */ }
        }
    }

    // ==================== requests ====================

    /// <summary>Methods that only the PC's own page may call (not a phone).</summary>
    public static bool IsLocalOnly(string method) => method is "provider" or "updgo" or "updcancel";

    public async Task<JsonNode?> Handle(string method, JsonObject p)
    {
        string Text(string key) => p[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        bool On(string key = "on") => p[key] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        Tool FindTool() => _engine.Tools.Find(Text("name")) ?? throw new LlmException("This tool no longer exists. Press Reload.");
        var s = _engine.State.Settings;

        switch (method)
        {
            case "get": break;
            case "provider":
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
                Save();
                await _engine.UseProvider();
                if (!_engine.Status.Running && _engine.Status.Installed && _engine.Provider.CanStart) _ = _engine.Start();
                break;
            case "start":
                if (await _engine.Start() is { } problem) throw new LlmException(problem);
                break;
            case "catalog":
                var all = s.Provider == "lmstudio" ? ModelCatalog.LmStudio : ModelCatalog.Ollama;
                return new JsonArray([.. all.SelectMany(m => m.Sizes).Select(z => (JsonNode)z.PullName)]);
            case "pull":
                if (!_engine.Provider.CanDownload) throw new LlmException("This engine manages its own models.");
                if (_pull.Active) throw new LlmException("One download at a time.");
                if (Text("name").Length == 0) throw new LlmException("Type a model name first.");
                _pulled = "";
                _ = _pull.Start(Text("name"));
                break;
            case "pullstop": _pull.Cancel(); break;
            case "model":
                if (!_engine.ModelIds.Contains(Text("id"))) throw new LlmException("This model is not installed.");
                s.Model = Text("id");
                Save();
                break;
            case "think": s.Think = On(); Save(); break;
            case "system":
                if (Text("text").Length > 20_000) throw new LlmException("This is too long.");
                s.System = Text("text");
                Save();
                break;
            case "workmode":
                s.WorkMode = On();
                _engine.Tools.Reload();
                if (Hub is { Enabled: true } hub) { hub.Stop(); _ = hub.Start(); } // drop the relay connections now (work mode) or open them again
                Save();
                break;
            case "briefat": Brief.SetTime(Text("text")); break;
            case "briefnow": Brief.Now(); break;
            case "updcheck": await Update.Check(); return UpdateState();
            case "updgo": _ = Update.Update(); return UpdateState();
            case "updcancel": Update.Cancel(); return UpdateState();
            case "mailauto": Mail.SetMode(Text("text")); break;
            case "mailevery":
                if (p["value"] is not JsonValue mv || !mv.TryGetValue<int>(out var every) || every is < 1 or > 120) throw new LlmException("Pick between 1 and 120 minutes.");
                s.MailAutoEvery = every;
                Save();
                break;
            case "mailname": s.MailName = Text("text"); Save(); break;
            case "mailnow": Mail.Now(); break;
            case "temp":
                if (p["value"] is not JsonValue tv || !tv.TryGetValue<double>(out var t) || t is < 0 or > 2) throw new LlmException("Pick a value between 0 and 2.");
                s.Temperature = Math.Round(t, 2);
                Save();
                break;
            case "remember":
                if (Text("text").Length is 0 or > 300) throw new LlmException("Type something short to remember.");
                _engine.Remember(Text("text"));
                Save();
                break;
            case "forget": _engine.State.Memories.Remove(Text("text")); Save(); break;
            case "tools": s.UseTools = On(); Save(); break;
            case "tool": _engine.Tools.Set(FindTool(), On()); Save(); break;
            case "untrust": s.ToolsTrusted.Remove(Text("name")); Save(); break;
            case "reload": _engine.Tools.Reload(); Save(); break;
            case "run":
                var tool = FindTool();
                if (!_engine.Tools.IsOn(tool)) throw new LlmException("Turn this tool on first.");
                var args = p["args"] as JsonObject ?? [];
                try
                {
                    using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                    return new JsonObject { ["result"] = Tool.Trim(await tool.RunAsync((JsonObject)args.DeepClone(), limit.Token), 20_000) };
                }
                catch (OperationCanceledException) { throw new LlmException("The tool took too long and was stopped."); }
                catch (Exception e) when (e is ToolException or HttpRequestException or IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
                {
                    throw new LlmException(e.Message);
                }
            case "answer":
                if (_asks.TryGetValue(Text("id"), out var a))
                {
                    if (On() && On("always")) { _engine.Tools.Trust(a.Tool); Save(); }
                    a.Done.TrySetResult(On());
                }
                break;
            case "remove":
                if (Hub?.Devices.FirstOrDefault(d => d.Id == Text("id")) is { } device) Hub.RemoveDevice(device);
                break;
            case "asknew": s.AskNewDevices = On(); Save(); break;
            case "pinstall":
                try { _engine.Tools.Install(Text("name")); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { throw new LlmException("Could not install it: " + e.Message); }
                Save();
                break;
            case "premove":
                try { _engine.Tools.Remove(Text("name")); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new LlmException("Could not remove it: " + e.Message); }
                Save();
                break;
            case "pset":
                // name: the plugin, id: the setting, text: the value (an empty value removes it)
                if (_engine.Tools.Plugins.FirstOrDefault(x => x.Id == Text("name"))?.Settings.Any(x => x.Key == Text("id")) != true) throw new LlmException("Unknown setting.");
                _engine.Tools.SetSetting(Text("name"), Text("id"), p["text"] is JsonValue pv && pv.TryGetValue<string>(out var raw) ? raw : "");
                Save();
                break;
            default: throw new LlmException("Unknown request.");
        }
        return State();
    }

    public JsonObject State()
    {
        var s = _engine.State.Settings;
        var tools = _engine.Tools;
        return new JsonObject
        {
            ["provider"] = s.Provider, ["name"] = _engine.Provider.Name, ["url"] = s.CustomUrl, ["running"] = _engine.Status.Running,
            ["installed"] = _engine.Status.Installed, ["canStart"] = _engine.Provider.CanStart, ["canPull"] = _engine.Provider.CanDownload,
            ["get"] = _engine.Provider.InstallUrl, ["starting"] = _engine.IsStarting,
            ["model"] = s.Model, ["models"] = new JsonArray([.. _engine.ModelIds.Select(m => (JsonNode)m)]), ["think"] = s.Think, ["temp"] = s.Temperature,
            ["pull"] = _pull.Active ? new JsonObject { ["name"] = _pull.Name, ["percent"] = _pull.Percent, ["detail"] = _pull.Detail } : null, ["pulled"] = _pulled,
            ["system"] = s.System, ["personas"] = new JsonArray([.. Persona.All.Select(x => new JsonObject { ["name"] = x.Name, ["prompt"] = x.Prompt })]),
            ["memories"] = new JsonArray([.. _engine.State.Memories.Select(m => (JsonNode)m)]),
            ["useTools"] = s.UseTools,
            ["tools"] = new JsonArray([.. tools.All.Select(t => new JsonObject
            {
                ["name"] = t.Name, ["title"] = t.Title, ["desc"] = t.Description, ["source"] = t.Source, ["on"] = tools.IsOn(t),
                ["confirm"] = t.Confirm, ["trusted"] = t.Confirm && s.ToolsTrusted.Contains(t.Name), ["params"] = t.Parameters.DeepClone()
            })]),
            ["problems"] = new JsonArray([.. tools.Plugins.Where(x => x.Problem is not null).Select(x => (JsonNode)(x.Folder + ": " + x.Problem))]),
            ["asks"] = new JsonArray([.. _asks.Select(x => new JsonObject { ["id"] = x.Key, ["title"] = x.Value.Tool.Title, ["source"] = x.Value.Tool.Source, ["detail"] = x.Value.Step.Detail })]),
            ["gallery"] = new JsonArray([.. tools.Gallery().Select(g => new JsonObject
            {
                ["id"] = g.Id, ["name"] = g.Name, ["desc"] = g.Description, ["needs"] = g.Needs, ["installed"] = ToolRegistry.IsInstalled(g.Id)
            })]),
            ["setup"] = new JsonArray([.. tools.Plugins.Where(x => x.Problem is null && x.Settings.Count > 0).Select(x => new JsonObject
            {
                ["id"] = x.Id, ["name"] = x.Name, ["help"] = x.Help,
                ["settings"] = new JsonArray([.. x.Settings.Select(v => new JsonObject
                {
                    ["key"] = v.Key, ["label"] = v.Label, ["secret"] = v.Secret, ["help"] = v.Help,
                    ["set"] = tools.GetSetting(x.Id, v.Key) is { Length: > 0 },
                    ["value"] = v.Secret ? "" : tools.GetSetting(x.Id, v.Key) ?? ""
                })])
            })]),
            ["work"] = s.WorkMode, ["engineLocal"] = _engine.Provider.IsLocal,
            ["brief"] = new JsonObject { ["at"] = s.BriefAt, ["status"] = Brief.Status, ["ready"] = tools.Find("list_events") is not null },
            ["mail"] = new JsonObject
            {
                ["mode"] = s.MailAuto, ["every"] = Mail.Every, ["name"] = s.MailName, ["status"] = Mail.Status,
                ["ready"] = tools.Find("list_emails") is not null && tools.Find("draft_reply") is not null,
                ["log"] = new JsonArray([.. s.MailLog.Take(12).Select(x => (JsonNode)x)])
            },
            ["update"] = UpdateState(),
            ["askNew"] = s.AskNewDevices,
            ["devices"] = new JsonArray([.. (Hub?.Devices ?? []).Select(d => new JsonObject { ["id"] = d.Id, ["name"] = d.Name, ["info"] = d.Info })])
        };
    }
}
