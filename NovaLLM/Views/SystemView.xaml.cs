using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Nova.Services;

namespace Nova.Views;

public partial class SystemView : UserControl
{
    private readonly MainWindow? _main;
    private readonly SystemInfo _info = new();
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _reading;

    public SystemView() => InitializeComponent();

    public SystemView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        _clock.Tick += async (_, _) => await Read();
        Loaded += async (_, _) => { _info.Cpu(); await Task.Delay(400); await Read(); _clock.Start(); };
        Unloaded += (_, _) => _clock.Stop();
        CpuText.Text = $"{Environment.ProcessorCount} threads";
    }

    private async Task Read()
    {
        if (_reading) return;
        _reading = true;
        CpuGauge.Value = _info.Cpu();
        var (used, total) = SystemInfo.Memory();
        RamGauge.Value = total > 0 ? used / total * 100 : 0;
        RamText.Text = $"{used:0.0} of {total:0} GB";
        DriveList.ItemsSource = await Task.Run(SystemInfo.Drives);
        var gpu = await _info.Gpu();
        GpuPanel.Visibility = VramPanel.Visibility = gpu is null ? Visibility.Collapsed : Visibility.Visible;
        NoGpuText.Visibility = gpu is null ? Visibility.Visible : Visibility.Collapsed;
        if (gpu is not null)
        {
            SubText.Text = gpu.Name;
            GpuGauge.Value = gpu.Load;
            GpuText.Text = $"{gpu.Temperature:0} °C";
            VramGauge.Value = gpu.TotalGb > 0 ? gpu.UsedGb / gpu.TotalGb * 100 : 0;
            VramText.Text = $"{gpu.UsedGb:0.0} of {gpu.TotalGb:0} GB";
        }
        _reading = false;
    }

    private void Ask_Click(object sender, RoutedEventArgs e)
    {
        var lines = new List<string> { $"Processor: {CpuGauge.Value:0}% busy, {CpuText.Text}", $"Memory: {RamText.Text} used" };
        if (GpuPanel.IsVisible) lines.Add($"Graphics card: {SubText.Text}, {GpuGauge.Value:0}% busy, {GpuText.Text}, video memory {VramText.Text} used");
        foreach (var d in DriveList.ItemsSource as DriveState[] ?? []) lines.Add($"Drive {d.Name} {d.Text}");
        _main?.CloseSheet();
        _main?.SendText("This is the current state of my PC:\n" + string.Join("\n", lines) + "\n\nIs anything worth worrying about, and which size of local AI model fits it best?");
    }
}
