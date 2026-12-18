using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Nova.Models;

/// <summary>Szól a felületnek, ha egy adat megváltozott.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise(params string[] names)
    {
        foreach (var n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }
}

/// <summary>Egy beszélgetés a bal oldali listában.</summary>
public class Chat : Observable
{
    private string _title = "New chat";
    private bool _renaming, _pinned, _busy;

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Title { get => _title; set => Set(ref _title, value ?? ""); }
    public bool Pinned { get => _pinned; set => Set(ref _pinned, value); }
    public ObservableCollection<ChatMessage> Messages { get; set; } = [];
    /// <summary>Utolsó módosítás, ezredmásodperc 1970 óta.</summary>
    public double Updated { get; set; } = Now();

    [JsonIgnore] public bool IsRenaming { get => _renaming; set => Set(ref _renaming, value); }
    /// <summary>Épp válaszol benne a modell.</summary>
    [JsonIgnore] public bool IsBusy { get => _busy; set => Set(ref _busy, value); }

    public void Touch() => Updated = Now();
    private static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

/// <summary>Egy tool használata egy válaszon belül: mit hívott a modell, és mi lett az eredménye.</summary>
public class ToolStep : Observable
{
    private string _status = "running", _result = "";

    /// <summary>Gépi név, pl. "get_weather".</summary>
    public string Name { get; set; } = "";
    /// <summary>Emberi név, pl. "Weather".</summary>
    public string Title { get; set; } = "";
    /// <summary>Rövid szöveg a paraméterekből, pl. "Budapest".</summary>
    public string Detail { get; set; } = "";
    /// <summary>"running", "done", "denied" vagy "error".</summary>
    public string Status { get => _status; set { if (Set(ref _status, value)) Raise(nameof(IsRunning), nameof(IsDone), nameof(IsBad), nameof(Label)); } }
    public string Result { get => _result; set => Set(ref _result, value ?? ""); }

    [JsonIgnore] public bool IsRunning => Status == "running";
    [JsonIgnore] public bool IsDone => Status == "done";
    [JsonIgnore] public bool IsBad => Status is "denied" or "error";
    [JsonIgnore] public string Label => Title + (Detail.Length > 0 ? ": " + Detail : "") + Status switch { "denied" => " (not allowed)", "error" => " (failed)", _ => "" };
}

/// <summary>Szöveges fájl, amit az üzenethez csatoltál.</summary>
public record AttachedFile(string Name, string Text);

/// <summary>Egy üzenet (a tiéd vagy a NOVÁ-é).</summary>
public partial class ChatMessage : Observable
{
    private string _content = "", _thinking = "";
    private string? _error, _stats;
    private bool _live, _canRedo, _expanded, _fresh;

    public string Role { get; set; } = "user";

    public string Content
    {
        get => _content;
        set
        {
            if (!Set(ref _content, value ?? "")) return;
            if (IsLive && Text.Length > 0) IsThinkingOpen = false; // megjött a válasz: a gondolatmenet becsukódik
            RaiseDerived();
        }
    }

    public string Thinking
    {
        get => _thinking;
        set
        {
            bool first = _thinking.Length == 0;
            if (!Set(ref _thinking, value ?? "")) return;
            if (IsLive && first && Text.Length == 0) IsThinkingOpen = true;
            RaiseDerived();
        }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Error { get => _error; set { if (Set(ref _error, value)) RaiseDerived(); } }

    /// <summary>Melyik modell, hány token, milyen gyorsan.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Stats { get => _stats; set { if (Set(ref _stats, value)) Raise(nameof(HasStats)); } }

    /// <summary>Csatolt képek fájlneve az images mappában.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Images { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<AttachedFile>? Files { get; set; }

    /// <summary>A toolok, amiket ehhez a válaszhoz használt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObservableCollection<ToolStep>? Tools { get; set; }

    public void AddTool(ToolStep step)
    {
        Tools ??= [];
        Tools.Add(step);
        Raise(nameof(Tools), nameof(HasTools), nameof(IsTyping));
    }

    // ---- csak a megjelenítéshez, nem mentjük ----
    [JsonIgnore] public bool IsUser => Role == "user";
    [JsonIgnore] public bool IsLive { get => _live; set { if (Set(ref _live, value)) RaiseDerived(); } }
    /// <summary>Most érkezett: ilyenkor animálva jelenik meg.</summary>
    [JsonIgnore] public bool IsFresh { get => _fresh; set => Set(ref _fresh, value); }
    [JsonIgnore] public bool CanRedo { get => _canRedo; set => Set(ref _canRedo, value); }
    [JsonIgnore] public bool IsThinkingOpen { get => _expanded; set => Set(ref _expanded, value); }
    [JsonIgnore] public string Text => Split().Text;
    [JsonIgnore] public string ThinkingText => Split().Thinking;
    [JsonIgnore] public bool HasText => Text.Length > 0;
    [JsonIgnore] public bool HasThinking => ThinkingText.Length > 0;
    [JsonIgnore] public bool HasError => !string.IsNullOrEmpty(Error);
    [JsonIgnore] public bool HasStats => !string.IsNullOrEmpty(Stats);
    [JsonIgnore] public bool HasTools => Tools is { Count: > 0 };
    [JsonIgnore] public bool IsTyping => IsLive && !HasText && !HasThinking && !HasError && !HasTools;
    [JsonIgnore] public string ThinkingHeader => IsLive && !HasText ? "Thinking..." : "Thought process";
    [JsonIgnore] public string[] ImagePaths => Images?.Select(Services.StateStore.ImagePath).Where(System.IO.File.Exists).ToArray() ?? [];

    private void RaiseDerived() => Raise(nameof(Text), nameof(ThinkingText), nameof(HasText), nameof(HasThinking),
        nameof(HasError), nameof(IsTyping), nameof(ThinkingHeader));

    /// <summary>Egyes modellek a választ és a gondolatmenetet egybe írják: &lt;think&gt;...&lt;/think&gt;.</summary>
    private (string Text, string Thinking) Split()
    {
        string text = _content, think = _thinking;
        var m = ThinkTag().Match(text);
        if (m.Success)
        {
            think = (think.Length > 0 ? think + "\n" : "") + m.Groups[1].Value.Trim();
            text = text[m.Length..];
        }
        return (string.IsNullOrWhiteSpace(text) ? "" : text.TrimStart(), think.Trim());
    }

    [GeneratedRegex(@"^\s*<think>([\s\S]*?)(</think>|$)")]
    private static partial Regex ThinkTag();
}
