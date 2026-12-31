using ScreenSeam.Control;
using ScreenSeam.Settings;

namespace ScreenSeam.Tests;

public class DocsTests
{
    private static readonly string Text = File.ReadAllText(Path.Combine(WordsTests.GetRoot(), "docs", "CLI.md"));

    [Fact]
    public void Every_command_is_described() =>
        Assert.Empty(CommandList.All.Where(c => !Text.Contains($"`seam {c.Usage.Replace("|", "\\|")}` | {c.Meaning.Replace("|", "\\|")}")).Select(c => c.Name));

    [Fact]
    public void Every_setting_is_described() =>
        Assert.Empty(SettingList.All.Where(s => !Text.Contains($"| `{s.Key}` |") || !Text.Contains(s.Meaning)).Select(s => s.Key));
}
