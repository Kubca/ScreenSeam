using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace ScreenSeam.LockScreen;

internal static unsafe class SessionStarter
{
    public static int StartInLockedSession(string user)
    {
        uint session = WTSGetActiveConsoleSessionId();
        if (!WTSQueryUserToken(session, out SafeAccessTokenHandle owner))
        {
            return 1;
        }

        using (owner)
        using (var identity = new WindowsIdentity(owner.DangerousGetHandle()))
        {
            if (identity.User?.Value != user || !SessionState.IsLocked(session))
            {
                return 0;
            }

            using FileStream? pictures = WindowsIdentity.RunImpersonated(owner, () => OpenPictures(owner));
            if (pictures is null)
            {
                return 0;
            }

            StartOnLockScreen(session, pictures.SafeFileHandle);
            return 0;
        }
    }

    private static FileStream? OpenPictures(SafeAccessTokenHandle owner)
    {
        if (SHGetKnownFolderPath(new Guid("F1B32785-6FBA-4FCF-9D55-7B8E7F157091"), 0, owner, out nint folder) != 0)
        {
            return null;
        }

        string file = LockPicture.GetFile(Marshal.PtrToStringUni(folder)!);
        Marshal.FreeCoTaskMem(folder);
        return File.Exists(file) ? new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete) : null;
    }

    private static void StartOnLockScreen(uint session, SafeFileHandle pictures)
    {
        const uint everything = 0xF01FF, withoutPrivileges = 1, inherit = 1;
        const int sessionId = 12, useHandles = 0x100;
        nint mine = 0, limited = 0;
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), everything, out mine) ||
                !CreateRestrictedToken(mine, withoutPrivileges, 0, 0, 0, 0, 0, 0, out limited) ||
                !SetTokenInformation(limited, sessionId, session, sizeof(uint)) ||
                !SetHandleInformation(pictures, inherit, inherit))
            {
                throw new Win32Exception();
            }

            fixed (char* desktop = @"winsta0\winlogon")
            {
                var start = new StartInfo { Size = sizeof(StartInfo), Desktop = (nint)desktop, Flags = useHandles, Input = pictures.DangerousGetHandle() };
                char[] line = $"\"{Environment.ProcessPath}\" --draw\0".ToCharArray();
                if (!CreateProcessAsUserW(limited, Environment.ProcessPath!, line, 0, 0, true, 0, 0, null, start, out ProcessInfo started))
                {
                    throw new Win32Exception();
                }

                CloseHandle(started.Process);
                CloseHandle(started.Thread);
            }
        }
        finally
        {
            CloseHandle(limited);
            CloseHandle(mine);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartInfo
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public int X, Y, Width, Height, Columns, Rows, Fill, Flags;
        public short Show, Reserved2;
        public nint Reserved3, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public nint Process;
        public nint Thread;
        public uint ProcessId;
        public uint ThreadId;
    }

    [DllImport("kernel32.dll")]
    private static extern uint WTSGetActiveConsoleSessionId();

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQueryUserToken(uint session, out SafeAccessTokenHandle token);

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(in Guid folder, uint flags, SafeAccessTokenHandle token, out nint path);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetHandleInformation(SafeFileHandle handle, uint mask, uint flags);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(nint process, uint access, out nint token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CreateRestrictedToken(
        nint token, uint flags, uint disabledCount, nint disabled, uint deletedCount, nint deleted, uint restrictedCount, nint restricted, out nint limited);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetTokenInformation(nint token, int kind, in uint value, int size);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessAsUserW(
        nint token, string program, [In, Out] char[] line, nint processRights, nint threadRights, bool inherit, uint flags, nint environment, string? folder,
        in StartInfo start, out ProcessInfo started);
}
