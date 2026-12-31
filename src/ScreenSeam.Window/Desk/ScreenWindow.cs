using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenSeam.Desk;

namespace ScreenSeam.Ui.Desk;

internal class ScreenWindow : Window
{
    private readonly PixelArea _place;

    protected ScreenWindow(PixelArea place, bool active)
    {
        _place = place;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = active;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SetResourceReference(BackgroundProperty, "Ground");
        SetResourceReference(FontFamilyProperty, "Face");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const uint keepOrderAndFocus = 0x0014;
        nint window = new WindowInteropHelper(this).Handle;

        SetWindowPos(window, 0, _place.Left, _place.Top, _place.Width, _place.Height, keepOrderAndFocus);
        SetWindowPos(window, 0, _place.Left, _place.Top, _place.Width, _place.Height, keepOrderAndFocus);
    }

    public static BitmapSource? CapturePicture(PixelArea place)
    {
        nint screen = GetDC(0);
        nint memory = CreateCompatibleDC(screen);
        nint bitmap = CreateCompatibleBitmap(screen, place.Width, place.Height);
        nint old = SelectObject(memory, bitmap);
        try
        {
            const uint copy = 0x00CC0020;
            if (!BitBlt(memory, 0, 0, place.Width, place.Height, screen, place.Left, place.Top, copy))
            {
                return null;
            }

            SelectObject(memory, old);
            BitmapSource picture = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            picture.Freeze();
            return picture;
        }
        finally
        {
            DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(0, screen);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint dc);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint dc);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleBitmap(nint dc, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint dc, nint item);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(nint to, int x, int y, int width, int height, nint from, int fromX, int fromY, uint how);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);
}
