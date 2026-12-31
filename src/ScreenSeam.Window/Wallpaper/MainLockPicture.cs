using System.Runtime.InteropServices;

namespace ScreenSeam.Ui.Wallpaper;

internal static class MainLockPicture
{
    private static readonly Guid LockScreenId = new("3EE9D3AD-B607-40AE-B426-7631D9821269");
    private static readonly Guid StorageFileId = new("5984C710-DAF2-43C8-8BB4-A4D3EACFD03F");
    private static readonly Guid AsyncInfoId = new("00000036-0000-0000-C000-000000000046");

    public static unsafe string ReadPath()
    {
        const int absoluteUri = 6, originalImageFile = 6;
        nint screen = 0, address = 0, text = 0;
        try
        {
            screen = GetFactory("Windows.System.UserProfile.LockScreen", LockScreenId);
            if (((delegate* unmanaged<nint, out nint, int>)GetMethod(screen, originalImageFile))(screen, out address) < 0 || address == 0 ||
                ((delegate* unmanaged<nint, out nint, int>)GetMethod(address, absoluteUri))(address, out text) < 0)
            {
                return string.Empty;
            }

            string uri = Marshal.PtrToStringUni((nint)WindowsGetStringRawBuffer(text, out uint length), (int)length);
            return Uri.TryCreate(uri, UriKind.Absolute, out Uri? found) && found.IsFile ? found.LocalPath : string.Empty;
        }
        finally
        {
            WindowsDeleteString(text);
            Release(address);
            Release(screen);
        }
    }

    public static async Task SetPicture(string path)
    {
        nint files = 0, screen = 0, opening = 0, file = 0, setting = 0;
        try
        {
            files = GetFactory("Windows.Storage.StorageFile", StorageFileId);
            opening = StartOpening(files, path);
            await WaitForEnd(opening);
            file = GetResult(opening);
            screen = GetFactory("Windows.System.UserProfile.LockScreen", LockScreenId);
            setting = StartSetting(screen, file);
            await WaitForEnd(setting);
        }
        finally
        {
            foreach (nint used in new[] { setting, file, opening, screen, files })
            {
                Release(used);
            }
        }
    }

    private static unsafe nint StartOpening(nint files, string path)
    {
        const int getFileFromPath = 6;
        Marshal.ThrowExceptionForHR(WindowsCreateString(path, (uint)path.Length, out nint text));
        try
        {
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint, out nint, int>)GetMethod(files, getFileFromPath))(files, text, out nint opening));
            return opening;
        }
        finally
        {
            WindowsDeleteString(text);
        }
    }

    private static unsafe nint GetResult(nint operation)
    {
        const int getResults = 8;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, out nint, int>)GetMethod(operation, getResults))(operation, out nint result));
        return result;
    }

    private static unsafe nint StartSetting(nint screen, nint file)
    {
        const int setImageFile = 8;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint, out nint, int>)GetMethod(screen, setImageFile))(screen, file, out nint setting));
        return setting;
    }

    private static async Task WaitForEnd(nint operation)
    {
        const int completed = 1, looks = 200, pauseMs = 50;
        for (int i = 0; i < looks; i++)
        {
            if (ReadStatus(operation) is var status && status != 0)
            {
                if (status != completed)
                {
                    throw new COMException("Windows did not take the picture.");
                }

                return;
            }

            await Task.Delay(pauseMs);
        }

        throw new COMException("Windows did not answer.");
    }

    private static unsafe int ReadStatus(nint operation)
    {
        const int getStatus = 7;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(operation, in AsyncInfoId, out nint info));
        try
        {
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, out int, int>)GetMethod(info, getStatus))(info, out int status));
            return status;
        }
        finally
        {
            Release(info);
        }
    }

    private static nint GetFactory(string name, Guid kind)
    {
        Marshal.ThrowExceptionForHR(WindowsCreateString(name, (uint)name.Length, out nint text));
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(text, kind, out nint factory));
            return factory;
        }
        finally
        {
            WindowsDeleteString(text);
        }
    }

    private static unsafe void* GetMethod(nint instance, int slot) => (*(void***)instance)[slot];

    private static void Release(nint instance)
    {
        if (instance != 0)
        {
            Marshal.Release(instance);
        }
    }

    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string text, uint length, out nint result);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(nint text);

    [DllImport("combase.dll")]
    private static extern unsafe char* WindowsGetStringRawBuffer(nint text, out uint length);

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(nint name, in Guid kind, out nint factory);
}
