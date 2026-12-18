using System.Text.RegularExpressions;

namespace Nova.Services;

/// <summary>
/// Hosszú távú memória: amit megjegyeztetsz vele („Jegyezd meg, hogy...”), azt minden beszélgetésben tudja.
/// A state.json fájlban marad, a gépeden.
/// </summary>
public static partial class Memory
{
    public const int MaxItems = 100, MaxLength = 300;

    /// <summary>Ha az üzenet megjegyzést kér, visszaadja, mit kell megjegyezni.</summary>
    public static string? Find(string message)
    {
        var m = Request().Match(message.Trim());
        if (!m.Success) return null;
        var text = m.Groups["what"].Value.Trim();
        return text.Length < 3 ? null : text.Length > MaxLength ? text[..MaxLength] : text;
    }

    /// <summary>A rendszerüzenet végére teszi a megjegyzett dolgokat.</summary>
    public static string Compose(string system, IReadOnlyCollection<string> facts) => facts.Count == 0 ? system
        : system + "\n\nFacts the user asked you to remember. Use them when they are relevant, and don't list them unless asked:\n"
            + string.Join("\n", facts.Select(f => "- " + f.ReplaceLineEndings(" ")));

    [GeneratedRegex(@"^(?:jegyezd\s+meg|ne\s+felejtsd\s+el|emlékezz\s+(?:rá|arra)|remember|don'?t\s+forget|memorize)\b\s*[,:]?\s*(?:hogy|that)?\b\s*[,:]?\s*(?<what>\S.*)$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Request();
}
