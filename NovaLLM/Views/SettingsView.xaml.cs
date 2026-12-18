using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Nova.Controls;
using Nova.Models;
using Nova.Services.Tools;
using Nova.Themes;

namespace Nova.Views;

public partial class SettingsView : UserControl
{
    private static readonly int[] ContextSizes = [2048, 4096, 8192, 16384, 32768, 65536];

    private readonly MainWindow? _main;
    private readonly bool _ready; // hamis, amíg betöltjük a mezőket: addig nem mentünk
    private bool _deleteArmed;

    private AppSettings S => _main!.State.Settings;

    public SettingsView() => InitializeComponent();

    public SettingsView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        MotionSwitch.IsChecked = S.Motion;
        BootSwitch.IsChecked = S.BootAnimation;
        AutostartSwitch.IsChecked = S.Autostart;
        ProviderText.Text = main.Engine.Provider.Name;
        ProviderUrl.Text = main.Engine.Provider.BaseUrl;
        SystemBox.Text = S.System;
        TemperatureSlider.Value = S.Temperature;
        ShowTemperature();
        ContextBox.ItemsSource = ContextSizes.Append(S.NumCtx).Distinct().Order().ToArray();
        ContextBox.SelectedItem = S.NumCtx;
        // Az LM Studio és a saját szerver maga dönti el a memória méretét.
        ContextBox.IsEnabled = main.Engine.Provider.Id == "ollama";
        if (!ContextBox.IsEnabled) { ContextLabel.Text = $"Memory per chat is set in {main.Engine.Provider.Name}"; ContextBox.Opacity = .5; }
        MemoryList.ItemsSource = main.State.Memories;
        ToolsSwitch.IsChecked = S.UseTools;
        ShowTools();
        _ready = true;
    }

    private void Theme_Loaded(object sender, RoutedEventArgs e)
    {
        if (_main is not null && sender is RadioButton { DataContext: Theme t } b) b.IsChecked = t.Name == S.Theme;
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null || sender is not RadioButton { DataContext: Theme t }) return;
        S.Theme = t.Name;
        _main.ChangeTheme(t.Name);
        _main.SaveSoon();
    }

    private void Motion_Click(object sender, RoutedEventArgs e)
    {
        Motion.Enabled = S.Motion = MotionSwitch.IsChecked == true;
        _main!.SaveSoon();
    }

    private void Boot_Click(object sender, RoutedEventArgs e) { S.BootAnimation = BootSwitch.IsChecked == true; _main!.SaveSoon(); }
    private async void Replay_Click(object sender, RoutedEventArgs e) => await _main!.PlayBoot();
    private void Autostart_Click(object sender, RoutedEventArgs e) { S.Autostart = AutostartSwitch.IsChecked == true; _main!.SaveSoon(); }
    private async void Provider_Click(object sender, RoutedEventArgs e) => await _main!.ChooseProvider();

    private void Persona_Loaded(object sender, RoutedEventArgs e)
    {
        if (_main is not null && sender is RadioButton { DataContext: Persona p } b) b.IsChecked = p.Prompt == S.System;
    }

    private void Persona_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { DataContext: Persona p }) SystemBox.Text = p.Prompt;
    }

    private void System_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_ready) return;
        S.System = SystemBox.Text;
        _main!.SaveSoon();
    }

    private void MemoryAdd_Click(object sender, RoutedEventArgs e) { _main!.Engine.Remember(MemoryBox.Text); MemoryBox.Clear(); }
    private void MemoryBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) MemoryAdd_Click(sender, e); }

    private void MemoryForget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: string fact }) return;
        _main!.State.Memories.Remove(fact);
        _main.SaveSoon();
    }

    private void Temperature_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;
        S.Temperature = Math.Round(TemperatureSlider.Value, 1);
        ShowTemperature();
        _main!.SaveSoon();
    }

    private void ShowTemperature() => TemperatureText.Text = S.Temperature.ToString("0.0", CultureInfo.InvariantCulture);

    private void Context_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || ContextBox.SelectedItem is not int size) return;
        S.NumCtx = size;
        _main!.SaveSoon();
    }

    // ==================== toolok ====================

    /// <summary>Egy sor a tool-listában.</summary>
    public class ToolRow(Tool tool, ToolRegistry registry, Action save)
    {
        public Tool Tool => tool;
        public string Title => tool.Title;
        public string Info => tool.Description + "  ·  " + tool.Source + (tool.Confirm && !Trusted ? "  ·  asks you first" : "");
        public bool Trusted => tool.Confirm && registry.IsTrusted(tool);
        public bool On { get => registry.IsOn(tool); set { registry.Set(tool, value); save(); } }
    }

    private void ShowTools()
    {
        var reg = _main!.Engine.Tools;
        ToolList.ItemsSource = reg.All.Select(t => new ToolRow(t, reg, _main.SaveSoon)).ToList();
        ToolList.IsEnabled = S.UseTools;
        ToolList.Opacity = S.UseTools ? 1 : .5;
        var problems = reg.Plugins.Where(p => p.Problem is not null).Select(p => $"{p.Name}: {p.Problem}").ToList();
        PluginProblems.Text = "Could not load: " + string.Join("\n", problems);
        PluginProblems.Visibility = problems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Tools_Click(object sender, RoutedEventArgs e)
    {
        S.UseTools = ToolsSwitch.IsChecked == true;
        ShowTools();
        _main!.SaveSoon();
    }

    private void ToolDistrust_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ToolRow row }) return;
        S.ToolsTrusted.Remove(row.Tool.Name);
        ShowTools();
        _main!.SaveSoon();
    }

    private void PluginsFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ToolRegistry.PluginsFolder);
            Process.Start(new ProcessStartInfo(ToolRegistry.PluginsFolder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { _main!.ShowToast("Could not open the folder: " + ex.Message); }
    }

    private void PluginsReload_Click(object sender, RoutedEventArgs e)
    {
        var reg = _main!.Engine.Tools;
        reg.Reload();
        ShowTools();
        int plugins = reg.Plugins.Count(p => p.Problem is null);
        _main.ShowToast(plugins == 0 ? "No plugins found yet" : $"{plugins} plugin{(plugins == 1 ? "" : "s")} loaded, {reg.All.Count} tools in total");
    }

    /// <summary>Két kattintás kell hozzá.</summary>
    private async void DeleteAll_Click(object sender, RoutedEventArgs e)
    {
        if (_deleteArmed) { _main!.DeleteAllChats(); _main.CloseSheet(); return; }
        _deleteArmed = true;
        DeleteAllButton.Content = "Click again to delete everything";
        await Task.Delay(3000);
        _deleteArmed = false;
        DeleteAllButton.Content = "Delete all chats";
    }
}
