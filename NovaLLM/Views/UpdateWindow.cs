using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Nova.Services;

namespace Nova.Views;

/// <summary>
/// "Update NovaLLM?" and then the download: the app's icon, "3.7.2 downloading… 12.30MB/58.10MB (21%)" and a bar.
/// When it is downloaded, the installer replaces the app and NovaLLM starts again by itself.
/// </summary>
public sealed class UpdateWindow : Window
{
    private readonly AppUpdater _up;
    private readonly TextBlock _sub = new(), _line = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 10) };
    private readonly TextBlock _notes = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ScrollViewer _notesBox;
    private readonly ProgressBar _bar = new() { Height = 8, Maximum = 1000, Visibility = Visibility.Collapsed };
    private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };

    /// <summary>"Later" was pressed for this version.</summary>
    public bool Later { get; private set; }

    public UpdateWindow(Window owner, AppUpdater up)
    {
        _up = up;
        Owner = owner;
        Title = "NovaLLM update";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "BackBrush");

        var head = new DockPanel();
        var icon = new Image { Width = 52, Height = 52, Margin = new Thickness(0, 0, 14, 0) };
        try { icon.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/icon.png")); } catch (Exception) { /* no picture, still works */ }
        DockPanel.SetDock(icon, Dock.Left);
        head.Children.Add(icon);
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { Text = "Update", FontSize = 18, FontWeight = FontWeights.SemiBold };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        _sub.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
        names.Children.Add(title);
        names.Children.Add(_sub);
        head.Children.Add(names);

        _line.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        _notes.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
        _notesBox = new ScrollViewer { Content = _notes, MaxHeight = 180, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(10, 8, 10, 8) };
        _notesBox.SetResourceReference(BackgroundProperty, "Panel2Brush");
        _bar.SetResourceReference(ForegroundProperty, "Accent2Brush");
        _bar.SetResourceReference(BackgroundProperty, "Panel2Brush");
        _bar.BorderThickness = new Thickness(0);

        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(head);
        panel.Children.Add(_line);
        panel.Children.Add(_notesBox);
        panel.Children.Add(_bar);
        panel.Children.Add(_buttons);
        Content = panel;

        up.Changed += Refresh;
        Closed += (_, _) => up.Changed -= Refresh;
        Draw();
    }

    private void Refresh() => Dispatcher.InvokeAsync(Draw);

    private Button Btn(string text, bool primary, Action click)
    {
        var b = new Button { Content = text, Style = (Style)FindResource(primary ? "PrimaryButton" : "GhostButton"), Margin = new Thickness(10, 0, 0, 0) };
        b.Click += (_, _) => click();
        return b;
    }

    private void Draw()
    {
        static string Mb(long n) => (n / 1048576.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "MB";
        _sub.Text = $"NovaLLM {AppUpdater.Current} → {_up.Available}";
        _buttons.Children.Clear();
        _notesBox.Visibility = Visibility.Collapsed;
        _bar.Visibility = Visibility.Collapsed;
        _bar.IsIndeterminate = false;
        switch (_up.Phase)
        {
            case "downloading":
                var pct = _up.Total > 0 ? (int)(_up.Got * 100 / _up.Total) : 0;
                _line.Text = $"{_up.Available} downloading… {Mb(_up.Got)}/{(_up.Total > 0 ? Mb(_up.Total) : "?")}" + (_up.Total > 0 ? $" ({pct}%)" : "");
                _bar.Visibility = Visibility.Visible;
                _bar.IsIndeterminate = _up.Total <= 0;
                if (_up.Total > 0) _bar.Value = _up.Got * 1000.0 / _up.Total;
                _buttons.Children.Add(Btn("Cancel", false, _up.Cancel));
                break;
            case "installing":
                _line.Text = "Installing… NovaLLM closes and starts again with the new version.";
                _bar.Visibility = Visibility.Visible;
                _bar.IsIndeterminate = true;
                break;
            case "error":
                _line.Text = "It didn't work: " + _up.Error;
                _buttons.Children.Add(Btn("Close", false, Close));
                _buttons.Children.Add(Btn("Try again", true, () => _ = _up.Update()));
                break;
            default:
                _line.Text = "A new version of NovaLLM is ready. Your chats and settings stay.";
                if (_up.Notes.Length > 0) { _notes.Text = _up.Notes; _notesBox.Visibility = Visibility.Visible; }
                _buttons.Children.Add(Btn("Later", false, () => { Later = true; Close(); }));
                _buttons.Children.Add(Btn("Update now", true, () => _ = _up.Update()));
                break;
        }
    }
}
