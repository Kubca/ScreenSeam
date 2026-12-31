using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using ScreenSeam.Control;

namespace ScreenSeam;

internal static class LockScreenTask
{
    public const string Install = "lock-install";
    public const string Remove = "lock-remove";

    private const string Name = "ScreenSeam lock screen";

    private static readonly string Program = Path.Combine(AppContext.BaseDirectory, "ScreenSeamLock.exe");

    public static bool Possible { get; } =
        File.Exists(Program) && Program.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\", StringComparison.OrdinalIgnoreCase);

    public static bool Installed
    {
        get
        {
            try
            {
                GetFolder().GetTask(Name);
                return true;
            }
            catch (Exception ex) when (ex is IOException or COMException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    public static void SetInstalled(bool wanted)
    {
        if (wanted == Installed)
        {
            return;
        }

        if (wanted && !Possible)
        {
            throw new ControlException(Reply.Failed, "Install ScreenSeam for everyone on the computer first. This part may only start from Program Files, where no other program can replace it.");
        }

        if (Startup.Elevated)
        {
            ApplyTask(wanted ? Install : Remove, WindowsIdentity.GetCurrent().User!.Value);
        }
        else if (Startup.RequestPermission($"{(wanted ? Install : Remove)} {WindowsIdentity.GetCurrent().User!.Value}") is not 0)
        {
            throw new ControlException(Reply.Failed, "Windows did not get the permission, nothing was changed.");
        }
    }

    public static void ApplyTask(string action, string user)
    {
        if (action == Remove)
        {
            if (Installed)
            {
                GetFolder().DeleteTask(Name, 0);
            }

            return;
        }

        string owner = SecurityElement.Escape(new SecurityIdentifier(user).Value);
        string xml = $"""
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Description>Shows the wallpaper on the other displays while the computer is locked.</Description></RegistrationInfo>
              <Triggers><SessionStateChangeTrigger><StateChange>SessionLock</StateChange><UserId>{owner}</UserId></SessionStateChangeTrigger></Triggers>
              <Principals><Principal id="system"><UserId>S-1-5-18</UserId></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="system"><Exec><Command>{SecurityElement.Escape(Program)}</Command><Arguments>{owner}</Arguments></Exec></Actions>
            </Task>
            """;
        const int createOrUpdate = 6, serviceAccount = 5;
        GetFolder().RegisterTask(Name, xml, createOrUpdate, null, null, serviceAccount, null);
    }

    private static dynamic GetFolder()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        return service.GetFolder("\\");
    }
}
