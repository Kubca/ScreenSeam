using System.Runtime.InteropServices;

namespace ScreenSeam.LockScreen;

internal static class SessionState
{
    public const uint Mine = uint.MaxValue;

    public static bool IsLocked(uint session)
    {
        const int extendedInfo = 25, flagsAt = 16, locked = 0;
        if (!WTSQuerySessionInformationW(0, session, extendedInfo, out nint info, out uint size))
        {
            return false;
        }

        try
        {
            return size > flagsAt + 4 && Marshal.ReadInt32(info, flagsAt) == locked;
        }
        finally
        {
            WTSFreeMemory(info);
        }
    }

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQuerySessionInformationW(nint server, uint session, int kind, out nint info, out uint size);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(nint memory);
}
