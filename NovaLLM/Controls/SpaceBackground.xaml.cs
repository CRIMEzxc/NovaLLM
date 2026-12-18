using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Nova.Controls;

public partial class SpaceBackground : UserControl
{
    private Window? _window;
    private bool _running;

    public SpaceBackground()
    {
        InitializeComponent();
        if (DesignerProperties.GetIsInDesignMode(this)) return;
        Loaded += (_, _) =>
        {
            _window = Window.GetWindow(this);
            if (_window is not null) { _window.Activated += (_, _) => Update(); _window.Deactivated += (_, _) => Update(); }
            Motion.Changed += Update;
            Update();
        };
    }

    /// <summary>Csak akkor mozog, ha nézed: háttérben a gép a modellé.</summary>
    private void Update()
    {
        bool gpu = RenderCapability.Tier >> 16 > 0; // videókártya nélkül a processzort terhelné
        bool want = gpu && Motion.Enabled && _window is { IsActive: true };
        if (want == _running) return;
        _running = want;
        var drift = (Storyboard)Resources["Drift"];
        if (!want) { drift.Pause(this); return; }
        try { drift.Resume(this); } catch (InvalidOperationException) { /* még nem indult */ }
        if (drift.GetCurrentStateSafe(this) is null) drift.Begin(this, true);
    }
}

internal static class StoryboardExtensions
{
    public static ClockState? GetCurrentStateSafe(this Storyboard s, FrameworkElement owner)
    {
        try { return s.GetCurrentState(owner); } catch (InvalidOperationException) { return null; }
    }
}
