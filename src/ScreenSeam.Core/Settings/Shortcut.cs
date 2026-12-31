namespace ScreenSeam.Settings;

public sealed record Shortcut(bool Ctrl, bool Alt, bool Shift, bool Win, string Key)
{
    public static Shortcut? ParseShortcut(string text)
    {
        bool ctrl = false, alt = false, shift = false, win = false;
        string key = string.Empty;
        foreach (string part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": ctrl = true; break;
                case "alt": alt = true; break;
                case "shift": shift = true; break;
                case "win" or "windows": win = true; break;
                default:
                    if (key.Length > 0)
                    {
                        return null;
                    }

                    key = part.ToUpperInvariant();
                    break;
            }
        }

        var shortcut = new Shortcut(ctrl, alt, shift, win, key);
        return shortcut.Code != 0 && (ctrl || alt || win) ? shortcut : null;
    }

    public uint Code => Key switch
    {
    [>= 'A' and <= 'Z' or >= '0' and <= '9'] => Key[0],
    ['F', .. var number] when int.TryParse(number, out int n) && n is >= 1 and <= 24 => (uint)(0x70 + n - 1),
        "LEFT" => 0x25,
        "UP" => 0x26,
        "RIGHT" => 0x27,
        "DOWN" => 0x28,
        "HOME" => 0x24,
        "END" => 0x23,
        "PAGEUP" => 0x21,
        "PAGEDOWN" => 0x22,
        "INSERT" => 0x2D,
        "SPACE" => 0x20,
        _ => 0,
    };

    public override string ToString() => string.Join('+', new[]
    {
        Ctrl ? "Ctrl" : null, Alt ? "Alt" : null, Shift ? "Shift" : null, Win ? "Win" : null,
        Key.Length > 1 && Key[0] != 'F' ? char.ToUpperInvariant(Key[0]) + Key[1..].ToLowerInvariant() : Key,
    }.Where(p => p is not null));
}
