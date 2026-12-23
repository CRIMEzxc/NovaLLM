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
    private readonly bool _ready; // false while we load the fields: no saving until then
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
        // LM Studio and your own server decide the memory size themselves.
        ContextBox.IsEnabled = main.Engine.Provider.Id == "ollama";
        if (!ContextBox.IsEnabled) { ContextLabel.Text = $"Memory per chat is set in {main.Engine.Provider.Name}"; ContextBox.Opacity = .5; }
        MemoryList.ItemsSource = main.State.Memories;
        ToolsSwitch.IsChecked = S.UseTools;
        ShowTools();
        ShowGallery();
        ShowMail();
        main.Mail.Changed += MailChanged;
        Unloaded += (_, _) => main.Mail.Changed -= MailChanged;
        MailEvery.Text = main.Mail.Every.ToString(CultureInfo.InvariantCulture);
        MailName.Text = S.MailName;
        var auto = "The nicest (automatic)";
        VoiceHu.ItemsSource = new[] { auto }.Concat(Services.Speaker.Voices("hu")).ToArray();
        VoiceEn.ItemsSource = new[] { auto }.Concat(Services.Speaker.Voices("en")).ToArray();
        VoiceHu.SelectedItem = S.VoiceHu.Length > 0 && ((string[])VoiceHu.ItemsSource).Contains(S.VoiceHu) ? S.VoiceHu : auto;
        VoiceEn.SelectedItem = S.VoiceEn.Length > 0 && ((string[])VoiceEn.ItemsSource).Contains(S.VoiceEn) ? S.VoiceEn : auto;
        RateSlider.Value = S.VoiceRate;
        ShowRate();
        AutoReadSwitch.IsChecked = S.AutoRead;
        WorkSwitch.IsChecked = S.WorkMode;
        BriefAt.Text = S.BriefAt;
        BriefStatus.Text = main.Control.Brief.Status;
        AppVersion.Text = "NovaLLM " + Services.AppUpdater.Current;
        main.Control.Brief.Changed += BriefChanged;
        Unloaded += (_, _) => main.Control.Brief.Changed -= BriefChanged;
        _ready = true;
    }

    // ---- morning briefing ----
    private void BriefChanged() => Dispatcher.InvokeAsync(() => { if (_main is not null) BriefStatus.Text = _main.Control.Brief.Status; });

    private void BriefAt_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_main is null || BriefAt.Text.Trim() == S.BriefAt) return;
        try { _main.Control.Brief.SetTime(BriefAt.Text); _main.SaveSoon(); }
        catch (Services.LlmException x) { _main.ShowToast(x.Message); BriefAt.Text = S.BriefAt; }
    }

    private void BriefNow_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null) return;
        _main.Control.Brief.Now();
        _main.ShowToast("Writing your briefing: it appears as a new chat in a minute.");
    }

    // ---- work mode ----
    private async void Work_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null) return;
        bool on = WorkSwitch.IsChecked == true;
        try { await _main.Control.Handle("workmode", new System.Text.Json.Nodes.JsonObject { ["on"] = on }); }
        catch (Exception x) when (x is Services.LlmException or InvalidOperationException or IOException) { _main.ShowToast(x.Message); }
        ShowTools();
        _main.ShowToast(on ? "Work mode is on: nothing leaves this computer and its network." : "Work mode is off.");
    }

    // ---- e-mail assistant ----
    private void MailChanged() => Dispatcher.InvokeAsync(ShowMail);

    private void ShowMail()
    {
        if (_main is null) return;
        MailOff.IsChecked = S.MailAuto == MailAssistant.Off;
        MailDraft.IsChecked = S.MailAuto == MailAssistant.Drafts;
        MailSend.IsChecked = S.MailAuto == MailAssistant.Send;
        bool ready = _main.Engine.Tools.Find("list_emails") is not null && _main.Engine.Tools.Find("draft_reply") is not null;
        MailStatus.Text = ready ? _main.Mail.Status : "This needs the Outlook plugin (in the Plugin gallery above).";
        MailLogText.Text = string.Join("\n", S.MailLog.Take(10));
    }

    private void Mail_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null || sender is not RadioButton { Tag: string mode }) return;
        _main.Mail.SetMode(mode);
        _main.SaveSoon();
        ShowMail();
    }

    private void MailEvery_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_main is null) return;
        if (int.TryParse(MailEvery.Text, out var n) && n is >= 1 and <= 120) { S.MailAutoEvery = n; _main.SaveSoon(); }
        MailEvery.Text = _main.Mail.Every.ToString(CultureInfo.InvariantCulture);
    }

    private void MailName_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_main is null) return;
        S.MailName = MailName.Text.Trim();
        _main.SaveSoon();
    }

    private void MailNow_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null) return;
        if (S.MailAuto == MailAssistant.Off) { _main.ShowToast("Switch it on first: Writes drafts or Replies when sure."); return; }
        _main.Mail.Now();
        _main.ShowToast("It looks at your e-mail in a few seconds.");
    }

    // ---- reading aloud ----
    private void Voice_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _main is null || sender is not ComboBox { Tag: string lang } box) return;
        var name = box.SelectedIndex <= 0 ? "" : box.SelectedItem as string ?? "";
        if (lang == "hu") { S.VoiceHu = name; Services.Speaker.VoiceHu = name; } else { S.VoiceEn = name; Services.Speaker.VoiceEn = name; }
        _main.SaveSoon();
    }

    private void ShowRate() => RateText.Text = RateSlider.Value == 0 ? "Speed: normal" : $"Speed: {(RateSlider.Value > 0 ? "+" : "")}{RateSlider.Value:0}";

    private void Rate_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RateText is null) return;
        ShowRate();
        if (!_ready || _main is null) return;
        S.VoiceRate = (int)RateSlider.Value;
        Services.Speaker.Rate = S.VoiceRate;
        _main.SaveSoon();
    }

    private void AutoRead_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null) return;
        S.AutoRead = AutoReadSwitch.IsChecked == true;
        _main.SaveSoon();
    }

    private void VoiceTry_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null || sender is not Button { Tag: string lang }) return;
        var text = lang == "hu" ? "Szia! Én a NovaLLM vagyok. Így hangzik, amikor felolvasom a válaszaimat." : "Hi! I am NovaLLM. This is how I sound when I read my answers aloud.";
        if (Services.Speaker.Say(text) is { } problem) _main.ShowToast(problem);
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

    /// <summary>One row in the tool list.</summary>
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

    // ==================== plugin gallery ====================

    public record GalleryRow(string Id, string Name, string Info, bool Installed, bool CanSet)
    {
        public string Action => Installed ? "Remove" : "Install";
    }

    private void ShowGallery()
    {
        var reg = _main!.Engine.Tools;
        GalleryList.ItemsSource = reg.Gallery().Select(g =>
        {
            bool installed = ToolRegistry.IsInstalled(g.Id);
            return new GalleryRow(g.Id, g.Name, g.Description + (g.Needs.Length > 0 ? "  Needs: " + g.Needs : ""), installed, installed && g.Settings.Count > 0);
        }).ToList();
    }

    private void PluginInstall_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: GalleryRow row }) return;
        var reg = _main!.Engine.Tools;
        try
        {
            if (!row.Installed) reg.Install(row.Id);
            else if (MessageBox.Show(Window.GetWindow(this)!, $"Remove the {row.Name} plugin and its settings?", "NovaLLM", MessageBoxButton.YesNo) == MessageBoxResult.Yes) reg.Remove(row.Id);
            else return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { _main.ShowToast("It didn't work: " + ex.Message); return; }
        _main.SaveSoon();
        ShowTools();
        ShowGallery();
        if (!row.Installed && reg.Plugins.FirstOrDefault(p => p.Id == row.Id) is { Settings.Count: > 0 } plugin) EditSettings(plugin);
        else _main.ShowToast(row.Installed ? $"{row.Name} removed" : $"{row.Name} installed and switched on");
    }

    private void PluginSettings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: GalleryRow row } && _main!.Engine.Tools.Plugins.FirstOrDefault(p => p.Id == row.Id) is { } plugin) EditSettings(plugin);
    }

    /// <summary>A small window with the plugin's settings. Secret values are never shown again, only replaced.</summary>
    private void EditSettings(Plugin plugin)
    {
        var reg = _main!.Engine.Tools;
        var panel = new StackPanel { Margin = new Thickness(22) };
        var title = new TextBlock { Text = plugin.Name + " settings", FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        panel.Children.Add(title);
        if (plugin.Help.Length > 0) panel.Children.Add(new TextBlock { Text = plugin.Help, TextWrapping = TextWrapping.Wrap, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 0, 0, 10) });
        var boxes = new List<(PluginSetting Setting, Control Box)>();
        foreach (var s in plugin.Settings)
        {
            var label = new TextBlock { Text = s.Label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            panel.Children.Add(label);
            if (s.Help.Length > 0) panel.Children.Add(new TextBlock { Text = s.Help, TextWrapping = TextWrapping.Wrap, Style = (Style)FindResource("Hint") });
            Control box = s.Secret ? new PasswordBox { Padding = new Thickness(8, 6, 8, 6) } : new TextBox { Text = reg.GetSetting(plugin.Id, s.Key) ?? "", Style = (Style)FindResource("FieldBox") };
            if (s.Secret && reg.GetSetting(plugin.Id, s.Key) is { Length: > 0 }) box.ToolTip = "Saved. Type a new one to replace it.";
            panel.Children.Add(box);
            boxes.Add((s, box));
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("GhostButton"), IsCancel = true };
        var save = new Button { Content = "Save", Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(10, 0, 0, 0), IsDefault = true };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        panel.Children.Add(buttons);
        var dialog = new Window
        {
            Owner = Window.GetWindow(this), Title = plugin.Name, Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = panel, ShowInTaskbar = false
        };
        dialog.SetResourceReference(Window.BackgroundProperty, "BackBrush");
        save.Click += (_, _) =>
        {
            foreach (var (s, box) in boxes)
            {
                var value = box is PasswordBox pb ? pb.Password : ((TextBox)box).Text;
                if (s.Secret && value.Length == 0) continue; // empty: keep the saved one
                reg.SetSetting(plugin.Id, s.Key, value);
            }
            _main.SaveSoon();
            dialog.DialogResult = true;
        };
        if (dialog.ShowDialog() == true) _main.ShowToast(plugin.Name + " settings saved");
    }

    private void PluginsReload_Click(object sender, RoutedEventArgs e)
    {
        var reg = _main!.Engine.Tools;
        reg.Reload();
        ShowTools();
        ShowGallery();
        int plugins = reg.Plugins.Count(p => p.Problem is null);
        _main.ShowToast(plugins == 0 ? "No plugins found yet" : $"{plugins} plugin{(plugins == 1 ? "" : "s")} loaded, {reg.All.Count} tools in total");
    }

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        UpdateButton.Content = "Looking…";
        try
        {
            if (await _main!.Control.Update.Check()) _main.ShowUpdate(true);
            else _main.ShowToast($"NovaLLM is up to date ({Services.AppUpdater.Current})");
        }
        finally
        {
            UpdateButton.IsEnabled = true;
            UpdateButton.Content = "Check for updates";
        }
    }

    /// <summary>It takes two clicks.</summary>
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
