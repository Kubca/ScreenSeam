using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using ScreenSeam.Desk;

namespace ScreenSeam.LockScreen;

internal static unsafe class LockWindows
{
    private const string ClassName = "ScreenSeamLock";

    private static readonly Dictionary<nint, LockPicture> s_windows = [];
    private static readonly WindowProcedure s_procedure = OnMessage;
    private static LockPicture[] s_pictures = [];
    private static string s_layout = string.Empty;
    private static bool s_wasLocked;
    private static long s_started;

    private delegate nint WindowProcedure(nint window, uint message, nint first, nint second);

    public static int ShowPictures()
    {
        using var only = new Mutex(true, @"Local\ScreenSeamLock", out bool first);
        if (!first)
        {
            return 0;
        }

        const int input = -10;
        using (var pictures = new FileStream(new SafeFileHandle(GetStdHandle(input), true), FileAccess.Read))
        {
            s_pictures = LockPicture.ReadPictures(pictures);
        }

        const int arrow = 32512;
        fixed (char* name = ClassName)
        {
            var kind = new WindowClass { Size = sizeof(WindowClass), Procedure = Marshal.GetFunctionPointerForDelegate(s_procedure), Cursor = LoadCursorW(0, arrow), Name = (nint)name };
            RegisterClassExW(kind);
        }

        s_started = Environment.TickCount64;
        const uint often = 300;
        CheckScreens();
        SetTimer(0, 0, often, 0);
        while (GetMessageW(out Message message, 0, 0, 0) > 0)
        {
            const uint timer = 0x0113;
            if (message.Kind == timer && !CheckScreens())
            {
                break;
            }

            DispatchMessageW(message);
        }

        return 0;
    }

    private static bool CheckScreens()
    {
        bool locked = SessionState.IsLocked(SessionState.Mine);
        s_wasLocked |= locked;
        const int patienceMs = 5000;
        if (!locked && (s_wasLocked || Environment.TickCount64 - s_started > patienceMs))
        {
            return false;
        }

        PixelArea[] others = ReadOtherDisplays();
        string layout = string.Join(' ', others);
        if (layout == s_layout)
        {
            return true;
        }

        s_layout = layout;
        foreach (nint window in s_windows.Keys)
        {
            DestroyWindow(window);
        }

        s_windows.Clear();
        const uint aboveWithoutFocus = 0x08000000 | 0x80 | 0x8, popup = 0x80000000;
        const int showWithoutFocus = 8;
        foreach (PixelArea place in others)
        {
            if (LockPicture.FindPicture(s_pictures, place) is not { } picture)
            {
                continue;
            }

            nint window = CreateWindowExW(aboveWithoutFocus, ClassName, string.Empty, popup, place.Left, place.Top, place.Width, place.Height, 0, 0, 0, 0);
            if (window != 0)
            {
                s_windows[window] = picture;
                ShowWindow(window, showWithoutFocus);
            }
        }

        return true;
    }

    private static PixelArea[] ReadOtherDisplays()
    {
        var found = new List<PixelArea>();
        MonitorCallback each = (monitor, _, area, _) =>
        {
            var info = new MonitorInfo { Size = sizeof(MonitorInfo) };
            const uint main = 1;
            if (GetMonitorInfoW(monitor, ref info) && (info.Flags & main) == 0)
            {
                found.Add(new PixelArea(area->Left, area->Top, area->Right - area->Left, area->Bottom - area->Top));
            }

            return true;
        };
        EnumDisplayMonitors(0, 0, each, 0);
        GC.KeepAlive(each);
        return [.. found];
    }

    private static nint OnMessage(nint window, uint message, nint first, nint second)
    {
        const uint paint = 0x000F, eraseBackground = 0x0014, mouseActivate = 0x0021;
        const nint withoutActivation = 3;
        switch (message)
        {
            case paint:
                DrawPicture(window);
                return 0;
            case eraseBackground:
                return 1;
            case mouseActivate:
                return withoutActivation;
            default:
                return DefWindowProcW(window, message, first, second);
        }
    }

    private static void DrawPicture(nint window)
    {
        nint canvas = BeginPaint(window, out PaintInfo paint);
        if (s_windows.GetValueOrDefault(window) is { } picture)
        {
            const uint copy = 0x00CC0020;
            const int smooth = 4;
            GetClientRect(window, out Rect area);
            var info = new BitmapInfo { Size = sizeof(BitmapInfo), Width = picture.Place.Width, Height = -picture.Place.Height, Planes = 1, Bits = 32 };
            SetStretchBltMode(canvas, smooth);
            fixed (byte* pixels = picture.Pixels)
            {
                StretchDIBits(canvas, 0, 0, area.Right, area.Bottom, 0, 0, picture.Place.Width, picture.Place.Height, pixels, info, 0, copy);
            }
        }

        EndPaint(window, paint);
    }

    private delegate bool MonitorCallback(nint monitor, nint canvas, Rect* area, nint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Area;
        public Rect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public int Size;
        public uint Style;
        public nint Procedure;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background, Menu, Name, SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nint First, Second;
        public uint Time;
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PaintInfo
    {
        public nint Canvas;
        public int Erase;
        public Rect Area;
        public int Restore, Update;
        public fixed byte Reserved[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public int Size, Width, Height;
        public short Planes, Bits;
        public int Compression, ImageSize, DotsX, DotsY, Colors, ImportantColors;
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int which);

    [DllImport("user32.dll")]
    private static extern ushort RegisterClassExW(in WindowClass kind);

    [DllImport("user32.dll")]
    private static extern nint LoadCursorW(nint module, nint name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(
        uint extended, string kind, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint data);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int how);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint window, uint message, nint first, nint second);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out Message message, nint window, uint from, uint to);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(in Message message);

    [DllImport("user32.dll")]
    private static extern nint SetTimer(nint window, nint id, uint every, nint procedure);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint canvas, nint area, MonitorCallback each, nint data);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern nint BeginPaint(nint window, out PaintInfo paint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(nint window, in PaintInfo paint);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint window, out Rect area);

    [DllImport("gdi32.dll")]
    private static extern int SetStretchBltMode(nint canvas, int mode);

    [DllImport("gdi32.dll")]
    private static extern int StretchDIBits(
        nint canvas, int x, int y, int width, int height, int fromX, int fromY, int fromWidth, int fromHeight, byte* pixels, in BitmapInfo info, uint colors, uint how);
}
