using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace ScreenSeam.Displays;

internal sealed class PathTable
{
    public const uint Every = 1;
    public const uint InUse = 2;

    public const uint Apply = 0x80;
    public const uint UseSupplied = 0x20;
    public const uint AllowChanges = 0x400;
    public const uint UseStored = 0x0F;

    public const int SourceId = 8;
    public const int SourceMode = 12;
    public const int TargetAdapter = 20;
    public const int TargetId = 28;
    public const int TargetMode = 32;
    public const int Technology = 36;
    public const int Rotation = 40;
    public const int Scaling = 44;
    public const int RefreshNumerator = 48;
    public const int RefreshDenominator = 52;
    public const int ScanOrder = 56;
    public const int TargetAvailable = 60;
    public const int PathFlags = 68;

    public const int ModeType = 0;
    public const int ModeId = 4;
    public const int ModeAdapter = 8;
    public const int ModeWidth = 16;
    public const int ModeHeight = 20;
    public const int ModePixelFormat = 24;
    public const int ModeLeft = 28;

    private const int PathSize = 72;
    private const int ModeSize = 64;

    private PathTable(byte[] paths, byte[] modes)
    {
        Paths = paths.Chunk(PathSize).Select(p => new Record(p)).ToList();
        Modes = modes.Chunk(ModeSize).Select(m => new Record(m)).ToList();
    }

    public List<Record> Paths { get; }

    public List<Record> Modes { get; }

    public static PathTable ReadPaths(uint which)
    {
        for (int attempt = 0; ; attempt++)
        {
            int error = GetDisplayConfigBufferSizes(which, out int pathCount, out int modeCount);
            if (error == 0)
            {
                var paths = new byte[pathCount * PathSize];
                var modes = new byte[modeCount * ModeSize];
                error = QueryDisplayConfig(which, ref pathCount, paths, ref modeCount, modes, 0);
                if (error == 0)
                {
                    return new PathTable(paths[..(pathCount * PathSize)], modes[..(modeCount * ModeSize)]);
                }
            }

            const int tooSmall = 122;
            if (error != tooSmall || attempt == 3)
            {
                throw new Win32Exception(error);
            }
        }
    }

    public int ApplyPaths(uint flags)
    {
        byte[] paths = Paths.SelectMany(p => p.Bytes).ToArray();
        byte[] modes = Modes.SelectMany(m => m.Bytes).ToArray();
        return SetDisplayConfig(Paths.Count, paths, Modes.Count, modes, flags);
    }

    public static int RestoreStoredPaths() => SetDisplayConfig(0, null, 0, null, Apply | UseStored);

    public sealed class Record(byte[] bytes)
    {
        public byte[] Bytes { get; } = bytes;

        public uint this[int offset]
        {
            get => BinaryPrimitives.ReadUInt32LittleEndian(Bytes.AsSpan(offset));
            set => BinaryPrimitives.WriteUInt32LittleEndian(Bytes.AsSpan(offset), value);
        }

        public Record CreateCopy() => new((byte[])Bytes.Clone());

        public uint Source => this[SourceId];

        public long Target => ((long)this[TargetAdapter] << 32) | this[TargetId];

        public bool Available => this[TargetAvailable] != 0;

        public bool Active => (this[PathFlags] & 1) != 0;

        public double Hz => this[RefreshDenominator] == 0 ? 0 : (double)this[RefreshNumerator] / this[RefreshDenominator];

        public string Connection => this[Technology] switch
        {
            0 => "VGA",
            4 => "DVI",
            5 => "HDMI",
            6 or 11 or 0x80000000 => "Internal",
            10 => "DisplayPort",
            15 => "Miracast",
            _ => string.Empty,
        };

        public (uint Identity, string Name, string DevicePath) ReadTarget()
        {
            var request = new byte[420];
            WriteHeader(request, 2);
            Bytes.AsSpan(TargetAdapter, 12).CopyTo(request.AsSpan(8));
            return DisplayConfigGetDeviceInfo(request) != 0
                ? (0, string.Empty, string.Empty)
                : (BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(28)), ReadText(request, 36, 128), ReadText(request, 164, 256));
        }

        public string ReadSourceName()
        {
            var request = new byte[84];
            WriteHeader(request, 1);
            Bytes.AsSpan(0, 12).CopyTo(request.AsSpan(8));
            return DisplayConfigGetDeviceInfo(request) != 0 ? string.Empty : ReadText(request, 20, 64);
        }

        private static void WriteHeader(byte[] request, uint kind)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(request, kind);
            BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(4), (uint)request.Length);
        }

        private static string ReadText(byte[] data, int offset, int length)
        {
            string text = Encoding.Unicode.GetString(data, offset, length);
            int end = text.IndexOf('\0');
            return end < 0 ? text : text[..end];
        }
    }

    public static Record CreateSourceMode(Record path, uint width, uint height, uint left)
    {
        var mode = new Record(new byte[ModeSize]);
        const uint source = 1, pixels32 = 4;
        mode[ModeType] = source;
        mode[ModeId] = path.Source;
        path.Bytes.AsSpan(0, 8).CopyTo(mode.Bytes.AsSpan(ModeAdapter));
        mode[ModeWidth] = width;
        mode[ModeHeight] = height;
        mode[ModePixelFormat] = pixels32;
        mode[ModeLeft] = left;
        return mode;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out int paths, out int modes);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref int pathCount, [Out] byte[] paths, ref int modeCount, [Out] byte[] modes, nint topology);

    [DllImport("user32.dll")]
    private static extern int SetDisplayConfig(int pathCount, byte[]? paths, int modeCount, byte[]? modes, uint flags);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo([In, Out] byte[] request);
}
