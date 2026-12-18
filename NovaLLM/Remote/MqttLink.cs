using System.Buffers.Binary;
using System.IO;
using System.Net.WebSockets;
using System.Text;

namespace Nova.Remote;

/// <summary>
/// Apró MQTT 3.1.1 kliens WebSocketen át (QoS 0). Csak azt tudja, ami a közvetítőhöz kell:
/// csatlakozás, feliratkozás, küldés, fogadás. Nem kell hozzá külső csomag.
/// </summary>
public sealed class MqttLink(Uri broker) : IDisposable
{
    private const int MaxPacket = 512 * 1024;
    private readonly ClientWebSocket _ws = new();
    private readonly SemaphoreSlim _sending = new(1, 1);
    private ushort _packetId;

    public Uri Broker => broker;
    public event Func<string, byte[], Task>? Received;

    /// <summary>Csatlakozik, és addig fut, amíg él a kapcsolat.</summary>
    public async Task Run(Func<Task> onConnected, CancellationToken ct)
    {
        _ws.Options.AddSubProtocol("mqtt");
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            await _ws.ConnectAsync(broker, timeout.Token);
            var id = "nova-" + Guid.NewGuid().ToString("N")[..16];
            // protokollnév, 4-es verzió, tiszta munkamenet, 60 mp életjel
            await Send(0x10, [.. Text("MQTT"), 4, 2, 0, 60, .. Text(id)], timeout.Token);
        }

        using var life = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var pings = Task.Run(async () =>
        {
            while (!life.IsCancellationRequested) { await Task.Delay(25_000, life.Token); await Send(0xC0, [], life.Token); }
        }, life.Token);
        try { await Read(onConnected, ct); }
        finally
        {
            life.Cancel();
            try { await pings; } catch (Exception) { /* a kapcsolattal együtt áll le */ }
        }
    }

    public Task Subscribe(string topic, CancellationToken ct) =>
        Send(0x82, [.. Number(++_packetId == 0 ? ++_packetId : _packetId), .. Text(topic), 0], ct);

    public Task Unsubscribe(string topic, CancellationToken ct) =>
        Send(0xA2, [.. Number(++_packetId == 0 ? ++_packetId : _packetId), .. Text(topic)], ct);

    public Task Publish(string topic, byte[] payload, CancellationToken ct) => Send(0x30, [.. Text(topic), .. payload], ct);

    private async Task Read(Func<Task> onConnected, CancellationToken ct)
    {
        var data = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var got = await _ws.ReceiveAsync(chunk, ct);
            if (got.MessageType == WebSocketMessageType.Close) throw new IOException("The relay closed the connection.");
            data.Write(chunk, 0, got.Count);

            var all = data.GetBuffer().AsMemory(0, (int)data.Length);
            int used = 0;
            while (TryPacket(all[used..], out byte head, out var body, out int size))
            {
                used += size;
                switch (head >> 4)
                {
                    case 2: // CONNACK
                        if (body.Span[1] != 0) throw new IOException("The relay refused the connection.");
                        await onConnected();
                        break;
                    case 3: // PUBLISH
                        int n = BinaryPrimitives.ReadUInt16BigEndian(body.Span);
                        var topic = Encoding.UTF8.GetString(body.Span.Slice(2, n));
                        int start = 2 + n + ((head & 6) != 0 ? 2 : 0);
                        var payload = body[start..].ToArray();
                        _ = Received?.Invoke(topic, payload); // sorrendben, a hosszú munkára nem várunk
                        break;
                }
            }
            if (used > 0)
            {
                var rest = all[used..].ToArray();
                data.SetLength(0);
                data.Write(rest);
            }
        }
    }

    private static bool TryPacket(ReadOnlyMemory<byte> m, out byte head, out ReadOnlyMemory<byte> body, out int size)
    {
        (head, body, size) = (0, default, 0);
        var s = m.Span;
        int length = 0, shift = 0, i = 1;
        while (true)
        {
            if (i >= s.Length) return false;
            byte b = s[i++];
            length |= (b & 127) << shift;
            shift += 7;
            if ((b & 128) == 0) break;
            if (shift > 21) throw new IOException("Bad packet.");
        }
        if (length > MaxPacket) throw new IOException("Packet too large.");
        if (s.Length < i + length) return false;
        (head, body, size) = (s[0], m.Slice(i, length), i + length);
        return true;
    }

    private async Task Send(byte head, byte[] body, CancellationToken ct)
    {
        var packet = new List<byte>(body.Length + 5) { head };
        int n = body.Length;
        do { byte b = (byte)(n % 128); n /= 128; packet.Add(n > 0 ? (byte)(b | 128) : b); } while (n > 0);
        packet.AddRange(body);
        await _sending.WaitAsync(ct);
        try { await _ws.SendAsync(packet.ToArray(), WebSocketMessageType.Binary, true, ct); }
        finally { _sending.Release(); }
    }

    private static byte[] Number(ushort v) => [(byte)(v >> 8), (byte)v];
    private static byte[] Text(string s) { var b = Encoding.UTF8.GetBytes(s); return [.. Number((ushort)b.Length), .. b]; }

    public void Dispose() => _ws.Dispose();
}
