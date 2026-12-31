using System.Text.Json;

namespace ScreenSeam.Desk;

public sealed record Brand(string Key, string Name, bool HasLogo);

public static class BrandList
{
    private sealed record Entry(string Key, string Name, string[]? Pnp, string[]? Names, string? Parent, string? Logo);

    private static readonly Entry[] Entries = LoadResource<Entry[]>("brands.json") ?? [];
    private static readonly Dictionary<string, string> Makers = LoadResource<Dictionary<string, string>>("pnp.json") ?? [];

    public static Brand FindBrand(string maker, string model)
    {
        Entry[] sameMaker = Entries.Where(e => e.Pnp?.Contains(maker) == true).ToArray();

        string bare = sameMaker.Select(e => e.Name + " ").FirstOrDefault(n => model.StartsWith(n, StringComparison.OrdinalIgnoreCase)) is { } prefix ? model[prefix.Length..] : model;
        Entry? entry =
            sameMaker.FirstOrDefault(e => e.Names?.Any(n => IsSameModel(bare, n)) == true) ??
            sameMaker.FirstOrDefault(e => e.Names is not { Length: > 0 }) ??
            Entries.FirstOrDefault(e => model.StartsWith(e.Name + " ", StringComparison.OrdinalIgnoreCase));

        Entry? drawn = entry?.Logo is null && entry?.Parent is { } parent ? Entries.FirstOrDefault(e => e.Key == parent && e.Logo is not null) ?? entry : entry;
        return entry is not null
            ? new Brand(drawn!.Key, entry.Name.Split(" (")[0], drawn.Logo is not null)
            : new Brand(string.Empty, Makers.GetValueOrDefault(maker) ?? maker, false);
    }

    private static bool IsSameModel(string model, string pattern) => pattern.StartsWith('^')
        ? model.StartsWith(pattern[1..], StringComparison.OrdinalIgnoreCase)
        : model.Contains(pattern, StringComparison.OrdinalIgnoreCase);

    private static T? LoadResource<T>(string name)
    {
        using Stream? stream = typeof(BrandList).Assembly.GetManifestResourceStream(name);
        return stream is null ? default : JsonSerializer.Deserialize<T>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
}
