using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace Nova.Controls;

/// <summary>
/// The NovaLLM star. At rest it breathes slowly; with Live="True" it glows and sends out rings of light.
/// It is the start screen picture, the answer icon and the "thinking" indicator.
/// </summary>
public class NovaStar : FrameworkElement
{
    private static DependencyProperty Reg<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(NovaStar),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((NovaStar)d).Hook()));

    public static readonly DependencyProperty LiveProperty = Reg(nameof(Live), false);
    public static readonly DependencyProperty BreatheProperty = Reg(nameof(Breathe), false);
    public static readonly DependencyProperty HotProperty = Reg(nameof(Hot), Color.FromRgb(0xFF, 0xEB, 0xC4));
    public static readonly DependencyProperty Color1Property = Reg(nameof(Color1), Color.FromRgb(0xFF, 0xAE, 0x57));
    public static readonly DependencyProperty Color2Property = Reg(nameof(Color2), Color.FromRgb(0xFF, 0x52, 0x77));
    public static readonly DependencyProperty Color3Property = Reg(nameof(Color3), Color.FromRgb(0x8E, 0x5C, 0xFF));

    /// <summary>Whether it is working right now (rings of light).</summary>
    public bool Live { get => (bool)GetValue(LiveProperty); set => SetValue(LiveProperty, value); }
    /// <summary>Nyugalomban is mozogjon-e finoman.</summary>
    public bool Breathe { get => (bool)GetValue(BreatheProperty); set => SetValue(BreatheProperty, value); }
    public Color Hot { get => (Color)GetValue(HotProperty); set => SetValue(HotProperty, value); }
    public Color Color1 { get => (Color)GetValue(Color1Property); set => SetValue(Color1Property, value); }
    public Color Color2 { get => (Color)GetValue(Color2Property); set => SetValue(Color2Property, value); }
    public Color Color3 { get => (Color)GetValue(Color3Property); set => SetValue(Color3Property, value); }

    private double _time, _heat;
    private TimeSpan _last;
    private bool _hooked;

    public NovaStar()
    {
        SetResourceReference(HotProperty, "HotColor");
        SetResourceReference(Color1Property, "Accent1Color");
        SetResourceReference(Color2Property, "Accent2Color");
        SetResourceReference(Color3Property, "Accent3Color");
        IsHitTestVisible = false;
        IsVisibleChanged += (_, _) => Hook();
        Loaded += (_, _) => Hook();
        Unloaded += (_, _) => Unhook();
    }

    private void Hook()
    {
        bool want = (Live || Breathe || _heat > .01) && IsVisible && Motion.Enabled && !DesignerProperties.GetIsInDesignMode(this);
        if (want == _hooked) return;
        if (!want) { Unhook(); return; }
        _hooked = true;
        _last = TimeSpan.Zero;
        CompositionTarget.Rendering += Tick;
    }

    private void Unhook()
    {
        if (!_hooked) return;
        _hooked = false;
        CompositionTarget.Rendering -= Tick;
    }

    private void Tick(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (_last == TimeSpan.Zero) _last = now;
        double dt = (now - _last).TotalSeconds;
        if (dt < 1 / 40.0) return; // 40 frames per second is enough, the model matters more to the computer
        _last = now;
        dt = Math.Min(dt, .1);
        _time += dt;
        _heat += ((Live ? 1 : 0) - _heat) * Math.Min(1, dt * 4);
        InvalidateVisual();
        if (!Live && !Breathe && _heat <= .01) { _heat = 0; Unhook(); }
    }

    /// <summary>A four-pointed, elongated star: the same shape as the diagonal of the N in the icon.</summary>
    public static Geometry Spark(double length, double width, double waist)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            double a = waist * 1.9, b = waist;
            c.BeginFigure(new Point(length, 0), true, true);
            c.QuadraticBezierTo(new Point(a, b), new Point(0, width), true, false);
            c.QuadraticBezierTo(new Point(-a, b), new Point(-length, 0), true, false);
            c.QuadraticBezierTo(new Point(-a, -b), new Point(0, -width), true, false);
            c.QuadraticBezierTo(new Point(a, -b), new Point(length, 0), true, false);
        }
        g.Freeze();
        return g;
    }

    public static Color Alpha(Color c, double a) => Color.FromArgb((byte)(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);

    protected override Size MeasureOverride(Size available)
    {
        double side = !double.IsNaN(Width) ? Width : !double.IsNaN(Height) ? Height : 30;
        return new Size(side, side);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) / 2;
        if (r < 2) return;
        var o = new Point(ActualWidth / 2, ActualHeight / 2);
        double breath = Math.Sin(_time * 1.3) * .5 + .5, flick = Math.Sin(_time * 7.3) * .5 + Math.Sin(_time * 11.9) * .5;
        double power = 1 + breath * .08 + _heat * (.16 + flick * .05);

        // glowing cloud
        var glow = new RadialGradientBrush { GradientStops =
        [
            new(Alpha(Hot, .95), 0), new(Alpha(Color1, .7), .16), new(Alpha(Color2, .32), .42), new(Alpha(Color3, .13), .7), new(Alpha(Color3, 0), 1)
        ] };
        dc.PushOpacity(.8 + _heat * .2);
        dc.DrawEllipse(glow, null, o, r * .92 * power, r * .92 * power);
        dc.Pop();

        // light echo: expanding rings
        for (int i = 0; i < 3 && _heat > .02; i++)
        {
            double k = (_time * .55 + i / 3.0) % 1;
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(i == 1 ? Color2 : Color1, (1 - k) * .65 * _heat)), Math.Max(.6, r * .022 * (1 - k * .5))), o, r * (.25 + k * .75), r * (.25 + k * .75));
        }

        dc.PushTransform(new TranslateTransform(o.X, o.Y));
        // faint cross rays
        dc.PushTransform(new RotateTransform(-40.5 + Math.Sin(_time * .6) * 4 * (1 + _heat)));
        dc.DrawGeometry(new SolidColorBrush(Alpha(Hot, .5)), null, Spark(r * .5 * power, r * .1, r * .03));
        dc.Pop();
        // main star
        dc.PushTransform(new RotateTransform(49.5 + Math.Sin(_time * .45) * 3 + _heat * Math.Sin(_time * 2.1) * 5));
        dc.DrawGeometry(new SolidColorBrush(Alpha(Color1, .55)), null, Spark(r * .93 * power, r * .3, r * .11));
        dc.DrawGeometry(new SolidColorBrush(Blend(Hot, Colors.White, .55)), null, Spark(r * .82 * power, r * .21, r * .072));
        dc.Pop();
        dc.Pop();
    }

    public static Color Blend(Color a, Color b, double k) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k));
}
