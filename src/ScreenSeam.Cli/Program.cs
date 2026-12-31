using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ScreenSeam.Cli;
using ScreenSeam.Control;
using ScreenSeam.Settings;

Console.OutputEncoding = new UTF8Encoding(false);
bool json = args.Contains("--json");
string[] words = args.Where(a => a != "--json").ToArray();
string name = words.FirstOrDefault()?.ToLowerInvariant() ?? "help";
string[] values = words.Skip(1).ToArray();

Reply reply;
try
{
    reply = await Run();
}
catch (ControlException ex)
{
    reply = Reply.CreateError(ex.Code, ex.Message);
}
catch (Exception ex) when (SeamClient.IsConnectionProblem(ex))
{
    reply = Reply.CreateError(Reply.Failed, ex.Message);
}

if (json)
{
    JsonObject output = reply.Ok
        ? new() { ["ok"] = true, ["data"] = reply.Data?.DeepClone() }
        : new() { ["ok"] = false, ["error"] = reply.Error, ["code"] = reply.Code };
    Console.WriteLine(output.ToJsonString(new JsonSerializerOptions(ControlPipe.Json) { WriteIndented = true }));
}
else if (!reply.Ok)
{
    Console.Error.WriteLine(reply.Error);
}
else if (reply.Data is not null)
{
    Printer.PrintResult(name, reply.Data, Console.Out);
}

return reply.Ok ? 0 : reply.Code;

async Task<Reply> Run()
{
    switch (name)
    {
        case "help" or "--help" or "-h" or "/?":
            Help();
            return new Reply(true);
        case "commands":
            return new Reply(true, Everything());
        case "start":
            return await SeamClient.StartProgram();
        case "watch":
            await foreach (JsonNode state in SeamClient.WatchStatus(CancellationToken.None))
            {
                Console.WriteLine(state.ToJsonString(ControlPipe.Json));
            }

            throw new ControlException(Reply.NotRunning, "ScreenSeam stopped.");
        case "export":
            {
                string path = Path.GetFullPath(OnlyFile("export"));
                Reply exported = await SeamClient.SendCommand("export", []);
                if (exported.Ok)
                {
                    await File.WriteAllTextAsync(path, exported.Data!["settings"]!.GetValue<string>());
                    return new Reply(true, new JsonObject { ["file"] = path });
                }

                return exported;
            }

        case "import":
            return await SeamClient.SendCommand("import", [await File.ReadAllTextAsync(OnlyFile("import"))]);
        case "wallpaper" when values is [var picture] && picture != "off":
            {
                string path = Path.GetFullPath(picture);
                if (!File.Exists(path))
                {
                    throw new ControlException(Reply.BadUse, $"There is no file {path}.");
                }

                Reply chosen = await SeamClient.SendCommand("wallpaper", [path]);
                return chosen.Ok ? await ApplyWallpaper(chosen) : chosen;
            }

        case "wallpaper" when values is ["off"]:
            return await ApplyWallpaper(await SeamClient.SendCommand("wallpaper", ["off"]));
        default:
            return CommandList.All.Any(c => c.Name == name)
                ? await SeamClient.SendCommand(name, values)
                : throw new ControlException(Reply.BadUse, $"There is no command '{name}'. Run 'seam help' for the list.");
    }
}

static async Task<Reply> ApplyWallpaper(Reply done)
{
    using Process window = Process.Start(Path.Combine(AppContext.BaseDirectory, "ScreenSeamWindow.exe"), "--wallpaper --chosen");
    await window.WaitForExitAsync();
    return window.ExitCode == 0 ? done : throw new ControlException(Reply.Failed, "The wallpaper could not be set. It has to be a picture that Windows can open.");
}

string OnlyFile(string command) => values is [var file] ? file : throw new ControlException(Reply.BadUse, $"Usage: seam {command} <file>");

static void Help()
{
    Console.WriteLine("Controls ScreenSeam from a terminal, a script or an AI assistant.\n");
    int width = CommandList.All.Max(c => c.Usage.Length) + 2;
    foreach (Command command in CommandList.All)
    {
        Console.WriteLine($"  seam {command.Usage.PadRight(width)}{command.Meaning}");
    }

    Console.WriteLine("\nAdd --json to any command for output meant for programs.");
    Console.WriteLine("<display> is a part of its name, its number from 'seam displays', or 'main'.");
}

static JsonObject Everything() => new()
{
    ["commands"] = new JsonArray(CommandList.All.Select(c => (JsonNode)new JsonObject
    {
        ["name"] = c.Name,
        ["usage"] = "seam " + c.Usage,
        ["meaning"] = c.Meaning,
        ["changes"] = c.Changes,
    }).ToArray()),
    ["settings"] = new JsonArray(SettingList.All.Select(s => (JsonNode)new JsonObject
    {
        ["key"] = s.Key,
        ["kind"] = s.Kind,
        ["choices"] = s.Choices is null ? null : new JsonArray(s.Choices.Select(c => (JsonNode)c).ToArray()),
        ["min"] = s.Kind == "number" ? s.Min : null,
        ["max"] = s.Kind == "number" ? s.Max : null,
        ["onlyPerson"] = s.OnlyPerson,
        ["meaning"] = s.Meaning,
    }).ToArray()),
    ["exitCodes"] = new JsonObject
    {
        ["0"] = "done",
        ["1"] = "failed",
        ["2"] = "wrong use",
        ["3"] = "ScreenSeam is not running",
        ["4"] = "only the user can change this, in the window",
    },
};
