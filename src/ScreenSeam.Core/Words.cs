using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using ScreenSeam.Settings;

namespace ScreenSeam;

public sealed class Words
{
    private static readonly ConcurrentDictionary<string, Words> Loaded = new();

    private readonly Dictionary<string, string> _texts;
    private readonly Words? _fallback;

    private Words(string language)
    {
        Language = language;
        using Stream stream = typeof(Words).Assembly.GetManifestResourceStream($"words.{language}.json")!;
        _texts = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        _fallback = language == "en" ? null : LoadLanguage("en");
    }

    public string Language { get; }

    public IEnumerable<string> Keys => _texts.Keys;

    public string this[string key] => _texts.GetValueOrDefault(key) ?? _fallback?[key] ?? key;

    public string FormatText(string key, params object[] values) => string.Format(CultureInfo.CurrentCulture, this[key], values);

    public static Words LoadLanguage(string language) => Loaded.GetOrAdd(language, l => new Words(l));

    public static Words SelectLanguage(string wanted, string windows) => LoadLanguage(Languages.PickLanguage(wanted, windows));

    public string GetStateText(string reason)
    {
        string[] parts = reason.Split(':', 2);
        string detail = parts.Length > 1 ? parts[1] : string.Empty;
        return FormatText("state." + parts[0], detail);
    }
}
