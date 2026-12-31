using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ScreenSeam.Desk;
using ScreenSeam.Motion;

namespace ScreenSeam.Mouse;

internal sealed unsafe class MouseHook : IDisposable
{
    private const uint Quit = 0x0012;
    private const uint Attach = Native.WM_APP + 1;
    private const uint Detach = Native.WM_APP + 2;

    private const int LongestHandMove = 900;

    private static MouseHook? s_active;

    private readonly LogFile _log;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private uint _id;
    private nint _hook;
    private volatile bool _wanted;

    private CursorPilot _pilot = new(DeskMap.Empty, new CursorOptions());
    private long _events;
    private long _crossings;
    private long _slowest;
    private volatile int _place;

    public MouseHook(LogFile log)
    {
        _log = log;
        s_active = this;
        _thread = new Thread(RunHook) { IsBackground = true, Name = "Mouse", Priority = ThreadPriority.Highest };
        _thread.Start();
        _ready.Wait();
    }

    public bool Attached => _hook != 0;

    public long Events => Interlocked.Read(ref _events);

    public long Crossings => Interlocked.Read(ref _crossings);

    public double SlowestMicroseconds => Interlocked.Read(ref _slowest) * 1e6 / System.Diagnostics.Stopwatch.Frequency;

    public int Place => _place;

    public void SetPilot(CursorPilot pilot) => Volatile.Write(ref _pilot, pilot);

    public void SetAttached(bool attached)
    {
        _wanted = attached;
        Native.PostThreadMessageW(_id, attached ? Attach : Detach, 0, 0);
    }

    public void AttachAgain()
    {
        if (_wanted)
        {
            Native.PostThreadMessageW(_id, Detach, 0, 0);
            Native.PostThreadMessageW(_id, Attach, 0, 0);
        }
    }

    private void RunHook()
    {
        _id = Native.GetCurrentThreadId();
        Native.PeekMessageW(out _, 0, 0, 0, 0);
        RuntimeHelpers.PrepareMethod(typeof(CursorPilot).GetMethod(nameof(CursorPilot.MoveCursor))!.MethodHandle);
        _ready.Set();

        while (Native.GetMessageW(out Native.MSG message, 0, 0, 0) > 0)
        {
            switch (message.Message)
            {
                case Attach when _hook == 0:
                    _hook = SetWindowsHookExW(14, &OnMouse, Native.GetModuleHandleW(null), 0);
                    if (_hook == 0)
                    {
                        _log.WriteWarning($"Mouse: Windows refused the connection ({Marshal.GetLastWin32Error()}).");
                    }

                    break;
                case Detach when _hook != 0:
                    UnhookWindowsHookEx(_hook);
                    _hook = 0;
                    Volatile.Read(ref _pilot).ResetState();
                    break;
            }
        }

        if (_hook != 0)
        {
            UnhookWindowsHookEx(_hook);
            _hook = 0;
        }
    }

    [UnmanagedCallersOnly]
    private static nint OnMouse(int code, nint message, nint data)
    {
        MouseHook self = s_active!;
        if (code == 0 && message == (nint)Native.WM_MOUSEMOVE && self.SteerCursor((HookData*)data))
        {
            return 1;
        }

        return CallNextHookEx(0, code, message, data);
    }

    private bool SteerCursor(HookData* data)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        Interlocked.Increment(ref _events);

        if (((ulong)data->Extra & 0xFFFFFF00) == 0xFF515700 || !Native.GetCursorPos(out Native.POINT now))
        {
            return false;
        }

        var from = new PixelPoint(now.X, now.Y);
        var to = new PixelPoint(data->Point.X, data->Point.Y);
        CursorPilot pilot = Volatile.Read(ref _pilot);
        if (Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) > LongestHandMove)
        {
            pilot.ResetState();
            return false;
        }

        CursorStep step = pilot.MoveCursor(from, to, Environment.TickCount64);
        if (!step.Steer)
        {
            return false;
        }

        if (IsCursorHeld())
        {
            pilot.ResetState();
            return false;
        }

        Native.SetCursorPos(step.To.X, step.To.Y);
        if (step.Crossed)
        {
            Interlocked.Increment(ref _crossings);
            _place++;
        }

        long took = System.Diagnostics.Stopwatch.GetTimestamp() - start;
        if (took > _slowest)
        {
            Interlocked.Exchange(ref _slowest, took);
        }

        return true;
    }

    private static bool IsCursorHeld()
    {
        var cursor = new CursorInfo { Size = (uint)sizeof(CursorInfo) };
        if (GetCursorInfo(ref cursor) && cursor.Flags == 0)
        {
            return true;
        }

        return IsCursorClipped();
    }

    public static bool IsCursorClipped()
    {
        const int left = 76, top = 77, width = 78, height = 79;
        return GetClipCursor(out Native.RECT clip) &&
            (clip.Left > GetSystemMetrics(left) || clip.Top > GetSystemMetrics(top) ||
             clip.Right < GetSystemMetrics(left) + GetSystemMetrics(width) || clip.Bottom < GetSystemMetrics(top) + GetSystemMetrics(height));
    }

    public void Dispose()
    {
        Native.PostThreadMessageW(_id, Quit, 0, 0);
        _thread.Join(1000);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HookData
    {
        public Native.POINT Point;
        public uint Data;
        public uint Flags;
        public uint Time;
        public nint Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorInfo
    {
        public uint Size;
        public uint Flags;
        public nint Cursor;
        public Native.POINT Point;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookExW(int kind, delegate* unmanaged<int, nint, nint, nint> callback, nint module, uint thread);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);

    [DllImport("user32.dll")]
    private static extern bool GetCursorInfo(ref CursorInfo info);

    [DllImport("user32.dll")]
    private static extern bool GetClipCursor(out Native.RECT area);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
