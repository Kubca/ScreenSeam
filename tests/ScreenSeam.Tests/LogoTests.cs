using System.Text.Json;
using System.Windows.Media;
using System.Xml.Linq;
using ScreenSeam.Desk;

namespace ScreenSeam.Tests;

public class LogoTests
{
    private static readonly string Folder = Path.Combine(WordsTests.GetRoot(), "assets", "brands");

    [Fact]
    public void Every_logo_can_be_drawn()
    {
        foreach (string file in Directory.GetFiles(Folder, "*.svg"))
        {
            XElement svg = XDocument.Load(file).Root!;
            Assert.All(svg.Descendants(), e => Assert.True(e.Name.LocalName is "path" or "title" && e.Attribute("transform") is null, $"{Path.GetFileName(file)}: {e.Name.LocalName}"));
            string path = string.Join(' ', svg.Descendants().Where(e => e.Name.LocalName == "path").Select(e => (string?)e.Attribute("d")));
            Exception? problem = Record.Exception(() =>
            {
                Geometry logo = Geometry.Parse("F1 " + path);
                Assert.InRange(logo.Bounds.Width, 1, 5000);
                Assert.InRange(logo.Bounds.Height, 1, 5000);
                Assert.True(logo.GetArea() > 100);
            });
            Assert.True(problem is null, $"{Path.GetFileName(file)}: {problem?.Message}");
        }
    }

    [Fact]
    public void Every_brand_with_a_logo_has_its_file_and_every_file_its_brand()
    {
        using JsonDocument brands = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "brands.json")));
        string[] used = brands.RootElement.EnumerateArray().Select(b => b.GetProperty("logo").GetString()!).Where(l => l is not null).Distinct().Order().ToArray();
        string[] files = Directory.GetFiles(Folder, "*.svg").Select(f => Path.GetFileName(f)!).Order().ToArray();
        Assert.Equal(files, used);
        Assert.All(brands.RootElement.EnumerateArray().Where(b => b.GetProperty("logo").GetString() is not null), b => Assert.Equal(b.GetProperty("key").GetString() + ".svg", b.GetProperty("logo").GetString()));
    }

    [Theory]
    [InlineData("GSM", "LG ULTRAGEAR+", "lg", "LG UltraGear")]
    [InlineData("AUS", "ROG PG27AQDM", "rog", "ROG")]
    [InlineData("AUS", "VG27AQ", "asus", "TUF Gaming")]
    [InlineData("DEL", "DELL AW3423DW", "alienware", "Alienware")]
    [InlineData("DEL", "DELL U2720Q", "dell", "Dell")]
    [InlineData("SAM", "Odyssey G9", "samsung", null)]
    [InlineData("ACR", "XV272U", "acer", null)]
    public void Known_brands_are_found(string maker, string model, string key, string? name)
    {
        Brand brand = BrandList.FindBrand(maker, model);
        Assert.Equal(key, brand.Key);
        Assert.True(brand.HasLogo);
        if (name is not null)
        {
            Assert.Equal(name, brand.Name);
        }
    }

    [Theory]
    [InlineData("XQZ", "SHINSHANG 27", "XQZ")]
    public void Unknown_brand_is_written_in_letters(string maker, string model, string name)
    {
        Brand brand = BrandList.FindBrand(maker, model);
        Assert.False(brand.HasLogo);
        Assert.Equal(name, brand.Name);
    }
}
