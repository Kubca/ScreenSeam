using System.Runtime.InteropServices;
using ScreenSeam.Health;

namespace ScreenSeam.Windows;

internal sealed class WindowRestorer(Action<string, string> tell)
{
    private const long TrustAfterMs = 3000;
    private const long PauseMs = 2500;

    private readonly DisplayReturnWatch _returnWatch = new();
    private readonly Dictionary<string, List<WindowPlace>> _trusted = [];
    private readonly Queue<(long At, List<WindowPlace> Spots)> _fresh = new();
    private long _returnAt;
    private int _rounds;
    private int _returned;

    private sealed record WindowPlace(nint Window, uint Process, Native.RECT Area, Placement Placement, bool Large, bool Small);

    public void OnDisplaysChanged() => _returnWatch.ReportDisplayCount(ReadArrangement().Count);

    public void CheckWindows(bool allowed)
    {
        long now = Environment.TickCount64;
        (string arrangement, int count) = ReadArrangement();
        if (count == 0)
        {
            return;
        }

        if (_returnWatch.CheckDisplays(arrangement, count, _trusted.ContainsKey(arrangement), now) is { } back)
        {
            _fresh.Clear();
            _returnAt = back ? now + PauseMs : 0;
            _rounds = 2;
            _returned = 0;
            return;
        }

        if (!allowed || Native.ButtonDown)
        {
            return;
        }

        if (_returnAt != 0)
        {
            if (now < _returnAt)
            {
                return;
            }

            _returned = Math.Max(_returned, RestoreWindows(_trusted[arrangement]));
            _returnAt = --_rounds > 0 ? now + PauseMs : 0;
            if (_returnAt == 0 && _returned > 0)
            {
                tell("windows-back", _returned.ToString());
            }

            return;
        }

        List<WindowPlace> spots = ReadWindows();
        if (ReadArrangement().Arrangement != arrangement)
        {
            return;
        }

        _fresh.Enqueue((now, spots));
        while (_fresh.Count > 0 && now - _fresh.Peek().At >= TrustAfterMs)
        {
            _trusted[arrangement] = _fresh.Dequeue().Spots;
        }

        while (_trusted.Count > 8)
        {
            _trusted.Remove(_trusted.Keys.First(k => k != arrangement));
        }
    }

    private static unsafe (string Arrangement, int Count) ReadArrangement()
    {
        var areas = new List<string>();
        Native.EnumMonitorsCallback each = (_, _, area, _) =>
        {
            areas.Add($"{area->Left},{area->Top},{area->Right},{area->Bottom}");
            return true;
        };
        Native.EnumDisplayMonitors(0, 0, each, 0);
        GC.KeepAlive(each);
        areas.Sort(StringComparer.Ordinal);
        return (string.Join(' ', areas), areas.Count);
    }

    private static List<WindowPlace> ReadWindows()
    {
        var spots = new List<WindowPlace>();
        Native.EnumWindowsCallback each = (window, _) =>
        {
            const int cloaked = 14;
            if (Native.IsWindowVisible(window) && window != Native.GetShellWindow() && GetWindowTextLengthW(window) > 0 &&
                (Native.GetWindowLong(window, Native.GWL_EXSTYLE) & (nint)Native.WS_EX_TOOLWINDOW) == 0 &&
                (Native.DwmGetWindowAttribute(window, cloaked, out int hidden, 4) < 0 || hidden == 0) &&
                ReadWindowPlace(window) is { } spot)
            {
                spots.Add(spot);
            }

            return true;
        };
        Native.EnumWindows(each, 0);
        GC.KeepAlive(each);
        return spots;
    }

    private static WindowPlace? ReadWindowPlace(nint window)
    {
        var placement = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (!Native.GetWindowRect(window, out Native.RECT area) || !GetWindowPlacement(window, ref placement))
        {
            return null;
        }

        Native.GetWindowThreadProcessId(window, out uint process);
        return new WindowPlace(window, process, area, placement, Native.IsZoomed(window), Native.IsIconic(window));
    }

    private static int RestoreWindows(List<WindowPlace> spots)
    {
        nint front = Native.GetForegroundWindow();
        int moved = 0;

        foreach (WindowPlace spot in Enumerable.Reverse(spots))
        {
            if (!Native.IsWindow(spot.Window) || ReadWindowPlace(spot.Window) is not { } now || now.Process != spot.Process ||
                now.Small != spot.Small || Native.IsHungAppWindow(spot.Window) || IsSamePlace(spot, now))
            {
                continue;
            }

            moved++;
            if (spot.Small)
            {
                SetPlacement(spot, ShowSmall);
            }
            else if (spot.Large)
            {
                SetPlacement(spot, ShowNormal);
                Thread.Sleep(60);
                SetPlacement(spot, ShowLarge);
            }
            else
            {
                if (now.Large)
                {
                    SetPlacement(spot, ShowNormal);
                    Thread.Sleep(60);
                }

                MoveWindow(spot);
                Thread.Sleep(90);
                MoveWindow(spot);
            }
        }

        if (moved > 0 && front != 0 && Native.GetForegroundWindow() != front)
        {
            Native.SetForegroundWindow(front);
        }

        return moved;
    }

    private static bool IsSamePlace(WindowPlace a, WindowPlace b) => a.Small
        ? IsSameArea(a.Placement.Normal, b.Placement.Normal)
        : a.Large == b.Large && IsSameArea(a.Area, b.Area);

    private static bool IsSameArea(Native.RECT a, Native.RECT b) =>
        Math.Abs(a.Left - b.Left) <= 2 && Math.Abs(a.Top - b.Top) <= 2 && Math.Abs(a.Right - b.Right) <= 2 && Math.Abs(a.Bottom - b.Bottom) <= 2;

    private static void SetPlacement(WindowPlace spot, int show)
    {
        const int withoutWaiting = 4;
        Placement placement = spot.Placement;
        placement.Length = Marshal.SizeOf<Placement>();
        placement.Flags |= withoutWaiting;
        placement.Show = show;
        SetWindowPlacement(spot.Window, ref placement);
    }

    private static void MoveWindow(WindowPlace spot) => Native.SetWindowPos(
        spot.Window, 0, spot.Area.Left, spot.Area.Top, spot.Area.Width, spot.Area.Height,
        Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_ASYNCWINDOWPOS);

    private const int ShowLarge = 3;
    private const int ShowNormal = 4;
    private const int ShowSmall = 7;

    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length;
        public int Flags;
        public int Show;
        public Native.POINT Minimised;
        public Native.POINT Maximised;
        public Native.RECT Normal;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(nint window, ref Placement placement);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPlacement(nint window, ref Placement placement);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLengthW(nint window);
}
