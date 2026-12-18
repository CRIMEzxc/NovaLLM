using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace Nova.Views;

public partial class BootView : UserControl
{
    private readonly TaskCompletionSource _scene = new();
    private readonly TaskCompletionSource _gone = new();

    public BootView() => InitializeComponent();

    public string Status { set => StatusText.Text = value; }

    /// <summary>Lejátssza a jelenetet. Kattintásra vagy billentyűre azonnal véget ér.</summary>
    public Task Play()
    {
        Focus();
        ((Storyboard)Resources["Boot"]).Begin(this);
        return _scene.Task;
    }

    /// <summary>Átúszik a programba.</summary>
    public Task Leave()
    {
        ((Storyboard)Resources["Leave"]).Begin(this);
        return _gone.Task;
    }

    private void Boot_Completed(object? sender, EventArgs e) => _scene.TrySetResult();
    private void Leave_Completed(object? sender, EventArgs e) => _gone.TrySetResult();
    private void Root_MouseDown(object sender, MouseButtonEventArgs e) => _scene.TrySetResult();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        e.Handled = true;
        _scene.TrySetResult();
    }
}
