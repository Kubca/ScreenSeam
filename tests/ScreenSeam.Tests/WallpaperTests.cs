using ScreenSeam.Desk;
using ScreenSeam.Wallpaper;

namespace ScreenSeam.Tests;

public class WallpaperTests
{
    private static readonly Area[] Mixed = TestDesk.Mixed.Panels.Select(p => p.Desk).ToArray();

    [Theory]
    [InlineData(5760, 1080)]
    [InlineData(1920, 1080)]
    [InlineData(1000, 3000)]
    public void Picture_covers_the_whole_desk(int width, int height)
    {
        PicturePlan plan = PicturePlan.CoverDesk(Mixed, width, height);
        Area[] parts = Mixed.Select(plan.GetPart).ToArray();
        Assert.All(parts, p => Assert.True(p.Left >= -1e-6 && p.Top >= -1e-6 && p.Right <= width + 1e-6 && p.Bottom <= height + 1e-6));
        Area used = PicturePlan.GetBounds(parts);
        Assert.True(Math.Abs(used.Width - width) < 1e-6 || Math.Abs(used.Height - height) < 1e-6);
    }

    [Fact]
    public void Slanted_line_meets_across_displays_of_different_density_and_a_gap()
    {
        const int width = 2400;
        const int height = 600;
        double Line(double x) => 150 + (0.12 * x);
        var picture = new byte[width * height * PictureCutter.BytesPerPixel];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                picture[((y * width) + x) * PictureCutter.BytesPerPixel] = (byte)(255 * Math.Clamp(y + 1 - Line(x + 0.5), 0, 1));
            }
        }

        Panel[] panels = [TestDesk.Mixed.GetPanel("mid"), TestDesk.Mixed.GetPanel("right") with { Desk = Area.CreateArea(new DeskPoint(614, 22.3), 530, 300) }];
        PicturePlan plan = PicturePlan.CoverDesk(panels.Select(p => p.Desk).ToArray(), width, height);
        foreach (Panel panel in panels)
        {
            int wide = panel.Pixels.Width;
            int tall = panel.Pixels.Height;
            byte[] cut = PictureCutter.CutPicture(picture, width, height, plan.GetPart(panel.Desk), wide, tall);
            foreach (int column in new[] { 8, wide / 2, wide - 9 })
            {
                double above = Enumerable.Range(0, tall).Sum(y => 1 - (cut[((y * wide) + column) * PictureCutter.BytesPerPixel] / 255.0));
                double found = panel.Desk.Top + (above * panel.MmPerPixel.Y);
                double inPicture = (panel.Desk.Left + ((column + 0.5) * panel.MmPerPixel.X) - plan.Corner.X) * plan.PixelsPerMm;
                double expected = plan.Corner.Y + (Line(inPicture) / plan.PixelsPerMm);
                Assert.InRange(found - expected, -0.05, 0.05);
            }
        }
    }

    [Fact]
    public void Picture_of_the_same_size_stays_as_it_is()
    {
        var picture = new byte[64 * 36 * PictureCutter.BytesPerPixel];
        new Random(7).NextBytes(picture);
        for (int i = 3; i < picture.Length; i += 4)
        {
            picture[i] = 255;
        }

        Assert.Equal(picture, PictureCutter.CutPicture(picture, 64, 36, new Area(0, 0, 64, 36), 64, 36));
    }

    [Fact]
    public void Sharp_size_follows_the_finest_display() =>
        Assert.Equal(new PixelPoint(10624, 2176), PicturePlan.GetSharpSize(TestDesk.Mixed.Panels.Select(p => (p.Desk, p.Pixels)).ToArray()));
}
