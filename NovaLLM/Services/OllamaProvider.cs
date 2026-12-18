using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nova.Services.Tools;

namespace Nova.Services;

public class OllamaProvider : LlmProvider
{
    private static readonly string Url = FindBaseUrl();

    public override string Id => "ollama";
    public override string Name => "Ollama";
    public override string BaseUrl => Url;
    public override bool CanStart => true;
    public override bool CanDownload => true;
    public override bool CanDelete => true;
    public override string InstallUrl => "https://ollama.com/download";

    private static string FindBaseUrl()
    {
        var host = (Environment.GetEnvironmentVariable("OLLAMA_HOST") ?? "").Trim();
        if (host.Length == 0) host = "127.0.0.1:11434";
        if (host.StartsWith(':')) host = "127.0.0.1" + host;
        if (!host.StartsWith("http", StringComparison.OrdinalIgnoreCase)) host = "http://" + host;
        if (!host.Split("://", 2)[1].Contains(':')) host = host.TrimEnd('/') + ":11434";
        return host.Replace("0.0.0.0", "127.0.0.1").Replace("localhost", "127.0.0.1").TrimEnd('/');
    }

    private static string? FindExe()
    {
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama"))
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ollama"))
            // Mac: a Finderből indított programok nem látják a teljes PATH-ot
            .Append("/usr/local/bin").Append("/opt/homebrew/bin").Append("/Applications/Ollama.app/Contents/Resources");
        return folders.Where(f => f.Length > 0)
            .Select(f => Path.Combine(f.Trim().Trim('"'), OperatingSystem.IsWindows() ? "ollama.exe" : "ollama")).FirstOrDefault(File.Exists);
    }

    public override async Task<EngineStatus> StatusAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(1500);
            var json = JsonNode.Parse(await Http.GetStringAsync(Url + "/api/tags", cts.Token));
            var models = (json?["models"] as JsonArray ?? [])
                .Where(m => !string.IsNullOrEmpty((string?)m?["name"]))
                .Select(m => new ModelInfo((string)m!["name"]!,
                    string.Join(", ", new[] { (string?)m["details"]?["parameter_size"], (string?)m["details"]?["quantization_level"] }.Where(s => !string.IsNullOrEmpty(s))),
                    ((double?)m["size"] ?? 0) / 1e9))
                .ToArray();
            return new EngineStatus(true, models, true);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return new EngineStatus(false, [], await Task.Run(FindExe) is not null);
        }
    }

    public override async Task<string?> StartAsync()
    {
        if ((await StatusAsync()).Running) return null;
        var exe = await Task.Run(FindExe);
        if (exe is null) return "Ollama was not found. Install it from https://ollama.com";
        try { using var p = Process.Start(new ProcessStartInfo(exe, "serve") { UseShellExecute = false, CreateNoWindow = true }); }
        catch (Exception e) { return "Could not start Ollama: " + e.Message; }
        return await WaitUntilRunning(30) ? null : "Ollama did not respond in time.";
    }

    public override async IAsyncEnumerable<ChatChunk> ChatAsync(ChatRequest r, [EnumeratorCancellation] CancellationToken ct)
    {
        var messages = new JsonArray();
        if (r.System.Trim().Length > 0) messages.Add(new JsonObject { ["role"] = "system", ["content"] = r.System });
        foreach (var m in r.Messages.Where(HasSomething))
        {
            var o = new JsonObject { ["role"] = m.Role, ["content"] = FullText(m) };
            var images = ImagesBase64(m).Select(b => (JsonNode)b).ToArray();
            if (images.Length > 0) o["images"] = new JsonArray(images);
            messages.Add(o);
        }
        // Ebben a válaszban már lefuttatott toolok: a modell kérése, aztán az eredmények.
        foreach (var round in r.Rounds ?? [])
        {
            messages.Add(new JsonObject
            {
                ["role"] = "assistant", ["content"] = round.Content,
                ["tool_calls"] = new JsonArray([.. round.Calls.Select(c => (JsonNode)new JsonObject
                    { ["function"] = new JsonObject { ["name"] = c.Name, ["arguments"] = c.Args.DeepClone() } })])
            });
            for (int i = 0; i < round.Calls.Count; i++)
                messages.Add(new JsonObject { ["role"] = "tool", ["tool_name"] = round.Calls[i].Name, ["content"] = round.Results[i] });
        }
        var payload = new JsonObject
        {
            ["model"] = r.Model, ["messages"] = messages, ["stream"] = true, ["keep_alive"] = "30m", ["think"] = r.Think,
            ["options"] = new JsonObject { ["temperature"] = r.Temperature, ["num_ctx"] = r.Context }
        };
        if (r.Tools is { Count: > 0 } tools && !NoTools.Contains(r.Model)) payload["tools"] = ToolsJson(tools);

        using var resp = await Open(payload, ct);
        using var reader = new StreamReader(await resp.Content.ReadAsStreamAsync(ct), Encoding.UTF8);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            JsonNode? o;
            try { o = JsonNode.Parse(line); } catch (JsonException) { continue; }
            if ((string?)o?["error"] is { } err) throw new LlmException(err);
            var m = o?["message"];
            int tokens = 0; double speed = 0;
            if ((bool?)o?["done"] == true)
            {
                tokens = (int?)o["eval_count"] ?? 0;
                var ns = (double?)o["eval_duration"] ?? 0;
                if (ns > 0) speed = tokens / (ns / 1e9);
            }
            List<ToolCall>? calls = null;
            foreach (var c in m?["tool_calls"] as JsonArray ?? [])
            {
                if ((string?)c?["function"]?["name"] is not { Length: > 0 } name) continue;
                (calls ??= []).Add(new ToolCall((string?)c["id"] ?? Guid.NewGuid().ToString("N")[..8], name, ParseArgs(c["function"]?["arguments"])));
            }
            yield return new ChatChunk((string?)m?["content"] ?? "", (string?)m?["thinking"] ?? "", tokens, speed, calls);
        }
    }

    private async Task<HttpResponseMessage> Open(JsonObject payload, CancellationToken ct)
    {
        while (true)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, Url + "/api/chat") { Content = JsonBody(payload) };
            HttpResponseMessage resp;
            try { resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct); }
            catch (HttpRequestException) { throw new LlmException("Ollama is offline. Press \"Start engine\" and try again."); }
            if (resp.IsSuccessStatusCode) return resp;
            using (resp)
            {
                var msg = ErrorText(await resp.Content.ReadAsStringAsync(ct), resp.StatusCode);
                // Ennek a modellnek nincs „thinking” kapcsolója: megpróbáljuk nélküle.
                if (payload.ContainsKey("think") && msg.Contains("think", StringComparison.OrdinalIgnoreCase)) { payload.Remove("think"); continue; }
                // Ez a modell nem tud toolt használni: megjegyezzük, és nélküle kérdezzük újra.
                if (payload.ContainsKey("tools") && SaysNoTools(msg)) { payload.Remove("tools"); NoTools.Add((string?)payload["model"] ?? ""); continue; }
                throw new LlmException(msg);
            }
        }
    }

    public override async IAsyncEnumerable<PullProgress> DownloadAsync(string model, [EnumeratorCancellation] CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, Url + "/api/pull") { Content = JsonBody(new JsonObject { ["model"] = model, ["stream"] = true }) };
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) throw new LlmException(ErrorText(await resp.Content.ReadAsStringAsync(ct), resp.StatusCode));
        using var reader = new StreamReader(await resp.Content.ReadAsStreamAsync(ct), Encoding.UTF8);
        bool ok = false;
        var layers = new Dictionary<string, (double Done, double Total)>(); // egy modell több darabból áll
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var o = JsonNode.Parse(line);
            if ((string?)o?["error"] is { } err) throw new LlmException(err);
            var status = (string?)o?["status"] ?? "";
            ok |= status == "success";
            if ((string?)o?["digest"] is { } digest && (double?)o["total"] is { } total) layers[digest] = ((double?)o["completed"] ?? 0, total);
            yield return new PullProgress(status, layers.Values.Sum(l => l.Done), layers.Values.Sum(l => l.Total));
        }
        if (!ok) throw new LlmException("The download stopped before it finished. Try again, it continues where it left off.");
    }

    public override async Task DeleteAsync(string model)
    {
        using var req = new HttpRequestMessage(HttpMethod.Delete, Url + "/api/delete") { Content = JsonBody(new JsonObject { ["model"] = model }) };
        using var resp = await Http.SendAsync(req);
        if (!resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.NotFound)
            throw new LlmException(ErrorText(await resp.Content.ReadAsStringAsync(), resp.StatusCode));
    }
}
