using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenSeam.Desk;
using ScreenSeam.Wallpaper;

namespace ScreenSeam.Ui.Wallpaper;

internal sealed record PictureFile(string Path, int Width, int Height, BitmapSource Picture)
{
    public const string Kinds = "*.png;*.jpg;*.jpeg;*.jfif;*.bmp;*.tif;*.tiff;*.gif;*.webp;*.heic;*.avif;*.jxr";

    public static PictureFile? LoadPicture(string path, int largest = int.MaxValue)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            BitmapFrame frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Transform turn = GetTurn(frame);
            BitmapSource whole = turn.Value.IsIdentity ? frame : new TransformedBitmap(frame, turn);
            int width = whole.PixelWidth;
            int height = whole.PixelHeight;
            double scale = Math.Min(1, (double)largest / Math.Max(width, height));
            BitmapSource picture = scale < 1 ? new TransformedBitmap(whole, new ScaleTransform(scale, scale)) : whole;
            var ready = new CachedBitmap(new FormatConvertedBitmap(picture, PixelFormats.Pbgra32, null, 0), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            ready.Freeze();
            return new PictureFile(path, width, height, ready);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException or OverflowException or InvalidOperationException or COMException or OutOfMemoryException)
        {
            return null;
        }
    }

    public byte[] CopyPixels()
    {
        int stride = Picture.PixelWidth * PictureCutter.BytesPerPixel;
        var pixels = new byte[stride * Picture.PixelHeight];
        Picture.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    public static void SavePicture(string path, byte[] pixels, int width, int height)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * PictureCutter.BytesPerPixel)));
        string fresh = path + ".new";
        using (FileStream stream = File.Create(fresh))
        {
            encoder.Save(stream);
        }

        File.Move(fresh, path, overwrite: true);
    }

    private static Transform GetTurn(BitmapFrame frame)
    {
        ushort way = 1;
        try
        {
            way = (frame.Metadata as BitmapMetadata)?.GetQuery("System.Photo.Orientation") as ushort? ?? 1;
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException or ArgumentException or COMException)
        {
        }

        return way switch
        {
            3 => new RotateTransform(180),
            6 => new RotateTransform(90),
            8 => new RotateTransform(270),
            _ => Transform.Identity,
        };
    }
}
