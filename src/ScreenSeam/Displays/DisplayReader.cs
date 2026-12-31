using System.Runtime.InteropServices;
using Microsoft.Win32;
using ScreenSeam.Desk;

namespace ScreenSeam.Displays;

internal static unsafe class DisplayReader
{
    public static List<Panel> ReadDisplays()
    {
        Dictionary<string, (string DevicePath, string Name, double Hz, string Connection)> known = ReadConnections();
        var found = new List<Panel>();

        Native.EnumMonitorsCallback each = (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = sizeof(MonitorInfo) };
            if (!GetMonitorInfoW(monitor, ref info))
            {
                return true;
            }

            string device = new(info.DeviceName);
            known.TryGetValue(device, out var about);
            Edid? edid = about.DevicePath is { Length: > 0 } path ? ReadEdid(path) : null;
            var pixels = new PixelArea(info.Area.Left, info.Area.Top, info.Area.Width, info.Area.Height);
            double scale = Native.GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;

            DeskPoint reported = edid?.SizeMm ?? default;
            bool turned = pixels.Height > pixels.Width && reported.X > reported.Y;
            DeskPoint size = turned ? new DeskPoint(reported.Y, reported.X) : reported;
            bool guessed = size.X < 60 || size.Y < 40;
            if (guessed)
            {
                size = new DeskPoint(pixels.Width * 25.4 / (96 * scale), pixels.Height * 25.4 / (96 * scale));
            }

            string id = edid?.Id ?? "unknown-" + device.TrimStart('\\', '.');
            for (int twin = 2; found.Exists(p => p.Id == id); twin++)
            {
                id = $"{edid?.Id ?? "unknown"}#{twin}";
            }

            (double hz, double maxHz) = ReadRefreshRates(device);
            PixelPoint native = edid is { Native: { X: > 0 } n } ? turned ? new PixelPoint(n.Y, n.X) : n : new PixelPoint(pixels.Width, pixels.Height);
            found.Add(new Panel
            {
                Id = id,
                Model = edid is { Model.Length: > 0 } ? edid.Model : about.Name is { Length: > 0 } name ? name : device.TrimStart('\\', '.'),
                Maker = edid?.Maker ?? string.Empty,
                Pixels = pixels,
                Desk = Area.CreateArea(default, size.X, size.Y),
                Scale = scale,
                Main = (info.Flags & 1) != 0,
                Facts = new PanelInfo
                {
                    Hz = about.Hz > 0 ? about.Hz : hz,
                    MaxHz = maxHz,
                    Native = native,
                    Year = edid?.Year ?? 0,
                    Connection = about.Connection ?? string.Empty,
                    ReportedMm = guessed ? default : size,
                    SizeGuessed = guessed,
                    Device = device,
                },
            });
            return true;
        };
        Native.EnumDisplayMonitors(0, 0, each, 0);
        GC.KeepAlive(each);
        return found;
    }

    private static Dictionary<string, (string, string, double, string)> ReadConnections()
    {
        var known = new Dictionary<string, (string, string, double, string)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (PathTable.Record path in PathTable.ReadPaths(PathTable.InUse).Paths)
            {
                (_, string name, string devicePath) = path.ReadTarget();
                known.TryAdd(path.ReadSourceName(), (devicePath, name, path.Hz, path.Connection));
            }
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }

        return known;
    }

    private static Edid? ReadEdid(string devicePath)
    {
        string[] parts = devicePath.Split('#');
        if (parts.Length < 3)
        {
            return null;
        }

        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{parts[1]}\{parts[2]}\Device Parameters");
        return key?.GetValue("EDID") is byte[] data ? Edid.ParseEdid(data) : null;
    }

    private static (double Now, double Max) ReadRefreshRates(string device)
    {
        var mode = new DevMode { Size = (ushort)sizeof(DevMode) };
        if (!EnumDisplaySettingsW(device, -1, ref mode))
        {
            return default;
        }

        uint now = mode.Frequency;
        uint width = mode.Width;
        uint height = mode.Height;
        uint max = now;
        for (int i = 0; EnumDisplaySettingsW(device, i, ref mode); i++)
        {
            if (mode.Width == width && mode.Height == height)
            {
                max = Math.Max(max, mode.Frequency);
            }
        }

        return (now, max);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Native.RECT Area;
        public Native.RECT Work;
        public uint Flags;
        public fixed char DeviceName[32];
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        public fixed char DeviceName[32];
        public ushort SpecVersion;
        public ushort DriverVersion;
        public ushort Size;
        public ushort DriverExtra;
        public uint Fields;
        public int X;
        public int Y;
        public uint Orientation;
        public uint FixedOutput;
        public short Color;
        public short Duplex;
        public short YResolution;
        public short TrueType;
        public short Collate;
        public fixed char FormName[32];
        public ushort LogPixels;
        public uint BitsPerPixel;
        public uint Width;
        public uint Height;
        public uint Flags;
        public uint Frequency;
        public fixed uint Rest[8];
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string device, int mode, ref DevMode settings);
}
