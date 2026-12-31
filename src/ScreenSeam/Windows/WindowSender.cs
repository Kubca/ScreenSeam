using ScreenSeam.Control;
using ScreenSeam.Desk;
using ScreenSeam.Settings;

namespace ScreenSeam.Windows;

internal static class WindowSender
{
    public static string SendWindow(DeskMap desk, WindowSettings settings, Func<Panel, Panel> choose)
    {
        nint window = Native.GetForegroundWindow();
        if (window == 0 || window == Native.GetShellWindow() || Native.ReadClassName(window) is "Shell_TrayWnd" or "WorkerW" or "Progman")
        {
            throw new ControlException(Reply.Failed, "There is no active window to send.");
        }

        if (WindowDragger.GetHomePanel(window, desk) is not { } from || !Native.GetWindowRect(window, out Native.RECT area))
        {
            throw new ControlException(Reply.Failed, "The active window could not be read.");
        }

        Panel to = choose(from);
        if (to.Id == from.Id)
        {
            return to.Id;
        }

        bool large = Native.IsZoomed(window);
        if (large)
        {
            Native.ShowWindow(window, 9);
            Native.GetWindowRect(window, out area);
        }

        double shrink = settings.Size == WindowSize.Real ? from.MmPerPixel.X / to.MmPerPixel.X : to.Scale / from.Scale;
        Native.RECT room = Native.GetWorkArea(WindowDragger.GetMonitor(to));
        double width = Math.Min(area.Width * shrink, room.Width);
        double height = Math.Min(area.Height * shrink, room.Height);
        double shareX = GetShare(area.Left - from.Pixels.Left, from.Pixels.Width - area.Width);
        double shareY = GetShare(area.Top - from.Pixels.Top, from.Pixels.Height - area.Height);
        int x = room.Left + (int)Math.Round(shareX * (room.Width - width));
        int y = room.Top + (int)Math.Round(shareY * (room.Height - height));

        for (int round = 0; round < 2; round++)
        {
            Native.SetWindowPos(window, 0, x, y, (int)Math.Round(width), (int)Math.Round(height), Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_ASYNCWINDOWPOS);
            Thread.Sleep(80);
        }

        if (large)
        {
            Native.ShowWindow(window, 3);
        }

        return to.Id;
    }

    private static double GetShare(double offset, double room) => room <= 0 ? 0 : Math.Clamp(offset / room, 0, 1);
}
