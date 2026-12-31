namespace ScreenSeam.Desk;

public enum Side { Left, Top, Right, Bottom }

public readonly record struct DeskPoint(double X, double Y)
{
    public double Length => Math.Sqrt((X * X) + (Y * Y));

    public static DeskPoint operator +(DeskPoint a, DeskPoint b) => new(a.X + b.X, a.Y + b.Y);

    public static DeskPoint operator -(DeskPoint a, DeskPoint b) => new(a.X - b.X, a.Y - b.Y);

    public static DeskPoint operator *(DeskPoint a, double by) => new(a.X * by, a.Y * by);
}

public readonly record struct PixelPoint(int X, int Y);

public readonly record struct PixelArea(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;

    public int Bottom => Top + Height;

    public bool Contains(PixelPoint p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;

    public PixelPoint GetNearestPoint(PixelPoint p) => new(Math.Clamp(p.X, Left, Right - 1), Math.Clamp(p.Y, Top, Bottom - 1));

    public Area ToArea() => new(Left, Top, Right, Bottom);
}

public readonly record struct Area(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;

    public double Height => Bottom - Top;

    public double Size => Empty ? 0 : Width * Height;

    public bool Empty => Right <= Left || Bottom <= Top;

    public DeskPoint Middle => new((Left + Right) / 2, (Top + Bottom) / 2);

    public static Area CreateArea(DeskPoint corner, double width, double height) => new(corner.X, corner.Y, corner.X + width, corner.Y + height);

    public bool Contains(DeskPoint p) => p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom;

    public DeskPoint GetNearestPoint(DeskPoint p) => new(Math.Clamp(p.X, Left, Right), Math.Clamp(p.Y, Top, Bottom));

    public Area GetCommonArea(Area other) => new(
        Math.Max(Left, other.Left), Math.Max(Top, other.Top), Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));

    public bool Overlaps(Area other, double tolerance = 0)
    {
        Area common = GetCommonArea(other);
        return common.Width > tolerance && common.Height > tolerance;
    }

    public Area MoveBy(double x, double y) => new(Left + x, Top + y, Right + x, Bottom + y);

    public double GetEdge(Side side) => side switch
    {
        Side.Left => Left,
        Side.Top => Top,
        Side.Right => Right,
        _ => Bottom,
    };
}

public static class Sides
{
    public static bool IsHorizontal(this Side side) => side is Side.Left or Side.Right;

    public static int GetDirection(this Side side) => side is Side.Right or Side.Bottom ? 1 : -1;

    public static Side GetOppositeSide(this Side side) => (Side)(((int)side + 2) % 4);
}
