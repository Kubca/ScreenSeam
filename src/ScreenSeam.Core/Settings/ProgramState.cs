namespace ScreenSeam.Settings;

public sealed record ScreenState(string Program = "", bool FullScreenGame = false, bool Borderless = false, string AntiCheat = "", bool Locked = false, bool CursorHeld = false);

public readonly record struct ProgramState(bool Mouse, bool Windows, string Reason)
{
    public bool InGame => Reason is "full-screen" or "held" || Reason.StartsWith("anti-cheat", StringComparison.Ordinal);

    public static ProgramState GetProgramState(SeamSettings settings, ScreenState scene)
    {
        if (!settings.Enabled)
        {
            return new(false, false, "off");
        }

        if (scene.Locked)
        {
            return new(false, false, "locked");
        }

        if (settings.Games.PauseForAntiCheat && scene.AntiCheat.Length > 0)
        {
            return new(false, false, "anti-cheat:" + scene.AntiCheat);
        }

        if (settings.Rules.Find(r => r.Enabled && r.IsSameProgram(scene.Program)) is { } rule)
        {
            return rule.Action switch
            {
                RuleAction.Ignore => new(false, false, "rule:" + scene.Program),
                RuleAction.NoWindows => new(true, false, "rule:" + scene.Program),
                _ => new(true, true, "working"),
            };
        }

        if (scene.FullScreenGame && settings.Games.PauseForFullScreen)
        {
            return new(false, false, "full-screen");
        }

        if (scene.Borderless && scene.CursorHeld)
        {
            return new(false, false, "held");
        }

        return scene.Borderless
            ? new(settings.Games.WorkInBorderless, false, settings.Games.WorkInBorderless ? "working" : "borderless")
            : new(true, true, "working");
    }
}
