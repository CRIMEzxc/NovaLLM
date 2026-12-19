using System.IO;
using Nova.Models;

namespace Nova.Services.Tools;

/// <summary>
/// All tools: the built-in ones and those loaded from the plugins folder.
/// Plugins mappa: %APPDATA%\NOVA\plugins (Macen ~/Library/Application Support/NOVA/plugins).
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
        Reload();
    }

    public static IEnumerable<Tool> BuiltIn() => [new ClockTool(), new CalculatorTool()];

    public void Reload()
    {
        var plugins = new List<Plugin>();
        try
        {
            Directory.CreateDirectory(PluginsFolder);
            WriteExamples();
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
        Changed?.Invoke();
    }

    public Tool? Find(string name) => _all.FirstOrDefault(t => t.Name == name);

    public bool IsOn(Tool t) => t.OnByDefault ? !_s.ToolsOff.Contains(t.Name) : _s.ToolsOn.Contains(t.Name);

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

    /// <summary>Example plugins for the _examples folder, so there is something to copy. These are not loaded.</summary>
    private static void WriteExamples()
    {
        var dir = Path.Combine(PluginsFolder, "_examples");
        if (Directory.Exists(dir)) return;
        foreach (var (name, files) in PluginExamples.All)
        {
            var d = Path.Combine(dir, name);
            Directory.CreateDirectory(d);
            foreach (var (file, text) in files) File.WriteAllText(Path.Combine(d, file), text);
        }
        File.WriteAllText(Path.Combine(PluginsFolder, "README.txt"), PluginExamples.Readme);
    }
}
