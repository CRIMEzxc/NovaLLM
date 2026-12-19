using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nova.Models;
using Nova.Services;

namespace Nova.Remote;

/// <summary>
/// The app also serves the same web page on your own Wi-Fi, without the internet.
/// Here too you need the code, and here too you have to approve the device.
/// </summary>
public class LanServer(RemoteHub hub, RemoteApi api)
{
    private const int FirstPort = 8765;
    private WebApplication? _app;
    private int _port;

    public string Url => _app is null ? "" : $"http://{LanIp()}:{_port}";

    public async Task<string?> Start()
    {
        for (int port = FirstPort; port < FirstPort + 20; port++)
        {
            var app = await Task.Run(() => Build(port));
            try
            {
                await Task.Run(() => app.StartAsync());
                (_app, _port) = (app, port);
                return null;
            }
            catch (IOException) { await app.DisposeAsync(); } // port in use: try the next one
        }
        return "No free port for the same Wi-Fi address.";
    }

    public void Stop()
    {
        var app = _app;
        _app = null;
        if (app is null) return;
        Task.Run(async () =>
        {
            using var cts = new CancellationTokenSource(500);
            try { await app.StopAsync(cts.Token); } catch (OperationCanceledException) { }
            await app.DisposeAsync();
        }).Wait(3000);
    }

    private WebApplication Build(int port)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => { o.Listen(IPAddress.Any, port); o.Limits.MaxRequestBodySize = 30_000_000; });
        var app = builder.Build();

        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            // A foreign website can't send such a header, so it can't misuse your browser.
            if (HttpMethods.IsPost(ctx.Request.Method) && !ctx.Request.Headers.ContainsKey("X-Nova")) { ctx.Response.StatusCode = 403; return; }
            await next(ctx);
        });
        app.MapGet("/", () => Results.Content(WebText("index.html").Replace("<head>", "<head><script>window.NOVA_LAN=1</script>"), "text/html; charset=utf-8"));
        app.MapPost("/api/pair", Pair);
        app.MapPost("/api/rpc", Rpc);
        return app;
    }

    private static string WebText(string name)
    {
        using var s = typeof(LanServer).Assembly.GetManifestResourceStream("web/" + name)!;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    private async Task Pair(HttpContext ctx)
    {
        var body = await Body(ctx);
        var code = ((string?)body?["code"] ?? "").ToUpperInvariant();
        if (!hub.CheckCode(code) || !hub.ConsumeCode(code))
        {
            await Task.Delay(600);
            await Json(ctx, 403, new JsonObject { ["error"] = "code" });
            return;
        }
        var name = RemoteHub.CleanName((string?)body?["name"] ?? "");
        if (!await hub.Ask(name, "lan")) { await Json(ctx, 403, new JsonObject { ["error"] = "denied" }); return; }
        var key = RandomNumberGenerator.GetBytes(32);
        var device = hub.AddDevice(name, "lan", key);
        await Json(ctx, 200, new JsonObject { ["token"] = device.Id + "." + Convert.ToHexStringLower(key) });
    }

    private async Task Rpc(HttpContext ctx)
    {
        if (FindDevice(ctx) is not { } device) { await Json(ctx, 401, new JsonObject { ["error"] = "signed out" }); return; }
        if (await Body(ctx) is not { } q) { ctx.Response.StatusCode = 400; return; }
        hub.Seen(device);
        var method = (string?)q["m"] ?? "";
        if (method == "watch") { await Watch(ctx); return; }
        var reply = new JsonObject();
        try { reply["r"] = await api.Call(method, q["p"] as JsonObject ?? []); }
        catch (Exception e) when (e is LlmException or FormatException or IOException) { reply["x"] = e.Message; }
        await Json(ctx, 200, reply);
    }

    /// <summary>A response that stays open: one event per line.</summary>
    private async Task Watch(HttpContext ctx)
    {
        var queue = Channel.CreateUnbounded<JsonObject>();
        var unwatch = api.Watch(o => { queue.Writer.TryWrite(o); return Task.CompletedTask; });
        ctx.Response.ContentType = "application/x-ndjson";
        try
        {
            await ctx.Response.WriteAsync("{\"e\":\"open\"}\n", ctx.RequestAborted);
            await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
            while (hub.Enabled && FindDevice(ctx) is not null)
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
                wait.CancelAfter(4_000);
                var line = "{\"e\":\"beat\"}";
                try { line = (await queue.Reader.ReadAsync(wait.Token)).ToJsonString(); }
                catch (OperationCanceledException) when (!ctx.RequestAborted.IsCancellationRequested) { /* just a keep-alive */ }
                if (FindDevice(ctx) is null) break; // you removed the device meanwhile
                await ctx.Response.WriteAsync(line + "\n", ctx.RequestAborted);
                await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException) { /* the page was closed */ }
        finally { unwatch(); }
    }

    private Device? FindDevice(HttpContext ctx)
    {
        var token = ctx.Request.Headers["X-Nova"].ToString().Split('.');
        if (token.Length != 2 || token[1].Length != 64) return null;
        try { return hub.FindDevice(token[0], Convert.FromHexString(token[1])); }
        catch (FormatException) { return null; }
    }

    private static async Task<JsonObject?> Body(HttpContext ctx)
    {
        try { return await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject; }
        catch (JsonException) { return null; }
    }

    private static Task Json(HttpContext ctx, int status, JsonObject o)
    {
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        return ctx.Response.WriteAsync(o.ToJsonString());
    }

    private static string LanIp()
    {
        try
        {
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Connect("10.255.255.255", 1); // sends nothing, only shows which of our network addresses is live
            return ((IPEndPoint)s.LocalEndPoint!).Address.ToString();
        }
        catch (SocketException) { return "127.0.0.1"; }
    }
}
