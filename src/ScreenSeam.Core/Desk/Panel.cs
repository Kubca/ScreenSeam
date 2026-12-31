namespace ScreenSeam.Desk;

public sealed record Panel
{
    public required string Id { get; init; }

    public required string Model { get; init; }

    public string Maker { get; init; } = string.Empty;

    public required PixelArea Pixels { get; init; }

    public required Area Desk { get; init; }

    public double Scale { get; init; } = 1;

    public bool Main { get; init; }

    public PanelInfo Facts { get; init; } = new();

    public DeskPoint MmPerPixel => new(Desk.Width / Pixels.Width, Desk.Height / Pixels.Height);

    public DeskPoint ToDesk(PixelPoint p) => new(
            Desk.Left + ((p.X - Pixels.Left + 0.5) * MmPerPixel.X),
            Desk.Top + ((p.Y - Pixels.Top + 0.5) * MmPerPixel.Y));

    public PixelPoint ToPixel(DeskPoint p) => Pixels.GetNearestPoint(new PixelPoint(
            Pixels.Left + (int)Math.Floor((p.X - Desk.Left) / MmPerPixel.X),
            Pixels.Top + (int)Math.Floor((p.Y - Desk.Top) / MmPerPixel.Y)));

    public Area ToDesk(Area pixels) => new(
            Desk.Left + ((pixels.Left - Pixels.Left) * MmPerPixel.X),
            Desk.Top + ((pixels.Top - Pixels.Top) * MmPerPixel.Y),
            Desk.Left + ((pixels.Right - Pixels.Left) * MmPerPixel.X),
            Desk.Top + ((pixels.Bottom - Pixels.Top) * MmPerPixel.Y));
}

public sealed record PanelInfo
{
    public double Hz { get; init; }

    public double MaxHz { get; init; }

    public PixelPoint Native { get; init; }

    public int Year { get; init; }

    public string Connection { get; init; } = string.Empty;

    public DeskPoint ReportedMm { get; init; }

    public bool SizeGuessed { get; init; }

    public string Device { get; init; } = string.Empty;
}

public sealed class DeskMap
{
    public static readonly DeskMap Empty = new([]);

    public DeskMap(IReadOnlyList<Panel> panels)
    {
        Panels = panels.ToArray();
        Key = string.Join('+', Panels.Select(p => p.Id).Order(StringComparer.Ordinal));
    }

    public Panel[] Panels { get; }

    public string Key { get; }

    public Panel? Main => Panels.FirstOrDefault(p => p.Main) ?? Panels.FirstOrDefault();

    public Panel? GetPanelAt(PixelPoint p)
    {
        foreach (Panel panel in Panels)
        {
            if (panel.Pixels.Contains(p))
            {
                return panel;
            }
        }

        return null;
    }

    public Panel? GetNearestPanel(PixelPoint p)
    {
        Panel? best = null;
        long distance = long.MaxValue;
        foreach (Panel panel in Panels)
        {
            PixelPoint near = panel.Pixels.GetNearestPoint(p);
            long x = near.X - p.X;
            long y = near.Y - p.Y;
            if ((x * x) + (y * y) < distance)
            {
                distance = (x * x) + (y * y);
                best = panel;
            }
        }

        return best;
    }
}
