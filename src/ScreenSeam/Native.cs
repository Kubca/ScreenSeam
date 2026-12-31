using System.Runtime.InteropServices;

namespace ScreenSeam;

internal static unsafe partial class Native
{
    public const uint WM_DESTROY = 0x0002;
    public const uint WM_ENDSESSION = 0x0016;
    public const uint WM_SETTINGCHANGE = 0x001A;
    public const uint WM_DISPLAYCHANGE = 0x007E;
    public const uint WM_NCHITTEST = 0x0084;
    public const uint WM_COMMAND = 0x0111;
    public const uint WM_TIMER = 0x0113;
    public const uint WM_MOUSEMOVE = 0x0200;
    public const uint WM_LBUTTONUP = 0x0202;
    public const uint WM_RBUTTONUP = 0x0205;
    public const uint WM_POWERBROADCAST = 0x0218;
    public const uint WM_DEVICECHANGE = 0x0219;
    public const uint WM_WTSSESSION_CHANGE = 0x02B1;
    public const uint WM_HOTKEY = 0x0312;
    public const uint WM_APP = 0x8000;

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const uint SWP_NOOWNERZORDER = 0x0200;
    public const uint SWP_ASYNCWINDOWPOS = 0x4000;

    public const uint WS_POPUP = 0x80000000;
    public const uint WS_CAPTION = 0x00C00000;
    public const uint WS_EX_TOPMOST = 0x00000008;
    public const uint WS_EX_TRANSPARENT = 0x00000020;
    public const uint WS_EX_TOOLWINDOW = 0x00000080;
    public const uint WS_EX_LAYERED = 0x00080000;
    public const uint WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    public const uint WS_EX_NOACTIVATE = 0x08000000;

    public const int GWL_STYLE = -16;
    public const int GWL_EXSTYLE = -20;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT(int x, int y)
    {
        public int X = x;
        public int Y = y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly int Width => Right - Left;

        public readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public nint Window;
        public uint Message;
        public nint W;
        public nint L;
        public uint Time;
        public POINT Point;
    }

    public delegate bool EnumWindowsCallback(nint window, nint data);

    public delegate bool EnumMonitorsCallback(nint monitor, nint dc, RECT* area, nint data);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    public static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    public static extern int GetMessageW(out MSG message, nint window, uint first, uint last);

    [DllImport("user32.dll")]
    public static extern bool PeekMessageW(out MSG message, nint window, uint first, uint last, uint remove);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(in MSG message);

    [DllImport("user32.dll")]
    public static extern nint DispatchMessageW(in MSG message);

    [DllImport("user32.dll")]
    public static extern bool PostMessageW(nint window, uint message, nint w, nint l);

    [DllImport("user32.dll")]
    public static extern bool PostThreadMessageW(uint thread, uint message, nint w, nint l);

    [DllImport("user32.dll")]
    public static extern nint SendMessageTimeoutW(nint window, uint message, nint w, nint l, uint flags, uint timeout, out nint result);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern nint GetModuleHandleW(string? name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowExW(
        uint exStyle, string className, string? name, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);

    [DllImport("user32.dll")]
    public static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    public static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    public static extern bool IsWindowArranged(nint window);

    [DllImport("user32.dll")]
    public static extern bool IsHungAppWindow(nint window);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(nint window, out RECT area);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    public static extern nint GetShellWindow();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint window, out uint process);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern nint GetWindowLong(nint window, int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint window, char* text, int length);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsCallback callback, nint data);

    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(nint dc, nint clip, EnumMonitorsCallback callback, nint data);

    [DllImport("user32.dll")]
    public static extern nint MonitorFromWindow(nint window, uint fallback);

    [DllImport("user32.dll")]
    public static extern nint MonitorFromPoint(POINT point, uint fallback);

    [DllImport("user32.dll")]
    public static extern nint MonitorFromRect(in RECT area, uint fallback);

    public static RECT GetWorkArea(nint monitor)
    {
        int* info = stackalloc int[10];
        info[0] = 40;
        GetMonitorInfoW(monitor, info);
        return *(RECT*)(info + 5);
    }

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, int* info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint FindWindowExW(nint parent, nint after, string className, string? name);

    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    public static extern nint GetWindowDpiAwarenessContext(nint window);

    [DllImport("user32.dll")]
    public static extern int GetAwarenessFromDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(nint window, int attribute, out RECT value, int size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();

    [DllImport("shell32.dll")]
    public static extern int SHQueryUserNotificationState(out int state);

    [DllImport("kernel32.dll")]
    public static extern nint OpenProcess(uint access, bool inherit, uint process);

    [DllImport("kernel32.dll")]
    public static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(nint process, uint flags, char* name, ref int length);

    public static bool ButtonDown => (GetAsyncKeyState(1) & 0x8000) != 0 || (GetAsyncKeyState(2) & 0x8000) != 0;

    public static string ReadClassName(nint window)
    {
        char* text = stackalloc char[128];
        return new string(text, 0, GetClassNameW(window, text, 128));
    }

    public static string? ReadProcessPath(uint process)
    {
        const uint queryLimited = 0x1000;
        nint handle = OpenProcess(queryLimited, false, process);
        if (handle == 0)
        {
            return null;
        }

        int length = 1024;
        char* name = stackalloc char[length];
        bool known = QueryFullProcessImageNameW(handle, 0, name, ref length);
        CloseHandle(handle);
        return known ? new string(name, 0, length) : null;
    }

    public static string GetProgramName(nint window)
    {
        GetWindowThreadProcessId(window, out uint process);
        return Path.GetFileNameWithoutExtension(ReadProcessPath(process) ?? string.Empty);
    }

    public static bool GetVisibleFrame(nint window, out RECT frame) =>
            DwmGetWindowAttribute(window, 9, out frame, sizeof(RECT)) >= 0 && frame.Width > 0;

    public static void PumpMessages()
    {
        while (PeekMessageW(out MSG message, 0, 0, 0, 1))
        {
            DispatchMessageW(message);
        }
    }
}
