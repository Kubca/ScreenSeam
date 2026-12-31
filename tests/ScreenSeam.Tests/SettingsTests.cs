using ScreenSeam.Control;
using ScreenSeam.Desk;
using ScreenSeam.Motion;
using ScreenSeam.Settings;

namespace ScreenSeam.Tests;

public class SettingsTests
{
    [Fact]
    public void Every_setting_reads_back_what_was_written()
    {
        foreach (Setting setting in SettingList.All)
        {
            var settings = new SeamSettings();
            string[] values = setting.Kind switch
            {
                "switch" => ["on", "off"],
                "number" => [FormattableString.Invariant($"{setting.Max}"), FormattableString.Invariant($"{setting.Min}")],
                "choice" => setting.Choices!,
                _ => ["Ctrl+Alt+M", "off"],
            };
            foreach (string value in values)
            {
                SettingList.ChangeSetting(settings, setting.Key, value, person: true);
                object now = setting.Get(SettingsFile.ParseSettings(SettingsFile.ToJson(settings)));
                Assert.Equal(setting.ParseValue(value), now);
            }
        }
    }

    [Fact]
    public void Only_a_person_may_change_what_grants_rights_or_risks_an_account()
    {
        foreach (string key in new[] { "app.asAdministrator", "app.startWithWindows" })
        {
            var error = Assert.Throws<ControlException>(() => SettingList.ChangeSetting(new SeamSettings(), key, "on", person: false));
            Assert.Equal(Reply.OnlyPerson, error.Code);
        }

        Assert.Throws<ControlException>(() => SettingList.ChangeSetting(new SeamSettings(), "games.pauseForAntiCheat", "off", person: false));
        SettingList.ChangeSetting(new SeamSettings(), "games.pauseForAntiCheat", "on", person: false);

        var incoming = new SeamSettings { App = { AsAdministrator = true }, Games = { PauseForAntiCheat = false } };
        Assert.Equal(2, SettingList.KeepProtectedSettings(new SeamSettings(), incoming).Length);
        Assert.False(incoming.App.AsAdministrator);
        Assert.True(incoming.Games.PauseForAntiCheat);
    }

    [Theory]
    [InlineData("edge.resistance", "-1")]
    [InlineData("edge.resistance", "NaN")]
    [InlineData("cursor.align", "maybe")]
    [InlineData("cursor.wrap", "3")]
    [InlineData("keys.toggle", "M")]
    [InlineData("nothing", "1")]
    public void Wrong_values_are_refused(string key, string value) =>
        Assert.Equal(Reply.BadUse, Assert.Throws<ControlException>(() => SettingList.ChangeSetting(new SeamSettings(), key, value, person: true)).Code);

    [Fact]
    public void A_damaged_file_falls_back_to_the_previous_one()
    {
        string folder = Directory.CreateTempSubdirectory("seam").FullName;
        try
        {
            var file = new SettingsFile(folder);
            file.SaveSettings(new SeamSettings { Edge = { Resistance = 5 } });
            file.SaveSettings(new SeamSettings { Edge = { Resistance = 7 } });
            File.WriteAllText(Path.Combine(folder, "settings.json"), "{ \"edge\": ");

            SeamSettings loaded = new SettingsFile(folder).LoadSettings(out string? problem);
            Assert.Equal(5, loaded.Edge.Resistance);
            Assert.NotNull(problem);
            Assert.True(File.Exists(Path.Combine(folder, "settings.json.broken")));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Nonsense_written_by_hand_is_repaired()
    {
        SeamSettings settings = SettingsFile.ParseSettings(
            """{ "edge": { "resistance": 9000, "own": null }, "app": null, "rules": [null, { "program": "" }], "desks": { "a": { "x": { "x": 0, "y": 0, "width": -5, "height": 10 } } } }""");
        Assert.Equal(100, settings.Edge.Resistance);
        Assert.Empty(settings.Rules);
        Assert.Empty(settings.Desks["a"]);
        Assert.NotNull(settings.App);
    }

    [Fact]
    public void Own_resistance_reaches_the_right_edge()
    {
        var settings = new SeamSettings { Edge = { Resistance = 2, Own = [new("left", Side.Right, 9)] } };
        CursorOptions options = settings.ToCursorOptions(TestDesk.Mixed);
        Assert.Equal(9, options.GetResistance(1, Side.Right));
        Assert.Equal(2, options.GetResistance(1, Side.Left));
        Assert.Equal(2, options.GetResistance(0, Side.Right));
    }

    [Theory]
    [InlineData("ctrl + alt + m", "Ctrl+Alt+M", 0x4D)]
    [InlineData("Win+Shift+F12", "Shift+Win+F12", 0x7B)]
    [InlineData("alt+left", "Alt+Left", 0x25)]
    public void Shortcuts_are_understood(string text, string shown, int code)
    {
        Shortcut shortcut = Shortcut.ParseShortcut(text)!;
        Assert.Equal(shown, shortcut.ToString());
        Assert.Equal((uint)code, shortcut.Code);
    }

    [Theory]
    [InlineData("Shift+A")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+F99")]
    public void Shortcuts_that_would_get_in_the_way_are_not(string text) => Assert.Null(Shortcut.ParseShortcut(text));

    [Fact]
    public void Anti_cheat_beats_rules_and_rules_beat_the_rest()
    {
        var settings = new SeamSettings { Rules = [new() { Program = "game*", Action = RuleAction.Correct }, new() { Program = "photo", Action = RuleAction.Ignore }] };
        var game = new ScreenState("GameX", FullScreenGame: true);

        Assert.True(ProgramState.GetProgramState(settings, game).Mouse);
        Assert.Equal("anti-cheat:vgc", ProgramState.GetProgramState(settings, game with { AntiCheat = "vgc" }).Reason);
        Assert.False(ProgramState.GetProgramState(settings, game with { Program = "other" }).Mouse);
        Assert.False(ProgramState.GetProgramState(settings, new ScreenState("Photo")).Mouse);
        Assert.Equal(new ProgramState(true, false, "working"), ProgramState.GetProgramState(settings, new ScreenState("x", Borderless: true)));
        settings.Enabled = false;
        Assert.Equal("off", ProgramState.GetProgramState(settings, game).Reason);
    }

    [Theory]
    [InlineData("BEService", true)]
    [InlineData("BEService_h1z1", true)]
    [InlineData("H1Z1_BE", true)]
    [InlineData("easyanticheat_eos", true)]
    [InlineData("start_protected_game", true)]
    [InlineData("EAAntiCheat.GameService", true)]
    [InlineData("vgc", true)]
    [InlineData("FiveM", true)]
    [InlineData("vgcore", false)]
    [InlineData("Adobe", false)]
    [InlineData("steam", false)]
    [InlineData("", false)]
    public void AntiCheatsAreKnownByName(string program, bool known)
    {
        var games = new GameSettings { AlsoAntiCheat = ["FiveM", ""] };

        Assert.Equal(known, games.IsAntiCheat(program));
    }

    [Theory]
    [InlineData("*", "anything", true)]
    [InlineData("", "anything", false)]
    [InlineData("photo*", "Photoshop", true)]
    [InlineData("photo", "Photoshop", false)]
    public void ARuleCanMatchMorePrograms(string rule, string program, bool same) =>
        Assert.Equal(same, new ProgramRule { Program = rule }.IsSameProgram(program));

    [Fact]
    public void ABorderlessGameThatHoldsTheCursorIsLeftAlone()
    {
        var settings = new SeamSettings();
        var game = new ScreenState("hl2", Borderless: true, CursorHeld: true);

        ProgramState state = ProgramState.GetProgramState(settings, game);
        Assert.Equal(new ProgramState(false, false, "held"), state);
        Assert.True(state.InGame);
        Assert.True(ProgramState.GetProgramState(settings, game with { CursorHeld = false }).Mouse);
        Assert.True(ProgramState.GetProgramState(settings, game with { Borderless = false }).Mouse);
        Assert.False(ProgramState.GetProgramState(settings, new ScreenState("notepad")).InGame);

        settings.Rules.Add(new ProgramRule { Program = "hl2", Action = RuleAction.Correct });
        Assert.True(ProgramState.GetProgramState(settings, game).Mouse);
    }

    [Fact]
    public void Commands_and_settings_have_unique_names()
    {
        Assert.Equal(CommandList.All.Length, CommandList.All.Select(c => c.Name).Distinct().Count());
        Assert.Equal(SettingList.All.Length, SettingList.All.Select(s => s.Key).Distinct().Count());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"hello":1}""")]
    [InlineData("""{"version":"1","cursor":{},"desks":{}}""")]
    [InlineData("not json")]
    public void Chosen_file_must_hold_settings(string text) => Assert.ThrowsAny<System.Text.Json.JsonException>(() => SettingsFile.ParseImportedSettings(text));

    [Fact]
    public void Exported_settings_can_be_chosen()
    {
        var settings = new SeamSettings();
        settings.Edge.Resistance = 12;
        Assert.Equal(12, SettingsFile.ParseImportedSettings(SettingsFile.ToJson(settings)).Edge.Resistance);
    }
}
