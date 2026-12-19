using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Threading;
using Nova.Models;
using Nova.Services;

namespace Nova.Views;

public partial class SetupView : UserControl
{
    private readonly AppSettings _settings;
    private readonly TaskCompletionSource<bool> _done = new();
    private readonly Dictionary<string, EngineStatus> _found = [];
    private readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _installing;

    public SetupView() : this(new AppSettings()) { }

    public SetupView(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        UrlBox.Text = settings.CustomUrl;
        KeyBox.Password = StateStore.UnprotectText(settings.CustomKey);
        (settings.Provider switch { "lmstudio" => LmStudioCard, "custom" => CustomCard, _ => OllamaCard }).IsChecked = true;
        CommandText.Text = EngineInstaller.Command("ollama");
        // While the install assistant is visible, it checks every three seconds whether Ollama has appeared.
        _watch.Tick += async (_, _) => { if (InstallPanel.Visibility == Visibility.Visible) await Look(new OllamaProvider(), OllamaDot, OllamaState); };
        Loaded += async (_, _) => { await Task.WhenAll(Look(new OllamaProvider(), OllamaDot, OllamaState), Look(new LmStudioProvider(), LmStudioDot, LmStudioState)); _watch.Start(); };
        Unloaded += (_, _) => _watch.Stop();
    }

    /// <summary>True if you picked one; false if you closed it.</summary>
    public Task<bool> Result => _done.Task;
    public void Cancel() => _done.TrySetResult(false);

    private string Picked => OllamaCard.IsChecked == true ? "ollama" : LmStudioCard.IsChecked == true ? "lmstudio" : "custom";

    /// <summary>Checks whether the engine is running or installed on this computer.</summary>
    private async Task Look(LlmProvider p, Ellipse dot, TextBlock state)
    {
        var s = await p.StatusAsync();
        _found[p.Id] = s;
        dot.SetResourceReference(Shape.FillProperty, s.Running ? "GreenBrush" : s.Installed ? "AmberBrush" : "RedBrush");
        state.Text = s.Running ? $"Running, {s.Models.Length} model{(s.Models.Length == 1 ? "" : "s")}" : s.Installed ? "Installed, not running" : "Not found on this PC";
        // If only one of them is there, offer that one.
        if (_settings.Provider.Length == 0 && _found.Count == 2 && !_found["ollama"].Installed && _found["lmstudio"].Installed) LmStudioCard.IsChecked = true;
        ShowPick();
    }

    private void Card_Checked(object sender, RoutedEventArgs e) => ShowPick();

    // ==================== install assistant ====================

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_installing) return;
        _installing = true;
        InstallButton.IsEnabled = false;
        InstallBar.Visibility = Visibility.Visible;
        InstallState.Text = "Downloading the official installer from ollama.com...";
        var progress = new Progress<(double Percent, string Detail)>(x =>
        {
            InstallFill.Width = Math.Max(6, InstallBar.ActualWidth * x.Percent / 100);
            InstallState.Text = x.Detail;
        });
        try
        {
            await EngineInstaller.Install("ollama", progress, CancellationToken.None);
            InstallState.Text = "The Ollama installer is open. Click Install there. NovaLLM will notice when it's done.";
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception or TaskCanceledException)
        {
            InstallState.Text = "Could not download it (" + ex.Message + "). Try the command on the right instead.";
            InstallButton.IsEnabled = true;
            InstallBar.Visibility = Visibility.Collapsed;
        }
        _installing = false;
    }

    private void CopyCommand_Click(object sender, RoutedEventArgs e)
    {
        if (!ClipboardHelper.Copy(CommandText.Text)) return;
        CopyButton.Content = "Copied";
        _ = Task.Delay(1600).ContinueWith(_ => Dispatcher.Invoke(() => CopyButton.Content = "Copy"));
    }

    private void OpenShell_Click(object sender, RoutedEventArgs e)
    {
        try { EngineInstaller.OpenShell(); }
        catch (System.ComponentModel.Win32Exception) { InstallState.Text = "Could not open PowerShell. Press the Windows key, type PowerShell and press Enter."; }
    }

    private void ShowPick()
    {
        if (GoButton is null || GetButton is null || Note is null) return; // the window is still loading
        var name = Picked switch { "ollama" => "Ollama", "lmstudio" => "LM Studio", _ => "this server" };
        CustomPanel.Visibility = Picked == "custom" ? Visibility.Visible : Visibility.Collapsed;
        GoButton.Content = "Use " + name;
        bool missing = _found.TryGetValue(Picked, out var s) && !s.Installed;
        bool assist = missing && Picked == "ollama";
        if (InstallPanel.Visibility == Visibility.Visible && !assist && Picked == "ollama" && s is { Installed: true })
            InstallState.Text = ""; // it got installed meanwhile
        InstallPanel.Visibility = assist ? Visibility.Visible : Visibility.Collapsed;
        GetButton.Visibility = missing && !assist ? Visibility.Visible : Visibility.Collapsed;
        GetButton.Content = "Download " + name;
        Note.Text = assist ? "" : missing ? $"{name} is free. Install it, then come back here: NovaLLM will find it."
            : Picked == "custom" ? "With an online service your messages leave this PC. With an address on your own network they don't." : "";
    }

    private void Get_Click(object sender, RoutedEventArgs e)
    {
        LlmProvider p = Picked == "lmstudio" ? new LmStudioProvider() : new OllamaProvider();
        Process.Start(new ProcessStartInfo(p.InstallUrl) { UseShellExecute = true });
    }

    private void Go_Click(object sender, RoutedEventArgs e)
    {
        if (Picked == "custom")
        {
            var url = UrlBox.Text.Trim();
            if (!Uri.TryCreate(url.Contains("://") ? url : "http://" + url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https"))
            {
                Note.Text = "This address doesn't look right. Example: http://127.0.0.1:8080";
                return;
            }
            _settings.CustomUrl = url;
            _settings.CustomKey = KeyBox.Password.Length > 0 ? StateStore.Protect(Encoding.UTF8.GetBytes(KeyBox.Password.Trim())) : "";
        }
        _settings.Provider = Picked;
        _done.TrySetResult(true);
    }
}
