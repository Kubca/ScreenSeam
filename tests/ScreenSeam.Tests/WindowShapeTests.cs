using ScreenSeam.Desk;
using ScreenSeam.Motion;

namespace ScreenSeam.Tests;

public class WindowShapeTests
{
    private static readonly DeskMap Desk = TestDesk.Mixed;
    private static readonly DeskPoint Points = new(800, 500);

    [Fact]
    public void A_window_on_one_display_has_exactly_its_natural_size()
    {
        Panel mid = Desk.GetPanel("mid");
        Area held = WindowShape.GetDraggedArea(Points, new DeskPoint(0.5, 0.1), new DeskPoint(300, 100), mid, Desk);
        DeskPoint natural = WindowShape.GetNaturalSize(Points, mid);
        Assert.Equal(natural.X, held.Width, 6);
        Assert.Equal(800 * 1.5 * 600 / 3840, held.Width, 6);
    }

    [Fact]
    public void The_size_changes_smoothly_on_the_way_and_the_hand_keeps_its_place()
    {
        double last = double.NaN;
        for (double x = 250; x > -250; x -= 1)
        {
            var hand = new DeskPoint(x, 150);
            Panel under = Desk.GetPanel(x >= 0 ? "mid" : "left");
            Area held = WindowShape.GetDraggedArea(Points, new DeskPoint(0.3, 0.05), hand, under, Desk);
            Assert.Equal(hand.X, held.Left + (0.3 * held.Width), 6);
            if (!double.IsNaN(last))
            {
                Assert.InRange(Math.Abs(held.Width - last), 0, 0.5);
            }

            last = held.Width;
        }
    }

    [Fact]
    public void A_dropped_window_moves_the_short_way_onto_its_display()
    {
        var across = Area.CreateArea(new DeskPoint(-100, 1300), 900, 500);
        Assert.Equal(Area.CreateArea(new DeskPoint(0, 1300), 900, 500), FitToDisplay(across, "mid"));

        var free = Area.CreateArea(new DeskPoint(-100, 100), 900, 500);
        Assert.Equal(free, FitToDisplay(free, "mid"));
    }

    [Fact]
    public void A_window_larger_than_its_display_shrinks_to_fit()
    {
        var huge = Area.CreateArea(new DeskPoint(-1920, 1080), 2507, 1250);
        Assert.Equal(new Area(-1920, 1080, 0, 2120), FitToDisplay(huge, "left"));
        Assert.Equal(Area.CreateArea(new DeskPoint(-1920, 1080), 2507, 1250), FitToDisplay(huge, "left", resize: false));

        var tall = Area.CreateArea(new DeskPoint(3700, 1000), 800, 1500);
        Assert.Equal(new Area(3840, 1080, 4640, 2120), FitToDisplay(tall, "right"));
    }

    private static Area FitToDisplay(Area window, string display, bool resize = true)
    {
        Panel home = Desk.GetPanel(display);
        var room = new Area(home.Pixels.Left, home.Pixels.Top, home.Pixels.Right, home.Pixels.Bottom - (40 * home.Scale));
        return WindowShape.FitToDisplay(window, home, room, Desk, resize);
    }
}
