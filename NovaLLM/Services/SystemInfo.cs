using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace Nova.Services;

public record DriveState(string Name, double FreeGb, double TotalGb)
{
    public double UsedPercent => TotalGb > 0 ? (1 - FreeGb / TotalGb) * 100 : 0;
    public string Text => $"{FreeGb:0} GB free of {TotalGb:0} GB";
}

/// <param name="Load">Terhelés százalékban.</param>
public record GpuState(string Name, double Load, double UsedGb, double TotalGb, double Temperature);

/// <summary>A gép állapota: processzor, memória, videókártya, tárhely.</summary>
public class SystemInfo
{
    private ulong _idle, _total;
    private bool _noNvidia;

    public double Cpu()
    {
        if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user)) return 0;
        ulong total = kernel + user; // a kernel ideje az üresjáratot is tartalmazza
        double dt = total - _total, di = idle - _idle;
        bool first = _total == 0;
        (_idle, _total) = (idle, total);
        return first || dt <= 0 ? 0 : Math.Clamp((1 - di / dt) * 100, 0, 100);
    }

    public static (double UsedGb, double TotalGb) Memory()
    {
        var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref m) ? ((m.TotalPhys - m.AvailPhys) / 1073741824.0, m.TotalPhys / 1073741824.0) : (0, 0);
    }

    public static DriveState[] Drives()
    {
        var list = new List<DriveState>();
        foreach (var d in DriveInfo.GetDrives())
            try { if (d is { DriveType: DriveType.Fixed, IsReady: true }) list.Add(new(d.Name.TrimEnd('\\'), d.AvailableFreeSpace / 1073741824.0, d.TotalSize / 1073741824.0)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* közben lehúzták */ }
        return [.. list];
    }

    /// <summary>NVIDIA-kártyák adatai a meghajtóval érkező nvidia-smi programból. Más kártyánál null.</summary>
    public async Task<GpuState?> Gpu()
    {
        if (_noNvidia) return null;
        try
        {
            using var p = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=name,utilization.gpu,memory.used,memory.total,temperature.gpu --format=csv,noheader,nounits")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            if (p is null) return null;
            using var cts = new CancellationTokenSource(3000);
            var line = await p.StandardOutput.ReadLineAsync(cts.Token);
            var c = line?.Split(',', StringSplitOptions.TrimEntries);
            if (c is not { Length: 5 }) { _noNvidia = true; return null; }
            static double N(string s) => double.TryParse(s, CultureInfo.InvariantCulture, out var d) ? d : 0;
            return new GpuState(c[0], N(c[1]), N(c[2]) / 1024, N(c[3]) / 1024, N(c[4]));
        }
        catch (Win32Exception) { _noNvidia = true; return null; } // nincs NVIDIA-meghajtó
        catch (OperationCanceledException) { return null; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExt; }
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
}
