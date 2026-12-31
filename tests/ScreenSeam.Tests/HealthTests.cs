using ScreenSeam.Health;

namespace ScreenSeam.Tests;

public class HealthTests
{
    private static readonly DisplayOutput Other = new(1, 11, true);
    private static readonly DisplayOutput Fine = new(7, 77, true);
    private static readonly DisplayOutput Mute = new(7, 0, false);
    private static readonly DisplayOutput Nameless = new(7, 0, true);
    private static readonly DisplayOutput Named = new(7, 77, false);

    [Fact]
    public void A_display_that_woke_up_too_slowly_is_restarted_and_restored()
    {
        var watch = new WakeWatch();
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Fine], 0));
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Mute], 1000));
        Assert.Equal(WakeAction.Restart, watch.CheckOutputs([Other, Mute], 5000));
        Assert.Equal(7, watch.Target);
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Mute], 6000));
        Assert.Equal(WakeAction.Restore, watch.CheckOutputs([Other, Named], 7000));
        Assert.Equal(WakeAction.Awake, watch.CheckOutputs([Other, Fine], 8000));
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Fine], 9000));
    }

    [Fact]
    public void A_display_that_recovers_alone_is_left_alone()
    {
        var watch = new WakeWatch();
        watch.CheckOutputs([Other, Fine], 0);
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Mute], 1000));
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Fine], 2000));
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Mute], 90_000));
    }

    [Fact]
    public void An_output_the_user_turned_off_or_that_never_worked_is_left_alone()
    {
        var watch = new WakeWatch();
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Mute], 0));
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Mute], 60_000));
        watch.CheckOutputs([Other, Fine], 61_000);
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Named], 120_000));
    }

    [Fact]
    public void It_gives_up_after_three_tries_and_starts_again_later()
    {
        var watch = new WakeWatch();
        watch.CheckOutputs([Other, Fine], 0);
        var seen = new List<WakeAction>();
        for (long now = 1000; now < 60_000; now += 1000)
        {
            seen.Add(watch.CheckOutputs([Other, Mute], now));
        }

        Assert.Equal(3, seen.Count(a => a == WakeAction.Restart));
        Assert.Contains(WakeAction.GiveUp, seen);
        long later = 60_000 + WakeWatch.ForgetTriesMs;
        watch.CheckOutputs([Other, Mute], later);
        Assert.Equal(WakeAction.Restart, watch.CheckOutputs([Other, Mute], later + WakeWatch.PatienceMs));
    }

    [Fact]
    public void A_display_that_is_lit_without_identity_gets_the_driver_restarted_and_its_place_back()
    {
        var watch = new WakeWatch();
        watch.CheckOutputs([Other, Fine], 0);
        watch.CheckOutputs([Other, Mute], 1000);
        Assert.Equal(WakeAction.Restart, watch.CheckOutputs([Other, Mute], 5000));
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Nameless], 6000));
        Assert.Equal(WakeAction.RestartDriver, watch.CheckOutputs([Other, Nameless], 13_000));
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Nameless], 14_000));
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Fine], 16_000));
        Assert.Equal(WakeAction.Restore, watch.CheckOutputs([Other, Fine], 17_000));
        Assert.Equal(WakeAction.Awake, watch.CheckOutputs([Other, Fine], 18_000));
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Fine], 19_000));
    }

    [Fact]
    public void The_driver_is_restarted_once_and_then_it_gives_up_quietly()
    {
        var watch = new WakeWatch();
        watch.CheckOutputs([Other, Fine], 0);
        var seen = new List<WakeAction>();
        for (long now = 1000; now < 300_000; now += 1000)
        {
            seen.Add(watch.CheckOutputs([Other, Nameless], now));
        }

        Assert.Equal(1, seen.Count(a => a == WakeAction.RestartDriver));
        Assert.Equal(1, seen.Count(a => a == WakeAction.GiveUp));
        Assert.Equal(WakeAction.Rest, seen[^1]);
    }

    [Fact]
    public void The_driver_waits_for_sign_in_and_is_left_alone_when_turned_off()
    {
        var watch = new WakeWatch();
        watch.CheckOutputs([Other, Fine], 0);
        watch.CheckOutputs([Other, Nameless], 1000);
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Nameless], 60_000, DriverRestart.Later));
        Assert.Equal(WakeAction.RestartDriver, watch.CheckOutputs([Other, Nameless], 61_000));

        var off = new WakeWatch();
        off.CheckOutputs([Other, Fine], 0);
        off.CheckOutputs([Other, Nameless], 1000, DriverRestart.Never);
        Assert.Equal(WakeAction.GiveUp, off.CheckOutputs([Other, Nameless], 5000, DriverRestart.Never));
        Assert.Equal(WakeAction.Rest, off.CheckOutputs([Other, Nameless], 6000, DriverRestart.Never));
    }

    [Theory]
    [InlineData(DriverRestart.Never, 60_000)]
    [InlineData(DriverRestart.Allowed, 3000)]
    [InlineData(DriverRestart.Later, 60_000)]
    public void A_display_that_says_its_name_later_gets_its_place_back(DriverRestart driver, long said)
    {
        var watch = new WakeWatch();
        watch.CheckOutputs([Other, Fine], 0);
        for (long now = 1000; now < said; now += 1000)
        {
            watch.CheckOutputs([Other, Nameless], now, driver);
        }

        var seen = Enumerable.Range(0, 20).Select(i => watch.CheckOutputs([Other, Fine], said + (i * 1000), driver)).ToList();
        Assert.Equal(1, seen.Count(a => a == WakeAction.Restore));
        Assert.Equal(1, seen.Count(a => a == WakeAction.Awake));
        Assert.Equal(WakeAction.Rest, seen[^1]);
    }

    [Fact]
    public void A_display_that_never_had_an_identity_is_left_alone()
    {
        var watch = new WakeWatch();
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Nameless], 0));
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other, Nameless], 60_000));
    }

    [Fact]
    public void A_display_that_is_unplugged_while_restarting_ends_the_attempt()
    {
        var watch = new WakeWatch();
        watch.CheckOutputs([Other, Fine], 0);
        watch.CheckOutputs([Other, Mute], 1000);
        watch.CheckOutputs([Other, Mute], 5000);
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other], 6000));
        Assert.Equal(WakeAction.Rest, watch.CheckOutputs([Other], 14_000));
    }

    [Fact]
    public void A_display_remembered_while_nobody_was_there_is_restarted_later()
    {
        var watch = new WakeWatch();
        watch.RememberOutputs([Other, Fine]);
        Assert.Equal(WakeAction.Wait, watch.CheckOutputs([Other, Mute], 1000));
        Assert.Equal(WakeAction.Restart, watch.CheckOutputs([Other, Mute], 1000 + WakeWatch.PatienceMs));
    }

    [Theory]
    [InlineData(0u, false, true)]
    [InlineData(7u, false, false)]
    [InlineData(0u, true, false)]
    [InlineData(7u, true, false)]
    public void Only_a_display_without_identity_and_picture_is_black(uint identity, bool lit, bool black) =>
        Assert.Equal(black, new DisplayOutput(1, identity, lit).Dark);

    [Fact]
    public void Comebacks_are_seen_even_when_they_fit_between_two_looks()
    {
        var watch = new DisplayReturnWatch();
        Assert.False(watch.CheckDisplays("abc", 3, false, 0));
        Assert.Null(watch.CheckDisplays("abc", 3, true, 1));
        Assert.False(watch.CheckDisplays("ab", 2, false, 2));
        Assert.True(watch.CheckDisplays("abc", 3, true, 3));
        watch.ReportDisplayCount(2);
        watch.ReportDisplayCount(3);
        Assert.True(watch.CheckDisplays("abc", 3, true, 4));
        Assert.Null(watch.CheckDisplays("abc", 3, true, 5));
        Assert.False(watch.CheckDisplays("abd", 3, true, 6));
    }

    [Fact]
    public void A_display_that_returns_in_an_emergency_mode_first_is_a_comeback()
    {
        var watch = new DisplayReturnWatch();
        watch.CheckDisplays("abc", 3, false, 0);
        Assert.False(watch.CheckDisplays("ab", 2, true, 1000));
        Assert.False(watch.CheckDisplays("abX", 3, false, 2000));
        Assert.Null(watch.CheckDisplays("abX", 3, false, 5000));
        Assert.True(watch.CheckDisplays("abc", 3, true, 6000));
        Assert.False(watch.CheckDisplays("abd", 3, true, 7000));
    }

    [Fact]
    public void Another_display_in_place_of_the_missing_one_is_forgotten_in_time()
    {
        var watch = new DisplayReturnWatch();
        watch.CheckDisplays("abc", 3, false, 0);
        watch.CheckDisplays("ab", 2, false, 1000);
        watch.CheckDisplays("abX", 3, false, 2000);
        Assert.False(watch.CheckDisplays("abc", 3, true, 2001 + DisplayReturnWatch.ForgetMs));
    }

    [Fact]
    public void Every_display_that_returns_counts()
    {
        var watch = new DisplayReturnWatch();
        watch.CheckDisplays("abcd", 4, false, 0);
        watch.CheckDisplays("abc", 3, false, 1);
        Assert.False(watch.CheckDisplays("ab", 2, true, 2));
        Assert.True(watch.CheckDisplays("abc", 3, true, 3));
        Assert.True(watch.CheckDisplays("abcd", 4, true, 4));
    }
}
