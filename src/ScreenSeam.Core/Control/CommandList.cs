namespace ScreenSeam.Control;

public sealed record Command(string Usage, string Meaning, bool Changes = false)
{
    public string Name => Usage.Split(' ')[0];
}

public static class CommandList
{
    public static readonly Command[] All =
    [
        new("status", "What the program is doing right now and why."),
        new("displays", "Displays with their place and size in millimetres, brand, refresh rate, and any that are connected but black."),
        new("get [setting]", "One setting, or all of them with their meaning and allowed values."),
        new("set <setting> <value>", "Change a setting. It works at once and is saved.", true),
        new("on", "Turn the program on.", true),
        new("off", "Turn the program off. Windows moves the cursor its own way.", true),
        new("move <display> <x> <y>", "Place a display at a position in millimetres. With --by, move it by that much.", true),
        new("size <display> <width> <height>", "Set the size of the picture in millimetres. 'size <display> auto' uses what the display reports.", true),
        new("edge <display> <left|top|right|bottom> <mm|default>", "Give one edge its own resistance.", true),
        new("replan", "Forget the placement and take it from Windows again.", true),
        new("brightness [display|all] [0-100]", "Read or set the brightness of displays that support it.", true),
        new("wake", "Restart displays that are connected but stayed black. The picture goes dark for a few seconds.", true),
        new("wallpaper [file|off]", "One picture across all displays, cut by their real size and place. 'off' brings back the previous wallpaper.", true),
        new("identify", "Show the name of each display on it for a moment."),
        new("send <display|next>", "Move the active window to a display and keep its real size.", true),
        new("find", "Bring the cursor to the middle of the main display.", true),
        new("rules", "Rules for individual programs."),
        new("rule-add <program> <correct|ignore|noWindows>", "Add or change the rule for a program. A trailing * matches the beginning of the name.", true),
        new("rule-remove <program>", "Remove the rule for a program.", true),
        new("history [count]", "What happened lately: displays that left, woke up or came back, games, repairs."),
        new("log [lines]", "The latest log lines, 40 by default."),
        new("reload", "Read the displays again and reconnect to the mouse.", true),
        new("watch", "Keep reporting what the program does, one JSON object per line."),
        new("export <file>", "Save all settings to a file."),
        new("import <file>", "Load settings from a file. Values only the user may change stay as they are.", true),
        new("show", "Open the ScreenSeam window."),
        new("start", "Start ScreenSeam in the background.", true),
        new("quit", "Stop ScreenSeam.", true),
        new("commands", "This list. With --json it also has every setting, for programs."),
    ];
}
