using ScreenSeam.Desk;

namespace ScreenSeam.Wallpaper;

public readonly record struct PicturePlan(DeskPoint Corner, double PixelsPerMm)
{
    public static PicturePlan CoverDesk(IReadOnlyCollection<Area> displays, int width, int height)
    {
        Area desk = GetBounds(displays);
        double scale = Math.Min(width / desk.Width, height / desk.Height);
        return new PicturePlan(new DeskPoint(desk.Middle.X - (width / scale / 2), desk.Middle.Y - (height / scale / 2)), scale);
    }

    public Area GetPart(Area display) => new(
        (display.Left - Corner.X) * PixelsPerMm, (display.Top - Corner.Y) * PixelsPerMm,
        (display.Right - Corner.X) * PixelsPerMm, (display.Bottom - Corner.Y) * PixelsPerMm);

    public static PixelPoint GetSharpSize(IReadOnlyCollection<(Area Desk, PixelArea Pixels)> displays)
    {
        Area desk = GetBounds(displays.Select(d => d.Desk));
        double finest = displays.Max(d => Math.Max(d.Pixels.Width / d.Desk.Width, d.Pixels.Height / d.Desk.Height));
        return new PixelPoint((int)Math.Ceiling(desk.Width * finest), (int)Math.Ceiling(desk.Height * finest));
    }

    public static Area GetBounds(IEnumerable<Area> displays) => displays.Aggregate((a, b) => new Area(
        Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom)));
}
