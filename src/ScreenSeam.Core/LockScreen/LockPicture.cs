using ScreenSeam.Desk;

namespace ScreenSeam.LockScreen;

public sealed record LockPicture(PixelArea Place, byte[] Pixels)
{
    public const string FileName = "screens.bin";
    public const int BytesPerPixel = 4;

    private const int Mark = 0x314B4C53;
    private const int MostScreens = 16;
    private const int LargestSide = 16384;

    public static string GetFile(string localAppData) => Path.Combine(localAppData, "ScreenSeam", "lock", FileName);

    public static void WritePictures(Stream to, IReadOnlyCollection<LockPicture> pictures)
    {
        using var writer = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Mark);
        writer.Write(pictures.Count);
        foreach (LockPicture picture in pictures)
        {
            writer.Write(picture.Place.Left);
            writer.Write(picture.Place.Top);
            writer.Write(picture.Place.Width);
            writer.Write(picture.Place.Height);
            writer.Write(picture.Pixels);
        }
    }

    public static LockPicture[] ReadPictures(Stream from)
    {
        using var reader = new BinaryReader(from, System.Text.Encoding.UTF8, leaveOpen: true);
        var found = new List<LockPicture>();
        try
        {
            if (reader.ReadInt32() != Mark || reader.ReadInt32() is not (> 0 and <= MostScreens and var count))
            {
                return [];
            }

            for (int i = 0; i < count; i++)
            {
                var place = new PixelArea(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                if (place.Width is < 1 or > LargestSide || place.Height is < 1 or > LargestSide)
                {
                    break;
                }

                byte[] pixels = reader.ReadBytes(checked(place.Width * place.Height * BytesPerPixel));
                if (pixels.Length != place.Width * place.Height * BytesPerPixel)
                {
                    break;
                }

                found.Add(new LockPicture(place, pixels));
            }
        }
        catch (EndOfStreamException)
        {
        }

        return [.. found];
    }

    public static LockPicture? FindPicture(IReadOnlyCollection<LockPicture> pictures, PixelArea place) =>
        pictures.FirstOrDefault(p => p.Place == place) ??
        pictures.FirstOrDefault(p => p.Place.Width == place.Width && p.Place.Height == place.Height) ??
        pictures.FirstOrDefault(p => p.Place.Left == place.Left && p.Place.Top == place.Top);
}
