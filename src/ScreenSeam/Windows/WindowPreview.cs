using System.Runtime.InteropServices;
using ScreenSeam.Desk;

namespace ScreenSeam.Windows;

internal sealed class WindowPreview : IDisposable
{
    private readonly nint _surface;
    private readonly Panel _panel;
    private readonly nint _picture;
    private bool _shown;

    public WindowPreview(Panel panel, nint window)
    {
        _panel = panel;
        _surface = Native.CreateWindowExW(
            Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOREDIRECTIONBITMAP | Native.WS_EX_TOPMOST,
            "STATIC", null, Native.WS_POPUP, panel.Pixels.Left, panel.Pixels.Top, panel.Pixels.Width, panel.Pixels.Height - 1, 0, 0, 0, 0);
        if (_surface != 0 && DwmRegisterThumbnail(_surface, window, out _picture) < 0)
        {
            _picture = 0;
        }
    }

    public Panel Panel => _panel;

    public bool ShowWindow(Area window)
    {
        if (_picture == 0 || DwmQueryThumbnailSourceSize(_picture, out Size source) < 0 || source.Width <= 0 || source.Height <= 0)
        {
            return false;
        }

        Area part = window.GetCommonArea(_panel.Desk);
        var look = new Look { Fields = 1 | 2 | 4 | 8, Opacity = 255, Visible = part.Empty ? 0 : 1 };
        if (!part.Empty)
        {
            DeskPoint mm = _panel.MmPerPixel;
            look.To = CreateRect((part.Left - _panel.Desk.Left) / mm.X, (part.Top - _panel.Desk.Top) / mm.Y,
                (part.Right - _panel.Desk.Left) / mm.X, (part.Bottom - _panel.Desk.Top) / mm.Y);
            double x = source.Width / window.Width;
            double y = source.Height / window.Height;
            look.From = CreateRect((part.Left - window.Left) * x, (part.Top - window.Top) * y,
                (part.Right - window.Left) * x, (part.Bottom - window.Top) * y);
        }

        if (DwmUpdateThumbnailProperties(_picture, look) < 0)
        {
            return false;
        }

        if (!_shown)
        {
            _shown = true;
            Native.SetWindowPos(_surface, -1, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }

        return true;
    }

    public void Dispose()
    {
        if (_picture != 0)
        {
            DwmUnregisterThumbnail(_picture);
        }

        if (_surface != 0)
        {
            Native.DestroyWindow(_surface);
        }
    }

    private static Native.RECT CreateRect(double left, double top, double right, double bottom) => new()
    {
        Left = (int)Math.Round(left),
        Top = (int)Math.Round(top),
        Right = (int)Math.Round(right),
        Bottom = (int)Math.Round(bottom),
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Size
    {
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Look
    {
        public uint Fields;
        public Native.RECT To;
        public Native.RECT From;
        public byte Opacity;
        public int Visible;
        public int OnlyClient;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUnregisterThumbnail(nint thumbnail);

    [DllImport("dwmapi.dll")]
    private static extern int DwmUpdateThumbnailProperties(nint thumbnail, in Look look);

    [DllImport("dwmapi.dll")]
    private static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out Size size);
}
