using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using Nova.Models;
using Nova.Services.Tools;

namespace Nova.Services;

/// <param name="Problem">If it runs but something is wrong (e.g. a bad API key), the text is here.</param>
public record EngineStatus(bool Running, ModelInfo[] Models, bool Installed, string? Problem = null);

/// <summary>A downloaded model.</summary>
public record ModelInfo(string Id, string Detail = "", double SizeGb = 0)
{
    public string SizeText => SizeGb > 0 ? $"{SizeGb:0.0} GB" : "";
    public string Summary => string.Join(", ", new[] { Detail, SizeText }.Where(s => s.Length > 0));
}

public record ChatChunk(string Content = "", string Thinking = "", int Tokens = 0, double TokensPerSecond = 0, IReadOnlyList<ToolCall>? Calls = null);
public record PullProgress(string Status, double Done = 0, double Total = 0);
/// <param name="Tools">The tools it may use. Empty: no tools.</param>
/// <param name="Rounds">Tools run so far in this answer, with their results.</param>
public record ChatRequest(string Model, IReadOnlyList<ChatMessage> Messages, string System, double Temperature, int Context, bool Think,
    IReadOnlyList<ToolSpec>? Tools = null, IReadOnlyList<ToolRound>? Rounds = null);
public class LlmException(string message) : Exception(message);

/// <summary>An "engine" that runs the models. A new provider needs a new class from this.</summary>
public abstract class LlmProvider
{
    protected static readonly HttpClient Http = new(new SocketsHttpHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string BaseUrl { get; }
    public virtual bool CanStart => false;
    public virtual bool CanDownload => false;
    public virtual bool CanDelete => false;
    public virtual string InstallUrl => "";

    /// <summary>Models that can't use tools (the engine returned an error for it).</summary>
    public HashSet<string> NoTools { get; } = [];

    public abstract Task<EngineStatus> StatusAsync();
    /// <summary>Starts it in the background. The error text on failure, null on success.</summary>
    public virtual Task<string?> StartAsync() => Task.FromResult<string?>($"{Name} is not reachable at {BaseUrl}");
    public abstract IAsyncEnumerable<ChatChunk> ChatAsync(ChatRequest request, CancellationToken ct);
    public virtual IAsyncEnumerable<PullProgress> DownloadAsync(string model, CancellationToken ct) => throw new NotSupportedException();
    public virtual Task DeleteAsync(string model) => throw new NotSupportedException();

    /// <summary>True if the model runs on this computer or on the local network.</summary>
    public bool IsLocal
    {
        get
        {
            if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var u)) return false;
            if (u.IsLoopback || !u.Host.Contains('.')) return true;
            if (!IPAddress.TryParse(u.Host, out var ip)) return u.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase);
            var b = ip.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32);
        }
    }

    public static LlmProvider Create(AppSettings s) => s.Provider switch
    {
        "lmstudio" => new LmStudioProvider(),
        "custom" => new OpenAiProvider(s.CustomUrl, StateStore.UnprotectText(s.CustomKey)),
        _ => new OllamaProvider()
    };

    // ---- shared helpers ----

    protected async Task<bool> WaitUntilRunning(int seconds)
    {
        for (int i = 0; i < seconds * 2; i++)
        {
            if ((await StatusAsync()).Running) return true;
            await Task.Delay(500);
        }
        return false;
    }

    /// <summary>The tool descriptions for the request (both Ollama and OpenAI expect this format).</summary>
    protected static JsonArray ToolsJson(IReadOnlyList<ToolSpec> tools) => new([.. tools.Select(t => (JsonNode)new JsonObject
    {
        ["type"] = "function",
        ["function"] = new JsonObject { ["name"] = t.Name, ["description"] = t.Description, ["parameters"] = t.Parameters.DeepClone() }
    })]);

    /// <summary>From the engine's error message: this model can't use tools.</summary>
    protected static bool SaysNoTools(string msg) => msg.Contains("tool", StringComparison.OrdinalIgnoreCase)
        && (msg.Contains("support", StringComparison.OrdinalIgnoreCase) || msg.Contains("not ", StringComparison.OrdinalIgnoreCase) || msg.Contains("invalid", StringComparison.OrdinalIgnoreCase));

    protected static JsonObject ParseArgs(JsonNode? node)
    {
        if (node is JsonObject o) return (JsonObject)o.DeepClone();
        if (node is JsonValue v && v.TryGetValue(out string? s) && s.Trim().Length > 0)
            try { if (JsonNode.Parse(s) is JsonObject p) return p; } catch (System.Text.Json.JsonException) { }
        return [];
    }

    protected static StringContent JsonBody(JsonNode node) => new(node.ToJsonString(), Encoding.UTF8, "application/json");

    protected static string ErrorText(string body, HttpStatusCode code)
    {
        try
        {
            var e = JsonNode.Parse(body)?["error"];
            var text = e is JsonObject o ? (string?)o["message"] : e?.ToString();
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        catch (Exception) { /* nem JSON volt */ }
        return body is { Length: > 0 and < 400 } && !body.TrimStart().StartsWith('<') ? body : $"The server answered with error {(int)code}.";
    }

    /// <summary>Puts the attached text files in front of the message.</summary>
    protected static string FullText(ChatMessage m) => m.Files is { Count: > 0 } files
        ? string.Concat(files.Select(f => $"File: {f.Name}\n```\n{f.Text}\n```\n\n")) + m.Content
        : m.Content;

    protected static IEnumerable<string> ImagesBase64(ChatMessage m) =>
        m.ImagePaths.Select(p => Convert.ToBase64String(File.ReadAllBytes(p)));

    protected static bool HasSomething(ChatMessage m) => m.Content.Length > 0 || m.Files is { Count: > 0 } || m.Images is { Count: > 0 };
}
