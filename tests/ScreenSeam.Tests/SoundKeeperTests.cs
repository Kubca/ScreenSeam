using ScreenSeam.Sound;

namespace ScreenSeam.Tests;

public class SoundKeeperTests
{
    private const long Later = 200_000;

    private static readonly SoundOutput Big = new("big", "Big display (Graphics)", true);
    private static readonly SoundOutput Small = new("small", "2- Small display (Graphics)", true);
    private static readonly SoundOutput Headset = new("headset", "Headset", false);

    private static SoundKeeper KeepBig()
    {
        var keeper = new SoundKeeper(string.Empty, 0);
        Assert.Null(keeper.CheckOutputs([Big, Small, Headset], "big", Later));
        Assert.Equal(Big.Name, keeper.Kept);
        return keeper;
    }

    [Fact]
    public void Sound_returns_to_the_display_that_fell_asleep()
    {
        SoundKeeper keeper = KeepBig();
        Assert.Null(keeper.CheckOutputs([Small, Headset], "small", Later + 2000));
        Assert.Equal("new", keeper.CheckOutputs([Big with { Id = "new" }, Small, Headset], "small", Later + 60_000));
        Assert.Null(keeper.CheckOutputs([Big with { Id = "new" }, Small, Headset], "new", Later + 62_000));
    }

    [Fact]
    public void A_display_chosen_by_the_user_stays_chosen()
    {
        SoundKeeper keeper = KeepBig();
        Assert.Null(keeper.CheckOutputs([Big, Small, Headset], "small", Later + 60_000));
        Assert.Equal("Small display (Graphics)", keeper.Kept);
    }

    [Fact]
    public void Headphones_are_never_taken_away()
    {
        SoundKeeper keeper = KeepBig();
        keeper.CheckOutputs([Small, Headset], "small", Later + 2000);
        Assert.Null(keeper.CheckOutputs([Big, Small, Headset], "headset", Later + 3000));
        Assert.Null(keeper.CheckOutputs([Big, Small, Headset], "headset", Later + 5000));
        Assert.Empty(keeper.Kept);
    }

    [Fact]
    public void An_output_that_no_longer_exists_is_replaced()
    {
        SoundKeeper keeper = KeepBig();
        Assert.Equal("big", keeper.CheckOutputs([Big, Small], "gone", Later + 60_000));
    }

    [Fact]
    public void Remembered_display_comes_back_after_the_start() =>
        Assert.Equal("big", new SoundKeeper(Big.Name, 0).CheckOutputs([Big, Small], "small", 1000));
}
