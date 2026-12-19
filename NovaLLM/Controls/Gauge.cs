using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Nova.Controls;

/// <summary>Round gauge from 0 to 100 with the number in the middle. The needle glides smoothly to the new value.</summary>
public class Gauge : FrameworkElement
{
    private static DependencyProperty Reg<T>(string n, T v) => DependencyProperty.Register(n, typeof(T), typeof(Gauge), new FrameworkPropertyMetadata(v, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ShownProperty = Reg(nameof(Shown), 0.0);
    public static readonly DependencyProperty TextProperty = Reg(nameof(Text), "");
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(Gauge), new PropertyMetadata(0.0, (d, e) =>
    {
        var g = (Gauge)d;
        if (!Motion.Enabled) { g.BeginAnimation(ShownProperty, null); g.Shown = (double)e.NewValue; return; }
        g.BeginAnimation(ShownProperty, new DoubleAnimation((double)e.NewValue, TimeSpan.FromMilliseconds(700)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Shown { get => (double)GetValue(ShownProperty); set => SetValue(ShownProperty, value); }
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    protected override Size MeasureOverride(Size a) { double s = double.IsNaN(Width) ? 120 : Width; return new(s, s); }

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) / 2 - 7;
        if (r < 5) return;
        var o = new Point(ActualWidth / 2, ActualHeight / 2);
        Brush B(string k) => TryFindResource(k) as Brush ?? Brushes.Gray;
        dc.DrawGeometry(null, Round(B("Panel2Brush"), 11), Arc(o, r, 270));
        if (Shown > .5) dc.DrawGeometry(null, Round(Shown > 90 ? B("RedBrush") : B("AccentGradient"), 11), Arc(o, r, 270 * Math.Min(100, Shown) / 100));
        var face = new Typeface(TryFindResource("TitleFont") as FontFamily ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var t = new FormattedText(Text.Length > 0 ? Text : $"{Shown:0}%", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, r * .4, B("TextBrush"), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(t, new Point(o.X - t.Width / 2, o.Y - t.Height / 2));
    }

    private static Pen Round(Brush b, double w) => new(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    private static Geometry Arc(Point o, double r, double degrees)
    {
        Point At(double d) { double a = (135 + d) * Math.PI / 180; return new(o.X + r * Math.Cos(a), o.Y + r * Math.Sin(a)); }
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(At(0), false, false); c.ArcTo(At(degrees), new Size(r, r), 0, degrees > 180, SweepDirection.Clockwise, true, false); }
        return g;
    }
}
