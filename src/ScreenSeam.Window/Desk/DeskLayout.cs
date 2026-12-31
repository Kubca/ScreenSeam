using ScreenSeam.Desk;
using ScreenSeam.Wallpaper;

namespace ScreenSeam.Ui.Desk;

internal readonly record struct Seam(int From, int To, bool Upright, double At, double Start, double End);

internal static class DeskLayout
{
    private const double LargestGap = 60;

    public static Area SnapArea(Area moved, IReadOnlyList<Area> others, double reach, out double? lineX, out double? lineY)
    {
        lineX = lineY = null;
        double bestX = reach;
        double bestY = reach;
        double shiftX = 0;
        double shiftY = 0;
        foreach (Area other in others)
        {
            bool beside = moved.Bottom > other.Top - reach && moved.Top < other.Bottom + reach;
            bool above = moved.Right > other.Left - reach && moved.Left < other.Right + reach;
            foreach ((double mine, double its, bool fits) in new[]
            {
                (moved.Left, other.Right, beside), (moved.Right, other.Left, beside),
                (moved.Left, other.Left, true), (moved.Right, other.Right, true), (moved.Middle.X, other.Middle.X, true),
            })
            {
                if (fits && Math.Abs(its - mine) < bestX)
                {
                    bestX = Math.Abs(its - mine);
                    shiftX = its - mine;
                    lineX = its;
                }
            }

            foreach ((double mine, double its, bool fits) in new[]
            {
                (moved.Top, other.Bottom, above), (moved.Bottom, other.Top, above),
                (moved.Top, other.Top, true), (moved.Bottom, other.Bottom, true), (moved.Middle.Y, other.Middle.Y, true),
            })
            {
                if (fits && Math.Abs(its - mine) < bestY)
                {
                    bestY = Math.Abs(its - mine);
                    shiftY = its - mine;
                    lineY = its;
                }
            }
        }

        return moved.MoveBy(shiftX, shiftY);
    }

    public static Area FindFreePlace(Area wanted, IReadOnlyList<Area> others)
    {
        if (!others.Any(o => o.Overlaps(wanted, 0.05)))
        {
            return wanted;
        }

        var candidates = new List<Area>();
        foreach (Area a in others)
        {
            Area[] sides =
            [
                wanted.MoveBy(a.Left - wanted.Right, 0), wanted.MoveBy(a.Right - wanted.Left, 0),
                wanted.MoveBy(0, a.Top - wanted.Bottom), wanted.MoveBy(0, a.Bottom - wanted.Top),
            ];
            candidates.AddRange(sides);
            foreach (Area b in others)
            {
                candidates.AddRange(sides[..2].SelectMany(s => new[] { s.MoveBy(0, b.Top - s.Bottom), s.MoveBy(0, b.Bottom - s.Top) }));
            }
        }

        return candidates.Where(c => !others.Any(o => o.Overlaps(c, 0.05)))
            .OrderBy(c => new DeskPoint(c.Left - wanted.Left, c.Top - wanted.Top).Length)
            .FirstOrDefault(wanted);
    }

    public static List<Seam> FindSeams(IReadOnlyList<Area> areas)
    {
        var seams = new List<Seam>();
        for (int i = 0; i < areas.Count; i++)
        {
            for (int j = 0; j < areas.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                Area a = areas[i];
                Area b = areas[j];
                double gapX = b.Left - a.Right;
                double gapY = b.Top - a.Bottom;
                double top = Math.Max(a.Top, b.Top);
                double bottom = Math.Min(a.Bottom, b.Bottom);
                double left = Math.Max(a.Left, b.Left);
                double right = Math.Min(a.Right, b.Right);
                if (gapX is > -0.5 and < LargestGap && bottom - top > 5)
                {
                    seams.Add(new Seam(i, j, true, (a.Right + b.Left) / 2, top, bottom));
                }
                else if (gapY is > -0.5 and < LargestGap && right - left > 5)
                {
                    seams.Add(new Seam(i, j, false, (a.Bottom + b.Top) / 2, left, right));
                }
            }
        }

        return seams;
    }

    public static Area GetBounds(IEnumerable<Area> areas) => PicturePlan.GetBounds(areas);
}
