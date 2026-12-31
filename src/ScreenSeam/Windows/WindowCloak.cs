using System.Runtime.InteropServices;

namespace ScreenSeam.Windows;

internal static unsafe class WindowCloak
{
    private const string Mark = "ScreenSeam.Hidden";

    private const int ViewForWindow = 6;
    private const int SetCloak = 12;

    private static readonly Guid Shell = new("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    private static readonly Guid Provider = new("6D5140C1-7436-11CE-8034-00AA006009FA");
    private static readonly Guid Views = new("1841C6D7-4F9D-42C0-AF41-8747538F10E5");

    public static bool HideWindow(nint window)
    {
        SetPropW(window, Mark, 1);
        if (ApplyCloak(window, 2))
        {
            return true;
        }

        RemovePropW(window, Mark);
        return false;
    }

    public static void ShowWindow(nint window)
    {
        for (int attempt = 0; attempt < 3 && Native.IsWindow(window); attempt++)
        {
            if (ApplyCloak(window, 0))
            {
                RemovePropW(window, Mark);
                return;
            }

            Thread.Sleep(20);
        }
    }

    public static int ShowForgottenWindows()
    {
        var forgotten = new List<nint>();
        Native.EnumWindowsCallback each = (window, _) =>
        {
            if (GetPropW(window, Mark) != 0)
            {
                forgotten.Add(window);
            }

            return true;
        };
        Native.EnumWindows(each, 0);
        GC.KeepAlive(each);
        forgotten.ForEach(ShowWindow);
        return forgotten.Count;
    }

    private static bool ApplyCloak(nint window, int how)
    {
        nint provider = 0, views = 0, view = 0;
        try
        {
            const uint localServer = 4;
            Guid list = Views;
            return CoCreateInstance(Shell, 0, localServer, Provider, out provider) >= 0 &&
                ((delegate* unmanaged<nint, Guid*, Guid*, nint*, int>)GetMethod(provider, 3))(provider, &list, &list, &views) >= 0 && views != 0 &&
                ((delegate* unmanaged<nint, nint, nint*, int>)GetMethod(views, ViewForWindow))(views, window, &view) >= 0 && view != 0 &&
                ((delegate* unmanaged<nint, uint, int, int>)GetMethod(view, SetCloak))(view, 1, how) >= 0;
        }
        finally
        {
            foreach (nint used in new[] { view, views, provider })
            {
                if (used != 0)
                {
                    Marshal.Release(used);
                }
            }
        }
    }

    private static void* GetMethod(nint instance, int index) => (*(void***)instance)[index];

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid type, nint outer, uint context, in Guid wanted, out nint instance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetPropW(nint window, string name, nint value);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetPropW(nint window, string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint RemovePropW(nint window, string name);
}
