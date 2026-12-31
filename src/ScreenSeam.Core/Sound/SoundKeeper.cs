using System.Text.RegularExpressions;

namespace ScreenSeam.Sound;

public sealed record SoundOutput(string Id, string Name, bool Display);

public sealed partial class SoundKeeper(string kept, long now)
{
    private const int SettleMs = 25_000;
    private const int StartMs = 90_000;

    private long _settledAt = now + StartMs;
    private string? _displays;

    public string Kept { get; private set; } = kept;

    public string? CheckOutputs(IReadOnlyCollection<SoundOutput> outputs, string current, long now)
    {
        SoundOutput? target = outputs.FirstOrDefault(o => o.Display && CleanName(o.Name) == Kept);
        string displays = string.Join(' ', outputs.Where(o => o.Display).Select(o => o.Id).Order());
        if ((Kept.Length > 0 && target is null) || (_displays is not null && _displays != displays))
        {
            _settledAt = Math.Max(_settledAt, now + SettleMs);
        }

        _displays = displays;
        SoundOutput? chosen = outputs.FirstOrDefault(o => o.Id == current);
        if (chosen is { Display: false })
        {
            Kept = string.Empty;
            return null;
        }

        if (Kept.Length == 0)
        {
            Kept = chosen is null ? string.Empty : CleanName(chosen.Name);
            return null;
        }

        if (target is null || target.Id == current)
        {
            return null;
        }

        if (chosen is null || now < _settledAt)
        {
            return target.Id;
        }

        Kept = CleanName(chosen.Name);
        return null;
    }

    public static string CleanName(string name) => Number().Replace(name, "$1");

    [GeneratedRegex(@"(^|\()\d+- ")]
    private static partial Regex Number();
}
