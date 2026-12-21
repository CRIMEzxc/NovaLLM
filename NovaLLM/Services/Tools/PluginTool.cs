using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Nova.Services.Tools;

/// <summary>
/// A plugin: a folder in the plugins folder, with a plugin.json in it. One plugin can bring several tools.
/// A tool can be one of two kinds:
///   "http":    calls a web address (e.g. weather, your own server, Home Assistant),
///   "command": runs a program or script (e.g. python, powershell), in the plugin's folder.
/// The value given by the model goes in place of {name} in the text.
/// </summary>
public class Plugin
{
    /// <summary>The folder's name, e.g. "gmail". Settings are stored under it.</summary>
    public string Id => Path.GetFileName(Folder);
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Version { get; init; } = "";
    public string Folder { get; init; } = "";
    public List<PluginTool> Tools { get; } = [];
    /// <summary>If plugin.json is broken, the error text is here.</summary>
    public string? Problem { get; init; }
    /// <summary>Help for setting it up (e.g. where to get a key).</summary>
    public string Help { get; init; } = "";
    /// <summary>What it needs on the computer, e.g. "Python 3".</summary>
    public string Needs { get; init; } = "";
    /// <summary>Values you fill in once in NovaLLM (addresses, keys). The plugin gets them as environment variables and as {env_NAME}.</summary>
    public List<PluginSetting> Settings { get; init; } = [];
    /// <summary>It uses the internet ("internet": true in plugin.json): off in work mode.</summary>
    public bool Internet { get; init; }
    /// <summary>The systems it works on ("windows", "mac", "linux"); empty: all.</summary>
    public List<string> Os { get; init; } = [];

    public bool ForThisComputer => Os.Count == 0 || Os.Contains(ThisOs);
    public static string ThisOs => OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "mac" : "linux";

    /// <summary>Reads only the description part of a plugin.json (for the plugin gallery).</summary>
    public static Plugin? Peek(string folder)
    {
        try
        {
            if (JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "plugin.json"))) is not JsonObject o) return null;
            return new Plugin
            {
                Name = (string?)o["name"] ?? Path.GetFileName(folder), Description = (string?)o["description"] ?? "", Version = (string?)o["version"] ?? "",
                Folder = folder, Help = (string?)o["help"] ?? "", Needs = (string?)o["needs"] ?? "",
                Os = [.. (o["os"] as JsonArray ?? []).Select(x => ((string?)x ?? "").ToLowerInvariant())],
                Settings = PluginSetting.From(o["settings"] as JsonArray), Internet = (bool?)o["internet"] ?? false
            };
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException) { return null; }
    }
}

/// <summary>One value of a plugin you fill in in NovaLLM, e.g. an e-mail address or an API key.</summary>
/// <summary>A value a plugin asks for. Optional ones have a default ("optional": true, or help that starts with "Default:").</summary>
public record PluginSetting(string Key, string Label, bool Secret, string Help, bool Optional = false)
{
    public static List<PluginSetting> From(JsonArray? list) =>
        [.. (list ?? []).OfType<JsonObject>().Select(s => new PluginSetting((string?)s["key"] ?? "", (string?)s["label"] ?? (string?)s["key"] ?? "", (bool?)s["secret"] ?? false, (string?)s["help"] ?? "",
                (bool?)s["optional"] ?? ((string?)s["help"] ?? "").StartsWith("Default:", StringComparison.OrdinalIgnoreCase)))
             .Where(s => s.Key.Length > 0)];
}

public partial class PluginTool : Tool
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <summary>The value of a plugin setting (plugin id, key), filled in by the tool registry.</summary>
    public static Func<string, string, string?> SettingOf { get; set; } = (_, _) => null;

    /// <summary>A setting of this plugin, or an environment variable of the same name.</summary>
    private string Env(string key) => SettingOf(_plugin.Id, key) is { Length: > 0 } v ? v : Environment.GetEnvironmentVariable(key) ?? "";
    private readonly string _name, _title, _description;
    private readonly JsonObject _parameters;
    private readonly bool _confirm;
    private readonly Plugin _plugin;
    private readonly JsonObject? _http, _command;

    public override string Name => _name;
    public override string Title => _title;
    public override string Description => _description;
    public override JsonObject Parameters => _parameters;
    public override bool Confirm => _confirm;
    public override string Source => _plugin.Name;
    public override bool OnByDefault => false;
    public override bool Internet => _plugin.Internet;
    public string Kind => _command is not null ? "command" : "http";

    private PluginTool(Plugin plugin, JsonObject o)
    {
        _plugin = plugin;
        _name = (string?)o["name"] ?? "";
        if (!ValidName().IsMatch(_name)) throw new ToolException($"Tool name \"{_name}\" may only use a-z, 0-9 and _ (at most 60 characters).");
        _title = (string?)o["title"] ?? _name.Replace('_', ' ');
        _description = (string?)o["description"] ?? "";
        if (_description.Trim().Length == 0) throw new ToolException($"Tool \"{_name}\" needs a description, so the model knows when to use it.");
        _parameters = o["parameters"] as JsonObject ?? new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() };
        _http = o["http"] as JsonObject;
        _command = o["command"] as JsonObject;
        if (_http is null == (_command is null)) throw new ToolException($"Tool \"{_name}\" needs exactly one of \"http\" or \"command\".");
        // Before running a program it always asks by default. For web calls only if the plugin asks for it, or it isn't GET.
        var method = ((string?)_http?["method"] ?? "GET").ToUpperInvariant();
        _confirm = (bool?)o["confirm"] ?? (_command is not null || method != "GET");
        if (_command is not null && (bool?)o["confirm"] == false) _confirm = true; // programs only with permission
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{0,59}$")]
    private static partial Regex ValidName();

    [GeneratedRegex(@"\{([a-zA-Z0-9_]+)\}")]
    private static partial Regex Slot();

    // ==================== loading ====================

    public static Plugin Load(string folder)
    {
        var file = Path.Combine(folder, "plugin.json");
        try
        {
            var o = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
                    ?? throw new ToolException("plugin.json must be a JSON object.");
            var plugin = new Plugin
            {
                Name = (string?)o["name"] ?? Path.GetFileName(folder),
                Description = (string?)o["description"] ?? "",
                Version = (string?)o["version"] ?? "",
                Folder = folder,
                Help = (string?)o["help"] ?? "",
                Needs = (string?)o["needs"] ?? "",
                Os = [.. (o["os"] as JsonArray ?? []).Select(x => ((string?)x ?? "").ToLowerInvariant())],
                Settings = PluginSetting.From(o["settings"] as JsonArray),
                Internet = o["internet"] is JsonValue iv && iv.TryGetValue<bool>(out var inet) && inet
            };
            if (!plugin.ForThisComputer) throw new ToolException("This plugin is for " + string.Join(" and ", plugin.Os) + " only.");
            foreach (var t in o["tools"] as JsonArray ?? throw new ToolException("plugin.json needs a \"tools\" list."))
                plugin.Tools.Add(new PluginTool(plugin, t as JsonObject ?? throw new ToolException("Every tool must be a JSON object.")));
            if (plugin.Tools.Count == 0) throw new ToolException("The \"tools\" list is empty.");
            return plugin;
        }
        catch (Exception e) when (e is JsonException or ToolException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return new Plugin { Name = Path.GetFileName(folder), Folder = folder, Problem = e.Message };
        }
    }

    // ==================== running ====================

    public override async Task<string> RunAsync(JsonObject args, CancellationToken ct)
    {
        foreach (var r in (_parameters["required"] as JsonArray ?? []).Select(n => (string?)n))
            if (r is not null && Str(args, r).Length == 0) throw new ToolException($"\"{r}\" is missing.");
        return _http is not null ? await RunHttp(args, ct) : await RunCommand(args, ct);
    }

    private enum As { Url, Json, Text }

    /// <summary>Fills in the {name} slots: URL-encoded in addresses, quoted in JSON, literally elsewhere, without line breaks.</summary>
    private string Fill(string template, JsonObject args, As mode) => Slot().Replace(template, m =>
    {
        var key = m.Groups[1].Value;
        // {env_HA_TOKEN}: a setting you filled in in NovaLLM (or an environment variable), so the secret isn't in plugin.json
        bool mine = key.StartsWith("env_", StringComparison.Ordinal);
        var v = mine ? Env(key[4..]) : Str(args, key);
        return mode switch
        {
            As.Url => mine ? v.Trim().TrimEnd('/') : Uri.EscapeDataString(v), // your own settings may be whole addresses
            As.Json => JsonSerializer.Serialize(v)[1..^1],
            _ => v.ReplaceLineEndings(" ")
        };
    });

    private async Task<string> RunHttp(JsonObject args, CancellationToken ct)
    {
        var method = new HttpMethod(((string?)_http!["method"] ?? "GET").ToUpperInvariant());
        var url = Fill((string?)_http["url"] ?? "", args, As.Url);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new ToolException($"The plugin's address is not valid: {url}");
        using var req = new HttpRequestMessage(method, uri);
        foreach (var h in _http["headers"] as JsonObject ?? [])
            req.Headers.TryAddWithoutValidation(h.Key, Fill((string?)h.Value ?? "", args, As.Text));
        if (method != HttpMethod.Get)
        {
            var body = _http["body"] is JsonValue tv && tv.TryGetValue(out string? template) ? Fill(template, args, As.Json) : args.ToJsonString();
            req.Content = new StringContent(body, Encoding.UTF8, (string?)_http["contentType"] ?? "application/json");
        }
        using var resp = await Http.SendAsync(req, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new ToolException($"The server answered {(int)resp.StatusCode}: {Trim(text, 400)}");
        return text.Trim().Length == 0 ? $"Done ({(int)resp.StatusCode})." : Trim(text, 12000);
    }

    private async Task<string> RunCommand(JsonObject args, CancellationToken ct)
    {
        var run = (_command!["run"] is JsonObject perOs ? (string?)perOs[Plugin.ThisOs] : (string?)_command["run"])
                  ?? throw new ToolException("\"command\" needs \"run\": the program to start.");
        if (run == "python" && !OperatingSystem.IsWindows()) run = "python3"; // Macs and Linux call it python3
        var info = new ProcessStartInfo(run)
        {
            WorkingDirectory = _plugin.Folder,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        // Every argument is passed separately, without a shell: the model can't "sneak in" a second command.
        foreach (var a in _command["args"] as JsonArray ?? []) info.ArgumentList.Add(Fill((string?)a ?? "", args, As.Text));
        info.Environment["NOVA_ARGS"] = args.ToJsonString();
        info.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var s in _plugin.Settings) if (Env(s.Key) is { Length: > 0 } value) info.Environment[s.Key] = value;
        // Mac: a program started from Finder doesn't see Homebrew's folder
        if (OperatingSystem.IsMacOS()) info.Environment["PATH"] = "/opt/homebrew/bin:/usr/local/bin:" + (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin");
        var seconds = Math.Clamp((int?)_command["timeout"] ?? 30, 1, 600);

        using var p = new Process { StartInfo = info };
        try { p.Start(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new ToolException(run.StartsWith("python")
                ? "Python 3 is needed for this plugin, but it isn't installed. Get it from python.org (on Windows, tick \"Add python.exe to PATH\"), then try again."
                : $"Could not start \"{run}\": {e.Message}. Is it installed and on the PATH?");
        }
        await p.StandardInput.WriteAsync(args.ToJsonString());
        p.StandardInput.Close();
        var outTask = p.StandardOutput.ReadToEndAsync(ct);
        var errTask = p.StandardError.ReadToEndAsync(ct);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(seconds));
        try { await p.WaitForExitAsync(limit.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch (InvalidOperationException) { }
            if (ct.IsCancellationRequested) throw;
            throw new ToolException($"It ran longer than {seconds} seconds, so I stopped it.");
        }
        var output = (await outTask).Trim();
        var error = (await errTask).Trim();
        if (p.ExitCode == 9009 && run.StartsWith("python")) // Windows' "python" placeholder when Python isn't installed
            throw new ToolException("Python 3 is needed for this plugin, but it isn't installed. Get it from python.org (tick \"Add python.exe to PATH\"), then try again.");
        if (p.ExitCode != 0) return Trim($"It didn't work (exit code {p.ExitCode}): {output}\n{error}".Trim(), 8000);
        return Trim(output.Length > 0 ? output : error.Length > 0 ? error : "(no output)", 12000);
    }
}
