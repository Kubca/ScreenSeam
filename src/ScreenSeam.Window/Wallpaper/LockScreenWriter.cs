using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenSeam.Control;
using ScreenSeam.Desk;
using ScreenSeam.LockScreen;
using ScreenSeam.Settings;

namespace ScreenSeam.Ui.Wallpaper;

internal static class LockScreenWriter
{
    private const byte WindowsShade = 51;

    private static readonly string File = LockPicture.GetFile(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    private static readonly string Folder = Path.GetDirectoryName(File)!;
    private static readonly string Before = Path.Combine(Folder, "before.txt");

    public static async Task<bool> SavePictures()
    {
        using var only = new Mutex(true, @"Local\ScreenSeamLockScreen", out bool first);
        if (!first)
        {
            return false;
        }

        try
        {
            bool all = await ReadSwitch("lockScreen.allDisplays");
            bool mainToo = all && await ReadSwitch("lockScreen.mainToo");
            if (!all && !Directory.Exists(Folder))
            {
                return true;
            }

            Directory.CreateDirectory(Folder);
            var desktop = new DesktopWallpaper();
            Dictionary<string, PixelArea> monitors = desktop.ReadMonitors();
            PixelArea main = monitors.Values.FirstOrDefault(m => m is { Left: 0, Top: 0 });
            if (all)
            {
                LockPicture[] pictures = monitors.Where(m => m.Value != main).Select(m => new LockPicture(m.Value, DrawPicture(desktop, m.Key, m.Value, monitors.Values, mainToo ? WindowsShade : (byte)0))).ToArray();
                string fresh = File + ".new";
                using (FileStream stream = System.IO.File.Create(fresh))
                {
                    LockPicture.WritePictures(stream, pictures);
                }

                System.IO.File.Move(fresh, File, overwrite: true);
            }
            else
            {
                System.IO.File.Delete(File);
            }

            await SetMainPicture(mainToo && main.Width > 0 ? desktop : null, monitors, main);
            return true;
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or InvalidOperationException or ControlException || SeamClient.IsConnectionProblem(ex))
        {
            return false;
        }
    }

    private static async Task SetMainPicture(DesktopWallpaper? desktop, Dictionary<string, PixelArea> monitors, PixelArea main)
    {
        string[] old = Directory.GetFiles(Folder, "main-*.png");
        if (desktop is null)
        {
            if (old.Length > 0)
            {
                string before = System.IO.File.Exists(Before) ? await System.IO.File.ReadAllTextAsync(Before) : string.Empty;
                if (IsOurs(MainLockPicture.ReadPath()) && System.IO.File.Exists(before))
                {
                    await MainLockPicture.SetPicture(before);
                }

                DeleteFiles([.. old, Before]);
            }

            return;
        }

        string now = MainLockPicture.ReadPath();
        if (!IsOurs(now))
        {
            await System.IO.File.WriteAllTextAsync(Before, now);
        }

        byte[] pixels = DrawPicture(desktop, monitors.First(m => m.Value == main).Key, main, monitors.Values, 0);
        string fresh = Path.Combine(Folder, $"main-{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels))[..16].ToLowerInvariant()}.png");
        if (now.Equals(fresh, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        PictureFile.SavePicture(fresh, pixels, main.Width, main.Height);
        await MainLockPicture.SetPicture(fresh);
        DeleteFiles(old.Where(o => !o.Equals(fresh, StringComparison.OrdinalIgnoreCase)));
    }

    private static byte[] DrawPicture(DesktopWallpaper desktop, string monitor, PixelArea place, IEnumerable<PixelArea> all, byte shade)
    {
        var canvas = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(canvas, BitmapScalingMode.HighQuality);
        using (DrawingContext draw = canvas.RenderOpen())
        {
            draw.DrawRectangle(new SolidColorBrush(desktop.Ground), null, new Rect(0, 0, place.Width, place.Height));
            if (desktop.GetPicture(monitor) is { Length: > 0 } path && PictureFile.LoadPicture(path) is { } picture)
            {
                draw.DrawImage(picture.Picture, GetFrame(desktop.Position, picture, place, all));
            }

            draw.DrawRectangle(new SolidColorBrush(Color.FromArgb(shade, 0, 0, 0)), null, new Rect(0, 0, place.Width, place.Height));
        }

        var target = new RenderTargetBitmap(place.Width, place.Height, 96, 96, PixelFormats.Pbgra32);
        target.Render(canvas);
        var pixels = new byte[place.Width * place.Height * LockPicture.BytesPerPixel];
        target.CopyPixels(pixels, place.Width * LockPicture.BytesPerPixel, 0);
        return pixels;
    }

    private static Rect GetFrame(int position, PictureFile picture, PixelArea place, IEnumerable<PixelArea> all)
    {
        Rect room = position == DesktopWallpaper.Span
            ? all.Select(a => new Rect(a.Left - place.Left, a.Top - place.Top, a.Width, a.Height)).Aggregate(Rect.Union)
            : new Rect(0, 0, place.Width, place.Height);
        if (position == DesktopWallpaper.Stretch)
        {
            return room;
        }

        double byWidth = room.Width / picture.Width;
        double byHeight = room.Height / picture.Height;
        double scale = position == DesktopWallpaper.Fit ? Math.Min(byWidth, byHeight) : Math.Max(byWidth, byHeight);
        double width = picture.Width * scale;
        double height = picture.Height * scale;
        return new Rect(room.X + ((room.Width - width) / 2), room.Y + ((room.Height - height) / 2), width, height);
    }

    private static async Task<bool> ReadSwitch(string key)
    {
        Reply reply = await SeamClient.SendCommand("get", [key]);
        return reply.Ok && reply.Data is JsonObject setting && (bool?)setting["value"] == true;
    }

    private static bool IsOurs(string path) => path.StartsWith(Folder + "\\", StringComparison.OrdinalIgnoreCase);

    private static void DeleteFiles(IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            System.IO.File.Delete(file);
        }
    }
}
