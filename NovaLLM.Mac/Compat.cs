// A közös kód néhány Windows-osztályt használ. Itt a Mac-es megfelelőjük, ugyanazon a néven.
using System.Collections.Concurrent;

namespace System.Windows.Threading
{
    public enum DispatcherPriority { Normal }

    public sealed class DispatcherOperation<T>(Task<T> task) { public Task<T> Task => task; }

    /// <summary>Egyetlen szál, ami sorban végzi a feladatokat (Windowson ez a felület szála).</summary>
    public sealed class Dispatcher : SynchronizationContext
    {
        private readonly BlockingCollection<Action> _work = [];
        private readonly Thread _thread;

        public Dispatcher()
        {
            _thread = new Thread(() =>
            {
                SetSynchronizationContext(this);
                foreach (var a in _work.GetConsumingEnumerable())
                    try { a(); } catch (Exception e) { Console.Error.WriteLine(e); }
            }) { IsBackground = true, Name = "Nova" };
            _thread.Start();
        }

        public override void Post(SendOrPostCallback d, object? state) => _work.Add(() => d(state));

        public DispatcherOperation<T> InvokeAsync<T>(Func<T> f)
        {
            var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _work.Add(() => { try { done.SetResult(f()); } catch (Exception e) { done.SetException(e); } });
            return new(done.Task);
        }

        public void Invoke(Action a)
        {
            if (Thread.CurrentThread == _thread) a();
            else InvokeAsync(() => { a(); return true; }).Task.GetAwaiter().GetResult();
        }
    }

    public sealed class DispatcherTimer
    {
        private readonly Timer _timer;
        public DispatcherTimer(TimeSpan every, DispatcherPriority _, EventHandler tick, Dispatcher on) =>
            _timer = new Timer(_ => on.InvokeAsync(() => { tick(this, EventArgs.Empty); return true; }), null, every, every);
    }
}

namespace System.Security.Cryptography
{
    public enum DataProtectionScope { CurrentUser }

    /// <summary>Titkok védelme: a kulcs egy fájlban van, amit csak a te felhasználód olvashat.</summary>
    public static class ProtectedData
    {
        private static readonly byte[] Key = LoadKey();

        private static byte[] LoadKey()
        {
            var path = Path.Combine(Nova.Services.StateStore.Folder, "secret.key");
            if (File.Exists(path) && File.ReadAllBytes(path) is { Length: 32 } old) return old;
            Directory.CreateDirectory(Nova.Services.StateStore.Folder);
            var key = RandomNumberGenerator.GetBytes(32);
            var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using var f = new FileStream(path, options);
            f.Write(key);
            return key;
        }

        public static byte[] Protect(byte[] data, byte[]? _, DataProtectionScope __)
        {
            var box = new byte[12 + data.Length + 16];
            RandomNumberGenerator.Fill(box.AsSpan(0, 12));
            using var aes = new AesGcm(Key, 16);
            aes.Encrypt(box.AsSpan(0, 12), data, box.AsSpan(12, data.Length), box.AsSpan(12 + data.Length));
            return box;
        }

        public static byte[] Unprotect(byte[] box, byte[]? _, DataProtectionScope __)
        {
            if (box.Length < 28) throw new CryptographicException("Too short.");
            var data = new byte[box.Length - 28];
            using var aes = new AesGcm(Key, 16);
            aes.Decrypt(box.AsSpan(0, 12), box.AsSpan(12, data.Length), box.AsSpan(12 + data.Length), data);
            return data;
        }
    }
}
