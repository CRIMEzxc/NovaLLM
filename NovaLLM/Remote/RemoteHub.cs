using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nova.Models;
using Nova.Services;

namespace Nova.Remote;

/// <summary>
/// Pairing with a code and managing connected devices. The internet connection goes through free public
/// MQTT relays, encrypted end to end (see Crypto.cs).
/// </summary>
public class RemoteHub
{
    /// <summary>The web page (Web/index.html, RELAYS) must have the same list.</summary>
    private static readonly string[] Brokers =
        Environment.GetEnvironmentVariable("NOVA_RELAYS")?.Split(',') ?? ["wss://broker.emqx.io:8084/mqtt", "wss://broker.hivemq.com:8884/mqtt"];

    private const string Prefix = "novallm/1/";
    private const int MaxTries = 5, Piece = 45_000;

    private sealed class Session
    {
        public required string Id, Room;
        public required Device Device;
        public required byte[] KeyIn, KeyOut;
        public required MqttLink Link;
        public long LastIn = -1, NextOut;
        public MemoryStream Partial = new();
        public Action? Unwatch;
        public readonly SemaphoreSlim Order = new(1, 1);
        public DateTime Seen = DateTime.UtcNow;
    }

    private readonly RemoteApi _api;
    private readonly LanServer _lan;
    private readonly ConcurrentDictionary<MqttLink, bool> _links = [];
    private readonly ConcurrentDictionary<string, Session> _sessions = [];
    private readonly ConcurrentDictionary<string, (Device Device, byte[] Key)> _rooms = [];
    private CancellationTokenSource? _life;
    private readonly object _pairLock = new();
    private (string Code, string Room, byte[] Auth, DateTime Expires)? _pairing;
    private int _tries, _asking;

    public List<Device> Devices { get; } = StateStore.LoadDevices();
    public bool Enabled => _life is not null;
    public bool RelayOnline => !_links.IsEmpty;
    public string? Code => _pairing?.Code;
    public DateTime? CodeExpires => _pairing?.Expires;
    public string LanUrl => _lan.Url;
    /// <summary>A new device is waiting for your answer.</summary>
    public bool IsAsking => _asking > 0;

    /// <summary>The interface asks you: do you let this device in?</summary>
    public Func<string, string, Task<bool>> Approve { get; set; } = (_, _) => Task.FromResult(false);
    /// <summary>Anything changed (code, devices, connection). May come from a background thread.</summary>
    public event Action? Changed;

    public RemoteHub(RemoteApi api)
    {
        _api = api;
        _lan = new LanServer(this, api);
        api.Control.Hub = this;
        foreach (var d in Devices) AddRoom(d);
    }

    public async Task<string?> Start()
    {
        if (Enabled) return null;
        _life = new CancellationTokenSource();
        foreach (var b in Brokers) _ = KeepConnected(new Uri(b.Trim()), _life.Token);
        var problem = await _lan.Start();
        Changed?.Invoke();
        return problem;
    }

    public void Stop()
    {
        _life?.Cancel();
        _life = null;
        EndPairing();
        foreach (var s in _sessions.Values) Close(s);
        _lan.Stop();
        Changed?.Invoke();
    }

    // ==================== code ====================

    public async Task NewCode()
    {
        var old = _pairing?.Room;
        var code = Crypto.NewCode();
        var (room, auth) = await Task.Run(() => Crypto.FromCode(code));
        lock (_pairLock) { _pairing = (code, room, auth, DateTime.Now.AddMinutes(10)); _tries = 0; }
        await Topics(room, true);
        if (old is not null) await Topics(old, false);
        Changed?.Invoke();
    }

    public void EndPairing()
    {
        var old = _pairing?.Room;
        lock (_pairLock) _pairing = null;
        if (old is not null) _ = Topics(old, false);
        Changed?.Invoke();
    }

    /// <summary>Wi-Fi pairing: checks the code. After 5 wrong tries a new code is made.</summary>
    public bool CheckCode(string code)
    {
        lock (_pairLock)
        {
            if (_pairing is not { } p || p.Expires < DateTime.Now) return false;
            if (Crypto.Same(Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(p.Code))) return true;
            if (++_tries < MaxTries) return false;
            _pairing = null;
        }
        _ = NewCode();
        return false;
    }

    /// <summary>Single use only: whoever gets here first gets the code.</summary>
    public bool ConsumeCode(string code)
    {
        lock (_pairLock)
        {
            if (_pairing?.Code != code) return false;
            var room = _pairing.Value.Room;
            _pairing = null;
            _ = Topics(room, false);
        }
        Changed?.Invoke();
        return true;
    }

    public async Task<bool> Ask(string name, string kind)
    {
        Interlocked.Increment(ref _asking);
        try { return await Approve(name, kind); }
        finally { Interlocked.Decrement(ref _asking); }
    }

    public Device AddDevice(string name, string kind, byte[] key)
    {
        var device = new Device { Id = Crypto.RoomOf(key), Name = CleanName(name), Kind = kind, Key = StateStore.Protect(key) };
        lock (Devices) { Devices.Add(device); StateStore.SaveDevices(Devices); }
        AddRoom(device);
        Changed?.Invoke();
        return device;
    }

    public void RemoveDevice(Device device)
    {
        lock (Devices) { Devices.Remove(device); StateStore.SaveDevices(Devices); }
        _rooms.TryRemove(device.Id, out _);
        _ = Topics(device.Id, false);
        foreach (var s in _sessions.Values.Where(s => s.Device == device)) Close(s);
        Changed?.Invoke();
    }

    public Device? FindDevice(string id, byte[] key) =>
        _rooms.TryGetValue(id, out var r) && Crypto.Same(r.Key, key) ? r.Device : null;

    public void Seen(Device device)
    {
        if (DateTime.Now - device.LastSeen < TimeSpan.FromMinutes(1)) return;
        device.LastSeen = DateTime.Now;
        lock (Devices) StateStore.SaveDevices(Devices);
        Changed?.Invoke();
    }

    public static string CleanName(string name)
    {
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return name.Length == 0 ? "Unknown device" : name.Length > 40 ? name[..40] : name;
    }

    private void AddRoom(Device d)
    {
        if (StateStore.Unprotect(d.Key) is not { } key) return;
        _rooms[d.Id] = (d, key);
        if (d.Kind == "relay") _ = Topics(d.Id, true);
    }

    // ==================== relay ====================

    private async Task KeepConnected(Uri broker, CancellationToken ct)
    {
        int wait = 2;
        while (!ct.IsCancellationRequested)
        {
            // work mode: nothing goes through the internet relays, phones connect on the same network only
            if (_api.Settings.WorkMode) { try { await Task.Delay(TimeSpan.FromSeconds(3), ct); } catch (OperationCanceledException) { return; } continue; }
            using var link = new MqttLink(broker);
            link.Received += (topic, payload) => OnMessage(link, topic, payload, ct);
            try
            {
                await link.Run(async () =>
                {
                    _links[link] = true;
                    wait = 2;
                    if (_pairing is { } p) await link.Subscribe(Prefix + p.Room + "/a", ct);
                    foreach (var (room, r) in _rooms) if (r.Device.Kind == "relay") await link.Subscribe(Prefix + room + "/a", ct);
                    Changed?.Invoke();
                }, ct);
            }
            catch (Exception e) when (e is WebSocketException or IOException or OperationCanceledException or InvalidOperationException) { /* we try again */ }
            _links.TryRemove(link, out _);
            foreach (var s in _sessions.Values.Where(s => s.Link == link)) Close(s);
            Changed?.Invoke();
            try { await Task.Delay(TimeSpan.FromSeconds(wait), ct); } catch (OperationCanceledException) { return; }
            wait = Math.Min(wait * 2, 20);
        }
    }

    private async Task Topics(string room, bool on)
    {
        foreach (var link in _links.Keys)
            try
            {
                if (on) await link.Subscribe(Prefix + room + "/a", CancellationToken.None);
                else await link.Unsubscribe(Prefix + room + "/a", CancellationToken.None);
            }
            catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { /* the connection just dropped */ }
    }

    private static Task Reply(MqttLink link, string room, JsonObject o, CancellationToken ct) =>
        link.Publish(Prefix + room + "/w", Encoding.UTF8.GetBytes(o.ToJsonString()), ct);

    private static string B64(byte[] b) => Convert.ToBase64String(b);

    private async Task OnMessage(MqttLink link, string topic, byte[] payload, CancellationToken ct)
    {
        try
        {
            if (!topic.StartsWith(Prefix) || !topic.EndsWith("/a") || payload.Length > 200_000) return;
            var room = topic[Prefix.Length..^2];
            if (JsonNode.Parse(payload) is not JsonObject m) return;
            if (_pairing is { } p && p.Room == room) { if ((string?)m["t"] == "pair1") await Pair(link, p, m, ct); }
            else if (_rooms.TryGetValue(room, out var r))
            {
                if ((string?)m["t"] == "s1") await OpenSession(link, room, r.Device, r.Key, m, ct);
                else if ((string?)m["s"] is { } sid && _sessions.TryGetValue(sid, out var s) && s.Room == room) await OnSealed(s, m, ct);
            }
        }
        catch (Exception e) when (e is JsonException or FormatException or CryptographicException or InvalidOperationException
                                      or WebSocketException or OperationCanceledException or IOException or ObjectDisposedException)
        {
            // broken or forged message: ignore it
        }
    }

    private async Task Pair(MqttLink link, (string Code, string Room, byte[] Auth, DateTime Expires) p, JsonObject m, CancellationToken ct)
    {
        if (p.Expires < DateTime.Now) return;
        var theirs = Convert.FromBase64String((string?)m["pub"] ?? "");
        var name = (string?)m["name"] ?? "";
        var mac = Convert.FromBase64String((string?)m["mac"] ?? "");
        if (!Crypto.Same(mac, Crypto.Mac(p.Auth, "web", theirs, Encoding.UTF8.GetBytes(name)))) { CheckCode(""); return; }
        if (!ConsumeCode(p.Code)) return; // someone has already used this code

        await Reply(link, p.Room, new JsonObject { ["t"] = "wait" }, ct);
        if (!await Ask(CleanName(name), "relay")) { await Reply(link, p.Room, new JsonObject { ["t"] = "deny" }, ct); return; }

        using var mine = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var pub = Crypto.PublicKey(mine);
        var key = Crypto.Expand(Crypto.Agree(mine, theirs), "novallm device key", 32, p.Auth);
        AddDevice(name, "relay", key);
        await Reply(link, p.Room, new JsonObject { ["t"] = "pair2", ["pub"] = B64(pub), ["mac"] = B64(Crypto.Mac(p.Auth, "app", theirs, pub)) }, ct);
    }

    private async Task OpenSession(MqttLink link, string room, Device device, byte[] key, JsonObject m, CancellationToken ct)
    {
        var auth = Crypto.Expand(key, "auth", 32);
        var theirs = Convert.FromBase64String((string?)m["n"] ?? "");
        if (theirs.Length != 16 || !Crypto.Same(Convert.FromBase64String((string?)m["m"] ?? ""), Crypto.Mac(auth, "s1", theirs))) return;
        var mine = RandomNumberGenerator.GetBytes(16);
        var keys = Crypto.Expand(key, "session", 64, [.. theirs, .. mine]);
        var s = new Session { Id = Convert.ToHexStringLower(mine[..8]), Room = room, Device = device, KeyIn = keys[..32], KeyOut = keys[32..], Link = link };
        _sessions[s.Id] = s;
        // At most 4 open pages per device
        foreach (var old in _sessions.Values.Where(x => x.Device == device).OrderByDescending(x => x.Seen).Skip(4)) Close(old);
        Seen(device);
        await Reply(link, room, new JsonObject { ["t"] = "s2", ["n"] = B64(mine), ["m"] = B64(Crypto.Mac(auth, "s2", theirs, mine)) }, ct);
    }

    private async Task OnSealed(Session s, JsonObject m, CancellationToken ct)
    {
        string? json = null;
        lock (s.Partial)
        {
            long n = (long?)m["n"] ?? -1;
            if (n <= s.LastIn) return; // replayed message
            var plain = Crypto.Open(s.KeyIn, n, Convert.FromBase64String((string?)m["d"] ?? ""));
            bool gap = n != s.LastIn + 1;
            s.LastIn = n;
            if (gap) s.Partial.SetLength(0);
            if (s.Partial.Length + plain.Length > 30_000_000) { s.Partial.SetLength(0); return; }
            s.Partial.Write(plain, 1, plain.Length - 1);
            if (plain[0] == 0) { json = Encoding.UTF8.GetString(s.Partial.ToArray()); s.Partial.SetLength(0); }
        }
        s.Seen = DateTime.UtcNow;
        if (json is null || JsonNode.Parse(json) is not JsonObject q) return;

        var method = (string?)q["m"] ?? "";
        var reply = new JsonObject { ["i"] = q["i"]?.DeepClone() };
        if (method == "watch")
        {
            s.Unwatch?.Invoke();
            s.Unwatch = _api.Watch(o => SendSealed(s, o, ct));
            reply["r"] = true;
        }
        else
        {
            try { reply["r"] = await _api.Call(method, q["p"] as JsonObject ?? []); }
            catch (Exception e) when (e is LlmException or FormatException or IOException) { reply["x"] = e.Message; }
        }
        await SendSealed(s, reply, ct);
    }

    private async Task SendSealed(Session s, JsonObject o, CancellationToken ct)
    {
        var data = Encoding.UTF8.GetBytes(o.ToJsonString());
        await s.Order.WaitAsync(ct);
        try
        {
            for (int at = 0; at == 0 || at < data.Length; at += Piece)
            {
                int len = Math.Min(Piece, data.Length - at);
                byte[] piece = [(byte)(at + len < data.Length ? 1 : 0), .. data.AsSpan(at, len)];
                long n = s.NextOut++;
                await Reply(s.Link, s.Room, new JsonObject { ["s"] = s.Id, ["n"] = n, ["d"] = B64(Crypto.Seal(s.KeyOut, n, piece)) }, ct);
            }
        }
        finally { s.Order.Release(); }
    }

    private void Close(Session s)
    {
        s.Unwatch?.Invoke();
        _sessions.TryRemove(s.Id, out _);
    }
}
