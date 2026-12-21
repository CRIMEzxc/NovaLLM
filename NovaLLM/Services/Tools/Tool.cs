using System.Text.Json.Nodes;

namespace Nova.Services.Tools;

/// <summary>What the model wants to call: which tool, with what data.</summary>
public record ToolCall(string Id, string Name, JsonObject Args);

/// <summary>A tool's description for the model (name, what it's for, what data it expects: JSON Schema).</summary>
public record ToolSpec(string Name, string Description, JsonObject Parameters);

/// <summary>One round: the model asked for tools, we ran them. It sees this at the next question too.</summary>
public record ToolRound(string Content, IReadOnlyList<ToolCall> Calls, IReadOnlyList<string> Results);

/// <summary>
/// A tool the model can use. Built in, or brought by a plugin (see PluginTool).
/// The Name may only be lowercase English letters, digits and underscores, because that's what models expect.
/// </summary>
public abstract class Tool
{
    /// <summary>Machine name, e.g. "get_time".</summary>
    public abstract string Name { get; }
    /// <summary>Human name in the settings, e.g. "Clock".</summary>
    public abstract string Title { get; }
    /// <summary>What it does: the model decides from this when to call it.</summary>
    public abstract string Description { get; }
    /// <summary>The expected data in JSON Schema form.</summary>
    public virtual JsonObject Parameters => new() { ["type"] = "object", ["properties"] = new JsonObject() };
    /// <summary>True if you have to be asked before every run.</summary>
    public virtual bool Confirm => false;
    /// <summary>Where it comes from: "Built in", or the plugin's name.</summary>
    public virtual string Source => "Built in";
    /// <summary>True if it uses the internet (it is off in work mode).</summary>
    public virtual bool Internet => false;
    /// <summary>Plugins are off by default until you turn them on.</summary>
    public virtual bool OnByDefault => true;

    /// <summary>Runs it and returns the result to the model as text.</summary>
    public abstract Task<string> RunAsync(JsonObject args, CancellationToken ct);

    /// <summary>Short text for the interface, e.g. "Budapest".</summary>
    public virtual string Describe(JsonObject args) =>
        string.Join(", ", args.Select(kv => kv.Value is JsonValue v ? v.ToString() : kv.Value?.ToJsonString() ?? "").Where(s => s.Length > 0)) is var s && s.Length > 90 ? s[..90] + "..." : s;

    public ToolSpec Spec => new(Name, Description, (JsonObject)Parameters.DeepClone());

    // ---- helpers for the parameters ----

    protected static JsonObject Schema(params (string Name, string Type, string Description, bool Required)[] props)
    {
        var p = new JsonObject();
        foreach (var x in props) p[x.Name] = new JsonObject { ["type"] = x.Type, ["description"] = x.Description };
        var o = new JsonObject { ["type"] = "object", ["properties"] = p };
        var req = props.Where(x => x.Required).Select(x => (JsonNode)x.Name).ToArray();
        if (req.Length > 0) o["required"] = new JsonArray(req);
        return o;
    }

    protected static string Str(JsonObject args, string name) => args[name] switch
    {
        JsonValue v when v.TryGetValue(out string? s) => s ?? "",
        null => "",
        var n => n.ToJsonString()
    };

    protected static double? Num(JsonObject args, string name) => args[name] switch
    {
        JsonValue v when v.TryGetValue(out double d) => d,
        JsonValue v when v.TryGetValue(out string? s) && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) => d,
        _ => null
    };

    /// <summary>Cuts a result that is too long, so the model's memory doesn't fill up.</summary>
    public static string Trim(string text, int max) => text.Length <= max ? text : text[..max] + $"\n[... cut, {text.Length - max} more characters]";
}

/// <summary>An error we also tell the model (e.g. missing data).</summary>
public class ToolException(string message) : Exception(message);
