using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenSeam.Desk;
using ScreenSeam.Ui.Desk;
using ScreenSeam.Wallpaper;

namespace ScreenSeam.Ui.Wallpaper;

internal sealed class WallpaperView : FrameworkElement
{
    private const double Tallest = 300;

    private DisplayItem[] _displays = [];
    private PictureFile? _picture;

    public WallpaperView()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Loaded += (_, _) => Appearance.Changed += InvalidateVisual;
        Unloaded += (_, _) => Appearance.Changed -= InvalidateVisual;
    }

    public void ShowPicture(DisplayItem[] displays, PictureFile? picture)
    {
        _displays = displays;
        _picture = picture;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available)
    {
        if (_displays.Length == 0)
        {
            return default;
        }

        Area desk = DeskLayout.GetBounds(_displays.Select(d => d.Desk));
        double scale = Math.Min(available.Width / desk.Width, Tallest / desk.Height);
        return new Size(desk.Width * scale, desk.Height * scale);
    }

    protected override void OnRender(DrawingContext canvas)
    {
        if (_displays.Length == 0)
        {
            return;
        }

        Area[] areas = _displays.Select(d => d.Desk).ToArray();
        Area desk = DeskLayout.GetBounds(areas);
        double scale = ActualWidth / desk.Width;
        var slab = new LinearGradientBrush(Appearance.GetColor("SlabTop"), Appearance.GetColor("SlabBottom"), 90);
        var rim = new Pen(Appearance.GetBrush("SlabRim"), 1);
        foreach (Area area in areas)
        {
            var place = new Rect((area.Left - desk.Left) * scale, (area.Top - desk.Top) * scale, area.Width * scale, area.Height * scale);
            place.Inflate(-1.5, -1.5);
            var shape = new RectangleGeometry(place, 5, 5);
            canvas.DrawGeometry(slab, null, shape);
            if (_picture is { } picture)
            {
                PicturePlan plan = PicturePlan.CoverDesk(areas, picture.Width, picture.Height);
                canvas.PushClip(shape);
                canvas.DrawImage(picture.Picture, new Rect(
                    (plan.Corner.X - desk.Left) * scale, (plan.Corner.Y - desk.Top) * scale, picture.Width / plan.PixelsPerMm * scale, picture.Height / plan.PixelsPerMm * scale));
                canvas.Pop();
            }

            canvas.DrawGeometry(null, rim, shape);
        }
    }
}
