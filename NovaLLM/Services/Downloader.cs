using System.IO;
using System.Net.Http;
using System.Text.Json;
using Nova.Models;

namespace Nova.Services;

/// <summary>A model download in the background. It continues after the sheet is closed.</summary>
public class Downloader(ChatEngine engine) : Observable
{
    private CancellationTokenSource? _cts;
    private string _name = "", _detail = "";
    private double _percent;
    private bool _active;

    public string Name { get => _name; private set => Set(ref _name, value); }
    public string Detail { get => _detail; private set => Set(ref _detail, value); }
    public double Percent { get => _percent; private set => Set(ref _percent, value); }
    public bool Active { get => _active; private set => Set(ref _active, value); }

    /// <summary>Done: model name and the error text (null if it worked).</summary>
    public event Action<string, string?>? Finished;

    public async Task Start(string model)
    {
        if (Active) return;
        using var cts = _cts = new CancellationTokenSource();
        (Name, Detail, Percent, Active) = (model.Replace("https://huggingface.co/", "").Replace("hf.co/", ""), "Starting", 0, true);
        string? problem = null;
        var provider = engine.Provider;
        var speed = new Queue<(long Time, double Done)>();
        try
        {
            if (!engine.Status.Running && await engine.Start() is { } p) throw new LlmException(p);
            await foreach (var s in provider.DownloadAsync(model, cts.Token))
            {
                if (s.Total <= 0) { Detail = s.Status is "" or "starting" ? "Starting" : s.Status; continue; }
                speed.Enqueue((Environment.TickCount64, s.Done));
                while (speed.Count > 2 && speed.Peek().Time < Environment.TickCount64 - 5000) speed.Dequeue();
                var (t0, d0) = speed.Peek();
                double seconds = (Environment.TickCount64 - t0) / 1000.0, rate = seconds > 0.5 ? (s.Done - d0) / seconds : 0;
                Percent = Math.Clamp(s.Done / s.Total * 100, 0, 100);
                Detail = $"{s.Done / 1e9:0.0} of {s.Total / 1e9:0.0} GB" + (rate > 0 ? $", {rate / 1e6:0.#} MB/s" : "");
            }
        }
        catch (OperationCanceledException) { problem = "Download stopped"; }
        catch (Exception e) when (e is LlmException or HttpRequestException or IOException or JsonException) { problem = e.Message; }
        Active = false;
        _cts = null;
        await engine.Refresh();
        Finished?.Invoke(Name, problem);
    }

    public void Cancel() => _cts?.Cancel();
}
