using System.Text.Json.Nodes;

namespace Nova.Services.Tools;

/// <summary>Amit a modell meg akar hívni: melyik toolt, milyen adatokkal.</summary>
public record ToolCall(string Id, string Name, JsonObject Args);

/// <summary>Egy tool leírása a modellnek (név, mire jó, milyen adatot vár: JSON Schema).</summary>
public record ToolSpec(string Name, string Description, JsonObject Parameters);

/// <summary>Egy kör: a modell toolokat kért, mi lefuttattuk őket. A következő kérdésnél ezt is látja.</summary>
public record ToolRound(string Content, IReadOnlyList<ToolCall> Calls, IReadOnlyList<string> Results);

/// <summary>
/// Egy eszköz, amit a modell használhat. Beépített, vagy egy plugin hozza (lásd PluginTool).
/// A Name csak angol kisbetű, szám és aláhúzás lehet, mert a modellek így várják.
/// </summary>
public abstract class Tool
{
    /// <summary>Gépi név, pl. "get_time".</summary>
    public abstract string Name { get; }
    /// <summary>Emberi név a beállításokban, pl. "Clock".</summary>
    public abstract string Title { get; }
    /// <summary>Mit csinál: a modell ebből dönti el, mikor hívja.</summary>
    public abstract string Description { get; }
    /// <summary>A várt adatok JSON Schema formában.</summary>
    public virtual JsonObject Parameters => new() { ["type"] = "object", ["properties"] = new JsonObject() };
    /// <summary>Igaz, ha minden futás előtt meg kell kérdezni téged.</summary>
    public virtual bool Confirm => false;
    /// <summary>Honnan jön: "Built in", vagy a plugin neve.</summary>
    public virtual string Source => "Built in";
    /// <summary>A pluginok alapból ki vannak kapcsolva, amíg be nem kapcsolod őket.</summary>
    public virtual bool OnByDefault => true;

    /// <summary>Lefuttatja, és szövegként visszaadja az eredményt a modellnek.</summary>
    public abstract Task<string> RunAsync(JsonObject args, CancellationToken ct);

    /// <summary>Rövid szöveg a felületre, pl. "Budapest".</summary>
    public virtual string Describe(JsonObject args) =>
        string.Join(", ", args.Select(kv => kv.Value is JsonValue v ? v.ToString() : kv.Value?.ToJsonString() ?? "").Where(s => s.Length > 0)) is var s && s.Length > 90 ? s[..90] + "..." : s;

    public ToolSpec Spec => new(Name, Description, (JsonObject)Parameters.DeepClone());

    // ---- segédek a paraméterekhez ----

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

    /// <summary>A túl hosszú eredményt levágja, hogy ne teljen meg a modell memóriája.</summary>
    public static string Trim(string text, int max) => text.Length <= max ? text : text[..max] + $"\n[... cut, {text.Length - max} more characters]";
}

/// <summary>Hiba, amit a modellnek is elmondunk (pl. hiányzó adat).</summary>
public class ToolException(string message) : Exception(message);
