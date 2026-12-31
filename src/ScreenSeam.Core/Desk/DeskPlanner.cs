namespace ScreenSeam.Desk;

public sealed record DisplayPlace(double X, double Y, double Width, double Height)
{
    public Area ToArea() => Area.CreateArea(new DeskPoint(X, Y), Width, Height);
}

public static class DeskPlanner
{
    public static DeskMap CreateDesk(IReadOnlyList<Panel> found, IReadOnlyDictionary<string, DisplayPlace>? saved = null)
    {
        var done = new List<Panel>();
        var waiting = found.OrderByDescending(p => p.Main).ToList();

        foreach (Panel panel in waiting.ToArray())
        {
            if (saved is not null && saved.TryGetValue(panel.Id, out DisplayPlace? place) && place is { Width: > 10, Height: > 10 })
            {
                done.Add(panel with { Desk = place.ToArea() });
                waiting.Remove(panel);
            }
        }

        if (done.Count == 0 && waiting.Count > 0)
        {
            Panel first = waiting[0];
            done.Add(first with { Desk = Area.CreateArea(default, first.Desk.Width, first.Desk.Height) });
            waiting.RemoveAt(0);
        }

        while (waiting.Count > 0)
        {
            (Panel next, Panel anchor, Side side) = FindClosestPair(done, waiting);
            waiting.Remove(next);
            done.Add(next with { Desk = MoveToFreePlace(PlaceBeside(anchor, next, side), done, side) });
        }

        return new DeskMap(found.Select(p => done.First(d => d.Id == p.Id)).ToArray());
    }

    private static (Panel Next, Panel Anchor, Side Side) FindClosestPair(List<Panel> done, List<Panel> waiting)
    {
        (Panel, Panel, Side) best = default;
        double bestScore = double.MaxValue;
        foreach (Panel next in waiting)
        {
            foreach (Panel anchor in done)
            {
                Area a = anchor.Pixels.ToArea();
                Area b = next.Pixels.ToArea();
                double gapX = Math.Max(0, Math.Max(b.Left - a.Right, a.Left - b.Right));
                double gapY = Math.Max(0, Math.Max(b.Top - a.Bottom, a.Top - b.Bottom));
                double sharedX = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
                double sharedY = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
                bool beside = sharedY > sharedX;
                Side side = beside
                    ? b.Middle.X < a.Middle.X ? Side.Left : Side.Right
                    : b.Middle.Y < a.Middle.Y ? Side.Top : Side.Bottom;

                double score = ((gapX + gapY) * 1000) - Math.Max(sharedX, sharedY);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = (next, anchor, side);
                }
            }
        }

        return best;
    }

    private static Area PlaceBeside(Panel anchor, Panel next, Side side)
    {
        Area a = anchor.Desk;
        double w = next.Desk.Width;
        double h = next.Desk.Height;
        return side switch
        {
            Side.Left => Area.CreateArea(new DeskPoint(a.Left - w, a.Top + GetEdgeOffset(anchor.Pixels.Top, anchor.Pixels.Height, next.Pixels.Top, next.Pixels.Height, a.Height, h)), w, h),
            Side.Right => Area.CreateArea(new DeskPoint(a.Right, a.Top + GetEdgeOffset(anchor.Pixels.Top, anchor.Pixels.Height, next.Pixels.Top, next.Pixels.Height, a.Height, h)), w, h),
            Side.Top => Area.CreateArea(new DeskPoint(a.Left + GetEdgeOffset(anchor.Pixels.Left, anchor.Pixels.Width, next.Pixels.Left, next.Pixels.Width, a.Width, w), a.Top - h), w, h),
            _ => Area.CreateArea(new DeskPoint(a.Left + GetEdgeOffset(anchor.Pixels.Left, anchor.Pixels.Width, next.Pixels.Left, next.Pixels.Width, a.Width, w), a.Bottom), w, h),
        };
    }

    private static double GetEdgeOffset(int start1, int length1, int start2, int length2, double real1, double real2)
    {
        double slack = length1 - length2;
        double offset = start2 - start1;
        if (Math.Abs(slack) >= 1)
        {
            double share = offset / slack;
            if (share is >= 0 and <= 1)
            {
                return share * (real1 - real2);
            }
        }

        double from = Math.Max(0, offset);
        double to = Math.Min(length1, offset + length2);
        double middle = (from + to) / 2;
        return (middle / length1 * real1) - ((middle - offset) / length2 * real2);
    }

    private static Area MoveToFreePlace(Area wanted, List<Panel> done, Side side)
    {
        for (int pass = 0; pass < done.Count; pass++)
        {
            Panel? hit = done.Find(d => d.Desk.Overlaps(wanted, 0.5));
            if (hit is null)
            {
                break;
            }

            wanted = side switch
            {
                Side.Left => wanted.MoveBy(hit.Desk.Left - wanted.Right, 0),
                Side.Right => wanted.MoveBy(hit.Desk.Right - wanted.Left, 0),
                Side.Top => wanted.MoveBy(0, hit.Desk.Top - wanted.Bottom),
                _ => wanted.MoveBy(0, hit.Desk.Bottom - wanted.Top),
            };
        }

        return wanted;
    }
}
