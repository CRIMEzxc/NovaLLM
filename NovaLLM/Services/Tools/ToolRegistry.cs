using System.IO;
using Nova.Models;

namespace Nova.Services.Tools;

/// <summary>
/// Az összes tool: a beépítettek és a plugins mappából betöltöttek.
/// Plugins mappa: %APPDATA%\NOVA\plugins (Macen ~/Library/Application Support/NOVA/plugins).
/// </summary>
public class ToolRegistry
{
    private readonly AppSettings _s;
    private List<Tool> _all = [];

    public IReadOnlyList<Tool> All => _all;
    public List<Plugin> Plugins { get; private set; } = [];
    public static string PluginsFolder => Path.Combine(StateStore.Folder, "plugins");

    /// <summary>Betöltéskor vagy újratöltéskor.</summary>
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
                if (Path.GetFileName(dir).StartsWith('_') || !File.Exists(Path.Combine(dir, "plugin.json"))) continue; // _examples és társai
                plugins.Add(PluginTool.Load(dir));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* nincs jogunk a mappához: csak a beépítettek */ }

        var all = BuiltIn().ToList();
        foreach (var t in plugins.SelectMany(p => p.Tools))
        {
            if (all.Any(x => x.Name == t.Name)) continue; // két plugin ugyanazzal a névvel: az első nyer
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

    /// <summary>Megkérdezés nélkül futhat-e (mert egyszer azt mondtad: mindig engedd).</summary>
    public bool IsTrusted(Tool t) => !t.Confirm || _s.ToolsTrusted.Contains(t.Name);
    public void Trust(Tool t) { if (!_s.ToolsTrusted.Contains(t.Name)) _s.ToolsTrusted.Add(t.Name); }

    /// <summary>A bekapcsolt toolok leírása a modellnek. Üres, ha a toolok ki vannak kapcsolva.</summary>
    public IReadOnlyList<ToolSpec> Specs => _s.UseTools ? [.. _all.Where(IsOn).Select(t => t.Spec)] : [];

    /// <summary>Példa pluginok a _examples mappába, hogy legyen mit lemásolni. Ezek nem töltődnek be.</summary>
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
