using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ScreenSeam.Ui.Pages;

internal sealed class Sketch : FrameworkElement
{
    private static readonly DependencyProperty WayProperty = DependencyProperty.Register(
        "Way", typeof(double), typeof(Sketch), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly bool _window;
    private bool? _on;

    public Sketch(bool window)
    {
        _window = window;
        Height = 176;
        Appearance.Changed += InvalidateVisual;
        Unloaded += (_, _) => Appearance.Changed -= InvalidateVisual;
        Loaded += (_, _) => Appearance.Changed += InvalidateVisual;
    }

    public void ShowSketch(bool on)
    {
        if (_on == on)
        {
            return;
        }

        _on = on;
        if (Appearance.Motion)
        {
            BeginAnimation(WayProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(_window ? 320 : 700)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext canvas)
    {
        bool on = _on ?? true;
        double way = (double)GetValue(WayProperty);
        const double middle = 263;
        var large = new Rect(middle - 262, 4, 260, 146);
        var small = new Rect(middle + 2, 40, 188, 106);
        var slab = new LinearGradientBrush(Appearance.GetColor("SlabTop"), Appearance.GetColor("SlabBottom"), 90);
        var rim = new Pen(Appearance.GetBrush("SlabRim"), 1);
        canvas.DrawRoundedRectangle(slab, rim, large, 6, 6);
        canvas.DrawRoundedRectangle(slab, rim, small, 6, 6);
        Brush accent = Appearance.GetBrush("Accent");
        if (_window)
        {
            double grow = on ? 1.6 - (0.6 * way) : 1 + (0.6 * way);
            var white = new SolidColorBrush(Color.FromRgb(236, 236, 238));
            var body = new Rect(middle - 104, 62, 102, 62);
            var rest = new Rect(middle + 2, 62 - (14 * (grow - 1)), 82 * grow, 62 * grow);
            rest.Height = Math.Min(rest.Height, small.Bottom - rest.Top - 3);
            canvas.DrawRectangle(white, null, body);
            canvas.DrawRectangle(white, null, rest);
            var bar = new SolidColorBrush(Color.FromRgb(196, 196, 201));
            canvas.DrawRectangle(bar, null, new Rect(body.Left, body.Top, body.Width, 11));
            canvas.DrawRectangle(bar, null, new Rect(rest.Left, rest.Top, rest.Width, 11 * grow));
        }
        else
        {
            double from = 92;
            double to = on ? 92 : 124;
            Point[] road = [new(middle - 214, from), new(middle, from), new(middle, to), new(middle + 122, to)];
            var pen = new Pen(accent, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            double length = GetLength(road);
            double left = length * way;
            Point end = road[0];
            for (int i = 1; i < road.Length && left > 0; i++)
            {
                double part = (road[i] - road[i - 1]).Length;
                end = part <= left ? road[i] : road[i - 1] + ((road[i] - road[i - 1]) * (left / Math.Max(0.01, part)));
                canvas.DrawLine(pen, road[i - 1], end);
                left -= part;
            }

            Geometry arrow = Geometry.Parse("M0,0 L0,17 L4.2,13.2 L7,19.4 L9.8,18.2 L7.1,12.2 L12.6,12.2 Z");
            canvas.PushTransform(new TranslateTransform(end.X, end.Y));
            canvas.DrawGeometry(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(23, 23, 26)), 1), arrow);
            canvas.Pop();
        }

        string text = App.Words[$"figure.{(_window ? "window" : "cross")}.{(on ? "on" : "off")}"];
        var words = new FormattedText(
            text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Variable Text, Segoe UI"), 14, Appearance.GetBrush("Muted"),
            VisualTreeHelper.GetDpi(this).PixelsPerDip)
        { MaxTextWidth = Math.Max(60, ActualWidth - small.Right - 24), MaxLineCount = 3 };
        canvas.DrawText(words, new Point(small.Right + 24, small.Top + ((small.Height - words.Height) / 2)));
    }

    protected override Size MeasureOverride(Size available) => new(Math.Min(available.Width, 720), 176);

    private static double GetLength(Point[] road)
    {
        double length = 0;
        for (int i = 1; i < road.Length; i++)
        {
            length += (road[i] - road[i - 1]).Length;
        }

        return length;
    }
}
