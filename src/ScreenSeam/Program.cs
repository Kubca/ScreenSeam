using System.Runtime;
using ScreenSeam;
using ScreenSeam.Control;
using ScreenSeam.Settings;

if (args is ["--grant", var action, ..])
{
    try
    {
        if (args is [_, LockScreenTask.Install or LockScreenTask.Remove, var user])
        {
            LockScreenTask.ApplyTask(action, user);
        }
        else if (action == "remove-all")
        {
            LockScreenTask.ApplyTask(LockScreenTask.Remove, string.Empty);
            Startup.ApplyTask("remove");
        }
        else
        {
            Startup.ApplyTask(action);
        }

        return 0;
    }
    catch (Exception)
    {
        return 1;
    }
}

bool quiet = args.Contains("--quiet");
string folder = SettingsFile.UserFolder;

Mutex? only = TakePlace();
if (only is null)
{
    if (!quiet)
    {
        try
        {
            await SeamClient.SendCommand("show", []);
        }
        catch (Exception ex) when (ex is ControlException || SeamClient.IsConnectionProblem(ex))
        {
            return Reply.Failed;
        }
    }

    return 0;
}

GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;

using var log = new LogFile(folder);
long started = Environment.TickCount64;
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    log.WriteWarning($"Crash: {e.ExceptionObject}");
    TrayHost.RemoveIcon();
    int revealed = ScreenSeam.Windows.WindowCloak.ShowForgottenWindows();

    bool again = Environment.TickCount64 - started > 60_000;
    log.WriteInfo($"Revealed {revealed} window(s){(again ? ", starting again" : string.Empty)}");
    if (again)
    {
        only.Dispose();
        Startup.RestartProgram(Startup.Elevated);
    }
};
log.WriteInfo($"Started, version {typeof(Engine).Assembly.GetName().Version!.ToString(3)}{(Startup.Elevated ? ", as administrator" : string.Empty)}");

bool startAgain = false;
bool againAsAdministrator = false;
using (var engine = new Engine(log, new SettingsFile(folder)))
{
    Startup.RepairStartup(engine.Settings.App.StartWithWindows, engine.Settings.App.AsAdministrator);
    if (engine.Settings.LockScreen.AllDisplays && !LockScreenTask.Installed)
    {
        engine.ChangeSettings(s => s.LockScreen.AllDisplays = false);
    }

    var host = new TrayHost(engine, folder);
    var commands = new Commands(engine, host.Quit, () =>
    {
        startAgain = true;
        againAsAdministrator = engine.Settings.App.AsAdministrator;
        host.Quit();
    });
    host.Commands = commands;
    using var pipe = new PipeServer(commands.RunCommand, engine.WatchStatus, log);
    if (!quiet)
    {
        try
        {
            Commands.OpenWindow(string.Empty);
        }
        catch (Exception ex)
        {
            log.WriteWarning($"Window: {ex.Message}");
        }
    }

    host.Run();
}

log.WriteInfo("Stopped");
only.Dispose();
if (startAgain)
{
    Startup.RestartProgram(againAsAdministrator);
}

return 0;

static Mutex? TakePlace()
{
    try
    {
        var mutex = new Mutex(true, @"Local\ScreenSeam", out bool first);
        if (first)
        {
            return mutex;
        }

        mutex.Dispose();
        return null;
    }
    catch (UnauthorizedAccessException)
    {
        return null;
    }
}
