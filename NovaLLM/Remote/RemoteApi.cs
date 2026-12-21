using System.Text.Json.Nodes;
using System.Windows.Threading;
using Nova.Models;
using Nova.Services;

namespace Nova.Remote;

/// <summary>What a connected device may ask for. It doesn't matter whether the request comes over the internet or Wi-Fi.</summary>
public class RemoteApi
{
    private readonly ChatEngine _engine;
    /// <summary>The settings (the hub reads work mode from here).</summary>
    public Nova.Models.AppSettings Settings => _engine.State.Settings;
    private readonly Dispatcher _ui;
    private readonly List<Func<JsonObject, Task>> _watchers = [];
    private readonly Dictionary<ChatMessage, (Chat Chat, int Content, int Thinking)> _sent = [];
    private readonly HashSet<ChatMessage> _dirty = [];
    private readonly DispatcherTimer _timer;

    /// <summary>Settings, models, tools, memory and devices (the settings panel of the page).</summary>
    public Control Control { get; }

    public RemoteApi(ChatEngine engine, Dispatcher ui, Downloader pull)
    {
        (_engine, _ui) = (engine, ui);
        Control = new Control(engine, pull);
        Control.Push += Push;
        Control.Edited += () => SettingsEdited?.Invoke();
        // We send the answer in small batches, so there aren't too many messages.
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(140), DispatcherPriority.Normal, (_, _) => SendDeltas(), ui);
        engine.ListChanged += () => Push(new JsonObject { ["e"] = "list" });
        engine.StatusChanged += () => Push(Hello("status"));
        engine.Streaming += (chat, m) =>
        {
            if (_watchers.Count == 0) return;
            if (!_sent.ContainsKey(m)) _sent[m] = (chat, 0, 0);
            _dirty.Add(m);
        };
        engine.ChatChanged += chat =>
        {
            SendDeltas();
            foreach (var m in _sent.Where(p => p.Value.Chat == chat && !p.Key.IsLive).Select(p => p.Key).ToList()) _sent.Remove(m);
            Push(new JsonObject { ["e"] = "chat", ["id"] = chat.Id });
        };
    }

    /// <summary>Subscribe to changes. The returned action unsubscribes.</summary>
    public Action Watch(Func<JsonObject, Task> send)
    {
        _ui.Invoke(() => _watchers.Add(send));
        return () => _ui.InvokeAsync(() => _watchers.Remove(send));
    }

    private void Push(JsonObject message)
    {
        foreach (var w in _watchers.ToList()) _ = Quiet(w, (JsonObject)message.DeepClone());
        static async Task Quiet(Func<JsonObject, Task> send, JsonObject m) { try { await send(m); } catch (Exception) { /* the device disconnected meanwhile */ } }
    }

    private void SendDeltas()
    {
        foreach (var m in _dirty)
        {
            var (chat, c, t) = _sent[m];
            if (m.Content.Length > c || m.Thinking.Length > t)
                Push(new JsonObject { ["e"] = "delta", ["id"] = chat.Id, ["co"] = c, ["c"] = m.Content[c..], ["to"] = t, ["t"] = m.Thinking[t..] });
            _sent[m] = (chat, m.Content.Length, m.Thinking.Length);
        }
        _dirty.Clear();
    }

    public async Task<JsonNode?> Call(string method, JsonObject p)
    {
        if (!method.StartsWith("set.")) return await _ui.InvokeAsync(() => Handle(method, p)).Task;
        // A connected device may change the settings too, except the engine itself (that needs the PC).
        if (Control.IsLocalOnly(method[4..])) throw new LlmException("This can only be changed on the PC.");
        return await await _ui.InvokeAsync(() => Control.Handle(method[4..], p)).Task;
    }

    private JsonNode? Handle(string method, JsonObject p)
    {
        string Text(string key) => p[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        bool Flag(string key) => p[key] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        Chat Chat() => _engine.Find(Text("id")) ?? throw new LlmException("This chat no longer exists.");

        switch (method)
        {
            case "hello": return Hello("hello");
            case "chats": return new JsonArray([.. _engine.Sorted.Select(Brief)]);
            case "chat": return Full(Chat());
            case "send":
                var images = new List<string>();
                foreach (var b64 in (p["images"] as JsonArray ?? []).Take(4))
                {
                    var bytes = Convert.FromBase64String((string?)b64 ?? "");
                    // We only save real JPEGs.
                    if (bytes.Length is < 4 or > 6_000_000 || bytes[0] != 0xFF || bytes[1] != 0xD8) throw new LlmException("This picture cannot be used.");
                    images.Add(StateStore.SaveImage(bytes));
                }
                var text = Text("text");
                if (text.Length > 200_000) throw new LlmException("This message is too long.");
                if (text.Trim().Length == 0 && images.Count == 0) throw new LlmException("The message is empty.");
                var chat = _engine.Find(Text("id")) ?? _engine.Create();
                if (chat.IsBusy) throw new LlmException("NovaLLM is still answering in this chat.");
                _ = _engine.Send(chat, text, images);
                return new JsonObject { ["id"] = chat.Id };
            case "redo": _ = _engine.Regenerate(Chat()); return true;
            case "stop": _engine.Stop(Chat()); return true;
            case "delete": _engine.Delete(Chat()); return true;
            case "rename": _engine.Rename(Chat(), Text("title")); return true;
            case "model":
                if (!_engine.ModelIds.Contains(Text("id"))) throw new LlmException("This model is not installed.");
                _engine.State.Settings.Model = Text("id");
                SettingsChanged();
                return true;
            case "think":
                _engine.State.Settings.Think = Flag("on");
                SettingsChanged();
                return true;
            case "start": _ = _engine.Start(); return true;
            default: throw new LlmException("Unknown request.");
        }
    }

    /// <summary>Tells the main window that a device changed something.</summary>
    public event Action? SettingsEdited;

    private void SettingsChanged()
    {
        SettingsEdited?.Invoke();
        Push(Hello("status"));
    }

    private JsonObject Hello(string kind) => new()
    {
        ["e"] = kind, ["pc"] = Environment.MachineName, ["provider"] = _engine.Provider.Name, ["running"] = _engine.Status.Running,
        ["starting"] = _engine.IsStarting, ["model"] = _engine.State.Settings.Model, ["think"] = _engine.State.Settings.Think,
        ["models"] = new JsonArray([.. _engine.ModelIds.Select(m => (JsonNode)m)])
    };

    private static JsonObject Brief(Chat c) => new()
    {
        ["id"] = c.Id, ["title"] = c.Title, ["pinned"] = c.Pinned, ["updated"] = c.Updated, ["busy"] = c.IsBusy
    };

    private static JsonObject Full(Chat c)
    {
        var o = Brief(c);
        o["messages"] = new JsonArray([.. c.Messages.Select(m => new JsonObject
        {
            ["role"] = m.Role, ["content"] = m.Content, ["thinking"] = m.Thinking, ["error"] = m.Error, ["stats"] = m.Stats, ["live"] = m.IsLive,
            ["images"] = m.Images?.Count ?? 0, ["files"] = new JsonArray([.. (m.Files ?? []).Select(f => (JsonNode)f.Name)])
        })]);
        return o;
    }
}
