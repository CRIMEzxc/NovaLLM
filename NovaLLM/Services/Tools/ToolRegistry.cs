using System.Text.Json.Nodes;
using System.IO;
using Nova.Models;

namespace Nova.Services.Tools;

/// <summary>
/// All tools: the built-in ones and those loaded from the plugins folder
/// (%APPDATA%\NOVA\plugins on Windows, ~/Library/Application Support/NOVA/plugins on a Mac, ~/.config/NOVA/plugins on Linux).
/// The plugins that come with NovaLLM are in plugins\_examples; the gallery in Settings installs them with one click.
/// </summary>
public class ToolRegistry
{
    private readonly AppSettings _s;
    private List<Tool> _all = [];

    public IReadOnlyList<Tool> All => _all;
    public List<Plugin> Plugins { get; private set; } = [];
    public static string PluginsFolder => Path.Combine(StateStore.Folder, "plugins");

    /// <summary>On loading or reloading.</summary>
    public event Action? Changed;

    public ToolRegistry(AppSettings settings)
    {
        _s = settings;
        PluginTool.SettingOf = (plugin, key) =>
            _s.PluginSettings.TryGetValue(plugin + "/" + key, out var v) && StateStore.Unprotect(v) is { } b ? System.Text.Encoding.UTF8.GetString(b) : null;
        Reload();
    }

    // ==================== the plugin gallery ====================

    private static string ExamplesFolder => Path.Combine(PluginsFolder, "_examples");

    /// <summary>The plugins that come with NovaLLM and work on this computer (installed or not).</summary>
    public List<Plugin> Gallery()
    {
        try
        {
            return [.. Directory.GetDirectories(ExamplesFolder).Select(Plugin.Peek).OfType<Plugin>()
                .Where(p => p.ForThisComputer).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Whether a plugin has every value it asks for (account, key...).</summary>
    private static bool Ready(Plugin p) => p.Settings.All(x => x.Optional || PluginTool.SettingOf(p.Id, x.Key) is { Length: > 0 });

    /// <summary>
    /// Every plugin that comes with NovaLLM is installed by itself (only the ones for this computer),
    /// except the ones you removed. Returns the ones installed now.
    /// </summary>
    private static List<string> InstallAll(List<string> removed)
    {
        var done = new List<string>();
        if (!Directory.Exists(ExamplesFolder)) return done;
        foreach (var from in Directory.GetDirectories(ExamplesFolder))
        {
            var id = Path.GetFileName(from);
            if (!SafeId(id) || removed.Contains(id) || Directory.Exists(Path.Combine(PluginsFolder, id))) continue;
            if (Plugin.Peek(from) is not { ForThisComputer: true }) continue;
            try { Copy(from, Path.Combine(PluginsFolder, id)); done.Add(id); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return done;
    }

    public static bool IsInstalled(string id) => Directory.Exists(Path.Combine(PluginsFolder, id));

    /// <summary>Copies a plugin from the gallery into the plugins folder and switches its tools on.</summary>
    public void Install(string id)
    {
        var from = Path.Combine(ExamplesFolder, id);
        if (!SafeId(id) || !Directory.Exists(from)) throw new InvalidOperationException("This plugin is not in the gallery.");
        var to = Path.Combine(PluginsFolder, id);
        _s.PluginsRemoved.Remove(id);
        if (!Directory.Exists(to)) Copy(from, to);
        Reload();
        foreach (var t in Plugins.FirstOrDefault(p => p.Id == id)?.Tools ?? []) Set(t, true);
        Changed?.Invoke();
    }

    /// <summary>Removes a plugin folder, with its settings.</summary>
    public void Remove(string id)
    {
        if (!SafeId(id)) return;
        var dir = Path.Combine(PluginsFolder, id);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        if (Directory.Exists(Path.Combine(ExamplesFolder, id)) && !_s.PluginsRemoved.Contains(id)) _s.PluginsRemoved.Add(id); // so it isn't put back
        foreach (var k in _s.PluginSettings.Keys.Where(k => k.StartsWith(id + "/")).ToList()) _s.PluginSettings.Remove(k);
        Reload();
    }

    /// <summary>Saves a value for a plugin (empty: removes it). Stored encrypted.</summary>
    public void SetSetting(string id, string key, string value)
    {
        if (!SafeId(id) || key.Length is 0 or > 80) return;
        if (value.Trim().Length == 0) _s.PluginSettings.Remove(id + "/" + key);
        else _s.PluginSettings[id + "/" + key] = StateStore.Protect(System.Text.Encoding.UTF8.GetBytes(value.Trim()));
        // Everything it needs is filled in now: its tools switch on (unless you switched some off before)
        if (Plugins.FirstOrDefault(p => p.Id == id) is { } pl && pl.Settings.Any(x => !x.Optional) && Ready(pl) && !pl.Tools.Any(IsOn))
        {
            foreach (var t in pl.Tools) Set(t, true);
            Changed?.Invoke();
        }
    }

    public string? GetSetting(string id, string key) => PluginTool.SettingOf(id, key);

    private static bool SafeId(string id) => id.Length is > 0 and < 80 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') && !id.StartsWith('_');

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), overwrite: true);
        foreach (var d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }

    public static IEnumerable<Tool> BuiltIn() => [new ClockTool(), new CalculatorTool()];

    public void Reload()
    {
        var plugins = new List<Plugin>();
        List<(string Id, HashSet<string> OldTools)> updated = [];
        List<string> added = [];
        try
        {
            Directory.CreateDirectory(PluginsFolder);
            WriteExamples();
            updated = UpdateInstalled();
            added = InstallAll(_s.PluginsRemoved);
            foreach (var dir in Directory.GetDirectories(PluginsFolder).Order(StringComparer.OrdinalIgnoreCase))
            {
                if (Path.GetFileName(dir).StartsWith('_') || !File.Exists(Path.Combine(dir, "plugin.json"))) continue; // _examples and the like
                plugins.Add(PluginTool.Load(dir));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* no access to the folder: only the built-in ones */ }

        var all = BuiltIn().ToList();
        foreach (var t in plugins.SelectMany(p => p.Tools))
        {
            if (all.Any(x => x.Name == t.Name)) continue; // two plugins with the same name: the first one wins
            all.Add(t);
        }
        Plugins = plugins;
        _all = all;
        // Plugins that came installed by themselves: their tools are on, once they have what they need
        // (a plugin that needs an account or a key switches on when you fill that in)
        foreach (var id in added)
            if (plugins.FirstOrDefault(p => p.Id == id) is { } pl && Ready(pl))
                foreach (var t in pl.Tools) Set(t, true);
        // A plugin you use got new tools in the update: switch those on too (the old ones stay as you set them)
        foreach (var (id, old) in updated)
        {
            var tools = plugins.FirstOrDefault(p => p.Id == id)?.Tools ?? [];
            if (!tools.Any(t => old.Contains(t.Name) && IsOn(t))) continue;
            foreach (var t in tools.Where(t => !old.Contains(t.Name))) Set(t, true);
        }
        Changed?.Invoke();
    }

    public Tool? Find(string name) => _all.FirstOrDefault(t => t.Name == name);

    public bool IsOn(Tool t) => !(_s.WorkMode && t.Internet) && (t.OnByDefault ? !_s.ToolsOff.Contains(t.Name) : _s.ToolsOn.Contains(t.Name));

    public void Set(Tool t, bool on)
    {
        _s.ToolsOff.Remove(t.Name);
        _s.ToolsOn.Remove(t.Name);
        if (t.OnByDefault && !on) _s.ToolsOff.Add(t.Name);
        if (!t.OnByDefault && on) _s.ToolsOn.Add(t.Name);
    }

    /// <summary>Whether it may run without asking (because you once said: always allow).</summary>
    public bool IsTrusted(Tool t) => !t.Confirm || _s.ToolsTrusted.Contains(t.Name);
    public void Trust(Tool t) { if (!_s.ToolsTrusted.Contains(t.Name)) _s.ToolsTrusted.Add(t.Name); }

    /// <summary>The description of the enabled tools for the model. Empty if tools are turned off.</summary>
    public IReadOnlyList<ToolSpec> Specs => _s.UseTools ? [.. _all.Where(IsOn).Select(t => t.Spec)] : [];

    /// <summary>
    /// Installed plugins from the gallery get the newer version that came with an update of NovaLLM
    /// (its files are copied over; your settings are kept, they are not in the plugin's folder).
    /// Returns which ones were updated, with the names of their tools before the update.
    /// </summary>
    private static List<(string Id, HashSet<string> OldTools)> UpdateInstalled()
    {
        var done = new List<(string, HashSet<string>)>();
        if (!Directory.Exists(ExamplesFolder)) return done;
        foreach (var from in Directory.GetDirectories(ExamplesFolder))
        {
            var id = Path.GetFileName(from);
            var to = Path.Combine(PluginsFolder, id);
            if (!SafeId(id) || !Directory.Exists(to) || !File.Exists(Path.Combine(to, "plugin.json"))) continue;
            try
            {
                var mine = JsonNode.Parse(File.ReadAllText(Path.Combine(to, "plugin.json")));
                var newer = JsonNode.Parse(File.ReadAllText(Path.Combine(from, "plugin.json")));
                if ((string?)mine?["version"] == (string?)newer?["version"]) continue;
                var old = (mine?["tools"] as JsonArray ?? []).Select(t => (string?)t?["name"] ?? "").ToHashSet();
                Copy(from, to);
                done.Add((id, old));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { /* leave it as it is */ }
        }
        return done;
    }

    /// <summary>
    /// The plugins that come with NovaLLM (NovaLLM/Plugins, built into the program) go into the _examples folder.
    /// It is rewritten when NovaLLM is updated, so new plugins appear in the gallery. Folders starting with _ are not loaded.
    /// </summary>
    private static void WriteExamples()
    {
        var version = typeof(ToolRegistry).Assembly.GetName().Version?.ToString() ?? "";
        var stamp = Path.Combine(ExamplesFolder, ".version");
        if (File.Exists(stamp) && File.ReadAllText(stamp) == version) return;
        var asm = typeof(ToolRegistry).Assembly;
        foreach (var name in asm.GetManifestResourceNames().Where(n => n.StartsWith("plugins/")))
        {
            var rel = name["plugins/".Length..].Replace('\\', '/');
            var file = Path.Combine([ExamplesFolder, .. rel.Split('/')]);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var input = asm.GetManifestResourceStream(name)!;
            using var output = File.Create(file);
            input.CopyTo(output);
        }
        File.WriteAllText(Path.Combine(PluginsFolder, "README.txt"), PluginExamples.Readme);
        File.WriteAllText(stamp, version);
    }
}
