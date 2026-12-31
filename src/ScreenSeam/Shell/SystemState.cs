using System.Runtime.InteropServices;
using ScreenSeam.Settings;

namespace ScreenSeam;

internal static unsafe class SystemState
{
    private static readonly string[] Rivals = ["LittleBigMouse", "MouseUnSnag"];

    public static bool IsFullScreenGame() => Native.SHQueryUserNotificationState(out int state) == 0 && state == 3;

    public static bool IsBorderless(nint window)
    {
        if (window == 0 || window == Native.GetShellWindow() || Native.IsIconic(window) || !Native.GetWindowRect(window, out Native.RECT area) ||
            ((uint)Native.GetWindowLong(window, Native.GWL_STYLE) & Native.WS_CAPTION) == Native.WS_CAPTION ||
            Native.ReadClassName(window) is "WorkerW" or "Progman" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow")
        {
            return false;
        }

        bool covers = false;
        Native.EnumMonitorsCallback each = (_, _, display, _) =>
        {
            covers |= area.Left <= display->Left && area.Top <= display->Top && area.Right >= display->Right && area.Bottom >= display->Bottom;
            return !covers;
        };
        Native.EnumDisplayMonitors(0, 0, each, 0);
        GC.KeepAlive(each);
        return covers;
    }

    public static (string AntiCheat, string[] Rivals) FindPrograms(GameSettings games)
    {
        string antiCheat = string.Empty;
        var rivals = new List<string>();
        nint list = CreateToolhelp32Snapshot(2, 0);
        if (list == -1)
        {
            return (antiCheat, []);
        }

        var entry = new ProcessEntry { Size = (uint)sizeof(ProcessEntry) };
        for (bool more = Process32FirstW(list, ref entry); more; more = Process32NextW(list, ref entry))
        {
            string name = Path.GetFileNameWithoutExtension(new string(entry.File));
            if (antiCheat.Length == 0 && games.PauseForAntiCheat && games.IsAntiCheat(name))
            {
                antiCheat = name;
            }

            if (Array.Find(Rivals, r => name.StartsWith(r, StringComparison.OrdinalIgnoreCase)) is { } rival && !rivals.Contains(rival))
            {
                rivals.Add(rival);
            }
        }

        Native.CloseHandle(list);
        return (antiCheat, [.. rivals]);
    }

    public static bool IsOutOfReach(nint window)
    {
        if (Startup.Elevated || window == 0)
        {
            return false;
        }

        Native.GetWindowThreadProcessId(window, out uint id);
        nint process = Native.OpenProcess(0x1000, false, id);
        if (process == 0)
        {
            return false;
        }

        bool readable = Startup.OpenProcessToken(process, 8, out nint token);
        bool denied = !readable && Marshal.GetLastWin32Error() == 5;
        if (readable)
        {
            Native.CloseHandle(token);
        }

        Native.CloseHandle(process);
        return denied;
    }

    public static long ReadWallpaperTime()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Themes");
        return Directory.Exists(folder)
            ? new DirectoryInfo(folder).EnumerateFiles("Transcoded*").Select(f => f.LastWriteTimeUtc.Ticks).DefaultIfEmpty().Max()
            : 0;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size;
        public uint Usage;
        public uint Id;
        public nint Heap;
        public uint Module;
        public uint Threads;
        public uint Parent;
        public int Priority;
        public uint Flags;
        public fixed char File[260];
    }

    [DllImport("kernel32.dll")]
    private static extern nint CreateToolhelp32Snapshot(uint what, uint process);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Process32FirstW(nint list, ref ProcessEntry entry);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Process32NextW(nint list, ref ProcessEntry entry);
}
