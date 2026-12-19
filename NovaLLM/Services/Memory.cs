using System.Text.RegularExpressions;

namespace Nova.Services;

/// <summary>
/// Long-term memory: what you ask it to remember ("Remember that...") it knows in every chat.
/// It stays in state.json, on your computer.
/// </summary>
public static partial class Memory
{
    public const int MaxItems = 100, MaxLength = 300;

    /// <summary>If the message asks to remember something, returns what to remember.</summary>
    public static string? Find(string message)
    {
        var m = Request().Match(message.Trim());
        if (!m.Success) return null;
        var text = m.Groups["what"].Value.Trim();
        return text.Length < 3 ? null : text.Length > MaxLength ? text[..MaxLength] : text;
    }

    /// <summary>Puts the remembered things at the end of the system message.</summary>
    public static string Compose(string system, IReadOnlyCollection<string> facts) => facts.Count == 0 ? system
        : system + "\n\nFacts the user asked you to remember. Use them when they are relevant, and don't list them unless asked:\n"
            + string.Join("\n", facts.Select(f => "- " + f.ReplaceLineEndings(" ")));

    [GeneratedRegex(@"^(?:jegyezd\s+meg|ne\s+felejtsd\s+el|emlékezz\s+(?:rá|arra)|remember|don'?t\s+forget|memorize)\b\s*[,:]?\s*(?:hogy|that)?\b\s*[,:]?\s*(?<what>\S.*)$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Request();
}
