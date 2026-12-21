using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Nova.Models;

/// <summary>Everything that goes into state.json. It also reads older NOVA saves.</summary>
public class AppState
{
    public ObservableCollection<Chat> Chats { get; set; } = [];
    public string? Active { get; set; }
    public AppSettings Settings { get; set; } = new();
    /// <summary>Long-term memory: what you asked it to remember.</summary>
    public ObservableCollection<string> Memories { get; set; } = [];
}

public class AppSettings
{
    // ---- modell ----
    /// <summary>"ollama", "lmstudio" or "custom". Empty: not chosen yet (first start).</summary>
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public string CustomUrl { get; set; } = "http://127.0.0.1:8080";
    /// <summary>Encrypted, readable only by this Windows account.</summary>
    public string CustomKey { get; set; } = "";
    public string System { get; set; } = Persona.All[0].Prompt;
    public double Temperature { get; set; } = 0.7;
    [JsonPropertyName("num_ctx")] public int NumCtx { get; set; } = 4096;
    public bool Think { get; set; }
    public bool Autostart { get; set; } = true;

    // ---- appearance ----
    public string Theme { get; set; } = "Supernova";
    public bool BootAnimation { get; set; } = true;
    public bool Motion { get; set; } = true;

    // ---- remote access ----
    public bool Remote { get; set; }
    /// <summary>Ask on the PC before a new device joins. Off: typing the code shown on the PC is enough.</summary>
    public bool AskNewDevices { get; set; }

    // ---- tools and plugins ----
    /// <summary>Whether the model may use tools (clock, calculator, plugins).</summary>
    public bool UseTools { get; set; } = true;
    /// <summary>Built-in tools that are turned off.</summary>
    public List<string> ToolsOff { get; set; } = [];
    /// <summary>Plugin tools that are turned on (plugins are off by default).</summary>
    public List<string> ToolsOn { get; set; } = [];
    /// <summary>For these you said "always allow", so it doesn't ask again.</summary>
    public List<string> ToolsTrusted { get; set; } = [];
    // ---- morning briefing ----
    /// <summary>"7:30": every day at this time it writes a summary of your day into a new chat. Empty: off.</summary>
    public string BriefAt { get; set; } = "";
    public DateTime BriefLast { get; set; }

    // ---- work mode ----
    /// <summary>Nothing leaves this computer and its network: no relay for the phone (only the same Wi-Fi),
    /// no plugins that use the internet, and only engines on this computer or its network.</summary>
    public bool WorkMode { get; set; }

    // ---- reading aloud (Windows voices) ----
    /// <summary>The chosen voices by name (empty: the nicest one is picked).</summary>
    public string VoiceHu { get; set; } = "";
    public string VoiceEn { get; set; } = "";
    /// <summary>-5 (slow) … 5 (fast), 0 normal.</summary>
    public int VoiceRate { get; set; }
    /// <summary>Reads every finished answer aloud by itself.</summary>
    public bool AutoRead { get; set; }

    // ---- e-mail assistant (answers new e-mail by itself, with the Outlook plugin) ----
    /// <summary>"" off, "draft" writes replies into Drafts, "send" sends the ones it is sure about.</summary>
    public string MailAuto { get; set; } = "";
    public int MailAutoEvery { get; set; } = 5;
    /// <summary>Only e-mails that came after it was switched on.</summary>
    public DateTime MailAutoSince { get; set; }
    /// <summary>Your name, to sign the replies (empty: no name).</summary>
    public string MailName { get; set; } = "";
    /// <summary>The line at the end of e-mails it sends by itself (empty: the default one).</summary>
    public string MailAutoNote { get; set; } = "";
    public List<string> MailSeen { get; set; } = [];
    public List<string> MailLog { get; set; } = [];
    /// <summary>Plugins you removed: they are not put back by themselves (all the others come installed).</summary>
    public List<string> PluginsRemoved { get; set; } = [];
    /// <summary>Values filled in for plugins ("gmail/GMAIL_ADDRESS"), encrypted.</summary>
    public Dictionary<string, string> PluginSettings { get; set; } = [];
}

/// <summary>A trusted device that has already connected with a code.</summary>
public class Device
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>"relay" (over the internet) or "lan" (same Wi-Fi).</summary>
    public string Kind { get; set; } = "relay";
    /// <summary>The device key, encrypted with your Windows account.</summary>
    public string Key { get; set; } = "";
    public DateTime Added { get; set; } = DateTime.Now;
    public DateTime LastSeen { get; set; } = DateTime.Now;

    [JsonIgnore] public string Info => (Kind == "lan" ? "Same Wi-Fi" : "Internet") + ", last seen " + LastSeen.ToString("yyyy-MM-dd HH:mm");
}

/// <summary>Ready-made roles: one click rewrites the system message. Feel free to add more.</summary>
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
