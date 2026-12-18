using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using Nova.Models;
using Nova.Services.Tools;

namespace Nova.Services;

/// <param name="Problem">Ha fut, de valami nem jó (pl. hibás API-kulcs), itt a szöveg.</param>
public record EngineStatus(bool Running, ModelInfo[] Models, bool Installed, string? Problem = null);

/// <summary>Egy letöltött modell.</summary>
public record ModelInfo(string Id, string Detail = "", double SizeGb = 0)
{
    public string SizeText => SizeGb > 0 ? $"{SizeGb:0.0} GB" : "";
    public string Summary => string.Join(", ", new[] { Detail, SizeText }.Where(s => s.Length > 0));
}

public record ChatChunk(string Content = "", string Thinking = "", int Tokens = 0, double TokensPerSecond = 0, IReadOnlyList<ToolCall>? Calls = null);
public record PullProgress(string Status, double Done = 0, double Total = 0);
/// <param name="Tools">A használható toolok. Üres: nincs tool.</param>
/// <param name="Rounds">Ebben a válaszban eddig lefuttatott toolok és eredményeik.</param>
public record ChatRequest(string Model, IReadOnlyList<ChatMessage> Messages, string System, double Temperature, int Context, bool Think,
    IReadOnlyList<ToolSpec>? Tools = null, IReadOnlyList<ToolRound>? Rounds = null);
public class LlmException(string message) : Exception(message);

/// <summary>Egy „motor”, ami a modelleket futtatja. Új szolgáltatóhoz ebből kell egy új osztály.</summary>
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

    /// <summary>Azok a modellek, amelyek nem tudnak toolt használni (a motor hibát adott rá).</summary>
    public HashSet<string> NoTools { get; } = [];

    public abstract Task<EngineStatus> StatusAsync();
    /// <summary>Elindítja a háttérben. Hiba esetén a hibaszöveg, siker esetén null.</summary>
    public virtual Task<string?> StartAsync() => Task.FromResult<string?>($"{Name} is not reachable at {BaseUrl}");
    public abstract IAsyncEnumerable<ChatChunk> ChatAsync(ChatRequest request, CancellationToken ct);
    public virtual IAsyncEnumerable<PullProgress> DownloadAsync(string model, CancellationToken ct) => throw new NotSupportedException();
    public virtual Task DeleteAsync(string model) => throw new NotSupportedException();

    /// <summary>Igaz, ha a modell ezen a gépen vagy a helyi hálózaton fut.</summary>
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

    // ---- közös segédek ----

    protected async Task<bool> WaitUntilRunning(int seconds)
    {
        for (int i = 0; i < seconds * 2; i++)
        {
            if ((await StatusAsync()).Running) return true;
            await Task.Delay(500);
        }
        return false;
    }

    /// <summary>A toolok leírása a kérésbe (az Ollama és az OpenAI is ezt a formát várja).</summary>
    protected static JsonArray ToolsJson(IReadOnlyList<ToolSpec> tools) => new([.. tools.Select(t => (JsonNode)new JsonObject
    {
        ["type"] = "function",
        ["function"] = new JsonObject { ["name"] = t.Name, ["description"] = t.Description, ["parameters"] = t.Parameters.DeepClone() }
    })]);

    /// <summary>A motor hibaüzenetéből: ez a modell nem tud toolt használni.</summary>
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

    /// <summary>A csatolt szöveges fájlokat az üzenet elé illeszti.</summary>
    protected static string FullText(ChatMessage m) => m.Files is { Count: > 0 } files
        ? string.Concat(files.Select(f => $"File: {f.Name}\n```\n{f.Text}\n```\n\n")) + m.Content
        : m.Content;

    protected static IEnumerable<string> ImagesBase64(ChatMessage m) =>
        m.ImagePaths.Select(p => Convert.ToBase64String(File.ReadAllBytes(p)));

    protected static bool HasSomething(ChatMessage m) => m.Content.Length > 0 || m.Files is { Count: > 0 } || m.Images is { Count: > 0 };
}
