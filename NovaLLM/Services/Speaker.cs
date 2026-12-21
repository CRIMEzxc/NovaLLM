using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Nova.Services;

/// <summary>Reads aloud with Windows' own voices (SAPI). No internet needed.</summary>
public static partial class Speaker
{
    private static dynamic? _voice;

    public static bool IsSpeaking
    {
        get { try { return _voice is not null && (int)_voice.Status.RunningState == 2; } catch (Exception e) when (IsVoiceProblem(e)) { return false; } }
    }

    public static void Stop() { try { _voice?.Speak("", 3); } catch (Exception e) when (IsVoiceProblem(e)) { /* already went quiet */ } }

    /// <summary>The chosen voice names ("" = the nicest) and speed (-5 … 5). Set from the settings.</summary>
    public static string VoiceHu { get; set; } = "";
    public static string VoiceEn { get; set; } = "";
    public static int Rate { get; set; }

    /// <summary>The voices for a language ("hu" or "en"), nicest first, by name.</summary>
    public static List<string> Voices(string language)
    {
        var names = new List<string>();
        var code = language == "hu" ? "Language=40E" : "Language=409";
        foreach (var t in Tokens(code))
        {
            try { var n = (string)((dynamic)t).GetDescription(0); if (!names.Contains(n)) names.Add(n); }
            catch (Exception e) when (IsVoiceProblem(e)) { }
        }
        return [.. names.OrderByDescending(Score)];
    }

    private static int Score(string name) => (name.Contains("Natural", StringComparison.OrdinalIgnoreCase) ? 50 : 0)
        + (name.Contains("Online", StringComparison.OrdinalIgnoreCase) ? 10 : 0) - (name.Contains("Desktop", StringComparison.OrdinalIgnoreCase) ? 5 : 0);

    /// <summary>The voices of both lists (the newer OneCore one first).</summary>
    private static List<object> Tokens(string language)
    {
        var all = new List<object>();
        try
        {
            if (Type.GetTypeFromProgID("SAPI.SpObjectTokenCategory") is { } type)
            {
                dynamic list = Activator.CreateInstance(type)!;
                list.SetId(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices", false);
                dynamic found = list.EnumerateTokens(language, "");
                for (int i = 0; i < (int)found.Count; i++) all.Add(found.Item(i));
            }
        }
        catch (Exception e) when (IsVoiceProblem(e)) { }
        try
        {
            if (Type.GetTypeFromProgID("SAPI.SpVoice") is { } vt)
            {
                dynamic v = _voice ?? Activator.CreateInstance(vt)!;
                dynamic old = v.GetVoices(language, "");
                for (int i = 0; i < (int)old.Count; i++) all.Add(old.Item(i));
            }
        }
        catch (Exception e) when (IsVoiceProblem(e)) { }
        return all;
    }

    /// <summary>The error text on failure, null on success.</summary>
    public static string? Say(string markdown)
    {
        try
        {
            if (_voice is null)
            {
                if (Type.GetTypeFromProgID("SAPI.SpVoice") is not { } type) return "Windows has no voice installed";
                _voice = Activator.CreateInstance(type)!;
            }
            var text = Plain(markdown);
            bool hu = IsHungarian(text);
            var chosen = hu ? VoiceHu : VoiceEn;
            object? pick = null;
            if (chosen.Length > 0)
                foreach (var t in Tokens(hu ? "Language=40E" : "Language=409"))
                {
                    try { if ((string)((dynamic)t).GetDescription(0) == chosen) { pick = t; break; } }
                    catch (Exception e) when (IsVoiceProblem(e)) { }
                }
            if ((pick ?? FindVoice(hu ? "Language=40E" : "Language=409")) is { } voice) _voice.Voice = voice;
            _voice.Rate = Math.Clamp(Rate, -5, 5);
            _voice.Speak(text, 1 | 2 | 16); // in the background, interrupting the previous one, as plain text
            return null;
        }
        catch (Exception e) when (IsVoiceProblem(e))
        {
            _voice = null;
            return "Windows could not read this aloud";
        }
    }

    /// <summary>40E: Hungarian, 409: English. Newer voices (Hungarian too) are in a separate list. If there is no such voice, the default one speaks.</summary>
    private static object? FindVoice(string language)
    {
        try
        {
            if (Type.GetTypeFromProgID("SAPI.SpObjectTokenCategory") is { } type)
            {
                dynamic list = Activator.CreateInstance(type)!;
                list.SetId(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices", false);
                dynamic found = list.EnumerateTokens(language, "");
                if ((int)found.Count > 0) return Best(found);
            }
        }
        catch (Exception e) when (IsVoiceProblem(e)) { /* older Windows: keep the plain list */ }
        try
        {
            dynamic old = _voice!.GetVoices(language, "");
            return (int)old.Count > 0 ? Best(old) : null;
        }
        catch (Exception e) when (IsVoiceProblem(e)) { return null; }
    }

    /// <summary>The nicest of the voices: natural (neural) ones first.</summary>
    private static object Best(dynamic tokens)
    {
        object best = tokens.Item(0);
        int bestScore = int.MinValue;
        for (int i = 0; i < (int)tokens.Count; i++)
        {
            dynamic t = tokens.Item(i);
            string name;
            try { name = (string)t.GetDescription(0); } catch (Exception e) when (IsVoiceProblem(e)) { name = ""; }
            int score = (name.Contains("Natural", StringComparison.OrdinalIgnoreCase) ? 50 : 0)
                + (name.Contains("Online", StringComparison.OrdinalIgnoreCase) ? 10 : 0)
                + (name.Contains("Desktop", StringComparison.OrdinalIgnoreCase) ? -5 : 0);
            if (score > bestScore) { best = t; bestScore = score; }
        }
        return best;
    }

    private static bool IsVoiceProblem(Exception e) => e is COMException or NotImplementedException or InvalidCastException
        or ArgumentException or UnauthorizedAccessException or System.IO.IOException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException;

    private static bool IsHungarian(string t) => Accents().Count(t) * 60 > t.Length || Hungarian().Count(t) * 45 > t.Length;

    /// <summary>What a voice should read: no code, links, table lines, list marks, emoji or markdown signs; lines end with a pause.</summary>
    private static string Plain(string t)
    {
        t = Code().Replace(t, "\n");
        t = InlineCode().Replace(t, "$1");
        t = Image().Replace(t, "");
        t = Link().Replace(t, "$1");
        t = Url().Replace(t, "");
        t = TableRule().Replace(t, "");
        t = TableEdge().Replace(t, "");
        t = TableCell().Replace(t, ", ");
        t = LineStart().Replace(t, "");
        t = Strong().Replace(t, "$2");
        t = Emoji().Replace(t, "");
        t = Marks().Replace(t, " ");
        t = LineEnd().Replace(t, "$1.\n");
        return Spaces().Replace(t, " ").Trim();
    }

    [GeneratedRegex(@"```[\s\S]*?(```|$)")] private static partial Regex Code();
    [GeneratedRegex(@"`([^`\n]*)`")] private static partial Regex InlineCode();
    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)")] private static partial Regex Image();
    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")] private static partial Regex Link();
    [GeneratedRegex(@"https?://\S+")] private static partial Regex Url();
    [GeneratedRegex(@"^[ \t]*\|?[ \t:|-]*-{2,}[ \t:|-]*$", RegexOptions.Multiline)] private static partial Regex TableRule();
    [GeneratedRegex(@"^[ \t]*\|[ \t]*|[ \t]*\|[ \t]*$", RegexOptions.Multiline)] private static partial Regex TableEdge();
    [GeneratedRegex(@"[ \t]*\|[ \t]*")] private static partial Regex TableCell();
    [GeneratedRegex(@"^[ \t]*(#{1,6}|>|[-*+•]|\d+[.)])[ \t]+", RegexOptions.Multiline)] private static partial Regex LineStart();
    [GeneratedRegex(@"(\*\*|__|~~)(\S[^\n]*?\S|\S)\1")] private static partial Regex Strong();
    [GeneratedRegex(@"\p{Cs}|[\u2600-\u27BF\u2B00-\u2BFF\uFE0F\u200D]")] private static partial Regex Emoji();
    [GeneratedRegex(@"[*#~^]|-{3,}|={3,}|->")] private static partial Regex Marks();
    [GeneratedRegex(@"([^.!?:;,\s])[ \t]*\n")] private static partial Regex LineEnd();
    [GeneratedRegex(@"[ \t]+")] private static partial Regex Spaces();
    [GeneratedRegex(@"[áéíóöőúüűÁÉÍÓÖŐÚÜŰ]")] private static partial Regex Accents();
    [GeneratedRegex(@"[őűŐŰ]|\b(és|hogy|nem|egy|van|az|is|vagy|meg|mint|ezt|azt)\b", RegexOptions.IgnoreCase)] private static partial Regex Hungarian();
}
