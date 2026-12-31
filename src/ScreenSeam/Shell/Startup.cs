using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using Microsoft.Win32;
using ScreenSeam.Control;

namespace ScreenSeam;

internal static unsafe class Startup
{
    private const string Name = "ScreenSeam";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool Elevated { get; } = IsElevated();

    private static string Program => Environment.ProcessPath!;

    public static bool ApplyStartup(bool atSignIn, bool asAdministrator)
    {
        bool hadTask = ReadTaskCommand() is not null;
        if (asAdministrator || hadTask)
        {
            string action = !asAdministrator ? "remove" : atSignIn ? "sign-in" : "manual";
            if (Elevated)
            {
                ApplyTask(action);
            }
            else if (RequestPermission(action) is not 0)
            {
                throw new ControlException(Reply.Failed, "Windows did not get the permission, nothing was changed.");
            }
        }

        SetRunKey(atSignIn && !asAdministrator);
        return asAdministrator != Elevated;
    }

    public static void RepairStartup(bool atSignIn, bool asAdministrator)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
        bool registered = key?.GetValue(Name) is not null;
        if (atSignIn && !asAdministrator ? !Equals(key?.GetValue(Name), GetStartCommand()) : registered)
        {
            SetRunKey(atSignIn && !asAdministrator);
        }
    }

    public static void ApplyTask(string action)
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        dynamic folder = service.GetFolder("\\");
        if (action == "remove")
        {
            if (ReadTaskCommand() is not null)
            {
                folder.DeleteTask(Name, 0);
            }

            return;
        }

        string user = WindowsIdentity.GetCurrent().Name;
        string trigger = action == "sign-in" ? $"<LogonTrigger><UserId>{SecurityElement.Escape(user)}</UserId></LogonTrigger>" : string.Empty;
        string xml = $"""
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Description>Starts ScreenSeam with the rights its user gave it.</Description></RegistrationInfo>
              <Triggers>{trigger}</Triggers>
              <Principals><Principal id="user"><UserId>{SecurityElement.Escape(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="user"><Exec><Command>{SecurityElement.Escape(Program)}</Command><Arguments>--quiet</Arguments></Exec></Actions>
            </Task>
            """;
        const int createOrUpdate = 6, interactiveToken = 3;
        folder.RegisterTask(Name, xml, createOrUpdate, null, null, interactiveToken, null);
    }

    public static void RestartProgram(bool asAdministrator)
    {
        if (asAdministrator && Elevated)
        {
            Process.Start(new ProcessStartInfo(Program, "--quiet") { UseShellExecute = false })?.Dispose();
        }
        else if (asAdministrator)
        {
            using Process? run = Process.Start(new ProcessStartInfo("schtasks.exe", $"/Run /TN {Name}") { UseShellExecute = false, CreateNoWindow = true });
            run?.WaitForExit(5000);
        }
        else
        {
            StartAsUser(Program, "--quiet");
        }
    }

    public static void StartAsUser(string program, string arguments)
    {
        if (!Elevated)
        {
            Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false })?.Dispose();
            return;
        }

        nint process = 0, token = 0, copy = 0;
        try
        {
            Native.GetWindowThreadProcessId(Native.GetShellWindow(), out uint desktop);
            process = Native.OpenProcess(0x1000, false, desktop);
            const uint duplicateAndQuery = 2 | 8, everythingNeeded = 0x18B;
            if (process == 0 || !OpenProcessToken(process, duplicateAndQuery, out token) || !DuplicateTokenEx(token, everythingNeeded, 0, 2, 1, out copy))
            {
                throw new Win32Exception();
            }

            var start = new StartInfo { Size = sizeof(StartInfo) };
            char[] line = $"\"{program}\" {arguments}\0".ToCharArray();
            if (!CreateProcessWithTokenW(copy, 0, program, line, 0, 0, null, start, out ProcessInfo started))
            {
                throw new Win32Exception();
            }

            Native.CloseHandle(started.Process);
            Native.CloseHandle(started.Thread);
        }
        finally
        {
            foreach (nint handle in new[] { copy, token, process })
            {
                if (handle != 0)
                {
                    Native.CloseHandle(handle);
                }
            }
        }
    }

    public static void SetHookTimeout(bool more)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop");
        const string value = "LowLevelHooksTimeout";
        if (more)
        {
            if (key.GetValue(value) is not int set || set < 1000)
            {
                key.SetValue(value, 1000, RegistryValueKind.DWord);
            }
        }
        else if (key.GetValue(value) is 1000)
        {
            key.DeleteValue(value);
        }
    }

    private static string GetStartCommand() => $"\"{Program}\" --quiet";

    private static void SetRunKey(bool on)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on)
        {
            key.SetValue(Name, GetStartCommand());
        }
        else
        {
            key.DeleteValue(Name, throwOnMissingValue: false);
        }
    }

    private static string? ReadTaskCommand()
    {
        try
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
            service.Connect();
            return (string)service.GetFolder("\\").GetTask(Name).Definition.Actions[1].Path;
        }
        catch (Exception ex) when (ex is IOException or COMException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static int? RequestPermission(string action)
    {
        try
        {
            using Process? helper = Process.Start(new ProcessStartInfo(Program, $"--grant {action}") { UseShellExecute = true, Verb = "runas" });
            helper!.WaitForExit();
            return helper.ExitCode;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    private static bool IsElevated()
    {
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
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

    [DllImport("advapi32.dll", SetLastError = true)]
    public static extern bool OpenProcessToken(nint process, uint access, out nint token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(nint token, uint access, nint attributes, int level, int kind, out nint copy);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessWithTokenW(
        nint token, uint logon, string program, [In, Out] char[] line, uint flags, nint environment, string? folder, in StartInfo start, out ProcessInfo started);
}
