using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Nova.Services;

/// <summary>Egy méret (változat) egy modellből, gombként jelenik meg.</summary>
/// <param name="PullName">Ezt kell letölteni.</param>
/// <param name="Gb">Letöltési méret. Ha becslés, az IsEstimate igaz.</param>
public record ModelSize(string PullName, string Label, double Gb, bool IsEstimate)
{
    public string Text => Gb > 0 ? $"{Label}  {(IsEstimate ? "~" : "")}{(Gb < 10 ? $"{Gb:0.0}" : $"{Gb:0}")} GB" : Label;
    /// <summary>0: kényelmesen elfér, 1: szűkös, 2: nem fér a memóriába, -1: nem tudjuk.</summary>
    public int Fit => Gb <= 0 ? -1 : Gb * 1.25 < ModelCatalog.MemoryGb * 0.6 ? 0 : Gb * 1.1 < ModelCatalog.MemoryGb * 0.9 ? 1 : 2;
    public string Hint => Fit switch
    {
        0 => $"Download {PullName}. It should fit this PC.",
        1 => $"Download {PullName}. Tight fit: it may run slowly.",
        2 => $"Download {PullName}. Probably too big for the {ModelCatalog.MemoryGb:0} GB of memory in this PC.",
        _ => $"Download {PullName}"
    };
}

/// <summary>Egy modellcsalád a könyvtárban.</summary>
public class CatalogModel
{
    public string Name { get; }
    public string Caps { get; }
    public double MillionPulls { get; }
    public ModelSize[] Sizes { get; }
    public bool Vision => Caps.Contains('v');
    public bool Tools => Caps.Contains('t');
    public bool Reasoning => Caps.Contains('r');
    public bool Audio => Caps.Contains('a');
    public string Popularity { get; }

    /// <summary>Ollama-könyvtár: a letöltési méretet a paraméterszámból becsüljük.</summary>
    public CatalogModel(string name, string caps, double pulls, string[] tags, string kind)
    {
        (Name, Caps, MillionPulls) = (name, caps, pulls);
        Popularity = pulls >= 1 ? $"{pulls:0.#}M downloads" : pulls > 0 ? $"{pulls * 1000:0}K downloads" : "";
        Sizes = tags.Length == 0 ? [new(name, "Download", 0, false)]
            : tags.Select(t => new ModelSize($"{name}:{t}", t, ModelCatalog.EstimateGb(t), true)).ToArray();
    }

    /// <summary>LM Studio vagy Hugging Face: egyetlen letölthető elem.</summary>
    public CatalogModel(string name, string caps, string popularity, ModelSize size) =>
        (Name, Caps, Popularity, Sizes) = (name, caps, popularity, [size]);
}

public static partial class ModelCatalog
{
    private static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(12) };

    /// <summary>A gép memóriája GB-ban.</summary>
    public static double MemoryGb { get; } = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1e9;

    public static IReadOnlyList<CatalogModel> Ollama { get; } = Lines("models-ollama.txt")
        .Select(p => new CatalogModel(p[0], p[2], Num(p[3]), p[1].Split(',', StringSplitOptions.RemoveEmptyEntries), "ollama")).ToArray();

    public static IReadOnlyList<CatalogModel> LmStudio { get; } = Lines("models-lmstudio.txt")
        .Select(p => new CatalogModel(p[0], p[2], "", new ModelSize(p[0], "Download", Num(p[1]), false))).ToArray();

    /// <summary>Élő keresés a Hugging Face GGUF-modelljei között (ezrek). Csak a keresőszót küldi el.</summary>
    public static async Task<CatalogModel[]> SearchHuggingFace(string query, string provider, CancellationToken ct)
    {
        var url = $"{HuggingFace}/api/models?filter=gguf&sort=downloads&direction=-1&limit=60&search={Uri.EscapeDataString(query)}";
        var list = JsonNode.Parse(await Web.GetStringAsync(url, ct)) as JsonArray ?? [];
        return list.Where(m => (bool?)m?["private"] != true && (string?)m?["id"] is { Length: > 0 }).Select(m =>
        {
            var id = (string)m!["id"]!;
            var tag = (string?)m["pipeline_tag"] ?? "";
            var downloads = (double?)m["downloads"] ?? 0;
            var pull = provider == "lmstudio" ? "https://huggingface.co/" + id : "hf.co/" + id;
            return new CatalogModel(id, tag.StartsWith("image-text") ? "v" : "",
                downloads >= 1e6 ? $"{downloads / 1e6:0.#}M downloads" : $"{downloads / 1e3:0}K downloads",
                new ModelSize(pull, "Download", 0, false));
        }).ToArray();
    }

    public static string HuggingFace { get; } = Environment.GetEnvironmentVariable("NOVA_HF_URL") ?? "https://huggingface.co";

    /// <summary>Q4-es tömörítésnél nagyjából 0,6 GB jut egymilliárd paraméterre, plusz egy kis állandó rész.</summary>
    public static double EstimateGb(string tag)
    {
        var m = SizeTag().Match(tag);
        if (!m.Success) return 0;
        double experts = m.Groups["x"].Success ? Num(m.Groups["x"].Value) : 1;
        double billions = experts * Num(m.Groups["n"].Value) * (m.Groups["u"].Value == "m" ? 0.001 : 1);
        if (m.Groups["e"].Success) billions *= 2; // Gemma „e2b/e4b”: a valós méret nagyjából a duplája
        return billions * 0.6 + 0.2;
    }

    private static IEnumerable<string[]> Lines(string file)
    {
        using var stream = typeof(ModelCatalog).Assembly.GetManifestResourceStream("assets/" + file);
        if (stream is null) return [];
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('|')).ToArray();
    }

    private static double Num(string s) => double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;

    [GeneratedRegex(@"^(?<e>e)?(?:(?<x>\d+)x)?(?<n>[\d.]+)(?<u>[bm])$")] private static partial Regex SizeTag();
}
