using ScreenSeam.Desk;

namespace ScreenSeam.Tests;

public class DeskTests
{
    private static Panel CreatePanel(string id, PixelArea pixels, double w, double h, bool main = false) =>
        TestDesk.CreatePanel(id, pixels, Area.CreateArea(default, w, h), main: main);

    [Fact]
    public void Displays_aligned_at_the_bottom_in_Windows_are_aligned_at_the_bottom_on_the_desk()
    {
        DeskMap desk = DeskPlanner.CreateDesk(
        [
            CreatePanel("left", new PixelArea(-1920, 1080, 1920, 1080), 530, 300),
            CreatePanel("mid", new PixelArea(0, 0, 3840, 2160), 600, 340, main: true),
            CreatePanel("top", new PixelArea(960, -1080, 1920, 1080), 530, 300),
        ]);
        Assert.Equal(new Area(0, 0, 600, 340), desk.GetPanel("mid").Desk);
        Assert.Equal(340, desk.GetPanel("left").Desk.Bottom, 6);
        Assert.Equal(0, desk.GetPanel("left").Desk.Right, 6);
        Assert.Equal(0, desk.GetPanel("top").Desk.Bottom, 6);
        Assert.Equal(600 / 2.0, desk.GetPanel("top").Desk.Middle.X, 6);
    }

    [Fact]
    public void Saved_places_win_and_new_displays_never_overlap()
    {
        var saved = new Dictionary<string, DisplayPlace> { ["b"] = new(700, 40, 500, 280) };
        DeskMap desk = DeskPlanner.CreateDesk(
        [
            CreatePanel("a", new PixelArea(0, 0, 1920, 1080), 530, 300, main: true),
            CreatePanel("b", new PixelArea(1920, 0, 1920, 1080), 530, 300),
            CreatePanel("c", new PixelArea(0, 1080, 1920, 1080), 530, 300),
            CreatePanel("d", new PixelArea(1920, 1080, 1920, 1080), 530, 300),
        ], saved);
        Assert.Equal(new Area(700, 40, 1200, 320), desk.GetPanel("b").Desk);
        foreach (Panel one in desk.Panels)
        {
            Assert.DoesNotContain(desk.Panels, other => other != one && other.Desk.Overlaps(one.Desk, 0.5));
        }
    }

    [Fact]
    public void Pixels_survive_the_way_to_the_desk_and_back()
    {
        foreach (Panel panel in TestDesk.Mixed.Panels)
        {
            for (int x = panel.Pixels.Left; x < panel.Pixels.Right; x += 97)
            {
                var pixel = new PixelPoint(x, panel.Pixels.Top + 501);
                Assert.Equal(pixel, panel.ToPixel(panel.ToDesk(pixel)));
            }
        }
    }

    [Fact]
    public void Reads_the_identification_of_a_display()
    {
        var data = new byte[128];
        new byte[] { 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0x1E, 0x6D, 0xE2, 0x5C, 9, 0, 0, 0, 30, 35 }.CopyTo(data, 0);
        data[21] = 60;
        data[22] = 34;
        new byte[] { 0x4D, 0xD0, 0x00, 0xA0, 0xF0, 0x70, 0x3E, 0x80, 0x30, 0x20, 0x35, 0x00, 0x55, 0x50, 0x21, 0, 0, 0x1A }.CopyTo(data, 54);
        new byte[] { 0, 0, 0, 0xFC, 0, (byte)'L', (byte)'G', (byte)' ', (byte)'X', 0x0A, 0x20, 0x20 }.CopyTo(data, 72);
        new byte[] { 0, 0, 0, 0xFF, 0, (byte)'S', (byte)'1', 0x0A }.CopyTo(data, 90);
        new byte[] { 0, 0, 0, 0xFD, 0, 48, 180, 0x0A }.CopyTo(data, 108);

        Edid edid = Edid.ParseEdid(data)!;
        Assert.Equal(("GSM", (ushort)0x5CE2, "S1", "LG X"), (edid.Maker, edid.Product, edid.Serial, edid.Model));
        Assert.Equal(new PixelPoint(3840, 2160), edid.Native);
        Assert.Equal(new DeskPoint(597, 336), edid.SizeMm);
        Assert.Equal((2025, 180.0), (edid.Year, edid.MaxHz));
        Assert.Null(Edid.ParseEdid(new byte[128]));
        Assert.Null(Edid.ParseEdid(data.AsSpan(0, 60)));
    }
}
