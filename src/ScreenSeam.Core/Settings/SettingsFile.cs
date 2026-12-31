using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScreenSeam.Settings;

public sealed class SettingsFile(string folder)
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly object _gate = new();
    private string _written = string.Empty;

    public static string UserFolder =>
            Environment.GetEnvironmentVariable("SCREENSEAM_FOLDER") is { Length: > 0 } other ? other : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenSeam");

    public string Folder => folder;

    private string Main => Path.Combine(folder, "settings.json");

    private string Spare => Path.Combine(folder, "settings.previous.json");

    public SeamSettings LoadSettings(out string? problem)
    {
        problem = null;
        foreach (string path in new[] { Main, Spare })
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                return ParseSettings(File.ReadAllText(path));
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                problem = $"{Path.GetFileName(path)}: {ex.Message}";
                KeepBrokenCopy(path);
            }
        }

        return new SeamSettings();
    }

    public void SaveSettings(SeamSettings settings)
    {
        string text = ToJson(settings);
        lock (_gate)
        {
            if (text == _written)
            {
                return;
            }

            Directory.CreateDirectory(folder);
            string fresh = Main + ".new";
            using (var stream = new FileStream(fresh, FileMode.Create, FileAccess.Write))
            {
                stream.Write(System.Text.Encoding.UTF8.GetBytes(text));
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(Main))
            {
                File.Replace(fresh, Main, Spare, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(fresh, Main);
            }

            _written = text;
        }
    }

    public static string ToJson(SeamSettings settings) => JsonSerializer.Serialize(settings, Json);

    public static SeamSettings ParseImportedSettings(string json)
    {
        using JsonDocument file = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (file.RootElement.ValueKind != JsonValueKind.Object ||
            !file.RootElement.TryGetProperty("version", out JsonElement version) || version.ValueKind != JsonValueKind.Number ||
            !file.RootElement.TryGetProperty("cursor", out _) || !file.RootElement.TryGetProperty("desks", out _))
        {
            throw new JsonException("It holds no settings of ScreenSeam.");
        }

        return ParseSettings(json);
    }

    public static SeamSettings ParseSettings(string json)
    {
        SeamSettings settings = JsonSerializer.Deserialize<SeamSettings>(json, Json) ?? throw new JsonException("The file is empty.");
        settings.Cursor ??= new();
        settings.Edge ??= new();
        settings.Windows ??= new();
        settings.Games ??= new();
        settings.Displays ??= new();
        settings.Wallpaper ??= new();
        settings.Wallpaper.Picture ??= string.Empty;
        settings.Keys ??= new();
        settings.App ??= new();
        settings.Edge.Own = (settings.Edge.Own ?? []).Where(e => e is { Display: not null }).ToList();
        settings.Games.AlsoAntiCheat ??= [];
        settings.Rules = (settings.Rules ?? []).Where(r => r is { Program.Length: > 0 }).ToList();
        settings.Desks = (settings.Desks ?? []).Where(d => d.Value is not null).ToDictionary(d => d.Key, d => d.Value
            .Where(p => p.Value is { Width: > 10 and < 10_000, Height: > 10 and < 10_000 } v && Math.Abs(v.X) < 100_000 && Math.Abs(v.Y) < 100_000)
            .ToDictionary(p => p.Key, p => p.Value));
        settings.Edge.Resistance = LimitNumber(settings.Edge.Resistance, 0, 100, 0);
        settings.Edge.FastFrom = LimitNumber(settings.Edge.FastFrom, 50, 5000, 500);
        settings.App.Language ??= "auto";
        return settings;
    }

    private static double LimitNumber(double value, double min, double max, double otherwise) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : otherwise;

    private static void KeepBrokenCopy(string path)
    {
        try
        {
            File.Copy(path, path + ".broken", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
