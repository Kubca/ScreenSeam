using ScreenSeam.Desk;
using ScreenSeam.Motion;

namespace ScreenSeam.Tests;

public class CursorPilotTests
{
    private readonly DeskMap _desk = TestDesk.Mixed;

    private CursorPilot CreatePilot(CursorOptions? options = null) => new(_desk, options ?? new CursorOptions());

    [Fact]
    public void Inside_a_display_Windows_moves_the_cursor()
    {
        CursorStep step = CreatePilot().MoveCursor(new PixelPoint(100, 100), new PixelPoint(107, 95), 0);
        Assert.False(step.Steer);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(700)]
    [InlineData(1500)]
    [InlineData(2000)]
    public void Crossing_keeps_the_height_on_the_desk(int row)
    {
        var from = new PixelPoint(0, row);
        CursorStep step = CreatePilot().MoveCursor(from, new PixelPoint(-6, row), 0);

        Assert.True(step.Crossed);
        Panel left = _desk.GetPanel("left");
        Assert.True(left.Pixels.Contains(step.To));
        double before = _desk.GetPanel("mid").ToDesk(from).Y;
        Assert.InRange(left.ToDesk(step.To).Y, before - left.MmPerPixel.Y, before + left.MmPerPixel.Y);
    }

    [Fact]
    public void A_corner_without_a_neighbour_still_lets_through_when_corners_are_on()
    {
        CursorStep open = CreatePilot().MoveCursor(new PixelPoint(0, 20), new PixelPoint(-6, 20), 0);
        Assert.True(open.Crossed);
        Assert.Equal(1080, open.To.Y);

        CursorStep shut = CreatePilot(new CursorOptions { Corners = false }).MoveCursor(new PixelPoint(0, 20), new PixelPoint(-6, 20), 0);
        Assert.False(shut.Crossed);
        Assert.Equal(new PixelPoint(0, 20), shut.To);
    }

    [Fact]
    public void A_thousand_crossings_do_not_shift_the_cursor()
    {
        CursorPilot pilot = CreatePilot();
        var at = new PixelPoint(2, 1234);
        double height = _desk.GetPanel("mid").ToDesk(at).Y;
        for (int i = 0; i < 1000; i++)
        {
            foreach (int step in new[] { -9, 9 })
            {
                at = pilot.MoveCursor(at, new PixelPoint(at.X + step, at.Y), i * 10).To;
            }
        }

        Assert.Equal(height, pilot.Position.Y, 6);
        Assert.InRange(_desk.GetPanelAt(at)!.ToDesk(at).Y, height - 0.3, height + 0.3);
    }

    [Fact]
    public void Diagonal_movement_keeps_its_direction_behind_the_edge()
    {
        Panel mid = _desk.GetPanel("mid");
        CursorPilot pilot = CreatePilot();
        pilot.MoveCursor(new PixelPoint(10, 1000), new PixelPoint(-30, 1040), 0);

        DeskPoint start = mid.ToDesk(new PixelPoint(10, 1000));
        DeskPoint moved = pilot.Position - start;
        Assert.Equal(-40 * mid.MmPerPixel.X, moved.X, 6);
        Assert.Equal(40 * mid.MmPerPixel.Y, moved.Y, 6);
    }

    [Fact]
    public void The_cursor_is_never_lost()
    {
        var random = new Random(5);
        CursorPilot pilot = CreatePilot();
        var at = new PixelPoint(1900, 1000);
        for (int i = 0; i < 200_000; i++)
        {
            int reach = i % 50 == 0 ? 700 : 40;
            var wanted = new PixelPoint(at.X + random.Next(-reach, reach + 1), at.Y + random.Next(-reach, reach + 1));
            CursorStep step = pilot.MoveCursor(at, wanted, i);
            at = step.To;
            Assert.NotNull(_desk.GetPanelAt(at));
        }
    }

    [Fact]
    public void Fast_movement_runs_across_a_narrow_display()
    {
        var desk = new DeskMap(
        [
            TestDesk.CreatePanel("a", new PixelArea(0, 0, 1000, 1000), new Area(0, 0, 300, 300), main: true),
            TestDesk.CreatePanel("thin", new PixelArea(1000, 0, 100, 1000), new Area(300, 0, 330, 300)),
            TestDesk.CreatePanel("c", new PixelArea(1100, 0, 1000, 1000), new Area(330, 0, 630, 300)),
        ]);
        CursorStep step = new CursorPilot(desk, new CursorOptions()).MoveCursor(new PixelPoint(990, 500), new PixelPoint(1190, 500), 0);
        Assert.Equal("c", desk.GetPanelAt(step.To)!.Id);
    }

    [Fact]
    public void A_gap_between_displays_is_skipped()
    {
        var desk = new DeskMap(
        [
            TestDesk.CreatePanel("a", new PixelArea(0, 0, 1000, 1000), new Area(0, 0, 300, 300), main: true),
            TestDesk.CreatePanel("b", new PixelArea(1000, 0, 1000, 1000), new Area(350, 30, 650, 330)),
        ]);
        var pilot = new CursorPilot(desk, new CursorOptions());
        CursorStep step = pilot.MoveCursor(new PixelPoint(999, 500), new PixelPoint(1002, 500), 0);
        Assert.True(step.Crossed);
        Assert.Equal(new PixelPoint(1002, 400), step.To);
    }

    [Fact]
    public void Resistance_holds_until_pushed_far_enough_and_lets_go_after_a_pause()
    {
        CursorPilot pilot = CreatePilot(new CursorOptions { ResistanceMm = 2 });
        var at = new PixelPoint(0, 1000);
        CursorStep first = pilot.MoveCursor(at, new PixelPoint(-6, 1000), 0);
        Assert.False(first.Crossed);
        Assert.Equal(0, first.To.X);
        Assert.False(pilot.MoveCursor(first.To, new PixelPoint(-6, 1000), 10).Crossed);
        Assert.True(pilot.MoveCursor(first.To, new PixelPoint(-6, 1000), 20).Crossed);

        pilot = CreatePilot(new CursorOptions { ResistanceMm = 2 });
        pilot.MoveCursor(at, new PixelPoint(-6, 1000), 0);
        pilot.MoveCursor(at, new PixelPoint(-6, 1000), 10);
        Assert.False(pilot.MoveCursor(at, new PixelPoint(-6, 1000), 2000).Crossed);
    }

    [Fact]
    public void Resistance_can_differ_by_edge_and_give_way_to_fast_movement()
    {
        var own = Enumerable.Repeat(double.NaN, 12).ToArray();
        own[(int)Side.Left] = 0;
        var options = new CursorOptions { ResistanceMm = 50, OwnResistance = own };
        Assert.True(CreatePilot(options).MoveCursor(new PixelPoint(0, 1000), new PixelPoint(-6, 1000), 0).Crossed);
        Assert.False(CreatePilot(options).MoveCursor(new PixelPoint(3839, 1500), new PixelPoint(3845, 1500), 0).Crossed);

        CursorPilot fast = CreatePilot(new CursorOptions { ResistanceMm = 50, FastPassesEasier = true, FastMmPerSecond = 300 });
        fast.MoveCursor(new PixelPoint(500, 1000), new PixelPoint(501, 1000), 0);
        Assert.True(fast.MoveCursor(new PixelPoint(0, 1000), new PixelPoint(-60, 1000), 8).Crossed);
    }

    [Theory]
    [InlineData(WrapMode.None, false)]
    [InlineData(WrapMode.Vertical, false)]
    [InlineData(WrapMode.Horizontal, true)]
    [InlineData(WrapMode.Both, true)]
    public void Wrap_continues_at_the_opposite_end(WrapMode wrap, bool through)
    {
        CursorStep step = CreatePilot(new CursorOptions { Wrap = wrap }).MoveCursor(new PixelPoint(-1920, 1500), new PixelPoint(-1925, 1500), 0);
        Assert.Equal(through, step.Crossed);
        Assert.Equal(through ? "right" : "left", _desk.GetPanelAt(step.To)!.Id);
    }

    [Fact]
    public void Even_speed_covers_the_same_distance_everywhere()
    {
        CursorPilot pilot = CreatePilot(new CursorOptions { EvenSpeed = true });

        double Travel(PixelPoint from, int pixels)
        {
            pilot.ResetState();
            DeskPoint start = _desk.GetPanelAt(from)!.ToDesk(from);
            pilot.MoveCursor(from, new PixelPoint(from.X + pixels, from.Y), 0);
            return pilot.Position.X - start.X;
        }

        Assert.Equal(Travel(new PixelPoint(1000, 1000), 150), Travel(new PixelPoint(-1500, 1500), 100), 3);
    }

    [Fact]
    public void Without_alignment_everything_is_left_to_Windows()
    {
        Assert.False(CreatePilot(new CursorOptions { Align = false }).MoveCursor(new PixelPoint(0, 1500), new PixelPoint(-6, 1500), 0).Steer);
    }

    [Fact]
    public void Deciding_never_allocates()
    {
        CursorPilot pilot = CreatePilot(new CursorOptions { EvenSpeed = true, ResistanceMm = 1, Wrap = WrapMode.Both });
        var at = new PixelPoint(20, 1000);
        pilot.MoveCursor(at, new PixelPoint(-30, 1000), 0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            at = pilot.MoveCursor(at, new PixelPoint(at.X + (i % 40 < 20 ? -9 : 9), at.Y + 1 - (i % 3)), i).To;
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
