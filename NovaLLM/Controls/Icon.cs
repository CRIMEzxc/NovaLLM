using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Nova.Controls;

/// <summary>Vonalas ikon. A színét a szülő gomb betűszínéből örökli.</summary>
public class Icon : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(Icon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FilledProperty = DependencyProperty.Register(
        nameof(Filled), typeof(bool), typeof(Icon),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(Icon), new FrameworkPropertyMetadata(Brushes.White,
            FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public Geometry? Data { get => (Geometry?)GetValue(DataProperty); set => SetValue(DataProperty, value); }
    /// <summary>Igaz: kitöltött forma. Hamis: csak körvonal.</summary>
    public bool Filled { get => (bool)GetValue(FilledProperty); set => SetValue(FilledProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        // Elég a szélességet (vagy a magasságot) megadni, az ikon négyzetes.
        double side = !double.IsNaN(Width) ? Width : !double.IsNaN(Height) ? Height : 17;
        return new Size(side, side);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Data is null || ActualWidth <= 0 || ActualHeight <= 0) return;
        double k = Math.Min(ActualWidth, ActualHeight) / 24;
        dc.PushTransform(new TranslateTransform((ActualWidth - 24 * k) / 2, (ActualHeight - 24 * k) / 2));
        dc.PushTransform(new ScaleTransform(k, k));
        var pen = Filled ? null : new Pen(Foreground, 2)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        dc.DrawGeometry(Filled ? Foreground : null, pen, Data);
        dc.Pop();
        dc.Pop();
    }
}
