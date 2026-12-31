using System.Globalization;
using System.Text.Json;
using ScreenSeam.Control;

namespace ScreenSeam.Settings;

public sealed record Setting(
    string Key, string Kind, string Meaning, Func<SeamSettings, object> Get, Action<SeamSettings, object> Set)
{
    public string[]? Choices { get; init; }

    public double Min { get; init; }

    public double Max { get; init; }

    public bool OnlyPerson { get; init; }

    public bool OnlyHere { get; init; }

    public object ParseValue(string text)
    {
        string value = text.Trim();
        switch (Kind)
        {
            case "switch":
                return value.ToLowerInvariant() switch
                {
                    "on" or "true" or "yes" or "1" => true,
                    "off" or "false" or "no" or "0" => false,
                    _ => throw Wrong("on or off"),
                };
            case "number":
                return ParseNumber(value) is { } number && number >= Min && number <= Max
                    ? number
                    : throw Wrong(string.Create(CultureInfo.InvariantCulture, $"a number from {Min} to {Max}"));
            case "choice":
                return Choices!.FirstOrDefault(c => c.Equals(value, StringComparison.OrdinalIgnoreCase)) ?? throw Wrong(string.Join(", ", Choices!));
            case "shortcut":
                return Shortcut.ParseShortcut(value)?.ToString() ?? (value is "" or "off" or "none" ? string.Empty : throw Wrong("a shortcut such as Ctrl+Alt+M, or off"));
            case "list":
                return string.Join(", ", value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(ProgramRule.CleanProgramName).Distinct(StringComparer.OrdinalIgnoreCase));
            default:
                return value;
        }

        ControlException Wrong(string allowed) => new(Reply.BadUse, $"'{text}' is not valid for {Key}. Use {allowed}.");
    }

    public static double? ParseNumber(string text) =>
        double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) ? value : null;
}

public static class SettingList
{
    public static readonly Setting[] All =
    [
        CreateSwitch("enabled", "The master switch. Off leaves the cursor and windows to Windows.", s => s.Enabled, (s, v) => s.Enabled = v),

        CreateSwitch("cursor.align", "Cross to the next display at the same height on the desk.", s => s.Cursor.Align, (s, v) => s.Cursor.Align = v),
        CreateSwitch("cursor.corners", "Let the cursor through where the neighbour is a little shorter or shifted, up to 6 cm.", s => s.Cursor.Corners, (s, v) => s.Cursor.Corners = v),
        CreateSwitch("cursor.evenSpeed", "The same hand movement covers the same distance on every display.", s => s.Cursor.EvenSpeed, (s, v) => s.Cursor.EvenSpeed = v),
        CreateChoice("cursor.wrap", "Going past the outer edge continues at the opposite one.", s => s.Cursor.Wrap, (s, v) => s.Cursor.Wrap = v),

        CreateAmount("edge.resistance", "How many millimetres the cursor has to push into an edge before it crosses.", 0, 100, s => s.Edge.Resistance, (s, v) => s.Edge.Resistance = v),
        CreateSwitch("edge.fastPassesEasier", "Fast movements meet less resistance.", s => s.Edge.FastPassesEasier, (s, v) => s.Edge.FastPassesEasier = v),
        CreateAmount("edge.fastFrom", "Speed in mm per second at which the resistance disappears.", 50, 5000, s => s.Edge.FastFrom, (s, v) => s.Edge.FastFrom = v),

        CreateSwitch("windows.seamless", "While a window is dragged across displays, show each part in the right size.", s => s.Windows.Seamless, (s, v) => s.Windows.Seamless = v),
        CreateSwitch("windows.settle", "A window stays on the display where it is dropped, and shrinks when it does not fit there.", s => s.Windows.Settle, (s, v) => s.Windows.Settle = v),
        CreateChoice("windows.size", "Size on another display: chosen by Windows, or the same real size in centimetres.", s => s.Windows.Size, (s, v) => s.Windows.Size = v),
        CreateSwitch("windows.skipOld", "Do not resize old programs that Windows stretches as a picture.", s => s.Windows.SkipOld, (s, v) => s.Windows.SkipOld = v),
        CreateSwitch("windows.restore", "Put windows back when a display that had gone returns.", s => s.Windows.Restore, (s, v) => s.Windows.Restore = v),

        CreateSwitch("displays.wake", "Bring back a display that stays black after sleep.", s => s.Displays.Wake, (s, v) => s.Displays.Wake = v),
        CreateSwitch("displays.restartDriver", "Restart the graphics driver when a display is lit but does not say what it is.", s => s.Displays.RestartDriver, (s, v) => s.Displays.RestartDriver = v),
        CreateSwitch("displays.linkBrightness", "Change the brightness of all displays together.", s => s.Displays.LinkBrightness, (s, v) => s.Displays.LinkBrightness = v),

        CreateSwitch("games.pauseForAntiCheat", "Let go of the mouse completely while an anti-cheat runs.", s => s.Games.PauseForAntiCheat, (s, v) => s.Games.PauseForAntiCheat = v) with { OnlyPerson = true },
        CreateSwitch("games.pauseForFullScreen", "Let go of the mouse while a game owns the whole screen.", s => s.Games.PauseForFullScreen, (s, v) => s.Games.PauseForFullScreen = v),
        CreateSwitch("games.workInBorderless", "Keep crossing straight over borderless full screen windows.", s => s.Games.WorkInBorderless, (s, v) => s.Games.WorkInBorderless = v),

        CreateSwitch("lockScreen.allDisplays", "While the computer is locked, show the wallpaper on the other displays too. Windows asks for permission once. Needs an installation for everyone.", s => s.LockScreen.AllDisplays, (s, v) => s.LockScreen.AllDisplays = v) with { OnlyHere = true },
        CreateSwitch("lockScreen.mainToo", "Use the matching part of the wallpaper as the lock screen picture of the main display.", s => s.LockScreen.MainToo, (s, v) => s.LockScreen.MainToo = v),
        CreateSwitch("sound.keep", "When a display wakes up and Windows or SteelSeries Sonar moved its sound to another display, bring it back.", s => s.Sound.Keep, (s, v) => s.Sound.Keep = v),

        new("games.alsoAntiCheat", "list", "More programs that count as an anti-cheat, separated by commas.",
            s => string.Join(", ", s.Games.AlsoAntiCheat), (s, v) => s.Games.AlsoAntiCheat = [.. ((string)v).Split(", ", StringSplitOptions.RemoveEmptyEntries)]) { OnlyPerson = true },

        CreateShortcut("keys.toggle", "Shortcut that turns the program on and off.", s => s.Keys.Toggle, (s, v) => s.Keys.Toggle = v),
        CreateShortcut("keys.findCursor", "Shortcut that brings the cursor to the middle of the main display.", s => s.Keys.FindCursor, (s, v) => s.Keys.FindCursor = v),
        CreateShortcut("keys.nextDisplay", "Shortcut that sends the active window to the next display.", s => s.Keys.NextDisplay, (s, v) => s.Keys.NextDisplay = v),
        CreateShortcut("keys.wake", "Shortcut that wakes a display that stayed black.", s => s.Keys.Wake, (s, v) => s.Keys.Wake = v),

        CreateSwitch("app.startWithWindows", "Start after signing in.", s => s.App.StartWithWindows, (s, v) => s.App.StartWithWindows = v) with { OnlyPerson = true },
        CreateSwitch("app.asAdministrator", "Start with administrator rights, needed to work over programs that have them.", s => s.App.AsAdministrator, (s, v) => s.App.AsAdministrator = v) with { OnlyPerson = true },
        CreateSwitch("app.trayIcon", "Icon next to the clock.", s => s.App.TrayIcon, (s, v) => s.App.TrayIcon = v),
        new("app.language", "choice", "Language of the window.", s => s.App.Language, (s, v) => s.App.Language = (string)v) { Choices = ["auto", .. Languages.All] },
        CreateChoice("app.look", "Light or dark window, or whatever Windows uses.", s => s.App.Look, (s, v) => s.App.Look = v),
        CreateSwitch("app.patience", "Let Windows wait up to a second for the program on a busy computer. Takes effect after signing in again.", s => s.App.Patience, (s, v) => s.App.Patience = v),
        CreateSwitch("app.detailedLog", "Write more into the log.", s => s.App.DetailedLog, (s, v) => s.App.DetailedLog = v),
    ];

    public static Setting FindSetting(string key) =>
        All.FirstOrDefault(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) ??
        throw new ControlException(Reply.BadUse, $"There is no setting '{key}'. Run 'seam get' for the list.");

    public static Setting ChangeSetting(SeamSettings settings, string key, string value, bool person)
    {
        Setting setting = FindSetting(key);
        object wanted = setting.ParseValue(value);
        if (setting.OnlyPerson && !person && !wanted.Equals(setting.Get(settings)))
        {
            throw new ControlException(Reply.OnlyPerson, $"{setting.Key} can only be changed by the user in the ScreenSeam window. Ask them.");
        }

        setting.Set(settings, wanted);
        return setting;
    }

    public static string[] KeepProtectedSettings(SeamSettings current, SeamSettings incoming)
    {
        Setting[] kept = All.Where(s => (s.OnlyPerson || s.OnlyHere) && !s.Get(current).Equals(s.Get(incoming))).ToArray();
        foreach (Setting setting in kept)
        {
            setting.Set(incoming, setting.Get(current));
        }

        return kept.Select(s => s.Key).ToArray();
    }

    private static Setting CreateSwitch(string key, string meaning, Func<SeamSettings, bool> get, Action<SeamSettings, bool> set) =>
        new(key, "switch", meaning, s => get(s), (s, v) => set(s, (bool)v));

    private static Setting CreateAmount(string key, string meaning, double min, double max, Func<SeamSettings, double> get, Action<SeamSettings, double> set) =>
        new(key, "number", meaning, s => get(s), (s, v) => set(s, (double)v)) { Min = min, Max = max };

    private static Setting CreateShortcut(string key, string meaning, Func<SeamSettings, string> get, Action<SeamSettings, string> set) =>
        new(key, "shortcut", meaning, s => get(s), (s, v) => set(s, (string)v));

    private static Setting CreateChoice<T>(string key, string meaning, Func<SeamSettings, T> get, Action<SeamSettings, T> set) where T : struct, Enum =>
        new(key, "choice", meaning, s => GetChoiceName(get(s)), (s, v) => set(s, Enum.Parse<T>((string)v, ignoreCase: true)))
        {
            Choices = Enum.GetValues<T>().Select(GetChoiceName).ToArray(),
        };

    private static string GetChoiceName<T>(T value) where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}

public static class Languages
{
    public static readonly string[] All = ["en", "cs", "de", "pl", "tr"];

    public static string PickLanguage(string wanted, string windows) =>
        All.Contains(wanted) ? wanted : All.Contains(windows) ? windows : windows == "sk" ? "cs" : "en";
}
