using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Nova.Services;

/// <summary>Felolvasás a Windows saját hangjaival (SAPI). Nem kell hozzá internet.</summary>
public static partial class Speaker
{
    private static dynamic? _voice;

    public static bool IsSpeaking
    {
        get { try { return _voice is not null && (int)_voice.Status.RunningState == 2; } catch (Exception e) when (IsVoiceProblem(e)) { return false; } }
    }

    public static void Stop() { try { _voice?.Speak("", 3); } catch (Exception e) when (IsVoiceProblem(e)) { /* már elhallgatott */ } }

    /// <summary>Hiba esetén a hibaszöveg, siker esetén null.</summary>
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
            if (FindVoice(IsHungarian(text) ? "Language=40E" : "Language=409") is { } voice) _voice.Voice = voice;
            _voice.Speak(text, 1 | 2 | 16); // háttérben, az előzőt megszakítva, sima szövegként
            return null;
        }
        catch (Exception e) when (IsVoiceProblem(e))
        {
            _voice = null;
            return "Windows could not read this aloud";
        }
    }

    /// <summary>40E: magyar, 409: angol. Az újabb hangok (a magyar is) külön listában vannak. Ha nincs ilyen hang, az alapértelmezett szólal meg.</summary>
    private static object? FindVoice(string language)
    {
        try
        {
            if (Type.GetTypeFromProgID("SAPI.SpObjectTokenCategory") is { } type)
            {
                dynamic list = Activator.CreateInstance(type)!;
                list.SetId(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices", false);
                dynamic found = list.EnumerateTokens(language, "");
                if ((int)found.Count > 0) return found.Item(0);
            }
        }
        catch (Exception e) when (IsVoiceProblem(e)) { /* régebbi Windows: marad a sima lista */ }
        try
        {
            dynamic old = _voice!.GetVoices(language, "");
            return (int)old.Count > 0 ? old.Item(0) : null;
        }
        catch (Exception e) when (IsVoiceProblem(e)) { return null; }
    }

    private static bool IsVoiceProblem(Exception e) => e is COMException or NotImplementedException or InvalidCastException
        or ArgumentException or UnauthorizedAccessException or System.IO.IOException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException;

    private static bool IsHungarian(string t) => Hungarian().Count(t) * 25 > t.Length / 6;

    private static string Plain(string t)
    {
        t = Code().Replace(t, " ");
        t = Link().Replace(t, "$1");
        return Marks().Replace(t, "").Trim();
    }

    [GeneratedRegex(@"```[\s\S]*?(```|$)")] private static partial Regex Code();
    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")] private static partial Regex Link();
    [GeneratedRegex(@"[*_`#>|~]|^\s*[-+]\s+|-{3,}", RegexOptions.Multiline)] private static partial Regex Marks();
    [GeneratedRegex(@"[őűŐŰ]|\b(és|hogy|nem|egy|van|az|is|vagy|meg|mint|ezt|azt)\b", RegexOptions.IgnoreCase)] private static partial Regex Hungarian();
}
