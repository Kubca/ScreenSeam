using ScreenSeam.Desk;

namespace ScreenSeam.Tests;

internal static class TestDesk
{
    public static Panel CreatePanel(string id, PixelArea pixels, Area desk, double scale = 1, bool main = false) =>
        new() { Id = id, Model = id, Pixels = pixels, Desk = desk, Scale = scale, Main = main };

    public static readonly DeskMap Mixed = new(
    [
        CreatePanel("mid", new PixelArea(0, 0, 3840, 2160), Area.CreateArea(new DeskPoint(0, 0), 600, 340), 1.5, true),
        CreatePanel("left", new PixelArea(-1920, 1080, 1920, 1080), Area.CreateArea(new DeskPoint(-530, 20), 530, 300)),
        CreatePanel("right", new PixelArea(3840, 1080, 1920, 1080), Area.CreateArea(new DeskPoint(600, 20), 530, 300)),
    ]);

    public static Panel GetPanel(this DeskMap desk, string id) => desk.Panels.Single(p => p.Id == id);
}
