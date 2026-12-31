using ScreenSeam.Desk;
using ScreenSeam.Motion;

namespace ScreenSeam.Settings;

public enum WindowSize { Windows, Real }

public enum RuleAction { Correct, Ignore, NoWindows }

public enum ThemeMode { Auto, Light, Dark }

public sealed class SeamSettings
{
    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;

    public CursorSettings Cursor { get; set; } = new();

    public EdgeSettings Edge { get; set; } = new();

    public WindowSettings Windows { get; set; } = new();

    public GameSettings Games { get; set; } = new();

    public DisplaySettings Displays { get; set; } = new();

    public WallpaperSettings Wallpaper { get; set; } = new();

    public LockScreenSettings LockScreen { get; set; } = new();

    public SoundSettings Sound { get; set; } = new();

    public KeySettings Keys { get; set; } = new();

    public AppSettings App { get; set; } = new();

    public List<ProgramRule> Rules { get; set; } = [];

    public Dictionary<string, Dictionary<string, DisplayPlace>> Desks { get; set; } = [];

    public CursorOptions ToCursorOptions(DeskMap desk)
    {
        double[]? own = null;
        foreach (OwnEdge edge in Edge.Own)
        {
            int panel = Array.FindIndex(desk.Panels, p => p.Id == edge.Display);
            if (panel >= 0)
            {
                own ??= Enumerable.Repeat(double.NaN, desk.Panels.Length * 4).ToArray();
                own[(panel * 4) + (int)edge.Side] = edge.Resistance;
            }
        }

        return new CursorOptions
        {
            Align = Cursor.Align,
            Corners = Cursor.Corners,
            EvenSpeed = Cursor.EvenSpeed,
            Wrap = Cursor.Wrap,
            ResistanceMm = Edge.Resistance,
            FastPassesEasier = Edge.FastPassesEasier,
            FastMmPerSecond = Edge.FastFrom,
            OwnResistance = own,
        };
    }
}

public sealed class CursorSettings
{
    public bool Align { get; set; } = true;

    public bool Corners { get; set; } = true;

    public bool EvenSpeed { get; set; }

    public WrapMode Wrap { get; set; }
}

public sealed class EdgeSettings
{
    public double Resistance { get; set; }

    public bool FastPassesEasier { get; set; }

    public double FastFrom { get; set; } = 500;

    public List<OwnEdge> Own { get; set; } = [];
}

public sealed record OwnEdge(string Display, Side Side, double Resistance);

public sealed class WindowSettings
{
    public bool Seamless { get; set; } = true;

    public bool Settle { get; set; } = true;

    public WindowSize Size { get; set; }

    public bool SkipOld { get; set; } = true;

    public bool Restore { get; set; } = true;
}

public sealed class DisplaySettings
{
    public bool Wake { get; set; } = true;

    public bool RestartDriver { get; set; } = true;

    public bool LinkBrightness { get; set; }
}

public sealed class GameSettings
{
    public static readonly string[] KnownAntiCheats =
        [
            "EasyAntiCheat*", "start_protected_game", "BEService*", "*_BE", "EAAntiCheat*",
        "vgc", "FACEIT", "faceitservice", "GameMon", "GameMon64",
    ];

    public bool PauseForAntiCheat { get; set; } = true;

    public bool PauseForFullScreen { get; set; } = true;

    public bool WorkInBorderless { get; set; } = true;

    public List<string> AlsoAntiCheat { get; set; } = [];

    public bool IsAntiCheat(string program) =>
        KnownAntiCheats.Any(known => ProgramRule.IsSameName(known, program)) || AlsoAntiCheat.Any(also => ProgramRule.IsSameName(also, program));
}

public sealed class KeySettings
{
    public string Toggle { get; set; } = string.Empty;

    public string FindCursor { get; set; } = string.Empty;

    public string NextDisplay { get; set; } = string.Empty;

    public string Wake { get; set; } = string.Empty;
}

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }

    public bool AsAdministrator { get; set; }

    public bool TrayIcon { get; set; } = true;

    public string Language { get; set; } = "auto";

    public ThemeMode Look { get; set; }

    public bool Patience { get; set; }

    public bool DetailedLog { get; set; }
}

public sealed class WallpaperSettings
{
    public string Picture { get; set; } = string.Empty;
}

public sealed class LockScreenSettings
{
    public bool AllDisplays { get; set; }

    public bool MainToo { get; set; }
}

public sealed class SoundSettings
{
    public bool Keep { get; set; }
}

public sealed class ProgramRule
{
    public string Program { get; set; } = string.Empty;

    public RuleAction Action { get; set; } = RuleAction.Ignore;

    public bool Enabled { get; set; } = true;

    public bool IsSameProgram(string program) => IsSameName(Program, program);

    public static bool IsSameName(string pattern, string program)
    {
        string name = pattern.Trim('*');
        if (name.Length == 0)
        {
            return pattern.Length > 0;
        }

        return (pattern[0] == '*', pattern[^1] == '*') switch
        {
            (true, true) => program.Contains(name, StringComparison.OrdinalIgnoreCase),
            (true, false) => program.EndsWith(name, StringComparison.OrdinalIgnoreCase),
            (false, true) => program.StartsWith(name, StringComparison.OrdinalIgnoreCase),
            _ => program.Equals(name, StringComparison.OrdinalIgnoreCase),
        };
    }

    public static string CleanProgramName(string program)
    {
        string name = Path.GetFileName(program.Trim().Trim('"'));
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
