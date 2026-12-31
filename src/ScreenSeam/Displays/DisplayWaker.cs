using System.Runtime.InteropServices;
using ScreenSeam.Control;
using ScreenSeam.Health;

namespace ScreenSeam.Displays;

internal sealed class DisplayWaker(LogFile log, Action<string, string> tell)
{
    private const uint PresentMs = 120_000;
    private const long LookMs = 45_000;

    private readonly WakeWatch _watch = new();
    private readonly object _switching = new();
    private long _lookUntil = Environment.TickCount64 + LookMs;
    private long _started;
    private bool _present;

    public void StartWatching() => Volatile.Write(ref _lookUntil, Environment.TickCount64 + LookMs);

    public void CheckDisplays(bool allowed, DriverRestart driver)
    {
        long now = Environment.TickCount64;

        bool present = IsUserPresent();
        if (present && !_present)
        {
            StartWatching();
        }

        _present = present;
        if (now > Volatile.Read(ref _lookUntil))
        {
            return;
        }

        lock (_switching)
        {
            if (!allowed || !present || SystemState.IsFullScreenGame())
            {
                _watch.RememberOutputs(ReadOutputs());
                return;
            }

            switch (_watch.CheckOutputs(ReadOutputs(), now, driver))
            {
                case WakeAction.Wait:
                    StartWatching();
                    break;
                case WakeAction.Restart:
                    StartWatching();
                    _started = _started == 0 ? now : _started;
                    log.WriteInfo($"Displays: one stayed black, restarting it (result {TurnOnOutput(_watch.Target)}).");
                    break;
                case WakeAction.RestartDriver:
                    StartWatching();
                    _started = _started == 0 ? now : _started;
                    log.WriteInfo("Displays: one is lit but does not say what it is, restarting the graphics driver.");
                    RestartDriver();
                    break;
                case WakeAction.Restore:
                    StartWatching();
                    _started = _started == 0 ? now : _started;
                    log.WriteInfo($"Displays: it answered, returning to the stored arrangement (result {PathTable.RestoreStoredPaths()}).");
                    break;
                case WakeAction.Awake:
                    tell("woken", ((now - _started) / 1000.0).ToString("0.0"));
                    _started = 0;
                    break;
                case WakeAction.GiveUp:
                    tell("wake-failed", string.Empty);
                    _started = 0;
                    break;
            }
        }
    }

    public (int Dark, int Woken) WakeDisplays()
    {
        if (SystemState.IsFullScreenGame())
        {
            throw new ControlException(Reply.Failed, "A full screen game is running. Leave it first, this switches display modes.");
        }

        lock (_switching)
        {
            long[] dark = ReadOutputs().Where(s => s.Dark || s.Nameless).Select(s => s.Key).ToArray();
            if (dark.Length == 0)
            {
                return (0, 0);
            }

            foreach (long key in ReadOutputs().Where(s => s.Dark).Select(s => s.Key))
            {
                TurnOnOutput(key);
            }

            if (!WaitForIdentity(dark))
            {
                RestartDriver();
                Thread.Sleep(1500);
                WaitForIdentity(dark);
                Thread.Sleep(1000);
            }

            PathTable.RestoreStoredPaths();
            Thread.Sleep(2000);
            int woken = ReadOutputs().Count(s => dark.Contains(s.Key) && s is { Lit: true, Identity: not 0 });
            if (woken > 0)
            {
                tell("woken", string.Empty);
            }

            return (dark.Length, woken);
        }
    }

    public static List<DisplayOutput> ReadOutputs()
    {
        var sockets = new List<DisplayOutput>();
        foreach (IGrouping<long, PathTable.Record> paths in PathTable.ReadPaths(PathTable.Every).Paths.Where(p => p.Available).GroupBy(p => p.Target))
        {
            sockets.Add(new DisplayOutput(paths.Key, paths.First().ReadTarget().Identity, paths.Any(p => p.Active)));
        }

        return sockets;
    }

    private static int TurnOnOutput(long target)
    {
        PathTable now = PathTable.ReadPaths(PathTable.InUse);
        PathTable.Record? free = PathTable.ReadPaths(PathTable.Every).Paths
            .Find(p => p.Available && p.Target == target && !now.Paths.Exists(used => used.Source == p.Source));
        if (free is null)
        {
            return -1;
        }

        uint right = (uint)now.Modes.Where(m => m[PathTable.ModeType] == 1).Max(m => (int)m[PathTable.ModeLeft] + (int)m[PathTable.ModeWidth]);
        const uint identity = 1, preferredScaling = 128, progressive = 1, active = 1;
        int result = -1;
        foreach ((uint width, uint height) in new[] { (3840u, 2160u), (1920u, 1080u), (1024u, 768u) })
        {
            PathTable table = PathTable.ReadPaths(PathTable.InUse);
            PathTable.Record path = free.CreateCopy();
            path[PathTable.SourceMode] = (uint)table.Modes.Count;
            path[PathTable.TargetMode] = uint.MaxValue;
            path[PathTable.Rotation] = identity;
            path[PathTable.Scaling] = preferredScaling;
            path[PathTable.RefreshNumerator] = 60;
            path[PathTable.RefreshDenominator] = 1;
            path[PathTable.ScanOrder] = progressive;
            path[PathTable.PathFlags] = active;
            table.Modes.Add(PathTable.CreateSourceMode(path, width, height, right));
            table.Paths.Add(path);
            result = table.ApplyPaths(PathTable.Apply | PathTable.UseSupplied | PathTable.AllowChanges);
            if (result == 0)
            {
                break;
            }
        }

        return result;
    }

    private static bool WaitForIdentity(long[] keys)
    {
        for (int wait = 0; wait < 10; wait++)
        {
            if (!ReadOutputs().Exists(s => keys.Contains(s.Key) && s.Identity == 0))
            {
                return true;
            }

            Thread.Sleep(500);
        }

        return false;
    }

    private static void RestartDriver()
    {
        byte[] shortcut = [0x5B, 0x11, 0x10, 0x42];
        const uint release = 2;
        foreach (byte key in shortcut)
        {
            keybd_event(key, 0, 0, 0);
        }

        Thread.Sleep(60);
        foreach (byte key in shortcut.Reverse())
        {
            keybd_event(key, 0, release, 0);
        }
    }

    private static bool IsUserPresent()
    {
        var info = new LastInput { Size = 8 };
        return GetLastInputInfo(ref info) && unchecked((uint)Environment.TickCount - info.Time) < PresentMs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, uint flags, nint extra);

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInput info);
}
