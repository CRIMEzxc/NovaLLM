using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nova.Models;

namespace Nova.Services;

/// <summary>Mentés ide: %APPDATA%\NOVA</summary>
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

    /// <summary>A mappán kívülre mutató nevet nem enged.</summary>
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
            try { File.Delete(ImagePath(name)); } catch (IOException) { /* épp meg van nyitva, marad */ }
    }

    public static AppState Load()
    {
        Directory.CreateDirectory(Folder);
        if (!File.Exists(StateFile)) return new AppState();
        try
        {
            var state = Clean(JsonSerializer.Deserialize<AppState>(File.ReadAllText(StateFile), Json));
            // Egyszeri biztonsági másolat arról, amit a korábbi változat hagyott itt.
            var backup = Path.Combine(Folder, "state.before-novallm.json");
            if (!File.Exists(backup)) File.Copy(StateFile, backup);
            return state;
        }
        catch (JsonException)
        {
            // Sérült fájl: félretesszük, nem írjuk felül.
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

    /// <summary>Előbb ideiglenes fájlba ír, így áramszünetkor sem marad félkész mentés.</summary>
    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, true);
    }

    // ---- titkok: csak a te Windows-fiókod tudja visszafejteni ----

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
