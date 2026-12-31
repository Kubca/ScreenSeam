namespace ScreenSeam.Windows;

internal sealed class FlyoutScaler(LogFile log)
{
    private const int FirstWindows11Build = 22000;
    private const int Cloaked = 14;
    private const long PauseMs = 60_000;

    private static readonly string[] Programs = ["StartMenuExperienceHost", "SearchApp"];

    private readonly Dictionary<nint, long> _resets = [];

    public void CheckFlyouts()
    {
        if (Environment.OSVersion.Version.Build >= FirstWindows11Build)
        {
            return;
        }

        nint window = 0;
        while ((window = Native.FindWindowExW(0, window, "Windows.UI.Core.CoreWindow", null)) != 0)
        {
            if (HasWrongScale(window, out Native.RECT area) && Native.GetProgramName(window) is { } program &&
                Programs.Contains(program, StringComparer.OrdinalIgnoreCase))
            {
                ResetScale(window, area, program);
            }
        }
    }

    private static bool HasWrongScale(nint window, out Native.RECT area)
    {
        if (!Native.GetWindowRect(window, out area) || Native.DwmGetWindowAttribute(window, Cloaked, out int hidden, 4) < 0 || hidden == 0)
        {
            return false;
        }

        Native.GetDpiForMonitor(Native.MonitorFromRect(area, 2), 0, out uint dpi, out _);
        return Native.GetDpiForWindow(window) != dpi;
    }

    private void ResetScale(nint window, Native.RECT area, string program)
    {
        long now = Environment.TickCount64;
        if (_resets.TryGetValue(window, out long last) && now - last < PauseMs)
        {
            return;
        }

        _resets[window] = now;
        if (FindOtherDisplay(Native.MonitorFromRect(area, 2)) is { } other)
        {
            Task.Run(() =>
            {
                MoveFlyout(window, other);
                Thread.Sleep(200);
                MoveFlyout(window, area);
                log.WriteInfo($"Windows: {program} had the scale of another display, now {Native.GetDpiForWindow(window)} DPI");
            });
        }
    }

    private static unsafe Native.RECT? FindOtherDisplay(nint own)
    {
        Native.RECT? other = null;
        Native.EnumMonitorsCallback each = (monitor, _, area, _) =>
        {
            if (monitor != own)
            {
                other = *area;
            }

            return true;
        };
        Native.EnumDisplayMonitors(0, 0, each, 0);
        GC.KeepAlive(each);
        return other;
    }

    private static void MoveFlyout(nint window, Native.RECT area)
    {
        const uint noOrder = 0x0004, noActivate = 0x0010;
        Native.SetWindowPos(window, 0, area.Left, area.Top, area.Width, area.Height, noOrder | noActivate);
    }
}
