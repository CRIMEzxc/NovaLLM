using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Nova.Controls;

/// <summary>
/// The boot animation drawing. It draws the whole scene from a single number, Progress (0..1):
///   0.00-0.36  the stardust swirls down into the center
///   0.36-0.42  a moment of silence, just a point of light
///   0.42-0.60  explosion: flash, shock waves, scattering dust
///   0.50-0.74  the letter N comes together, its diagonal is the star
///   0,64-0,90  megjelenik a felirat
/// In the designer you can look at any moment with the Progress slider.
/// </summary>
public class BootScene : FrameworkElement
{
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(nameof(Progress), typeof(double), typeof(BootScene),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }

    private readonly record struct Dust(double Angle, double Distance, double Size, double Delay, double Spin, int Tone, double Out);

    private static readonly Dust[] Cloud = MakeCloud(420);
    private static readonly Geometry Stems = Geometry.Parse("M-220,270V-250M220,250V-270");
    private static readonly Geometry Flare = NovaStar.Spark(418, 112, 37);

    private static Dust[] MakeCloud(int n)
    {
        var r = new Random(42);
        return [.. Enumerable.Range(0, n).Select(_ => new Dust(r.NextDouble() * Math.Tau, .35 + Math.Pow(r.NextDouble(), .7) * .9,
            .7 + Math.Pow(r.NextDouble(), 3) * 2.4, r.NextDouble() * .35, 1.2 + r.NextDouble() * 1.8, r.Next(4), .25 + Math.Pow(r.NextDouble(), 1.6) * 1.15))];
    }

    private Color Res(string key, Color fallback) => TryFindResource(key) is Color c ? c : fallback;

    private static double Part(double t, double from, double to) => Math.Clamp((t - from) / (to - from), 0, 1);
    private static double OutCubic(double x) => 1 - Math.Pow(1 - x, 3);
    private static double OutExpo(double x) => x >= 1 ? 1 : 1 - Math.Pow(2, -10 * x);
    private static double InCubic(double x) => x * x * x;
    private static double OutBack(double x) => 1 + 2.2 * Math.Pow(x - 1, 3) + 1.2 * Math.Pow(x - 1, 2);

    protected override void OnRender(DrawingContext dc)
    {
        double t = Progress, w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 10) return;
        Color hot = Res("HotColor", Color.FromRgb(255, 235, 196)), c1 = Res("Accent1Color", Colors.Orange), c2 = Res("Accent2Color", Colors.HotPink),
            c3 = Res("Accent3Color", Colors.BlueViolet), text = Res("TextColor", Colors.White);
        Color[] tones = [hot, c1, c2, c3];
        double unit = Math.Min(w, h * 1.5) / 2;
        var o = new Point(w / 2, h / 2 - h * .06 * OutCubic(Part(t, .56, .8)));

        double fall = InCubic(Part(t, 0, .38)), bang = Part(t, .42, 1), burst = OutExpo(Part(t, .42, .95)), core = Part(t, .1, .38);

        // nebula glow around the star
        double aura = t < .42 ? .15 + core * .45 : .55 + .45 * (1 - Part(t, .42, .7));
        double size = unit * (t < .42 ? .55 - .4 * fall : .25 + .75 * burst);
        dc.DrawEllipse(new RadialGradientBrush { GradientStops =
        [
            new(NovaStar.Alpha(hot, aura * .9), 0), new(NovaStar.Alpha(c1, aura * .5), .18), new(NovaStar.Alpha(c2, aura * .28), .42),
            new(NovaStar.Alpha(c3, aura * .14), .7), new(NovaStar.Alpha(c3, 0), 1)
        ] }, null, o, size, size);

        // csillagpor
        foreach (var d in Cloud)
        {
            double x, y, tailX, tailY, light;
            if (t < .42)
            {
                double k = InCubic(Part(t, d.Delay * .25, .36));
                (x, y) = Spiral(d, k, unit, o);
                (tailX, tailY) = Spiral(d, Math.Max(0, k - .035 - .07 * k), unit, o);
                light = Part(t, 0, .08) * (.35 + .65 * k) * (k >= 1 ? 0 : 1);
            }
            else
            {
                double k = OutExpo(Part(t, .42, .42 + .5)), lag = OutExpo(Part(t, .42, .42 + .58));
                double a = d.Angle + d.Spin * .12 * k;
                (x, y) = (o.X + Math.Cos(a) * d.Out * unit * k * 1.25, o.Y + Math.Sin(a) * d.Out * unit * k * 1.02);
                (tailX, tailY) = (o.X + Math.Cos(a) * d.Out * unit * lag * .98 * 1.25, o.Y + Math.Sin(a) * d.Out * unit * lag * .98 * 1.02);
                light = .9 - .62 * Part(t, .5, .85);
            }
            if (light <= .01) continue;
            var pen = new Pen(new SolidColorBrush(NovaStar.Alpha(tones[d.Tone], light)), d.Size) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(pen, new Point(tailX, tailY), new Point(x + .01, y));
        }

        // shock waves
        for (int i = 0; i < 3 && bang > 0; i++)
        {
            double k = OutExpo(Part(t, .42 + i * .035, .86 + i * .05)), fade = 1 - Part(t, .5 + i * .03, .84 + i * .05);
            if (fade <= 0 || k <= 0) continue;
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(NovaStar.Alpha(i switch { 0 => hot, 1 => c1, _ => c2 }, fade * (.85 - i * .2))), unit * (.03 - i * .007) * (1.1 - k) + 1), o, unit * k * (1.35 - i * .25), unit * k * (1.35 - i * .25));
        }

        // point of light in the silence
        if (t is > .2 and < .46)
        {
            double p = Part(t, .2, .38), q = 1 - Part(t, .43, .46);
            dc.DrawEllipse(new SolidColorBrush(NovaStar.Alpha(Colors.White, p * q)), null, o, 2 + 5 * p, 2 + 5 * p);
        }

        DrawLogo(dc, t, o, unit, hot, c1, c2);
        DrawName(dc, t, new Point(w / 2, o.Y + unit * .40), unit, text);

        // flash
        double flash = t < .42 ? 0 : 1 - Part(t, .425, .53);
        if (flash > 0) dc.DrawRectangle(new SolidColorBrush(NovaStar.Alpha(hot, flash * flash * .95)), null, new Rect(0, 0, w, h));
    }

    private static (double X, double Y) Spiral(Dust d, double k, double unit, Point o)
    {
        double a = d.Angle + d.Spin * k * k * 1.7, r = d.Distance * unit * 1.25 * (1 - k);
        return (o.X + Math.Cos(a) * r, o.Y + Math.Sin(a) * r * .82);
    }

    private static void DrawLogo(DrawingContext dc, double t, Point o, double unit, Color hot, Color c1, Color c2)
    {
        double star = Part(t, .44, .66), stems = Part(t, .54, .76);
        if (star <= 0) return;
        double k = unit * .30 / 420;
        dc.PushTransform(new TranslateTransform(o.X, o.Y));
        dc.PushTransform(new ScaleTransform(k, k));
        if (stems > 0)
        {
            // the two strokes grow up and down from the center
            double grow = Math.Max(.001, OutBack(stems));
            dc.PushTransform(new ScaleTransform(1, grow));
            dc.PushOpacity(Part(stems, 0, .35));
            var lit = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(0, 0), GradientOrigin = new Point(0, 0), RadiusX = 345, RadiusY = 345,
                GradientStops = [new(hot, .55), new(c1, .72), new(c2, 1)] };
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(NovaStar.Alpha(c2, .22)), 170) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Stems);
            dc.DrawGeometry(null, new Pen(lit, 100) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Stems);
            dc.Pop();
            dc.Pop();
        }
        // the star spins into place on the diagonal
        double e = OutExpo(star), scale = 2.6 - 1.6 * e;
        dc.PushTransform(new RotateTransform(49.5 - 150 * (1 - e)));
        dc.PushTransform(new ScaleTransform(scale * Math.Min(1, star * 6), scale * Math.Min(1, star * 6)));
        dc.DrawGeometry(new SolidColorBrush(NovaStar.Alpha(c1, .35)), new Pen(new SolidColorBrush(NovaStar.Alpha(c1, .25)), 46) { LineJoin = PenLineJoin.Round }, Flare);
        dc.DrawGeometry(new SolidColorBrush(NovaStar.Blend(hot, Colors.White, .75)), null, Flare);
        for (int i = 0; i < 4; i++) dc.Pop();
    }

    private void DrawName(DrawingContext dc, double t, Point center, double unit, Color color)
    {
        if (t < .62) return;
        const string name = "NovaLLM";
        var face = new Typeface((TryFindResource("TitleFont") as FontFamily) ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        double size = Math.Clamp(unit * .13, 22, 76), dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var letters = name.Select(ch => new FormattedText(ch.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, new SolidColorBrush(color), dpi)).ToArray();
        // The letters gather into place from far away.
        double open = 1 - OutExpo(Part(t, .62, .9)), gap = size * (.02 + open * .75);
        double x = center.X - (letters.Sum(l => l.WidthIncludingTrailingWhitespace) + gap * (name.Length - 1)) / 2;
        for (int i = 0; i < letters.Length; i++)
        {
            double k = Part(t, .62 + i * .014, .76 + i * .014);
            dc.PushOpacity(OutCubic(k));
            dc.DrawText(letters[i], new Point(x, center.Y + size * .5 * (1 - OutExpo(k))));
            dc.Pop();
            x += letters[i].WidthIncludingTrailingWhitespace + gap;
        }
    }
}
