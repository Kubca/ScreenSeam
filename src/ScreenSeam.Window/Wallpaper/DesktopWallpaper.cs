using System.Runtime.InteropServices;
using ScreenSeam.Desk;

namespace ScreenSeam.Ui.Wallpaper;

internal sealed class DesktopWallpaper
{
    public const int Stretch = 2;
    public const int Fit = 3;
    public const int Fill = 4;
    public const int Span = 5;

    private readonly IDesktopWallpaper _desktop = (IDesktopWallpaper)new DesktopWallpaperClass();

    public int Position
    {
        get => _desktop.GetPosition();
        set => _desktop.SetPosition(value);
    }

    public Dictionary<string, PixelArea> ReadMonitors()
    {
        var found = new Dictionary<string, PixelArea>();
        for (uint i = 0; i < _desktop.GetMonitorDevicePathCount(); i++)
        {
            string monitor = _desktop.GetMonitorDevicePathAt(i);
            if (monitor.Length > 0 && _desktop.GetMonitorRECT(monitor, out Rect area) == 0)
            {
                found[monitor] = new PixelArea(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
            }
        }

        return found;
    }

    public string GetPicture(string monitor) => _desktop.GetWallpaper(monitor) ?? string.Empty;

    public System.Windows.Media.Color Ground
    {
        get
        {
            uint color = _desktop.GetBackgroundColor();
            return System.Windows.Media.Color.FromRgb((byte)color, (byte)(color >> 8), (byte)(color >> 16));
        }
    }

    public void SetPicture(string monitor, string picture) => _desktop.SetWallpaper(monitor, picture);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [ComImport]
    [Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
    private class DesktopWallpaperClass;

    [ComImport]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string picture);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string? GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint index);

        uint GetMonitorDevicePathCount();

        [PreserveSig]
        int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Rect area);

        void SetBackgroundColor(uint color);

        uint GetBackgroundColor();

        void SetPosition(int position);

        int GetPosition();
    }
}
