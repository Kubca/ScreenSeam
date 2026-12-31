using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shell;

namespace ScreenSeam.Ui.Parts;

internal sealed class RoundFrame : Grid
{
    private const double Corner = 22;
    private const double ShadowRoom = 16;
    private const double Grip = 6;
    private const int CaptionHeight = 58;

    private static readonly bool s_windowsRounds = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    private readonly Window _window;
    private readonly Border[] _layers;
    private readonly Border _shadow = new() { Background = Brushes.Black, Effect = new BlurEffect { Radius = ShadowRoom, RenderingBias = RenderingBias.Performance }, IsHitTestVisible = false };
    private readonly Border _rim = new() { BorderThickness = new Thickness(1), IsHitTestVisible = false };
    private readonly WindowChrome _chrome = new() { UseAeroCaptionButtons = false, CornerRadius = default };

    public RoundFrame(Window window, UIElement body, params Border[] layers)
    {
        _window = window;
        _layers = layers;
        _shadow.SetResourceReference(OpacityProperty, "WindowShadow");
        _rim.SetResourceReference(Border.BorderBrushProperty, "WindowRim");
        WindowChrome.SetWindowChrome(window, _chrome);
        if (s_windowsRounds)
        {
            _chrome.GlassFrameThickness = new Thickness(0, 0, 0, 1);
            window.SetResourceReference(Window.BackgroundProperty, "Ground");
        }
        else
        {
            _chrome.GlassFrameThickness = default;
            window.WindowStyle = WindowStyle.None;
            window.Background = Brushes.Transparent;
            Children.Add(_shadow);
        }

        Children.Add(body);
        Children.Add(_rim);
        window.LocationChanged += (_, _) => UpdateShape();
        window.StateChanged += (_, _) => UpdateShape();
        SizeChanged += (_, _) => UpdateShape();
        UpdateShape();
    }

    public static double Room => s_windowsRounds ? 0 : ShadowRoom;

    public void OnWindowCreated()
    {
        nint window = new WindowInteropHelper(_window).Handle;
        if (s_windowsRounds)
        {
            const int cornerPreference = 33, round = 2;
            DwmSetWindowAttribute(window, cornerPreference, round, sizeof(int));
        }
        else
        {
            HwndSource source = HwndSource.FromHwnd(window)!;
            source.AddHook(OnMessage);
            source.CompositionTarget!.BackgroundColor = Colors.Transparent;
            ShowTransparency(window);
        }

        UpdateShape();
    }

    private static void ShowTransparency(nint window)
    {
        const uint enable = 1, region = 2;
        nint nothing = CreateRectRgn(0, 0, -1, -1);
        DwmEnableBlurBehindWindow(window, new BlurBehind { Flags = enable | region, Enable = 1, Region = nothing });
        DeleteObject(nothing);
    }

    private void UpdateShape()
    {
        bool max = _window.WindowState == WindowState.Maximized;
        bool flat = max || IsSnapped();
        double room = flat ? 0 : Room;
        double corner = flat || s_windowsRounds ? 0 : Corner;
        var margin = new Thickness(max && s_windowsRounds ? SystemParameters.WindowResizeBorderThickness.Left + 4 : room);
        if (Margin != margin)
        {
            Margin = margin;
        }

        _chrome.CaptionHeight = CaptionHeight + room;
        _chrome.ResizeBorderThickness = new Thickness(max ? 0 : room + Grip);
        _shadow.Visibility = flat ? Visibility.Collapsed : Visibility.Visible;
        _rim.Visibility = flat || s_windowsRounds ? Visibility.Collapsed : Visibility.Visible;
        _shadow.CornerRadius = _rim.CornerRadius = new CornerRadius(corner);
        foreach (Border layer in _layers)
        {
            layer.CornerRadius = new CornerRadius(corner);
        }
    }

    private bool IsSnapped()
    {
        nint window = new WindowInteropHelper(_window).Handle;
        return window != 0 && ReadWork(window) is { } display && GetWindowRect(window, out Area place) && place.Top <= display.Work.Top && place.Bottom >= display.Work.Bottom;
    }

    private static Display? ReadWork(nint window)
    {
        const uint nearest = 2;
        var display = new Display { Size = Marshal.SizeOf<Display>() };
        return GetMonitorInfoW(MonitorFromWindow(window, nearest), ref display) ? display : null;
    }

    private nint OnMessage(nint window, int message, nint first, nint second, ref bool handled)
    {
        const int sizeLimits = 0x0024;
        if (message == sizeLimits && ReadWork(window) is { } display)
        {
            var limits = Marshal.PtrToStructure<Limits>(second);
            limits.Left = display.Work.Left - display.Whole.Left;
            limits.Top = display.Work.Top - display.Whole.Top;
            limits.Width = display.Work.Right - display.Work.Left;
            limits.Height = display.Work.Bottom - display.Work.Top;
            double scale = VisualTreeHelper.GetDpi(_window).DpiScaleX;
            limits.LeastWidth = (int)(_window.MinWidth * scale);
            limits.LeastHeight = (int)(_window.MinHeight * scale);
            Marshal.StructureToPtr(limits, second, false);
            handled = true;
        }

        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Area
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Display
    {
        public int Size;
        public Area Whole;
        public Area Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Limits
    {
        public int Reserved1, Reserved2;
        public int Width, Height, Left, Top;
        public int LeastWidth, LeastHeight, MostWidth, MostHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlurBehind
    {
        public uint Flags;
        public int Enable;
        public nint Region;
        public int Maximized;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmEnableBlurBehindWindow(nint window, in BlurBehind blur);

    [DllImport("gdi32.dll")]
    private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint otherwise);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref Display display);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Area area);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);
}
