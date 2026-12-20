using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Nova.Models;
using Nova.Remote;

namespace Nova.Views;

public partial class DevicesView : UserControl
{
    private readonly MainWindow? _main;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private string? _shown;
    private bool _switching, _making;

    private RemoteHub Hub => _main!.Hub;

    public DevicesView() => InitializeComponent();

    public DevicesView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        void Changed() => Dispatcher.InvokeAsync(Show);
        Hub.Changed += Changed;
        _clock.Tick += async (_, _) =>
        {
            // Expired or already used: here comes the new one.
            bool need = Hub.Enabled && (Hub.CodeExpires is { } t ? t < DateTime.Now : !Hub.IsAsking);
            if (need && !_making && !_switching)
            {
                _making = true;
                await Hub.NewCode();
                _making = false;
            }
            ShowTime();
        };
        Loaded += async (_, _) =>
        {
            if (Hub.Enabled && Hub.Code is null) await Hub.NewCode();
            _clock.Start();
        };
        // The code only lives while this sheet is open.
        Unloaded += (_, _) => { Hub.Changed -= Changed; _clock.Stop(); Hub.EndPairing(); };
        Show();
    }

    private void Show()
    {
        OnSwitch.IsChecked = Hub.Enabled;
        AskSwitch.IsChecked = _main?.State.Settings.AskNewDevices == true;
        CodePanel.Visibility = Hub is { Enabled: true, Code: not null } ? Visibility.Visible : Visibility.Collapsed;
        WherePanel.Visibility = Hub.Enabled ? Visibility.Visible : Visibility.Collapsed;
        StateText.Text = !Hub.Enabled ? "Off. Nobody can reach this PC."
            : Hub.RelayOnline ? "On, over the internet and on this Wi-Fi." : "On for this Wi-Fi. Connecting to the internet relay...";
        LanBox.Text = Hub.LanUrl;
        if (Hub.Code != _shown)
        {
            _shown = Hub.Code;
            Letters.ItemsSource = _shown?.Select(c => c.ToString()).ToArray();
        }
        List<Device> devices;
        lock (Hub.Devices) devices = [.. Hub.Devices.OrderByDescending(d => d.LastSeen)];
        DeviceList.ItemsSource = devices;
        DevicesPanel.Visibility = devices.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowTime();
    }

    private void ShowTime()
    {
        if (Hub.CodeExpires is not { } t) return;
        var left = t - DateTime.Now;
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        TimeBar.Value = left.TotalSeconds;
        TimeText.Text = $"Good for {(int)left.TotalMinutes}:{left.Seconds:00}, for one device";
    }

    private async void OnSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (_switching) return; // against double clicks
        _switching = true;
        bool on = OnSwitch.IsChecked == true;
        await _main!.SetRemote(on);
        if (on) await Hub.NewCode();
        _switching = false;
        Show();
    }

    private void AskSwitch_Click(object sender, RoutedEventArgs e)
    {
        _main!.State.Settings.AskNewDevices = AskSwitch.IsChecked == true;
        _main.SaveSoon();
    }

    private void CopyCode_Click(object sender, RoutedEventArgs e) { if (Hub.Code is { } c) _main!.CopyText(c); }
    private void CopyLan_Click(object sender, RoutedEventArgs e) => _main!.CopyText(LanBox.Text);
    private async void NewCode_Click(object sender, RoutedEventArgs e) => await Hub.NewCode();

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Device d }) return;
        Hub.RemoveDevice(d);
        _main!.ShowToast($"{d.Name} can no longer connect");
    }
}
