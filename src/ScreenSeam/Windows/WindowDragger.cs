using System.Runtime.InteropServices;
using ScreenSeam.Desk;
using ScreenSeam.Motion;
using ScreenSeam.Settings;

namespace ScreenSeam.Windows;

internal sealed class WindowDragger : IDisposable
{
    private const double StartShowingMm2 = 6;
    private const double StopShowingMm2 = 2;
    private const double SlideMs = 130;
    private const int ClickPixels = 4;
    private const int PlaceRounds = 4;

    private readonly LogFile _log;
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private nint _next;
    private volatile bool _closing;
    private volatile DragJob _work = new(DeskMap.Empty, new WindowSettings());

    private sealed record DragJob(DeskMap Desk, WindowSettings Settings);

    public WindowDragger(LogFile log)
    {
        _log = log;
        _thread = new Thread(RunWorker) { IsBackground = true, Name = "Carrier", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void SetOptions(DeskMap desk, WindowSettings settings) => _work = new DragJob(desk, settings);

    public void StartDrag(nint window)
    {
        Interlocked.Exchange(ref _next, window);
        _wake.Set();
    }

    private void RunWorker()
    {
        while (_wake.WaitOne() && !_closing)
        {
            nint window = Interlocked.Exchange(ref _next, 0);
            if (window == 0)
            {
                continue;
            }

            try
            {
                DragWindow(window, _work);
            }
            catch (Exception ex)
            {
                _log.WriteWarning($"Windows: could not follow a dragged window: {ex.Message}");
            }
        }
    }

    private void DragWindow(nint window, DragJob work)
    {
        WindowSettings settings = work.Settings;
        if (work.Desk.Panels.Length < 2 || !(settings.Seamless || settings.Settle || settings.Size == WindowSize.Real) || IsResizing(window))
        {
            return;
        }

        var grip = new WindowGrip(window, work.Desk);
        var previews = new List<WindowPreview>();
        bool hidden = false;
        bool mirroring = settings.Seamless;
        bool moved = false;
        Area held = default;
        Native.POINT hand = default;
        long released = 0;

        try
        {
            while (IsMoving(window) && !_closing)
            {
                Native.PumpMessages();
                released = Native.ButtonDown ? 0 : released == 0 ? Environment.TickCount64 : released;
                if (released != 0 && Environment.TickCount64 - released > 1500 && Native.IsHungAppWindow(window))
                {
                    break;
                }

                moved = moved || grip.HasMoved();
                if (!moved || !Native.GetCursorPos(out Native.POINT at) || work.Desk.GetNearestPanel(new PixelPoint(at.X, at.Y)) is not { } under || !grip.UpdateGrip(at, hidden))
                {
                    Hide();
                    Native.DwmFlush();
                    continue;
                }

                hand = at;
                DeskPoint cursor = under.ToDesk(new PixelPoint(at.X, at.Y));
                held = settings.Size == WindowSize.Real && grip.CanResize(settings)
                    ? WindowShape.GetAreaAroundCursor(cursor, grip.Share, grip.RealSize)
                    : WindowShape.GetDraggedArea(grip.Points, grip.Share, cursor, under, work.Desk);

                double enough = hidden ? StopShowingMm2 : StartShowingMm2;
                bool across = work.Desk.Panels.Count(p => held.GetCommonArea(p.Desk).Size > enough) > 1;
                if (!mirroring || !across)
                {
                    Hide();
                    Native.DwmFlush();
                    continue;
                }

                if (previews.Count == 0)
                {
                    previews.AddRange(work.Desk.Panels.Select(p => new WindowPreview(p, window)));
                }

                if (!previews.TrueForAll(m => m.ShowWindow(held)))
                {
                    mirroring = false;
                    Hide();
                    continue;
                }

                if (!hidden)
                {
                    Native.DwmFlush();
                    hidden = WindowCloak.HideWindow(window);
                    mirroring = hidden;
                    if (!hidden)
                    {
                        Hide();
                        continue;
                    }
                }

                Native.DwmFlush();
            }

            if (grip.Points.X > 0 && !Native.ButtonDown)
            {
                DropWindow(window, work, grip, previews, hidden, held, hand);
            }
        }
        finally
        {
            Hide();
        }

        void Hide()
        {
            if (hidden)
            {
                WindowCloak.ShowWindow(window);
                Native.DwmFlush();
                hidden = false;
            }

            previews.ForEach(m => m.Dispose());
            previews.Clear();
        }
    }

    private static void DropWindow(nint window, DragJob work, WindowGrip grip, List<WindowPreview> previews, bool hidden, Area held, Native.POINT hand)
    {
        if (!IsFreeWindow(window) || !Native.GetVisibleFrame(window, out Native.RECT seen) || GetHomePanel(window, work.Desk) is not { } home)
        {
            return;
        }

        Area frame = new(seen.Left, seen.Top, seen.Right, seen.Bottom);
        Area target = frame;
        WindowSettings settings = work.Settings;
        Panel under = settings.Settle && work.Desk.GetNearestPanel(new PixelPoint(hand.X, hand.Y)) is { } panel ? panel : home;
        if (settings.Size == WindowSize.Real && under.Id != grip.Start?.Id && grip.CanResize(settings))
        {
            target = GetAreaInHand(Math.Round(grip.RealSize.X / under.MmPerPixel.X), Math.Round(grip.RealSize.Y / under.MmPerPixel.Y));
        }
        else if (under.Id != home.Id)
        {
            double change = under.Scale / home.Scale;
            target = GetAreaInHand(Math.Round(frame.Width * change), Math.Round(frame.Height * change));
        }

        if (settings.Settle)
        {
            Native.RECT room = Native.GetWorkArea(GetMonitor(under));
            target = WindowShape.FitToDisplay(target, under, new Area(room.Left, room.Top, room.Right, room.Bottom), work.Desk, HasSizingBorder(window));
        }

        if (target == frame)
        {
            return;
        }

        if (hidden && AreAnimationsOn())
        {
            SlideWindow(previews, held, under.ToDesk(target));
        }

        PlaceWindow(window, target);

        Area GetAreaInHand(double width, double height) => Area.CreateArea(
            new DeskPoint(Math.Round(hand.X - (grip.Share.X * width)), Math.Round(hand.Y - (grip.Share.Y * height))), width, height);
    }

    private static void PlaceWindow(nint window, Area target)
    {
        for (int round = 0; round < PlaceRounds; round++)
        {
            if (!IsFreeWindow(window) || !Native.GetWindowRect(window, out Native.RECT outer) || !Native.GetVisibleFrame(window, out Native.RECT seen))
            {
                return;
            }

            int left = (int)Math.Round(target.Left) - seen.Left;
            int top = (int)Math.Round(target.Top) - seen.Top;
            int wider = (int)Math.Round(target.Width) - seen.Width;
            int taller = (int)Math.Round(target.Height) - seen.Height;
            if (left == 0 && top == 0 && wider == 0 && taller == 0)
            {
                return;
            }

            bool resize = HasSizingBorder(window) && (wider != 0 || taller != 0);
            Native.SetWindowPos(window, 0, outer.Left + left, outer.Top + top, outer.Width + wider, outer.Height + taller,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_ASYNCWINDOWPOS | (resize ? 0 : Native.SWP_NOSIZE));
            Thread.Sleep(60);
        }
    }

    private static void SlideWindow(List<WindowPreview> previews, Area from, Area to)
    {
        long start = Environment.TickCount64;
        double done;
        do
        {
            done = Math.Min(1, (Environment.TickCount64 - start) / SlideMs);
            double k = 1 - Math.Pow(1 - done, 3);
            var now = new Area(Mix(from.Left, to.Left), Mix(from.Top, to.Top), Mix(from.Right, to.Right), Mix(from.Bottom, to.Bottom));
            if (!previews.TrueForAll(m => m.ShowWindow(now)) || Native.DwmFlush() < 0)
            {
                return;
            }

            double Mix(double a, double b) => a + ((b - a) * k);
        }
        while (done < 1);
    }

    public static bool IsFreeWindow(nint window) =>
        Native.IsWindow(window) && !Native.IsZoomed(window) && !Native.IsIconic(window) && !Native.IsWindowArranged(window);

    public static Panel? GetHomePanel(nint window, DeskMap desk)
    {
        nint monitor = Native.MonitorFromWindow(window, 2);
        return Array.Find(desk.Panels, p => GetMonitor(p) == monitor);
    }

    public static nint GetMonitor(Panel panel) => Native.MonitorFromPoint(new Native.POINT(panel.Pixels.Left + 1, panel.Pixels.Top + 1), 0);

    private static bool HasSizingBorder(nint window) => (Native.GetWindowLong(window, Native.GWL_STYLE) & 0x00040000) != 0;

    private static unsafe bool IsMoving(nint window)
    {
        const uint inMoveSize = 2;
        var info = new ThreadInfo { Size = sizeof(ThreadInfo) };
        return GetGUIThreadInfo(Native.GetWindowThreadProcessId(window, out _), ref info) && (info.Flags & inMoveSize) != 0;
    }

    private static bool IsResizing(nint window)
    {
        Native.GetCursorPos(out Native.POINT at);
        nint point = (at.Y << 16) | (at.X & 0xFFFF);
        const int firstEdge = 10, lastEdge = 17;
        return Native.SendMessageTimeoutW(window, Native.WM_NCHITTEST, 0, point, 2, 60, out nint hit) != 0 && hit is >= firstEdge and <= lastEdge;
    }

    private static bool AreAnimationsOn() => !SystemParametersInfoW(0x1042, 0, out int on, 0) || on != 0;

    public void Dispose()
    {
        _closing = true;
        _wake.Set();
        _thread.Join(1500);
    }

    private sealed class WindowGrip
    {
        private readonly nint _window;
        private readonly DeskMap _desk;
        private readonly Native.RECT _first;

        public WindowGrip(nint window, DeskMap desk)
        {
            _window = window;
            _desk = desk;
            Start = GetHomePanel(window, desk);
            Native.GetWindowRect(window, out _first);
            if (Start is not null && Native.GetVisibleFrame(window, out Native.RECT seen))
            {
                RealSize = new DeskPoint(seen.Width * Start.MmPerPixel.X, seen.Height * Start.MmPerPixel.Y);
            }
        }

        public Panel? Start { get; }

        public DeskPoint Points { get; private set; }

        public DeskPoint Share { get; private set; }

        public DeskPoint RealSize { get; private set; }

        public bool HasMoved()
        {
            int enough = (int)Math.Ceiling(ClickPixels * (Start?.Scale ?? 1));
            return Native.GetWindowRect(_window, out Native.RECT now) && (Math.Abs(now.Left - _first.Left) > enough || Math.Abs(now.Top - _first.Top) > enough);
        }

        public bool UpdateGrip(Native.POINT hand, bool frozen)
        {
            if (frozen)
            {
                return true;
            }

            if (!IsFreeWindow(_window) || !Native.GetWindowRect(_window, out Native.RECT outer) || outer.Width < 2 || outer.Height < 2)
            {
                return false;
            }

            double scale = GetWindowScale(_window, _desk);
            var points = new DeskPoint(outer.Width / scale, outer.Height / scale);
            if (Math.Abs(points.X - Points.X) > Points.X * 0.02 || Math.Abs(points.Y - Points.Y) > Points.Y * 0.02)
            {
                bool shrunk = Points.X > 0;
                Points = points;
                Share = new DeskPoint(
                    Math.Clamp((hand.X - outer.Left) / (double)outer.Width, 0, 1), Math.Clamp((hand.Y - outer.Top) / (double)outer.Height, 0, 1));
                if (shrunk && GetHomePanel(_window, _desk) is { } home && Native.GetVisibleFrame(_window, out Native.RECT seen))
                {
                    RealSize = new DeskPoint(seen.Width * home.MmPerPixel.X, seen.Height * home.MmPerPixel.Y);
                }
            }

            return true;
        }

        public bool CanResize(WindowSettings settings) =>
            RealSize.X > 0 && HasSizingBorder(_window) && !(settings.SkipOld && IsOldProgram(_window));
    }

    private const int PerMonitor = 2;

    private static bool IsOldProgram(nint window) =>
        Native.GetAwarenessFromDpiAwarenessContext(Native.GetWindowDpiAwarenessContext(window)) != PerMonitor;

    private static double GetWindowScale(nint window, DeskMap desk) =>
            !IsOldProgram(window) && Native.GetDpiForWindow(window) is > 0 and var dpi ? dpi / 96.0 : GetHomePanel(window, desk)?.Scale ?? 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct ThreadInfo
    {
        public int Size;
        public uint Flags;
        public nint Active;
        public nint Focus;
        public nint Capture;
        public nint Menu;
        public nint MoveSize;
        public nint Caret;
        public Native.RECT CaretArea;
    }

    [DllImport("user32.dll")]
    private static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out int value, uint flags);
}
