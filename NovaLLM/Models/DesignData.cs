using Nova.Services;

namespace Nova.Models;

/// <summary>
/// Mintaadatok a Visual Studio tervezőjéhez, hogy szerkesztés közben ne üres ablakot láss.
/// A futó programban ezek nem jelennek meg.
/// </summary>
public static class DesignData
{
    public static ChatMessage User { get; } = new()
    {
        Role = "user", Content = "Szia! Mutass egy rövid példát.", Files = [new("notes.txt", "")]
    };

    public static ChatMessage Bot { get; } = new()
    {
        Role = "assistant",
        CanRedo = true,
        Stats = "qwen3.5:4b, 212 tokens, 48 tokens/s",
        Thinking = "Így néz ki a gondolatmenet doboza.",
        Content = "Ez egy **minta válasz**, hogy lásd a kinézetet:\n\n- első pont\n- második pont `kóddal`\n\n```python\nprint(\"Szia!\")\n```"
    };

    public static Chat Chat { get; } = new() { Title = "Minta beszélgetés", Pinned = true, Messages = [User, Bot] };

    public static Chat[] Chats { get; } =
        [Chat, new() { Title = "Receptötletek vacsorára" }, new() { Title = "Python szkript fájlokhoz" }];

    public static string[] Models { get; } = ["qwen3.5:4b", "gemma4:e4b"];

    public static CatalogModel CatalogItem { get; } = new("qwen3.5", "vtr", 30, ["0.8b", "2b", "4b", "9b", "27b"], "ollama");
    public static CatalogModel[] Catalog { get; } =
        [CatalogItem, new("gemma4", "vtra", 31.4, ["e2b", "e4b", "12b", "26b"], "ollama"), new("gpt-oss", "tr", 16.6, ["20b", "120b"], "ollama")];

    public static ModelInfo[] Installed { get; } = [new("qwen3.5:4b", "4.3B, Q4_K_M", 3.4), new("gemma4:e4b", "7.9B, Q4_K_M", 5.9)];
    public static Device[] Devices { get; } = [new() { Name = "Chrome on Android" }, new() { Name = "Edge on Windows", Kind = "lan" }];
}
