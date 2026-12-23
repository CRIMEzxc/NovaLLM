using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Nova.Controls;
using Nova.Models;
using Nova.Remote;
using Nova.Services;
using Nova.Themes;
using Nova.Views;

namespace Nova;

/// <summary>An attachment in the input box, before sending.</summary>
public record Attachment(string Name, BitmapSource? Thumb, byte[]? Jpeg, string? Text);

public partial class MainWindow : Window
{
    public AppState State { get; }
    public ChatEngine Engine { get; }
    /// <summary>Answers new e-mail by itself (Settings, E-mail assistant).</summary>
    public Services.Tools.MailAssistant Mail => _api.Control.Mail;
    /// <summary>The settings commands shared with the phone (work mode uses it, so the relay is dropped too).</summary>
    public Remote.Control Control => _api.Control;
    public RemoteHub Hub { get; }
    public Downloader Downloads { get; }

    private readonly RemoteApi _api;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly DispatcherTimer _engineTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    private readonly ObservableCollection<Attachment> _attachments = [];
    private bool _stickToBottom = true;
    private bool _filling;                // true while we fill the lists (not the user clicking)
    private bool _haloOn, _sheetLocked;
    private Chat? _deleteArmed;
    private TaskCompletionSource<bool?>? _ask;
    private readonly SemaphoreSlim _askTurn = new(1, 1);

    private Chat? Current => Engine.Find(State.Active);

    public MainWindow()
    {
        State = StateStore.Load();
        ThemeManager.Apply(State.Settings.Theme);
        Motion.Enabled = State.Settings.Motion;
        Engine = new ChatEngine(State);
        Downloads = new Downloader(Engine);
        _api = new RemoteApi(Engine, Dispatcher, Downloads);
        // A new device only has to be approved here if you asked for that in Settings: typing the code shown here is proof enough.
        Hub = new RemoteHub(_api) { Approve = (name, kind) => State.Settings.AskNewDevices ? Dispatcher.InvokeAsync(() => AskDevice(name)).Task.Unwrap() : Task.FromResult(true) };
        InitializeComponent();
        AttachmentList.ItemsSource = _attachments;

        _saveTimer.Tick += (_, _) => SaveNow();
        _engineTimer.Tick += async (_, _) => await Engine.Refresh();
        SourceInitialized += (_, _) => TitleBar.Style(this);

        Engine.ListChanged += ShowChatList;
        Engine.ChatChanged += chat => { if (chat == Current || Current is null) ShowChat(); };
        Engine.StatusChanged += ShowEngine;
        Engine.SaveNeeded += SaveSoon;
        Engine.Remembered += fact => ShowToast("I'll remember: " + fact);
        // reading aloud: the voices and speed from the settings, and every finished answer if you asked for that
        Services.Speaker.VoiceHu = State.Settings.VoiceHu; Services.Speaker.VoiceEn = State.Settings.VoiceEn; Services.Speaker.Rate = State.Settings.VoiceRate;
        _api.Control.Brief.Ready += chat => Dispatcher.InvokeAsync(() => ShowToast("Your morning briefing is ready: " + chat.Title));
        Engine.Answered += (chat, answer) => { if (State.Settings.AutoRead && chat == Current && Services.Speaker.Say(answer.Text) is { } problem) ShowToast(problem); };
        // updates: it asks when there is a new version, then shows the download, installs it and starts again
        _api.Control.QuitApp = () => Dispatcher.Invoke(() => Application.Current.Shutdown());
        _api.Control.Update.Changed += () => Dispatcher.InvokeAsync(() => ShowUpdate(false));
        _api.Control.LocalAsk = (tool, step, ct) => Dispatcher.InvokeAsync(() => AskTool(tool, step, ct)).Task.Unwrap();
        _api.SettingsEdited += () => { ShowThinking(); ShowEngine(); SaveSoon(); };
        Hub.Changed += () => Dispatcher.InvokeAsync(ShowConnect);
        Downloads.PropertyChanged += (_, _) => ShowLibraryButton();
        Downloads.Finished += (name, problem) => ShowToast(problem ?? $"{name} is ready to use");

        ShowThinking();
        ShowChatList();
        ShowChat();
        ShowConnect();
        // The boot scene covers the interface before the first frame.
        if (State.Settings.BootAnimation && Motion.Enabled) BootLayer.Children.Add(new BootView());
    }

    // ==================== startup ====================

    protected override async void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (BootLayer.Children.Count > 0)
        {
            var boot = (BootView)BootLayer.Children[0];
            var ready = Prepare(boot);
            await boot.Play();
            await Task.WhenAny(ready, Task.Delay(1500));
            await Reveal(boot);
        }
        else await Engine.Refresh();

        _engineTimer.Start();
        if (State.Settings.Provider.Length == 0) await ChooseProvider();
        if (State.Settings.Remote && await Hub.Start() is { } problem) ShowToast(problem);
        InputBox.Focus();
        if (!Engine.Status.Running && Engine.Status.Installed && Engine.Provider.CanStart && State.Settings.Autostart) await Engine.Start();
    }

    /// <summary>What really happens during the boot animation.</summary>
    private async Task Prepare(BootView boot)
    {
        boot.Status = State.Chats.Count == 0 ? "Getting ready" : $"Loaded {State.Chats.Count} chat{(State.Chats.Count == 1 ? "" : "s")}";
        await Task.Delay(900);
        if (State.Settings.Provider.Length == 0) return;
        boot.Status = $"Looking for {Engine.Provider.Name}";
        await Engine.Refresh();
        await Task.Delay(500);
        boot.Status = Engine.Status.Running ? $"{Engine.Provider.Name} is running, {Engine.Status.Models.Length} models ready" : $"{Engine.Provider.Name} is asleep";
    }

    private async Task Reveal(BootView boot)
    {
        Motion.Play(Sidebar, Entrance.Left, 120);
        Motion.Play(MainPart, Entrance.Up, 220);
        await boot.Leave();
        BootLayer.Children.Clear();
    }

    /// <summary>Boot animation again, from Settings.</summary>
    public async Task PlayBoot()
    {
        if (BootLayer.Children.Count > 0) return;
        var boot = new BootView { Status = "Just for the view" };
        BootLayer.Children.Add(boot);
        await boot.Play();
        await boot.Leave();
        BootLayer.Children.Clear();
    }

    /// <summary>Engine picker. Required on first start, closable later.</summary>
    public async Task ChooseProvider()
    {
        bool first = State.Settings.Provider.Length == 0;
        var view = new SetupView(State.Settings);
        ShowSheet(view, !first);
        if (!await view.Result) return;
        await Engine.UseProvider();
        SaveSoon();
        CloseSheet();
        if (!Engine.Status.Running && Engine.Status.Installed && Engine.Provider.CanStart) await Engine.Start();
        if (Engine.Status is { Running: true, Models.Length: 0 } && Engine.Provider.CanDownload) OpenLibrary();
    }

    private Views.UpdateWindow? _updateWindow;
    private string _updateLater = "";

    /// <summary>The update window: when a new version is found (unless you said "Later" for it), or when you asked.</summary>
    public void ShowUpdate(bool asked)
    {
        var up = _api.Control.Update;
        if (_updateWindow is not null || up.Available is null) return;
        if (!asked && up.Phase.Length == 0 && _updateLater == up.Available) return;
        _updateWindow = new Views.UpdateWindow(this, up);
        _updateWindow.Closed += (_, _) => { if (_updateWindow?.Later == true) _updateLater = up.Available ?? ""; _updateWindow = null; };
        _updateWindow.Show();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        Engine.StopAll();
        Speaker.Stop();
        Downloads.Cancel();
        SaveNow();
        Hub.Stop();
    }

    // ==================== saving ====================

    /// <summary>Saves with a short delay, so it doesn't keep writing to disk while you type.</summary>
    public void SaveSoon()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveNow()
    {
        _saveTimer.Stop();
        try { StateStore.Save(State); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowToast("Could not save: " + e.Message); }
    }

    // ==================== chat list ====================

    private void ShowChatList()
    {
        var q = SearchBox.Text.Trim();
        // Searches the titles and the messages too.
        var items = Engine.Sorted.Where(c => q.Length == 0 || c.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase)
            || c.Messages.Any(m => m.Content.Contains(q, StringComparison.CurrentCultureIgnoreCase))).ToList();
        _filling = true;
        if (ChatList.ItemsSource is not List<Chat> old || !old.SequenceEqual(items)) ChatList.ItemsSource = items;
        ChatList.SelectedItem = items.FirstOrDefault(c => c.Id == State.Active);
        _filling = false;
        NoChatsText.Text = q.Length > 0 ? "No chat mentions this." : "Your chats will be listed here.";
        NoChatsText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChatList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || ChatList.SelectedItem is not Chat chat) return;
        Open(chat);
    }

    private void Open(Chat chat)
    {
        State.Active = chat.Id;
        _stickToBottom = true;
        ShowChat();
        Motion.Play(MessageList, Entrance.Up);
        SaveSoon();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ShowChatList();

    private void NewChat_Click(object sender, RoutedEventArgs e)
    {
        if (Current is not { Messages.Count: 0 }) // one empty chat is enough
        {
            State.Active = Engine.Create().Id;
            ShowChatList();
            ShowChat();
        }
        InputBox.Focus();
    }

    /// <summary>Delete with two clicks: the first one only warns.</summary>
    public async void DeleteChat(Chat chat)
    {
        if (_deleteArmed != chat)
        {
            _deleteArmed = chat;
            ShowToast("Click the bin again to delete this chat");
            await Task.Delay(2500);
            if (_deleteArmed == chat) _deleteArmed = null;
            return;
        }
        _deleteArmed = null;
        Engine.Delete(chat);
        ShowChat();
    }

    public void DeleteAllChats()
    {
        foreach (var chat in State.Chats.ToList()) Engine.Delete(chat);
        ShowChat();
        SaveSoon();
    }

    // ==================== messages ====================

    private void ShowChat()
    {
        var chat = Current;
        if (!ReferenceEquals(MessageList.ItemsSource, chat?.Messages)) MessageList.ItemsSource = chat?.Messages;
        bool empty = chat is not { Messages.Count: > 0 };
        Welcome.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ExportButton.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (chat is not null) // the "retry" button only shows on the last, finished answer
            foreach (var m in chat.Messages) m.CanRedo = !chat.IsBusy && !m.IsUser && m == chat.Messages[^1];
        if (_stickToBottom) MessageScroll.ScrollToBottom();
        ShowSendButton();
    }

    private void MessageScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0)
        {
            if (_stickToBottom) MessageScroll.ScrollToBottom();
        }
        else _stickToBottom = MessageScroll.ScrollableHeight - MessageScroll.VerticalOffset < 80;
        DownButton.Visibility = !_stickToBottom && MessageScroll.ScrollableHeight - MessageScroll.VerticalOffset > 300 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Down_Click(object sender, RoutedEventArgs e) { _stickToBottom = true; MessageScroll.ScrollToBottom(); }

    // Otherwise the code blocks and text boxes would swallow the mouse wheel.
    private void MessageScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        MessageScroll.ScrollToVerticalOffset(MessageScroll.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    private void Send_Click(object sender, RoutedEventArgs e)
    {
        if (Current is { IsBusy: true } busy) Engine.Stop(busy);
        else SendText(InputBox.Text);
    }

    private void InputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && PasteImage()) { e.Handled = true; return; }
        if (e.Key != Key.Enter || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) return; // Shift+Enter: new line
        e.Handled = true;
        if (Current is not { IsBusy: true }) SendText(InputBox.Text);
    }

    private void InputBox_TextChanged(object sender, TextChangedEventArgs e) => ShowSendButton();

    private void ShowSendButton()
    {
        bool busy = Current is { IsBusy: true };
        SendButton.IsEnabled = busy || InputBox.Text.Trim().Length > 0 || _attachments.Count > 0;
        SendButton.ToolTip = busy ? "Stop (Esc)" : "Send";
        SendIcon.Data = (Geometry)FindResource(busy ? "IconStop" : "IconSend");
        SendIcon.Filled = busy;
    }

    public async void SendText(string text)
    {
        if (text.Trim().Length == 0 && _attachments.Count == 0 || Current is { IsBusy: true }) return;
        List<string> images;
        try { images = [.. _attachments.Where(a => a.Jpeg is not null).Select(a => StateStore.SaveImage(a.Jpeg!))]; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowToast("Could not save the picture: " + e.Message); return; }
        var files = _attachments.Where(a => a.Text is not null).Select(a => new AttachedFile(a.Name, a.Text!)).ToList();
        if (images.Count > 0 && Engine.Provider.Id == "ollama" && ModelCatalog.Ollama.FirstOrDefault(m => m.Name == State.Settings.Model.Split(':')[0]) is { Vision: false } blind)
            ShowToast($"{blind.Name} can't see pictures. Choose a model marked Vision for that.");

        var chat = Current;
        if (chat is null) { chat = Engine.Create(); State.Active = chat.Id; }
        InputBox.Clear();
        _attachments.Clear();
        InputBox.Focus();
        _stickToBottom = true;
        await Engine.Send(chat, text, images, files);
    }

    public async void Regenerate() { _stickToBottom = true; if (Current is { } chat) await Engine.Regenerate(chat); }
    public async void EditMessage(ChatMessage m, string text) { _stickToBottom = true; if (Current is { } chat) await Engine.Edit(chat, m, text); }
    public void CopyText(string text) => ShowToast(ClipboardHelper.Copy(text) ? "Copied" : "Could not copy, try again");

    // ==================== attachments ====================

    private void Attach_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Multiselect = true, Filter = "Pictures and text files|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.txt;*.md;*.csv;*.json;*.xml;*.html;*.css;*.js;*.ts;*.py;*.cs;*.cpp;*.h;*.java;*.lua;*.sql;*.yaml;*.yml;*.log;*.ini;*.bat;*.ps1|All files|*.*" };
        if (dialog.ShowDialog(this) == true) Attach(dialog.FileNames);
        InputBox.Focus();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) Attach(files);
    }

    private void Attach(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            var name = Path.GetFileName(path);
            if (_attachments.Count >= 6) { ShowToast("Six files per message at most"); break; }
            try
            {
                if (Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".webp")
                {
                    using var s = File.OpenRead(path);
                    _attachments.Add(MakeImage(name, BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad)));
                    continue;
                }
                if (new FileInfo(path).Length > 300_000) { ShowToast($"{name} is too big. Text files can be up to 300 KB."); continue; }
                var text = File.ReadAllText(path);
                if (text.Contains('\0')) { ShowToast($"{name} is not a text file or a picture"); continue; }
                _attachments.Add(new Attachment(name, null, null, text));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or System.Runtime.InteropServices.COMException)
            {
                ShowToast($"Could not open {name}");
            }
        }
        ShowSendButton();
    }

    private bool PasteImage()
    {
        try
        {
            if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not { } image) return false;
            _attachments.Add(MakeImage("Pasted picture", image));
            ShowSendButton();
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException) { return false; }
    }

    /// <summary>JPEG of at most 1280 pixels: enough for the model, and faster.</summary>
    private static Attachment MakeImage(string name, BitmapSource image)
    {
        double k = Math.Min(1, 1280.0 / Math.Max(image.PixelWidth, image.PixelHeight));
        BitmapSource small = k < 1 ? new TransformedBitmap(image, new ScaleTransform(k, k)) : image;
        var jpeg = new JpegBitmapEncoder { QualityLevel = 86 };
        jpeg.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(small, PixelFormats.Bgr24, null, 0)));
        using var ms = new MemoryStream();
        jpeg.Save(ms);
        return new Attachment(name, small, ms.ToArray(), null);
    }

    private void RemoveAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Attachment a }) _attachments.Remove(a);
        ShowSendButton();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (Current is not { Messages.Count: > 0 } chat) return;
        var name = string.Concat(chat.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)).Trim();
        var dialog = new SaveFileDialog { FileName = name + ".md", Filter = "Markdown|*.md|Text|*.txt" };
        if (dialog.ShowDialog(this) != true) return;
        try { File.WriteAllText(dialog.FileName, ChatEngine.ToMarkdown(chat)); ShowToast("Chat saved"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ShowToast("Could not save: " + ex.Message); }
    }

    // ==================== engine and models ====================

    private async void EngineButton_Click(object sender, RoutedEventArgs e)
    {
        if (Engine.Provider.Id == "custom") { await ChooseProvider(); return; }
        if (await Engine.Start() is { } problem) ShowToast(problem);
    }

    private void ShowEngine()
    {
        var s = Engine.Status;
        var name = Engine.Provider.Name;
        bool starting = Engine.IsStarting && !s.Running;
        EngineDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, s.Running ? "GreenBrush" : starting ? "AmberBrush" : "RedBrush");
        EngineTitle.Text = s.Running ? name + " is running" : starting ? "Starting " + name : name + " is off";
        EngineSub.Text = s.Running ? $"{s.Models.Length} model{(s.Models.Length == 1 ? "" : "s")} ready"
            : s.Problem ?? (starting ? "This takes a few seconds" : s.Installed ? Engine.Provider.BaseUrl : "Not found on this PC");
        EngineSub.ToolTip = s.Problem;
        EngineButton.Visibility = s.Running ? Visibility.Collapsed : Visibility.Visible;
        EngineButton.IsEnabled = !starting;
        EngineButton.Content = Engine.Provider.Id == "custom" ? "Check address" : "Start engine";
        Halo(s.Running);

        _filling = true;
        var ids = Engine.ModelIds;
        if (ids.Length == 0)
        {
            ModelBox.ItemsSource = new[] { s.Running ? "No model yet" : "Model" };
            ModelBox.SelectedIndex = 0;
        }
        else
        {
            // Only replace it when it changes, otherwise it would close the open list.
            if (ModelBox.ItemsSource is not string[] old || !old.SequenceEqual(ids)) ModelBox.ItemsSource = ids;
            ModelBox.SelectedItem = State.Settings.Model;
        }
        _filling = false;
        Welcome.Sub = !s.Running ? $"{name} is off. Your first message will start it."
            : ids.Length == 0 ? "First get a model: press Get models above." : $"{State.Settings.Model} is listening.";
        FootText.Text = Engine.Provider.IsLocal ? "Runs on your own hardware. Answers can be wrong." : $"Messages are sent to {Engine.Provider.BaseUrl}. Answers can be wrong.";
        ShowLibraryButton();
    }

    /// <summary>A slow "heartbeat" around the green dot while the engine runs.</summary>
    private void Halo(bool on)
    {
        on &= Motion.Enabled;
        if (on == _haloOn) return;
        _haloOn = on;
        if (!on) { EngineHalo.BeginAnimation(OpacityProperty, null); HaloScale.BeginAnimation(ScaleTransform.ScaleXProperty, null); HaloScale.BeginAnimation(ScaleTransform.ScaleYProperty, null); return; }
        DoubleAnimation Beat(double from, double to)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(2.4)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new CubicEase() };
            Timeline.SetDesiredFrameRate(a, 24);
            return a;
        }
        EngineHalo.BeginAnimation(OpacityProperty, Beat(.6, 0));
        HaloScale.BeginAnimation(ScaleTransform.ScaleXProperty, Beat(1, 2.8));
        HaloScale.BeginAnimation(ScaleTransform.ScaleYProperty, Beat(1, 2.8));
    }

    private void ShowLibraryButton() =>
        LibraryText.Text = Downloads.Active ? $"Downloading {Downloads.Percent:0}%" : "Get models";

    private void ModelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || Engine.Status.Models.Length == 0 || ModelBox.SelectedItem is not string model) return;
        UseModel(model);
    }

    public void UseModel(string id)
    {
        State.Settings.Model = id;
        ShowEngine();
        SaveSoon();
        if (SheetLayer.IsVisible) { CloseSheet(); ShowToast("Now using " + id); }
    }

    public async void Download(string model)
    {
        if (Downloads.Active) { ShowToast("One download at a time. Wait for this one or stop it."); return; }
        await Downloads.Start(model);
    }

    private void Library_Click(object sender, RoutedEventArgs e) => OpenLibrary();
    private void OpenLibrary() => ShowSheet(new ModelsView(this));
    private void Settings_Click(object sender, RoutedEventArgs e) => ShowSheet(new SettingsView(this));
    private void System_Click(object sender, RoutedEventArgs e) => ShowSheet(new SystemView(this));
    private void Connect_Click(object sender, RoutedEventArgs e) => ShowSheet(new DevicesView(this));

    private void ThinkToggle_Click(object sender, RoutedEventArgs e)
    {
        State.Settings.Think = ThinkToggle.IsChecked == true;
        SaveSoon();
    }

    private void ShowThinking() => ThinkToggle.IsChecked = State.Settings.Think;

    // ==================== remote access ====================

    public async Task SetRemote(bool on)
    {
        State.Settings.Remote = on;
        SaveSoon();
        if (!on) Hub.Stop();
        else if (await Hub.Start() is { } problem) ShowToast(problem);
    }

    private void ShowConnect() => ConnectIcon.SetResourceReference(Nova.Controls.Icon.ForegroundProperty, Hub.Enabled ? "GreenBrush" : "TextBrush");

    /// <summary>Asks whether you let the new device in. Refuses by itself after a minute.</summary>
    private async Task<bool> AskDevice(string name) => await Ask("Let this device in?", name,
        "It will be able to read all your chats and use your models. Only allow it if you just typed the code there yourself.", false) == 1;

    /// <summary>Asks whether a tool the model wants to use may run. After "Always allow" it doesn't ask again.</summary>
    /// A phone can answer the same question; then this dialog closes (ct), and a dialog nobody answered counts as no answer.
    private async Task<bool?> AskTool(Services.Tools.Tool tool, ToolStep step, CancellationToken ct)
    {
        var what = tool is Services.Tools.PluginTool { Kind: "command" } ? "It runs a program on this PC" : "It sends a request to the internet or your network";
        var answer = await Ask($"Use {tool.Title}?", step.Detail.Length > 0 ? step.Detail : tool.Title,
            $"{what}. It comes from: {tool.Source}. Only allow it if you trust it and you asked for this.", true, ct);
        if (answer == 2) { Engine.Tools.Trust(tool); SaveSoon(); return true; }
        return answer < 0 ? null : answer == 1;
    }

    /// <summary>1: yes, 0: no, 2: always allow, -1: no answer (it timed out, or it was answered elsewhere).</summary>
    private async Task<int> Ask(string title, string text, string hint, bool canAlways, CancellationToken ct = default)
    {
        await _askTurn.WaitAsync(ct);
        try
        {
            _ask = new TaskCompletionSource<bool?>();
            AskTitle.Text = title;
            AskText.Text = text;
            AskHint.Text = hint;
            AskAlways.Visibility = canAlways ? Visibility.Visible : Visibility.Collapsed;
            AskLayer.Visibility = Visibility.Visible;
            AskStar.Live = true;
            Motion.Play(AskLayer, Entrance.Fade);
            Motion.Play(AskBox, Entrance.Grow);
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            AskNo.Focus(); // an accidental Enter must not let anything in
            var done = await Task.WhenAny(_ask.Task, Task.Delay(TimeSpan.FromSeconds(60), ct));
            return done != _ask.Task ? -1 : _ask.Task.Result switch { true => 1, false => 0, null => 2 };
        }
        finally
        {
            AskLayer.Visibility = Visibility.Collapsed;
            AskStar.Live = false;
            _ask = null;
            _askTurn.Release();
        }
    }

    private void AskYes_Click(object sender, RoutedEventArgs e) => _ask?.TrySetResult(true);
    private void AskNo_Click(object sender, RoutedEventArgs e) => _ask?.TrySetResult(false);
    private void AskAlways_Click(object sender, RoutedEventArgs e) => _ask?.TrySetResult(null);

    // ==================== slide-in sheet ====================

    public void ShowSheet(UserControl view, bool canClose = true)
    {
        (SheetContent.Content as SetupView)?.Cancel();
        bool wasOpen = SheetLayer.IsVisible;
        SheetContent.Content = view;
        // The model library scrolls by itself, we scroll the other sheets.
        SheetScroll.VerticalScrollBarVisibility = view is ModelsView ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        SheetScroll.ScrollToTop();
        _sheetLocked = !canClose;
        SheetClose.Visibility = canClose ? Visibility.Visible : Visibility.Collapsed;
        SheetLayer.BeginAnimation(OpacityProperty, null);
        SheetLayer.Visibility = Visibility.Visible;
        if (!wasOpen) Motion.Play(Scrim, Entrance.Fade);
        Motion.Play(Sheet, Entrance.Up);
    }

    public void CloseSheet()
    {
        if (!SheetLayer.IsVisible) return;
        (SheetContent.Content as SetupView)?.Cancel();
        void Hide() { SheetLayer.Visibility = Visibility.Collapsed; SheetLayer.BeginAnimation(OpacityProperty, null); SheetContent.Content = null; InputBox.Focus(); }
        if (!Motion.Enabled) { Hide(); return; }
        var closing = SheetContent.Content;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(170));
        fade.Completed += (_, _) => { if (SheetContent.Content == closing) Hide(); }; // another sheet may have opened meanwhile
        SheetLayer.BeginAnimation(OpacityProperty, fade);
    }

    private void SheetClose_Click(object sender, RoutedEventArgs e) => CloseSheet();
    private void Scrim_MouseDown(object sender, MouseButtonEventArgs e) { if (!_sheetLocked) CloseSheet(); }

    // ==================== header, theme, shortcuts ====================

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        double to = Sidebar.Width > 100 ? 0 : 280;
        if (!Motion.Enabled) { Sidebar.BeginAnimation(WidthProperty, null); Sidebar.Width = to; return; }
        var slide = new DoubleAnimation(to, TimeSpan.FromMilliseconds(320)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } };
        Sidebar.BeginAnimation(WidthProperty, slide);
    }

    /// <summary>Fades from the old picture to the new colors.</summary>
    public void ChangeTheme(string name)
    {
        if (Motion.Enabled && Root.ActualWidth > 0)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var shot = new RenderTargetBitmap((int)(Root.ActualWidth * dpi.DpiScaleX), (int)(Root.ActualHeight * dpi.DpiScaleY), 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            shot.Render(Root);
            FadeImage.Source = shot;
            FadeImage.Visibility = Visibility.Visible;
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(520));
            fade.Completed += (_, _) => { if (FadeImage.Source == shot) { FadeImage.Visibility = Visibility.Collapsed; FadeImage.Source = null; } };
            FadeImage.BeginAnimation(OpacityProperty, fade);
        }
        ThemeManager.Apply(name);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (BootLayer.Children.Count > 0) return;
        if (e.Key == Key.Escape)
        {
            if (AskLayer.IsVisible) _ask?.TrySetResult(false);
            else if (SheetLayer.IsVisible) { if (!_sheetLocked) CloseSheet(); }
            else if (Current is { IsBusy: true } busy && InputBox.IsKeyboardFocused) Engine.Stop(busy);
            else return;
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.Control || AskLayer.IsVisible || _sheetLocked && SheetLayer.IsVisible) return;
        switch (e.Key)
        {
            case Key.N: CloseSheet(); NewChat_Click(sender, e); break;
            case Key.K: CloseSheet(); if (Sidebar.Width < 100) Menu_Click(sender, e); SearchBox.Focus(); SearchBox.SelectAll(); break;
            case Key.M: OpenLibrary(); break;
            case Key.D: Connect_Click(sender, e); break;
            case Key.P: System_Click(sender, e); break;
            case Key.B: Menu_Click(sender, e); break;
            case Key.S: Export_Click(sender, e); break;
            case Key.OemComma: Settings_Click(sender, e); break;
            default: return;
        }
        e.Handled = true;
    }

    public void ShowToast(string text)
    {
        ToastText.Text = text;
        double stay = Math.Clamp(1400 + text.Length * 45, 2200, 6000);
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(180)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(stay)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(stay + 250)));
        Toast.BeginAnimation(OpacityProperty, fade);
        if (Motion.Enabled)
            ToastMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(20, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } });
    }
}
