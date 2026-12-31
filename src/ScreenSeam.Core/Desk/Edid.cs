using System.Buffers.Binary;
using System.Text;

namespace ScreenSeam.Desk;

public sealed record Edid(string Maker, ushort Product, string Serial, string Model, DeskPoint SizeMm, PixelPoint Native, int Year, double MaxHz)
{
    private static ReadOnlySpan<byte> Magic => [0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00];

    public string Id => $"{Maker}{Product:X4}-{(Serial.Length > 0 ? Serial : "0")}";

    public static Edid? ParseEdid(ReadOnlySpan<byte> data)
    {
        if (data.Length < 128 || !data[..8].SequenceEqual(Magic))
        {
            return null;
        }

        int packed = BinaryPrimitives.ReadUInt16BigEndian(data[8..]);
        string maker = string.Create(3, packed, static (text, code) =>
        {
            for (int i = 0; i < 3; i++)
            {
                text[i] = (char)('A' - 1 + ((code >> (10 - (5 * i))) & 31));
            }
        });
        ushort product = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]);
        uint number = BinaryPrimitives.ReadUInt32LittleEndian(data[12..]);
        string serial = number == 0 ? string.Empty : number.ToString();
        string model = string.Empty;
        var size = new DeskPoint(data[21] * 10, data[22] * 10);
        var native = default(PixelPoint);
        double maxHz = 0;

        for (int at = 54; at <= 108; at += 18)
        {
            ReadOnlySpan<byte> block = data.Slice(at, 18);
            if (block[0] != 0 || block[1] != 0)
            {
                if (native == default)
                {
                    native = new PixelPoint(block[2] | ((block[4] & 0xF0) << 4), block[5] | ((block[7] & 0xF0) << 4));
                    var exact = new DeskPoint(block[12] | ((block[14] & 0xF0) << 4), block[13] | ((block[14] & 0x0F) << 8));

                    if (exact.X >= 60 && exact.Y >= 40)
                    {
                        size = exact;
                    }
                }

                continue;
            }

            switch (block[3])
            {
                case 0xFC:
                    model = ReadText(block);
                    break;
                case 0xFF:
                    serial = ReadText(block) is { Length: > 0 } text ? text : serial;
                    break;
                case 0xFD:
                    maxHz = block[6] + ((block[4] & 0x02) != 0 ? 255 : 0);
                    break;
            }
        }

        return new Edid(maker, product, serial, model, size, native, data[17] == 0 ? 0 : 1990 + data[17], maxHz);
    }

    private static string ReadText(ReadOnlySpan<byte> block)
    {
        ReadOnlySpan<byte> raw = block.Slice(5, 13);
        int end = raw.IndexOf((byte)0x0A);
        var text = new StringBuilder();
        foreach (byte b in end < 0 ? raw : raw[..end])
        {
            if (b is >= 0x20 and < 0x7F)
            {
                text.Append((char)b);
            }
        }

        return text.ToString().Trim();
    }
}
