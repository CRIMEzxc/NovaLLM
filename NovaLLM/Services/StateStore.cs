using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nova.Models;

namespace Nova.Services;

/// <summary>Saves here: %APPDATA%\NOVA</summary>
public static class StateStore
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "NOVA");

    private static string StateFile => Path.Combine(Folder, "state.json");
    private static string DevicesFile => Path.Combine(Folder, "devices.json");
    private static string ImagesFolder => Path.Combine(Folder, "images");

    /// <summary>Doesn't allow a name pointing outside the folder.</summary>
    public static string ImagePath(string name) => Path.Combine(ImagesFolder, Path.GetFileName(name));

    public static string SaveImage(byte[] jpeg)
    {
        Directory.CreateDirectory(ImagesFolder);
        var name = Guid.NewGuid().ToString("N") + ".jpg";
        File.WriteAllBytes(ImagePath(name), jpeg);
        return name;
    }

    public static void DeleteImages(Chat chat)
    {
        foreach (var name in chat.Messages.SelectMany(m => m.Images ?? []))
            try { File.Delete(ImagePath(name)); } catch (IOException) { /* it is open right now, keep it */ }
    }

    public static AppState Load()
    {
        Directory.CreateDirectory(Folder);
        if (!File.Exists(StateFile)) return new AppState();
        try
        {
            var state = Clean(JsonSerializer.Deserialize<AppState>(File.ReadAllText(StateFile), Json));
            // A one-time backup of what the earlier version left here.
            var backup = Path.Combine(Folder, "state.before-novallm.json");
            if (!File.Exists(backup)) File.Copy(StateFile, backup);
            return state;
        }
        catch (JsonException)
        {
            // Damaged file: set it aside, don't overwrite it.
            File.Move(StateFile, Path.Combine(Folder, $"state.broken-{DateTime.Now:yyyyMMdd-HHmmss}.json"), true);
            return new AppState();
        }
    }

    public static void Save(AppState state) => Write(StateFile, JsonSerializer.Serialize(state, Json));

    private static AppState Clean(AppState? s)
    {
        s ??= new AppState();
        s.Settings ??= new AppSettings();
        s.Settings.Provider ??= "";
        s.Settings.Model ??= "";
        s.Settings.System ??= "";
        s.Settings.Theme ??= "Supernova";
        s.Settings.CustomUrl ??= "";
        s.Settings.CustomKey ??= "";
        s.Chats ??= [];
        s.Memories = [.. (s.Memories ?? []).Where(m => !string.IsNullOrWhiteSpace(m))];
        foreach (var bad in s.Chats.Where(c => c is null || string.IsNullOrEmpty(c.Id)).ToList()) s.Chats.Remove(bad);
        foreach (var c in s.Chats)
        {
            c.Messages ??= [];
            foreach (var bad in c.Messages.Where(m => m is null).ToList()) c.Messages.Remove(bad);
        }
        return s;
    }

    public static List<Device> LoadDevices()
    {
        try { return JsonSerializer.Deserialize<List<Device>>(File.ReadAllText(DevicesFile), Json) ?? []; }
        catch (Exception e) when (e is IOException or JsonException) { return []; }
    }

    public static void SaveDevices(IEnumerable<Device> devices) => Write(DevicesFile, JsonSerializer.Serialize(devices, Json));

    /// <summary>Writes to a temporary file first, so a power cut can't leave a half-written save.</summary>
    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, true);
    }

    // ---- secrets: only your Windows account can decrypt them ----

    public static string Protect(byte[] secret) =>
        Convert.ToBase64String(ProtectedData.Protect(secret, null, DataProtectionScope.CurrentUser));

    public static byte[]? Unprotect(string text)
    {
        try { return ProtectedData.Unprotect(Convert.FromBase64String(text), null, DataProtectionScope.CurrentUser); }
        catch (Exception e) when (e is CryptographicException or FormatException) { return null; }
    }

    public static string UnprotectText(string text) =>
        text.Length > 0 && Unprotect(text) is { } bytes ? Encoding.UTF8.GetString(bytes) : "";
}
