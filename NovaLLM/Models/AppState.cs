using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Nova.Models;

/// <summary>Minden, ami a state.json fájlba kerül. A régebbi NOVA mentéseit is olvassa.</summary>
public class AppState
{
    public ObservableCollection<Chat> Chats { get; set; } = [];
    public string? Active { get; set; }
    public AppSettings Settings { get; set; } = new();
    /// <summary>Hosszú távú memória: amit megjegyeztettél vele.</summary>
    public ObservableCollection<string> Memories { get; set; } = [];
}

public class AppSettings
{
    // ---- modell ----
    /// <summary>"ollama", "lmstudio" vagy "custom". Üres: még nem választottál (első indítás).</summary>
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public string CustomUrl { get; set; } = "http://127.0.0.1:8080";
    /// <summary>Titkosítva, csak ezen a Windows-fiókon olvasható.</summary>
    public string CustomKey { get; set; } = "";
    public string System { get; set; } = Persona.All[0].Prompt;
    public double Temperature { get; set; } = 0.7;
    [JsonPropertyName("num_ctx")] public int NumCtx { get; set; } = 4096;
    public bool Think { get; set; }
    public bool Autostart { get; set; } = true;

    // ---- megjelenés ----
    public string Theme { get; set; } = "Supernova";
    public bool BootAnimation { get; set; } = true;
    public bool Motion { get; set; } = true;

    // ---- távoli elérés ----
    public bool Remote { get; set; }

    // ---- toolok és pluginok ----
    /// <summary>Használhat-e toolokat a modell (óra, számológép, pluginok).</summary>
    public bool UseTools { get; set; } = true;
    /// <summary>Kikapcsolt beépített toolok.</summary>
    public List<string> ToolsOff { get; set; } = [];
    /// <summary>Bekapcsolt plugin-toolok (a pluginok alapból ki vannak kapcsolva).</summary>
    public List<string> ToolsOn { get; set; } = [];
    /// <summary>Ezeknél azt mondtad: „mindig engedd”, nem kérdez többet.</summary>
    public List<string> ToolsTrusted { get; set; } = [];
}

/// <summary>Egy megbízható eszköz, ami már csatlakozott kóddal.</summary>
public class Device
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>"relay" (interneten át) vagy "lan" (azonos Wi-Fi).</summary>
    public string Kind { get; set; } = "relay";
    /// <summary>Az eszköz kulcsa, a Windows-fiókoddal titkosítva.</summary>
    public string Key { get; set; } = "";
    public DateTime Added { get; set; } = DateTime.Now;
    public DateTime LastSeen { get; set; } = DateTime.Now;

    [JsonIgnore] public string Info => (Kind == "lan" ? "Same Wi-Fi" : "Internet") + ", last seen " + LastSeen.ToString("yyyy-MM-dd HH:mm");
}

/// <summary>Kész szerepek: egy kattintással átírják a rendszerüzenetet. Bátran bővítsd.</summary>
public record Persona(string Name, string Prompt)
{
    public static Persona[] All { get; } =
    [
        new("Nova", "You are NOVA, a helpful, friendly assistant. Reply in the same language the user writes in. Be clear and concise."),
        new("Coder", "You are a senior software engineer. Reply in the user's language. Give complete, working code first, then a short explanation. Point out bugs and edge cases."),
        new("Teacher", "You are a patient teacher. Reply in the user's language. Explain step by step with simple words and one everyday example, then ask one question to check understanding."),
        new("Writer", "You are a skilled editor and writer. Reply in the user's language. Keep the author's voice, cut filler, and prefer concrete words."),
        new("Translator", "You are a professional translator. Translate the user's text between Hungarian and English, keeping tone and formatting. Output only the translation."),
        new("Brainstorm", "You are a creative partner. Reply in the user's language. Offer several clearly different ideas, including one bold one, and say which you would pick and why.")
    ];
}
