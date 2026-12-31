using ScreenSeam.Desk;

namespace ScreenSeam.Motion;

public enum WrapMode { None, Horizontal, Vertical, Both }

public sealed record CursorOptions
{
    public bool Align { get; init; } = true;

    public bool Corners { get; init; } = true;

    public bool EvenSpeed { get; init; }

    public WrapMode Wrap { get; init; }

    public double ResistanceMm { get; init; }

    public bool FastPassesEasier { get; init; }

    public double FastMmPerSecond { get; init; } = 500;

    public double[]? OwnResistance { get; init; }

    public double GetResistance(int panel, Side side) =>
        OwnResistance is { } own && (panel * 4) + (int)side is var at && at < own.Length && !double.IsNaN(own[at]) ? own[at] : ResistanceMm;
}

public readonly record struct CursorStep(bool Steer, PixelPoint To, bool Crossed);

public sealed class CursorPilot(DeskMap desk, CursorOptions options)
{
    private const double CornerReachMm = 60;

    private const double GapReachMm = 400;

    private const double LetGoMm = 3;
    private const long LetGoMs = 400;

    private readonly Panel[] _panels = desk.Panels;
    private readonly double[] _gain = GetSpeedFactors(desk, options);

    private PixelPoint _at = new(int.MinValue, 0);
    private DeskPoint _exact;
    private long _lastMove;

    private int _pushPanel = -1;
    private Side _pushSide;
    private double _pushed;

    public DeskMap Desk => desk;

    public DeskPoint Position => _exact;

    public CursorStep MoveCursor(PixelPoint from, PixelPoint to, long now)
    {
        int index = GetPanelIndex(from);
        if (index < 0)
        {
            ResetState();
            return new CursorStep(false, to, false);
        }

        Panel panel = _panels[index];

        DeskPoint start = from == _at ? _exact : panel.ToDesk(from);
        DeskPoint step = new DeskPoint((to.X - from.X) * panel.MmPerPixel.X, (to.Y - from.Y) * panel.MmPerPixel.Y) * _gain[index];
        double seconds = Math.Clamp(now - _lastMove, 1, 100) / 1000.0;
        if (now - _lastMove > LetGoMs)
        {
            _pushPanel = -1;
        }

        _lastMove = now;

        DeskPoint end = start + step;
        if (panel.Desk.Contains(end) && (_gain[index] != 1 || panel.Pixels.Contains(to)))
        {
            if (_pushPanel == index && Math.Abs(GetEdgePosition(end, _pushSide) - panel.Desk.GetEdge(_pushSide)) > LetGoMm)
            {
                _pushPanel = -1;
            }

            return CreateStep(_gain[index] == 1 ? to : panel.ToPixel(end), end, to, false);
        }

        if (!options.Align)
        {
            ResetState();
            return new CursorStep(false, to, false);
        }

        bool crossed = false;
        for (int hop = 0; hop < _panels.Length && !panel.Desk.Contains(end); hop++)
        {
            (Side side, double share) = FindExit(panel.Desk, start, step);
            DeskPoint edge = panel.Desk.GetNearestPoint(start + (step * share));
            DeskPoint rest = step * (1 - share);
            (int next, DeskPoint entry) = FindNextPanel(index, side, edge);
            if (next < 0 || !IsPushedThrough(index, side, Math.Abs(side.IsHorizontal() ? rest.X : rest.Y), step.Length / seconds))
            {
                break;
            }

            crossed = true;
            index = next;
            panel = _panels[next];
            start = entry;
            step = rest;
            end = entry + rest;
        }

        DeskPoint place = panel.Desk.GetNearestPoint(end);
        return CreateStep(panel.ToPixel(place), place, to, crossed);
    }

    public void ResetState()
    {
        _at = new PixelPoint(int.MinValue, 0);
        _pushPanel = -1;
    }

    private CursorStep CreateStep(PixelPoint pixel, DeskPoint exact, PixelPoint wanted, bool crossed)
    {
        _at = pixel;
        _exact = exact;
        return new CursorStep(pixel != wanted, pixel, crossed);
    }

    private int GetPanelIndex(PixelPoint p)
    {
        for (int i = 0; i < _panels.Length; i++)
        {
            if (_panels[i].Pixels.Contains(p))
            {
                return i;
            }
        }

        return -1;
    }

    private static (Side Side, double Share) FindExit(Area area, DeskPoint start, DeskPoint step)
    {
        double x = step.X > 0 ? (area.Right - start.X) / step.X : step.X < 0 ? (area.Left - start.X) / step.X : double.PositiveInfinity;
        double y = step.Y > 0 ? (area.Bottom - start.Y) / step.Y : step.Y < 0 ? (area.Top - start.Y) / step.Y : double.PositiveInfinity;
        return x <= y
            ? (step.X > 0 ? Side.Right : Side.Left, Math.Clamp(x, 0, 1))
            : (step.Y > 0 ? Side.Bottom : Side.Top, Math.Clamp(y, 0, 1));
    }

    private (int Panel, DeskPoint Entry) FindNextPanel(int from, Side side, DeskPoint edge)
    {
        int best = -1;
        double bestGap = GapReachMm;
        double bestMiss = options.Corners ? CornerReachMm : 0;

        for (int i = 0; i < _panels.Length; i++)
        {
            if (i == from)
            {
                continue;
            }

            Area area = _panels[i].Desk;
            double gap = (area.GetEdge(side.GetOppositeSide()) - GetEdgePosition(edge, side)) * side.GetDirection();
            if (gap < -5 || gap > GapReachMm)
            {
                continue;
            }

            double miss = GetEdgeDistance(area, side, edge);
            if (miss < bestMiss - 0.01 || (miss <= bestMiss && gap < bestGap))
            {
                best = i;
                bestMiss = miss;
                bestGap = gap;
            }
        }

        if (best >= 0)
        {
            return (best, _panels[best].Desk.GetNearestPoint(edge));
        }

        return side.IsHorizontal() ? options.Wrap is WrapMode.Horizontal or WrapMode.Both ? FindOppositePanel(side, edge) : (-1, default)
            : options.Wrap is WrapMode.Vertical or WrapMode.Both ? FindOppositePanel(side, edge) : (-1, default);
    }

    private (int Panel, DeskPoint Entry) FindOppositePanel(Side side, DeskPoint edge)
    {
        Side enter = side.GetOppositeSide();
        int best = -1;
        double farthest = double.NegativeInfinity;
        for (int i = 0; i < _panels.Length; i++)
        {
            double distance = _panels[i].Desk.GetEdge(enter) * enter.GetDirection();
            if (GetEdgeDistance(_panels[i].Desk, side, edge) <= (options.Corners ? CornerReachMm : 0) && distance > farthest)
            {
                farthest = distance;
                best = i;
            }
        }

        if (best < 0)
        {
            return (-1, default);
        }

        Area area = _panels[best].Desk;
        DeskPoint entry = side.IsHorizontal() ? new DeskPoint(area.GetEdge(enter), edge.Y) : new DeskPoint(edge.X, area.GetEdge(enter));
        return (best, area.GetNearestPoint(entry));
    }

    private bool IsPushedThrough(int panel, Side side, double push, double speed)
    {
        double needed = options.GetResistance(panel, side);
        if (needed <= 0)
        {
            return true;
        }

        if (options.FastPassesEasier && options.FastMmPerSecond > 0)
        {
            needed *= Math.Clamp(1 - (speed / options.FastMmPerSecond), 0, 1);
        }

        if (_pushPanel != panel || _pushSide != side)
        {
            _pushPanel = panel;
            _pushSide = side;
            _pushed = 0;
        }

        _pushed += push;
        if (_pushed < needed)
        {
            return false;
        }

        _pushPanel = -1;
        return true;
    }

    private static double GetEdgePosition(DeskPoint p, Side side) => side.IsHorizontal() ? p.X : p.Y;

    private static double GetEdgeDistance(Area area, Side side, DeskPoint edge) => side.IsHorizontal()
            ? Math.Max(0, Math.Max(area.Top - edge.Y, edge.Y - area.Bottom))
            : Math.Max(0, Math.Max(area.Left - edge.X, edge.X - area.Right));

    private static double[] GetSpeedFactors(DeskMap desk, CursorOptions options)
    {
        var gains = new double[desk.Panels.Length];
        Array.Fill(gains, 1);
        if (options.EvenSpeed && options.Align && desk.Main is { } main)
        {
            double wanted = main.Scale * main.MmPerPixel.X;
            for (int i = 0; i < gains.Length; i++)
            {
                double gain = wanted / (desk.Panels[i].Scale * desk.Panels[i].MmPerPixel.X);
                gains[i] = Math.Abs(gain - 1) < 0.01 ? 1 : Math.Clamp(gain, 0.25, 4);
            }
        }

        return gains;
    }
}
