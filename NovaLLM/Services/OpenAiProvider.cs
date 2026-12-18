using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nova.Services.Tools;

namespace Nova.Services;

/// <summary>Bármilyen OpenAI-kompatibilis szerver: llama.cpp, Jan, KoboldCpp, vLLM, OpenRouter...</summary>
public class OpenAiProvider(string url, string key) : LlmProvider
{
    private readonly string _url = Normalize(url);

    public override string Id => "custom";
    public override string Name => "Custom server";
    public override string BaseUrl => _url;

    /// <summary>A végén lévő /v1-et és a hiányzó http://-t is kezeli.</summary>
    private static string Normalize(string url)
    {
        url = url.Trim().TrimEnd('/');
        if (url.Length > 0 && !url.Contains("://")) url = "http://" + url;
        return url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) ? url[..^3] : url;
    }

    protected HttpRequestMessage Request(HttpMethod method, string path, JsonNode? body = null)
    {
        if (!Uri.TryCreate(_url + path, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new LlmException("The server address is not valid. Check it in Settings.");
        var req = new HttpRequestMessage(method, uri);
        if (key.Length > 0) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        if (body is not null) req.Content = JsonBody(body);
        return req;
    }

    public override async Task<EngineStatus> StatusAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(IsLocal ? 1500 : 8000);
            using var resp = await Http.SendAsync(Request(HttpMethod.Get, "/v1/models"), cts.Token);
            if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return new EngineStatus(false, [], true, "The server refused the API key");
            resp.EnsureSuccessStatusCode();
            var json = JsonNode.Parse(await resp.Content.ReadAsStringAsync(cts.Token));
            var models = (json?["data"] as JsonArray ?? []).Select(m => (string?)m?["id"])
                .Where(id => !string.IsNullOrEmpty(id) && !id.Contains("embed", StringComparison.OrdinalIgnoreCase))
                .Select(id => new ModelInfo(id!)).ToArray();
            return new EngineStatus(true, models, true);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or LlmException)
        {
            return new EngineStatus(false, [], true);
        }
    }

    /// <summary>Az LM Studio a modell képességei alapján tudja, kapcsolható-e a gondolkodás.</summary>
    protected virtual string? ReasoningEffort(ChatRequest r) => null;

    public override async IAsyncEnumerable<ChatChunk> ChatAsync(ChatRequest r, [EnumeratorCancellation] CancellationToken ct)
    {
        var messages = new JsonArray();
        if (r.System.Trim().Length > 0) messages.Add(new JsonObject { ["role"] = "system", ["content"] = r.System });
        foreach (var m in r.Messages.Where(HasSomething))
        {
            var images = ImagesBase64(m).ToArray();
            JsonNode content = FullText(m);
            if (images.Length > 0)
            {
                var parts = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = FullText(m) });
                foreach (var b in images)
                    parts.Add(new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = "data:image/jpeg;base64," + b } });
                content = parts;
            }
            messages.Add(new JsonObject { ["role"] = m.Role, ["content"] = content });
        }
        foreach (var round in r.Rounds ?? [])
        {
            messages.Add(new JsonObject
            {
                ["role"] = "assistant", ["content"] = round.Content,
                ["tool_calls"] = new JsonArray([.. round.Calls.Select(c => (JsonNode)new JsonObject
                {
                    ["id"] = c.Id, ["type"] = "function",
                    ["function"] = new JsonObject { ["name"] = c.Name, ["arguments"] = c.Args.ToJsonString() }
                })])
            });
            for (int i = 0; i < round.Calls.Count; i++)
                messages.Add(new JsonObject { ["role"] = "tool", ["tool_call_id"] = round.Calls[i].Id, ["content"] = round.Results[i] });
        }
        var payload = new JsonObject
        {
            ["model"] = r.Model, ["messages"] = messages, ["stream"] = true, ["temperature"] = r.Temperature,
            ["stream_options"] = new JsonObject { ["include_usage"] = true }
        };
        if (ReasoningEffort(r) is { } effort) payload["reasoning_effort"] = effort;
        if (r.Tools is { Count: > 0 } tools && !NoTools.Contains(r.Model)) payload["tools"] = ToolsJson(tools);

        using var resp = await Open(payload, ct);
        using var reader = new StreamReader(await resp.Content.ReadAsStreamAsync(ct), Encoding.UTF8);
        var clock = new Stopwatch();
        // A tool-hívások darabokban jönnek (név, majd az argumentumok szövege részletekben): itt rakjuk össze őket.
        var pending = new SortedDictionary<int, (string Id, string Name, StringBuilder Args)>();
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (!line.StartsWith("data:")) continue;
            var data = line[5..].Trim();
            if (data == "[DONE]") break;
            JsonNode? o;
            try { o = JsonNode.Parse(data); } catch (JsonException) { continue; }
            if (o?["error"] is not null) throw new LlmException(ErrorText(data, HttpStatusCode.InternalServerError));
            var delta = (o?["choices"] as JsonArray)?.FirstOrDefault()?["delta"];
            foreach (var tc in delta?["tool_calls"] as JsonArray ?? [])
            {
                int index = (int?)tc?["index"] ?? pending.Count;
                (string Id, string Name, StringBuilder Args) cur = pending.TryGetValue(index, out var x) ? x : ("", "", new StringBuilder());
                if ((string?)tc?["id"] is { Length: > 0 } id) cur.Id = id;
                if ((string?)tc?["function"]?["name"] is { Length: > 0 } fn) cur.Name = fn;
                if (tc?["function"]?["arguments"] is JsonValue av && av.TryGetValue(out string? part)) cur.Args.Append(part);
                else if (tc?["function"]?["arguments"] is JsonObject ao) cur.Args.Append(ao.ToJsonString());
                pending[index] = cur;
            }
            // A gondolatmenet mezőneve szerverenként más.
            var thinking = (string?)delta?["reasoning_content"] ?? (string?)delta?["reasoning"] ?? "";
            var content = (string?)delta?["content"] ?? "";
            if ((thinking.Length > 0 || content.Length > 0) && !clock.IsRunning) clock.Start();
            int tokens = (int?)o?["usage"]?["completion_tokens"] ?? 0;
            yield return new ChatChunk(content, thinking, tokens, tokens > 0 && clock.Elapsed.TotalSeconds > 0.05 ? tokens / clock.Elapsed.TotalSeconds : 0);
        }
        if (pending.Count > 0)
            yield return new ChatChunk(Calls: [.. pending.Values.Where(p => p.Name.Length > 0)
                .Select(p => new ToolCall(p.Id.Length > 0 ? p.Id : "call_" + Guid.NewGuid().ToString("N")[..8], p.Name, ParseArgs(JsonValue.Create(p.Args.ToString()))))]);
    }

    private async Task<HttpResponseMessage> Open(JsonObject payload, CancellationToken ct)
    {
        while (true)
        {
            using var req = Request(HttpMethod.Post, "/v1/chat/completions", payload);
            HttpResponseMessage resp;
            try { resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct); }
            catch (HttpRequestException) { throw new LlmException($"{Name} is offline ({BaseUrl}). Start it and try again."); }
            if (resp.IsSuccessStatusCode) return resp;
            using (resp)
            {
                var msg = ErrorText(await resp.Content.ReadAsStringAsync(ct), resp.StatusCode);
                // Nem minden szerver ismeri ezeket a mezőket: hiba esetén megpróbáljuk nélkülük.
                if (payload.ContainsKey("reasoning_effort") && msg.Contains("reasoning", StringComparison.OrdinalIgnoreCase)) { payload.Remove("reasoning_effort"); continue; }
                if (payload.ContainsKey("stream_options") && msg.Contains("stream_options", StringComparison.OrdinalIgnoreCase)) { payload.Remove("stream_options"); continue; }
                if (payload.ContainsKey("tools") && SaysNoTools(msg)) { payload.Remove("tools"); NoTools.Add((string?)payload["model"] ?? ""); continue; }
                throw new LlmException(msg);
            }
        }
    }
}

/// <summary>LM Studio: OpenAI-kompatibilis csevegés, saját modellista és letöltés.</summary>
public class LmStudioProvider() : OpenAiProvider("http://127.0.0.1:1234", "")
{
    private readonly HashSet<string> _canReason = [];

    public override string Id => "lmstudio";
    public override string Name => "LM Studio";
    public override bool CanStart => true;
    public override bool CanDownload => true;
    public override string InstallUrl => "https://lmstudio.ai/download";

    private static string? FindCli()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var path = Path.Combine(home, ".lmstudio", "bin", OperatingSystem.IsWindows() ? "lms.exe" : "lms");
        return File.Exists(path) ? path : null;
    }

    private static bool IsInstalled() => FindCli() is not null || Directory.Exists("/Applications/LM Studio.app") || Directory.Exists(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LM Studio"));

    protected override string? ReasoningEffort(ChatRequest r) => _canReason.Contains(r.Model) ? r.Think ? "medium" : "none" : null;

    public override async Task<EngineStatus> StatusAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(1500);
            using var resp = await Http.SendAsync(Request(HttpMethod.Get, "/api/v1/models"), cts.Token);
            if (resp.StatusCode == HttpStatusCode.Unauthorized)
                return new EngineStatus(false, [], true, "LM Studio asks for an API token. Use \"Custom server\" to enter it.");
            if (resp.IsSuccessStatusCode)
            {
                var json = JsonNode.Parse(await resp.Content.ReadAsStringAsync(cts.Token));
                var models = new List<ModelInfo>();
                foreach (var m in json?["models"] as JsonArray ?? [])
                {
                    if ((string?)m?["type"] != "llm" || (string?)m["key"] is not { Length: > 0 } id) continue;
                    if (m["capabilities"]?["reasoning"] is JsonObject) _canReason.Add(id);
                    models.Add(new ModelInfo(id, string.Join(", ", new[] { (string?)m["params_string"], (string?)m["quantization"]?["name"] }.Where(s => !string.IsNullOrEmpty(s))),
                        ((double?)m["size_bytes"] ?? 0) / 1e9));
                }
                return new EngineStatus(true, [.. models], true);
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return new EngineStatus(false, [], await Task.Run(IsInstalled));
        }
        return await base.StatusAsync(); // régebbi LM Studio: csak az OpenAI-féle lista van
    }

    public override async Task<string?> StartAsync()
    {
        if ((await StatusAsync()).Running) return null;
        if (await Task.Run(FindCli) is not { } cli)
            return "LM Studio was not found. Install it from https://lmstudio.ai, open it once, then try again.";
        try { using var p = Process.Start(new ProcessStartInfo(cli, "server start") { UseShellExecute = false, CreateNoWindow = true }); }
        catch (Exception e) { return "Could not start LM Studio: " + e.Message; }
        return await WaitUntilRunning(40) ? null : "LM Studio did not respond in time. Open it and turn on the server on its Developer page.";
    }

    public override async IAsyncEnumerable<PullProgress> DownloadAsync(string model, [EnumeratorCancellation] CancellationToken ct)
    {
        yield return new PullProgress("starting");
        using var first = await Http.SendAsync(Request(HttpMethod.Post, "/api/v1/models/download", new JsonObject { ["model"] = model }), ct);
        var body = await first.Content.ReadAsStringAsync(ct);
        if (!first.IsSuccessStatusCode) throw new LlmException(ErrorText(body, first.StatusCode));
        var job = JsonNode.Parse(body);
        while (true)
        {
            switch ((string?)job?["status"])
            {
                case "completed" or "already_downloaded": yield return new PullProgress("success", 1, 1); yield break;
                case "failed": throw new LlmException("LM Studio could not download this model.");
            }
            yield return new PullProgress((string?)job?["status"] ?? "downloading", (double?)job?["downloaded_bytes"] ?? 0, (double?)job?["total_size_bytes"] ?? 0);
            if ((string?)job?["job_id"] is not { } id) throw new LlmException("LM Studio did not start the download.");
            await Task.Delay(700, ct);
            using var next = await Http.SendAsync(Request(HttpMethod.Get, "/api/v1/models/download/status/" + Uri.EscapeDataString(id)), ct);
            body = await next.Content.ReadAsStringAsync(ct);
            if (!next.IsSuccessStatusCode) throw new LlmException(ErrorText(body, next.StatusCode));
            job = JsonNode.Parse(body);
        }
    }
}
