using System.Windows;
using System.Windows.Media;

namespace Nova.Controls;

/// <summary>Álló csillagok. Csak átméretezéskor rajzolja újra, így nem terheli a gépet.</summary>
public class StarField : FrameworkElement
{
    public static readonly DependencyProperty SeedProperty = DependencyProperty.Register(nameof(Seed), typeof(int), typeof(StarField), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CountProperty = DependencyProperty.Register(nameof(Count), typeof(int), typeof(StarField), new FrameworkPropertyMetadata(90, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(StarField), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public int Seed { get => (int)GetValue(SeedProperty); set => SetValue(SeedProperty, value); }
    public int Count { get => (int)GetValue(CountProperty); set => SetValue(CountProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var rnd = new Random(Seed);
        for (int i = 0; i < Count; i++)
        {
            // 2560x1440-es égboltból vágjuk ki az ablaknyit, így átméretezéskor a csillagok a helyükön maradnak
            var p = new Point(rnd.NextDouble() * 2560, rnd.NextDouble() * 1440);
            double size = .5 + Math.Pow(rnd.NextDouble(), 5) * 1.3, light = .15 + rnd.NextDouble() * .5;
            if (p.X > ActualWidth || p.Y > ActualHeight) continue;
            dc.PushOpacity(light);
            dc.DrawEllipse(Fill, null, p, size, size);
            dc.Pop();
        }
    }
}
