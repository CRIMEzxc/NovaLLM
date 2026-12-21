using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using Nova.Models;
using Nova.Services.Tools;

namespace Nova.Services;

/// <summary>
/// The brain of the chat. The main window and remote devices both send messages through it,
/// so everything ends up in the same place, and you see on the PC what you type on your phone.
/// All of its calls happen on the UI thread.
/// </summary>
public class ChatEngine
{
    private readonly Dictionary<Chat, CancellationTokenSource> _running = [];
    private bool _starting;

    /// <summary>It may ask for tools this many times within one answer, then it has to answer.</summary>
    public const int MaxToolRounds = 6;

    public AppState State { get; }
    public LlmProvider Provider { get; private set; }
    public ToolRegistry Tools { get; }
    /// <summary>Asks you whether a tool may run. If not set, tools that need permission don't run.</summary>
    public Func<Tool, ToolStep, Task<bool>>? AskTool { get; set; }
    public EngineStatus Status { get; private set; } = new(false, [], true);
    public bool IsStarting => _starting;

    /// <summary>New/deleted/renamed chat.</summary>
    public event Action? ListChanged;
    /// <summary>New message, or an answer started/finished.</summary>
    public event Action<Chat>? ChatChanged;
    /// <summary>A new piece of an answer in progress.</summary>
    public event Action<Chat, ChatMessage>? Streaming;
    public event Action? StatusChanged;
    public event Action? SaveNeeded;
    /// <summary>An answer is finished (with text).</summary>
    public event Action<Chat, ChatMessage>? Answered;
    /// <summary>It remembered something in long-term memory.</summary>
    public event Action<string>? Remembered;

    public ChatEngine(AppState state)
    {
        State = state;
        Provider = LlmProvider.Create(state.Settings);
        Tools = new ToolRegistry(state.Settings);
    }

    public bool AnyBusy => _running.Count > 0;
    public string[] ModelIds => [.. Status.Models.Select(m => m.Id)];

    // ==================== motor ====================

    public async Task UseProvider()
    {
        Provider = LlmProvider.Create(State.Settings);
        Status = new EngineStatus(false, [], true);
        StatusChanged?.Invoke();
        await Refresh();
    }

    public async Task Refresh()
    {
        var provider = Provider;
        var now = await provider.StatusAsync();
        if (provider != Provider) return;                             // you switched providers meanwhile
        if (!now.Running && AnyBusy && Status.Running) return;        // it may respond slowly while answering, it is still running
        Status = now;
        if (now.Models.Length > 0 && !ModelIds.Contains(State.Settings.Model))
            State.Settings.Model = now.Models[0].Id;
        StatusChanged?.Invoke();
    }

    /// <summary>The error text on failure, null on success.</summary>
    public async Task<string?> Start()
    {
        if (_starting)
        {
            while (_starting) await Task.Delay(200); // already starting: wait for it
            return Status.Running ? null : $"{Provider.Name} is offline.";
        }
        _starting = true;
        StatusChanged?.Invoke();
        var problem = await Provider.StartAsync();
        _starting = false;
        await Refresh();
        return problem;
    }

    // ==================== chats ====================

    public Chat? Find(string? id) => State.Chats.FirstOrDefault(c => c.Id == id);

    public IEnumerable<Chat> Sorted => State.Chats.OrderByDescending(c => c.Pinned).ThenByDescending(c => c.Updated);

    public Chat Create()
    {
        var chat = new Chat();
        State.Chats.Add(chat);
        ListChanged?.Invoke();
        SaveNeeded?.Invoke();
        return chat;
    }

    /// <summary>A new chat that starts with an answer from NovaLLM (e.g. the morning briefing). You can go on from there.</summary>
    public Chat AddNote(string title, string text)
    {
        var chat = new Chat { Title = title };
        chat.Messages.Add(new ChatMessage { Role = "assistant", Content = text });
        State.Chats.Add(chat);
        chat.Touch();
        ListChanged?.Invoke();
        ChatChanged?.Invoke(chat);
        SaveNeeded?.Invoke();
        return chat;
    }

    public void Delete(Chat chat)
    {
        Stop(chat);
        State.Chats.Remove(chat);
        if (State.Active == chat.Id) State.Active = null;
        StateStore.DeleteImages(chat);
        ListChanged?.Invoke();
        ChatChanged?.Invoke(chat);
        SaveNeeded?.Invoke();
    }

    public void Rename(Chat chat, string title)
    {
        title = title.Trim();
        if (title.Length == 0) return;
        chat.Title = title.Length > 120 ? title[..120] : title;
        ListChanged?.Invoke();
        SaveNeeded?.Invoke();
    }

    public void TogglePin(Chat chat)
    {
        chat.Pinned = !chat.Pinned;
        ListChanged?.Invoke();
        SaveNeeded?.Invoke();
    }

    // ==================== messages ====================

    public Task Send(Chat chat, string text, List<string>? images = null, List<AttachedFile>? files = null)
    {
        text = text.Trim().Replace("\r\n", "\n");
        if (chat.IsBusy || text.Length == 0 && images is not { Count: > 0 } && files is not { Count: > 0 }) return Task.CompletedTask;
        if (Memory.Find(text) is { } fact) Remember(fact);
        chat.Messages.Add(new ChatMessage
        {
            Role = "user", Content = text, IsFresh = true,
            Images = images is { Count: > 0 } ? images : null, Files = files is { Count: > 0 } ? files : null
        });
        if (chat.Messages.Count == 1)
        {
            var title = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (title.Length == 0) title = files is { Count: > 0 } ? files[0].Name : "Image";
            chat.Title = title.Length > 42 ? title[..42] : title;
        }
        chat.Touch();
        ListChanged?.Invoke();
        return Generate(chat);
    }

    public void Remember(string fact)
    {
        fact = fact.Trim();
        if (fact.Length == 0 || State.Memories.Contains(fact)) return;
        if (State.Memories.Count >= Memory.MaxItems) State.Memories.RemoveAt(0); // the oldest one goes
        State.Memories.Add(fact.Length > Memory.MaxLength ? fact[..Memory.MaxLength] : fact);
        SaveNeeded?.Invoke();
        Remembered?.Invoke(fact);
    }

    public Task Regenerate(Chat chat)
    {
        if (chat.IsBusy || chat.Messages.Count == 0) return Task.CompletedTask;
        if (!chat.Messages[^1].IsUser) chat.Messages.RemoveAt(chat.Messages.Count - 1);
        return Generate(chat);
    }

    /// <summary>Rewrites an earlier question: the messages after it are deleted and a new answer is made.</summary>
    public Task Edit(Chat chat, ChatMessage message, string text)
    {
        int i = chat.Messages.IndexOf(message);
        text = text.Trim();
        if (chat.IsBusy || i < 0 || !message.IsUser || text.Length == 0) return Task.CompletedTask;
        while (chat.Messages.Count > i + 1) chat.Messages.RemoveAt(chat.Messages.Count - 1);
        message.Content = text;
        return Generate(chat);
    }

    public void Stop(Chat chat)
    {
        if (_running.TryGetValue(chat, out var cts)) cts.Cancel();
    }

    public void StopAll()
    {
        foreach (var cts in _running.Values.ToList()) cts.Cancel();
    }

    private async Task Generate(Chat chat)
    {
        var answer = new ChatMessage { Role = "assistant", IsLive = true, IsFresh = true };
        using var cts = new CancellationTokenSource();
        _running[chat] = cts;
        chat.IsBusy = true;
        var history = chat.Messages.ToList();
        chat.Messages.Add(answer);
        ChatChanged?.Invoke(chat);
        SaveNeeded?.Invoke(); // your question is kept even if you close the program meanwhile

        var content = new StringBuilder();
        var thinking = new StringBuilder();
        int tokens = 0;
        double speed = 0;
        void Flush()
        {
            answer.Thinking = thinking.ToString();
            answer.Content = content.ToString();
            Streaming?.Invoke(chat, answer);
        }

        var model = "";
        var toolNote = "";
        try
        {
            if (State.Settings.WorkMode && !Provider.IsLocal)
                throw new LlmException($"Work mode is on: NovaLLM only uses engines on this computer or its network, and {Provider.BaseUrl} is outside. Turn work mode off in Settings, or pick Ollama or LM Studio.");
            if (!Status.Running && await Start() is { } problem) throw new LlmException(problem);
            cts.Token.ThrowIfCancellationRequested();
            var s = State.Settings;
            model = s.Model;
            if (!ModelIds.Contains(model)) throw new LlmException("There is no model yet. Open the model library and download one.");

            long last = 0;
            var system = Memory.Compose(s.System, State.Memories);
            var tools = Tools.Specs;
            var rounds = new List<ToolRound>();
            for (int round = 0; ; round++)
            {
                var calls = new List<ToolCall>();
                var said = new StringBuilder();
                // In the last round we don't offer tools: it has to answer then.
                var request = new ChatRequest(model, history, system, s.Temperature, s.NumCtx, s.Think, round < MaxToolRounds ? tools : null, rounds);
                await foreach (var chunk in Provider.ChatAsync(request, cts.Token))
                {
                    content.Append(chunk.Content);
                    said.Append(chunk.Content);
                    thinking.Append(chunk.Thinking);
                    if (chunk.Calls is { Count: > 0 }) calls.AddRange(chunk.Calls);
                    if (chunk.Tokens > 0) (tokens, speed) = (chunk.Tokens, chunk.TokensPerSecond);
                    // For long answers we redraw less often, so it doesn't stutter.
                    if (Environment.TickCount64 - last < (content.Length > 6000 ? 250 : 60)) continue;
                    Flush();
                    last = Environment.TickCount64;
                }
                if (calls.Count == 0) break;
                if (content.Length > 0 && content[^1] != '\n') content.Append("\n\n");
                Flush();
                var results = new List<string>();
                foreach (var call in calls) results.Add(await RunTool(chat, answer, call, cts.Token));
                rounds.Add(new ToolRound(said.ToString(), calls, results));
            }
            if (tools.Count > 0 && Provider.NoTools.Contains(model)) toolNote = ", this model can't use tools";
        }
        catch (OperationCanceledException) { /* Stop gomb */ }
        catch (Exception e) when (e is LlmException or HttpRequestException or IOException)
        {
            answer.Error = e.Message;
        }

        Flush();
        answer.IsLive = false;
        if (answer.HasText) answer.Stats = model + (tokens > 0 ? $", {tokens} tokens" : "") + (speed > 0 ? $", {speed:0.#} tokens/s" : "") + toolNote;
        foreach (var step in answer.Tools ?? []) if (step.IsRunning) step.Status = "error"; // you stopped it meanwhile
        _running.Remove(chat);
        chat.IsBusy = false;
        if (!answer.HasText && !answer.HasThinking && !answer.HasError) chat.Messages.Remove(answer);
        chat.Touch();
        ListChanged?.Invoke();
        ChatChanged?.Invoke(chat);
        if (answer.HasText && !answer.HasError) Answered?.Invoke(chat, answer);
        SaveNeeded?.Invoke();
    }

    /// <summary>Runs a tool the model asked for. The result (or the error) goes back to the model as text.</summary>
    private async Task<string> RunTool(Chat chat, ChatMessage answer, ToolCall call, CancellationToken ct)
    {
        var tool = Tools.Find(call.Name);
        var step = new ToolStep { Name = call.Name, Title = tool?.Title ?? call.Name, Detail = tool?.Describe(call.Args) ?? "" };
        answer.AddTool(step);
        Streaming?.Invoke(chat, answer);
        string result;
        if (tool is null || !Tools.IsOn(tool) || !State.Settings.UseTools)
        {
            step.Status = "error";
            result = $"There is no tool called \"{call.Name}\". Answer without it.";
        }
        else if (!Tools.IsTrusted(tool) && !(AskTool is { } ask && await ask(tool, step)))
        {
            step.Status = "denied";
            result = AskTool is null
                ? "This tool needs the user's permission, which can only be given in the NovaLLM window on the PC. Tell the user."
                : "The user did not allow this. Don't try it again; answer without it.";
        }
        else
        {
            try
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(TimeSpan.FromMinutes(3));
                result = await tool.RunAsync(call.Args, limit.Token);
                step.Status = "done";
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                step.Status = "error";
                result = "The tool took too long and was stopped.";
            }
            catch (Exception e) when (e is ToolException or HttpRequestException or IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
            {
                step.Status = "error";
                result = "The tool failed: " + e.Message;
            }
        }
        step.Result = Tool.Trim(result, 4000);
        Streaming?.Invoke(chat, answer);
        return Tool.Trim(result, 12000);
    }

    /// <summary>The chat as markdown, for saving.</summary>
    public static string ToMarkdown(Chat chat)
    {
        var sb = new StringBuilder($"# {chat.Title}\n\n");
        foreach (var m in chat.Messages)
        {
            sb.Append(m.IsUser ? "## You\n\n" : "## NovaLLM\n\n");
            foreach (var f in m.Files ?? []) sb.Append($"(attached: {f.Name})\n\n");
            if (m.Images is { Count: > 0 }) sb.Append($"({m.Images.Count} image)\n\n");
            sb.Append(m.IsUser ? m.Content : m.Text).Append("\n\n");
        }
        return sb.ToString();
    }
}
