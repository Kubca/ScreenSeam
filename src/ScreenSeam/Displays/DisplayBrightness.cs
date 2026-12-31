using System.Runtime.InteropServices;
using ScreenSeam.Desk;

namespace ScreenSeam.Displays;

internal sealed class DisplayBrightness(LogFile log)
{
    private const byte Luminance = 0x10;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> _talking = new();
    private readonly Dictionary<string, int?> _known = [];
    private readonly Dictionary<string, uint> _max = [];
    private readonly Dictionary<string, long> _silent = [];

    public int? GetBrightness(Panel panel, bool ask = false)
    {
        lock (_talking.GetOrAdd(panel.Id, _ => new object()))
        {
            lock (_known)
            {
                if (!ask && _known.TryGetValue(panel.Id, out int? value) && (value is not null || Environment.TickCount64 - _silent.GetValueOrDefault(panel.Id) < 60_000))
                {
                    return value;
                }
            }

            int? read = null;
            uint most = 0;
            UseMonitor(panel, handle =>
            {
                for (int attempt = 0; attempt < 3 && read is null; attempt++)
                {
                    if (attempt > 0)
                    {
                        Thread.Sleep(60);
                    }

                    if (GetVCPFeatureAndVCPFeatureReply(handle, Luminance, 0, out uint now, out uint max) && max > 0)
                    {
                        read = (int)Math.Round(now * 100.0 / max);
                        most = max;
                    }
                }
            });
            lock (_known)
            {
                _max[panel.Id] = most;
                _silent[panel.Id] = Environment.TickCount64;
                return _known[panel.Id] = read;
            }
        }
    }

    public int? GetKnownBrightness(Panel panel)
    {
        lock (_known)
        {
            return _known.GetValueOrDefault(panel.Id);
        }
    }

    public bool IsNotSupported(Panel panel)
    {
        lock (_known)
        {
            return _known.TryGetValue(panel.Id, out int? value) && value is null && Environment.TickCount64 - _silent.GetValueOrDefault(panel.Id) < 60_000;
        }
    }

    public bool SetBrightness(Panel panel, int percent)
    {
        lock (_talking.GetOrAdd(panel.Id, _ => new object()))
        {
            if (GetBrightness(panel) is null)
            {
                return false;
            }

            uint most;
            lock (_known)
            {
                most = _max[panel.Id];
            }

            bool done = false;
            uint value = (uint)Math.Round(Math.Clamp(percent, 0, 100) * most / 100.0);
            UseMonitor(panel, handle => done = SetVCPFeature(handle, Luminance, value) || SetVCPFeature(handle, Luminance, value));
            if (done)
            {
                lock (_known)
                {
                    _known[panel.Id] = Math.Clamp(percent, 0, 100);
                }
            }
            else
            {
                log.WriteWarning($"Brightness: {panel.Model} did not accept the change.");
            }

            return done;
        }
    }

    public void ClearValues()
    {
        lock (_known)
        {
            _known.Clear();
        }
    }

    private static void UseMonitor(Panel panel, Action<nint> talk)
    {
        nint monitor = Native.MonitorFromPoint(new Native.POINT(panel.Pixels.Left + 1, panel.Pixels.Top + 1), 0);
        if (monitor == 0 || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0)
        {
            return;
        }

        var monitors = new PhysicalMonitor[count];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, monitors))
        {
            return;
        }

        try
        {
            talk(monitors[0].Handle);
        }
        finally
        {
            DestroyPhysicalMonitors(count, monitors);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public nint Handle;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
    }

    [DllImport("dxva2.dll")]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);

    [DllImport("dxva2.dll")]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll")]
    private static extern bool DestroyPhysicalMonitors(uint count, PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll")]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(nint monitor, byte code, nint kind, out uint now, out uint max);

    [DllImport("dxva2.dll")]
    private static extern bool SetVCPFeature(nint monitor, byte code, uint value);
}
