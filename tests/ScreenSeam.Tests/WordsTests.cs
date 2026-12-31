using System.Text.RegularExpressions;
using ScreenSeam.Settings;

namespace ScreenSeam.Tests;

public partial class WordsTests
{
    public static TheoryData<string> Languages => [.. Settings.Languages.All];

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_language_has_the_same_texts_and_places(string language)
    {
        Words english = Words.LoadLanguage("en");
        Words other = Words.LoadLanguage(language);
        Assert.Equal(english.Keys.Order(), other.Keys.Order());
        foreach (string key in english.Keys)
        {
            Assert.False(string.IsNullOrWhiteSpace(other[key]), key);
            Assert.Equal(PlaceRegex().Matches(english[key]).Select(m => m.Value).Order(), PlaceRegex().Matches(other[key]).Select(m => m.Value).Order());
        }
    }

    [Fact]
    public void Every_text_used_in_the_code_exists_and_none_is_left_over()
    {
        string code = string.Concat(Directory.EnumerateFiles(Path.Combine(GetRoot(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\obj\", StringComparison.Ordinal)).Select(File.ReadAllText));
        HashSet<string> known = [.. Words.LoadLanguage("en").Keys];

        string[] used = QuotedRegex().Matches(code).Select(m => m.Groups[1].Value).Distinct().ToArray();
        string[] families = known.Select(k => k[..k.IndexOf('.')]).Where(f => f is not ("games" or "windows" or "cursor" or "app" or "state")).Distinct().ToArray();
        Assert.DoesNotContain(used, u => families.Contains(u.Split('.')[0]) && !known.Contains(u));

        string[] built = ["state.", "event.", "set.", "choice.", "nav.", "figure.", "games."];
        Assert.DoesNotContain(known, k => !built.Any(k.StartsWith) && !used.Contains(k));
    }

    [Fact]
    public void Every_setting_and_choice_has_a_name()
    {
        HashSet<string> known = [.. Words.LoadLanguage("en").Keys];
        foreach (Setting setting in SettingList.All.Where(s => s.Key is not ("enabled" or "games.alsoAntiCheat")))
        {
            Assert.Contains("set." + setting.Key, known);
            foreach (string choice in setting.Choices ?? [])
            {
                if (setting.Key != "app.language" || choice == "auto")
                {
                    Assert.Contains($"choice.{setting.Key}.{choice}", known);
                }
            }
        }
    }

    [Theory]
    [InlineData("anti-cheat:vgc", "vgc")]
    [InlineData("working", "Working")]
    [InlineData("rule:photoshop", "photoshop")]
    public void State_is_told_in_words(string reason, string part) => Assert.Contains(part, Words.LoadLanguage("en").GetStateText(reason));

    internal static string GetRoot()
    {
        string folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "ScreenSeam.sln")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        return folder;
    }

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex PlaceRegex();

    [GeneratedRegex("\"([a-z]+(?:\\.[a-zA-Z-]+)+)(?<!\\.(?:json|txt|dll|exe))\"")]
    private static partial Regex QuotedRegex();
}
