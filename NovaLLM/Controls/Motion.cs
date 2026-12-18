using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Nova.Controls;

public enum Entrance { None, Up, Left, Grow, Fade }

/// <summary>
/// Megjelenési animáció bármilyen elemre, a XAML-ben:  c:Motion.Enter="Up"  c:Motion.Delay="80"
/// Akkor játssza le, amikor az elem láthatóvá válik.
/// </summary>
public static class Motion
{
    private static bool _wanted = true;

    /// <summary>A Beállítások kapcsolója. A Windows „animációk kikapcsolása” beállítását is tiszteletben tartja.</summary>
    public static bool Enabled
    {
        get => _wanted && SystemParameters.ClientAreaAnimation;
        set { _wanted = value; Changed?.Invoke(); }
    }
    public static event Action? Changed;

    public static readonly DependencyProperty EnterProperty = DependencyProperty.RegisterAttached(
        "Enter", typeof(Entrance), typeof(Motion), new PropertyMetadata(Entrance.None, Hook));
    public static Entrance GetEnter(DependencyObject o) => (Entrance)o.GetValue(EnterProperty);
    public static void SetEnter(DependencyObject o, Entrance v) => o.SetValue(EnterProperty, v);

    /// <summary>Késleltetés ezredmásodpercben, hogy az elemek egymás után érkezzenek.</summary>
    public static readonly DependencyProperty DelayProperty = DependencyProperty.RegisterAttached("Delay", typeof(int), typeof(Motion), new PropertyMetadata(0));
    public static int GetDelay(DependencyObject o) => (int)o.GetValue(DelayProperty);
    public static void SetDelay(DependencyObject o, int v) => o.SetValue(DelayProperty, v);

    private static void Hook(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not FrameworkElement el || DesignerProperties.GetIsInDesignMode(o)) return;
        el.IsVisibleChanged += (_, a) => { if ((bool)a.NewValue) Play(el); };
    }

    public static void Play(FrameworkElement el) => Play(el, GetEnter(el), GetDelay(el));

    public static void Play(FrameworkElement el, Entrance kind, int delay = 0)
    {
        if (kind == Entrance.None || !Enabled) return;
        var ease = new QuinticEase { EasingMode = EasingMode.EaseOut };
        var start = TimeSpan.FromMilliseconds(delay);

        DoubleAnimation Anim(double from, double to, int ms) => new(from, to, TimeSpan.FromMilliseconds(ms))
        { BeginTime = start, EasingFunction = ease, FillBehavior = FillBehavior.Stop };

        // A késleltetés alatt is rejtve legyen: ezért 0-tól induló kulcskocka.
        var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.Zero));
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, start));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(el.Opacity, start + TimeSpan.FromMilliseconds(380), ease));
        el.BeginAnimation(UIElement.OpacityProperty, fade);

        if (kind is Entrance.Up or Entrance.Left)
        {
            var move = new TranslateTransform();
            el.RenderTransform = move;
            move.BeginAnimation(kind == Entrance.Up ? TranslateTransform.YProperty : TranslateTransform.XProperty, Anim(kind == Entrance.Up ? 22 : -26, 0, 620));
        }
        else if (kind == Entrance.Grow)
        {
            var scale = new ScaleTransform();
            el.RenderTransform = scale;
            el.RenderTransformOrigin = new Point(.5, .5);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(.94, 1, 480));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(.94, 1, 480));
        }
    }
}
