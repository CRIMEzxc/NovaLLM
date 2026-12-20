using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using System.Windows.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nova.Models;
using Nova.Remote;
using Nova.Services;

namespace Nova;

/// <summary>
/// The Mac and Linux version: runs in the background, its interface opens in its own window (or, run by hand, in the browser). Only this computer can reach it,
/// with a secret key. Other devices connect with a code, just like on Windows.
/// </summary>
public static class Program
{
    private const int FirstPort = 8790;
    private static string TokenFile => Path.Combine(StateStore.Folder, "local.json");

    public static async Task Main(string[] args)
    {
        bool quiet = args.Contains("--no-browser");
        var saved = ReadSaved();
        if (saved is { } s && await IsAlive(s.Port, s.Token))
        {
            if (!quiet) Open(s.Port, s.Token);
            Console.WriteLine($"NovaLLM: opened the running app (port {s.Port})");
            return; // already running: just open it
        }

        var token = saved?.Token ?? Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var ui = new Dispatcher();
        var desk = await ui.InvokeAsync(() => new Desk(ui)).Task;

        for (int port = FirstPort; port < FirstPort + 20; port++)
        {
            var app = Build(desk, token, port);
            try { await app.StartAsync(); }
            catch (IOException) { await app.DisposeAsync(); continue; } // port in use: try the next one
            Save(port, token);
            Console.WriteLine($"NovaLLM: ready on port {port}");
            if (!quiet) Open(port, token);
            else if (!Console.IsOutputRedirected) Console.WriteLine($"NovaLLM: http://127.0.0.1:{port}/#t={token}"); // not into a log file: the key is secret
            Console.WriteLine("NovaLLM: stopped (" + await desk.WaitForQuit() + ")");
            await app.StopAsync(new CancellationTokenSource(800).Token);
            return;
        }
        Console.Error.WriteLine("No free port.");
    }

    private static (int Port, string Token)? ReadSaved()
    {
        try
        {
            var o = JsonNode.Parse(File.ReadAllText(TokenFile));
            return (string?)o?["token"] is { Length: 64 } t ? ((int?)o["port"] ?? 0, t) : null;
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { return null; }
    }

    private static void Save(int port, string token)
    {
        Directory.CreateDirectory(StateStore.Folder);
        File.Delete(TokenFile);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var f = new FileStream(TokenFile, options);
        f.Write(Encoding.UTF8.GetBytes(new JsonObject { ["port"] = port, ["token"] = token }.ToJsonString()));
    }

    private static async Task<bool> IsAlive(int port, string token)
    {
        try
        {
            using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(1.5) };
            using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/api/rpc") { Content = new StringContent("{\"m\":\"hello\"}") };
            req.Headers.Add("X-Nova", token);
            return (await http.SendAsync(req)).IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or ArgumentException) { return false; }
    }

    private static void Open(int port, string token)
    {
        var url = $"http://127.0.0.1:{port}/#t={token}";
        try
        {
            using var p = Process.Start(new ProcessStartInfo(OperatingSystem.IsMacOS() ? "/usr/bin/open" : "xdg-open", [url]));
            if (p is not null && p.WaitForExit(10_000) && p.ExitCode != 0)
            {
                Console.WriteLine(OperatingSystem.IsMacOS() ? $"NovaLLM: the browser didn't open (exit code {p.ExitCode}), trying again"
                    : $"NovaLLM: no browser opened (exit code {p.ExitCode}). Start NovaLLM again from a desktop session to open it.");
                if (OperatingSystem.IsMacOS()) Process.Start(new ProcessStartInfo("/usr/bin/osascript", ["-e", $"open location \"{url}\""]))?.Dispose();
            }
        }
        catch (System.ComponentModel.Win32Exception) { Console.WriteLine($"NovaLLM: couldn't open the browser. Open http://127.0.0.1:{port}/ yourself."); }
    }

    private static WebApplication Build(Desk desk, string token, int port)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => { o.Listen(IPAddress.Loopback, port); o.Limits.MaxRequestBodySize = 30_000_000; });
        var app = builder.Build();
        string page;
        using (var r = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("web/index.html")!)) page = r.ReadToEnd();
        page = page.Replace("<head>", "<head><script>window.NOVA_LAN=1;window.NOVA_LOCAL=1</script>");

        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            // A foreign website must not reach the program running on your computer.
            if (ctx.Request.Host.Host is not ("127.0.0.1" or "localhost")) { ctx.Response.StatusCode = 403; return; }
            await next(ctx);
        });
        app.MapGet("/", () => Results.Content(page, "text/html; charset=utf-8"));
        app.MapPost("/api/rpc", async ctx =>
        {
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(ctx.Request.Headers["X-Nova"].ToString()), Encoding.UTF8.GetBytes(token))) { ctx.Response.StatusCode = 401; return; }
            JsonObject? q;
            try { q = await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject; } catch (JsonException) { q = null; }
            if (q is null) { ctx.Response.StatusCode = 400; return; }
            if ((string?)q["m"] == "watch") { await Watch(ctx, desk); return; }
            var reply = new JsonObject();
            try { reply["r"] = await desk.Call((string?)q["m"] ?? "", q["p"] as JsonObject ?? []); }
            catch (Exception e) when (e is LlmException or FormatException or IOException or HttpRequestException) { reply["x"] = e.Message; }
            ctx.Response.ContentType = "application/json; charset=utf-8";
            await ctx.Response.WriteAsync(reply.ToJsonString());
        });
        return app;
    }

    private static async Task Watch(HttpContext ctx, Desk desk)
    {
        var queue = Channel.CreateUnbounded<JsonObject>();
        using var _ = desk.Watch(o => queue.Writer.TryWrite(o));
        ctx.Response.ContentType = "application/x-ndjson";
        try
        {
            var line = "{\"e\":\"open\"}";
            while (true)
            {
                await ctx.Response.WriteAsync(line + "\n", ctx.RequestAborted);
                await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
                wait.CancelAfter(10_000);
                try { line = (await queue.Reader.ReadAsync(wait.Token)).ToJsonString(); }
                catch (OperationCanceledException) when (!ctx.RequestAborted.IsCancellationRequested) { line = "{\"e\":\"beat\"}"; }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException) { /* the page was closed */ }
    }
}
