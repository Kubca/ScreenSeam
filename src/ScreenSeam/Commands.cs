using System.Text.Json.Nodes;
using ScreenSeam.Control;
using ScreenSeam.Desk;
using ScreenSeam.Displays;
using ScreenSeam.Health;
using ScreenSeam.Settings;

namespace ScreenSeam;

internal sealed class Commands(Engine engine, Action quit, Action startAgain)
{
    public async Task<Reply> RunCommand(Request request, bool person)
    {
        string[] args = request.Args;
        JsonNode? data = request.Command switch
        {
            "status" => RequireNoValues(args, engine.GetStatus()),
            "displays" => RequireNoValues(args, GetDisplays()),
            "get" => GetSetting(args),
            "set" => SetSetting(args, person),
            "on" => SetEnabled(true),
            "off" => SetEnabled(false),
            "move" => MoveDisplay(args),
            "size" => SetDisplaySize(args),
            "place" => PlaceDisplays(args),
            "edge" => SetEdge(args),
            "replan" => ResetDesk(),
            "brightness" => await Task.Run(() => SetBrightness(args)).ConfigureAwait(false),
            "wake" => await Task.Run(WakeDisplays).ConfigureAwait(false),
            "wallpaper" => SetWallpaper(args),
            "identify" => OpenWindow("--identify"),
            "show" => OpenWindow(string.Empty),
            "send" => await Task.Run(() => SendWindow(args)).ConfigureAwait(false),
            "find" => FindCursor(),
            "rules" => GetRules(),
            "rule-add" => AddRule(args),
            "rule-remove" => RemoveRule(args),
            "history" => GetHistory(args),
            "log" => new JsonObject { ["lines"] = CreateList(engine.Log.ReadLatest(args.Length > 0 ? (int)ParseNumber(args[0], 1, 1000) : 40)) },
            "reload" => ReloadSettings(),
            "export" => new JsonObject { ["settings"] = SettingsFile.ToJson(engine.Settings) },
            "import" => ImportSettings(args),
            "sound-kept" => KeepSound(args),
            "sound-back" => ReportSound(args),
            "quit" => QuitProgram(),
            _ => throw new ControlException(Reply.BadUse, $"There is no command '{request.Command}'. Run 'seam help'."),
        };
        return new Reply(true, data);
    }

    public void RunInBackground(Request request) => Task.Run(async () =>
        {
            try
            {
                await RunCommand(request, true).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                engine.Log.WriteWarning($"'{request.Command}': {ex.Message}");
            }
        });

    private static JsonNode RequireNoValues(string[] args, JsonNode data) =>
        args.Length == 0 ? data : throw new ControlException(Reply.BadUse, "This command takes no values.");

    private JsonObject GetDisplays()
    {
        DeskMap desk = engine.Desk;
        SeamSettings settings = engine.Settings;
        Dictionary<string, DisplayPlace>? placed = settings.Desks.GetValueOrDefault(desk.Key);
        var list = new JsonArray();
        Panel[] ordered = SortPanels(desk);
        for (int i = 0; i < ordered.Length; i++)
        {
            Panel p = ordered[i];
            Brand brand = BrandList.FindBrand(p.Maker, p.Model);
            var edges = new JsonObject();
            foreach (OwnEdge own in settings.Edge.Own.Where(e => e.Display == p.Id))
            {
                edges[own.Side.ToString().ToLowerInvariant()] = own.Resistance;
            }

            list.Add(new JsonObject
            {
                ["number"] = i + 1,
                ["id"] = p.Id,
                ["model"] = p.Model,
                ["brand"] = brand.Name,
                ["brandKey"] = brand.Key,
                ["logo"] = brand.HasLogo,
                ["main"] = p.Main,
                ["pixels"] = Rect(p.Pixels.Left, p.Pixels.Top, p.Pixels.Width, p.Pixels.Height),
                ["desk"] = Rect(p.Desk.Left, p.Desk.Top, p.Desk.Width, p.Desk.Height),
                ["scale"] = p.Scale,
                ["dotsPerInch"] = Math.Round(25.4 / p.MmPerPixel.X, 1),
                ["hz"] = Math.Round(p.Facts.Hz, 2),
                ["maxHz"] = Math.Round(p.Facts.MaxHz, 2),
                ["native"] = new JsonObject { ["width"] = p.Facts.Native.X, ["height"] = p.Facts.Native.Y },
                ["year"] = p.Facts.Year == 0 ? null : p.Facts.Year,
                ["connection"] = p.Facts.Connection,
                ["reportedMm"] = p.Facts.SizeGuessed ? null : new JsonObject { ["width"] = p.Facts.ReportedMm.X, ["height"] = p.Facts.ReportedMm.Y },
                ["placedByUser"] = placed?.ContainsKey(p.Id) == true,
                ["edges"] = edges,
            });
        }

        List<DisplayOutput> sockets = DisplayWaker.ReadOutputs();
        return new JsonObject { ["key"] = desk.Key, ["displays"] = list, ["dark"] = sockets.Count(s => s.Dark) };

        static JsonObject Rect(double x, double y, double width, double height) => new()
        {
            ["x"] = Math.Round(x, 2),
            ["y"] = Math.Round(y, 2),
            ["width"] = Math.Round(width, 2),
            ["height"] = Math.Round(height, 2),
        };
    }

    private JsonNode GetSetting(string[] args)
    {
        SeamSettings settings = engine.Settings;
        if (args.Length == 1)
        {
            Setting one = SettingList.FindSetting(args[0]);
            return new JsonObject { ["key"] = one.Key, ["value"] = JsonValue.Create(one.Get(settings)) };
        }

        return new JsonObject
        {
            ["settings"] = new JsonArray(SettingList.All.Select(s => (JsonNode)new JsonObject
            {
                ["key"] = s.Key,
                ["value"] = JsonValue.Create(s.Get(settings)),
                ["kind"] = s.Kind,
                ["choices"] = s.Choices is null ? null : CreateList(s.Choices),
                ["min"] = s.Kind == "number" ? s.Min : null,
                ["max"] = s.Kind == "number" ? s.Max : null,
                ["onlyPerson"] = s.OnlyPerson,
                ["meaning"] = s.Meaning,
            }).ToArray()),
        };
    }

    private JsonNode SetSetting(string[] args, bool person)
    {
        RequireValues(args, 2, "set <setting> <value>");
        SeamSettings before = engine.Settings;
        Setting? setting = null;
        SeamSettings tried = SettingsFile.ParseSettings(SettingsFile.ToJson(before));
        setting = SettingList.ChangeSetting(tried, args[0], args[1], person);

        bool again = false;
        if (setting.Key is "app.startWithWindows" or "app.asAdministrator" && !setting.Get(tried).Equals(setting.Get(before)))
        {
            again = Startup.ApplyStartup(tried.App.StartWithWindows, tried.App.AsAdministrator);
        }
        else if (setting.Key == "lockScreen.allDisplays")
        {
            LockScreenTask.SetInstalled(tried.LockScreen.AllDisplays);
        }
        else if (setting.Key == "app.patience")
        {
            Startup.SetHookTimeout(tried.App.Patience);
        }

        engine.ChangeSettings(s => SettingList.ChangeSetting(s, args[0], args[1], person));
        if (again)
        {
            startAgain();
        }

        return new JsonObject { ["key"] = setting.Key, ["value"] = JsonValue.Create(setting.Get(engine.Settings)), ["restarting"] = again ? true : null };
    }

    private JsonNode SetEnabled(bool on)
    {
        engine.ChangeSettings(s => s.Enabled = on);
        return engine.GetStatus();
    }

    private JsonNode MoveDisplay(string[] args)
    {
        bool by = args.Contains("--by");
        args = args.Where(a => a != "--by").ToArray();
        RequireValues(args, 3, "move <display> <x> <y> [--by]");
        Panel panel = FindPanel(args[0]);
        double x = ParseNumber(args[1], -20_000, 20_000);
        double y = ParseNumber(args[2], -20_000, 20_000);
        Area to = by ? panel.Desk.MoveBy(x, y) : Area.CreateArea(new DeskPoint(x, y), panel.Desk.Width, panel.Desk.Height);
        return SavePlaces(new() { [panel.Id] = to });
    }

    private JsonNode SetDisplaySize(string[] args)
    {
        if (args.Length == 2 && args[1] == "auto")
        {
            Panel automatic = FindPanel(args[0]);
            if (automatic.Facts.SizeGuessed)
            {
                throw new ControlException(Reply.Failed, $"{automatic.Model} does not say how big it is. Measure the picture and enter its size.");
            }

            return SavePlaces(new() { [automatic.Id] = Area.CreateArea(new DeskPoint(automatic.Desk.Left, automatic.Desk.Top), automatic.Facts.ReportedMm.X, automatic.Facts.ReportedMm.Y) });
        }

        RequireValues(args, 3, "size <display> <width> <height>");
        Panel panel = FindPanel(args[0]);
        return SavePlaces(new() { [panel.Id] = Area.CreateArea(new DeskPoint(panel.Desk.Left, panel.Desk.Top), ParseNumber(args[1], 50, 5000), ParseNumber(args[2], 50, 5000)) });
    }

    private JsonNode PlaceDisplays(string[] args)
    {
        if (args.Length == 0 || args.Length % 5 != 0)
        {
            throw new ControlException(Reply.BadUse, "Usage: seam place <display> <x> <y> <width> <height> ...");
        }

        var places = new Dictionary<string, Area>();
        for (int i = 0; i < args.Length; i += 5)
        {
            places[FindPanel(args[i]).Id] = Area.CreateArea(
                new DeskPoint(ParseNumber(args[i + 1], -20_000, 20_000), ParseNumber(args[i + 2], -20_000, 20_000)), ParseNumber(args[i + 3], 50, 5000), ParseNumber(args[i + 4], 50, 5000));
        }

        return SavePlaces(places);
    }

    private JsonNode SavePlaces(Dictionary<string, Area> places)
    {
        DeskMap desk = engine.Desk;
        Dictionary<string, Area> all = desk.Panels.ToDictionary(p => p.Id, p => places.GetValueOrDefault(p.Id, p.Desk));
        foreach ((string one, Area area) in all)
        {
            if (all.Any(other => other.Key != one && other.Value.Overlaps(area, 1)))
            {
                throw new ControlException(Reply.BadUse, "Displays would overlap there.");
            }
        }

        engine.ChangeSettings(s => s.Desks[desk.Key] = all.ToDictionary(p => p.Key, p => new DisplayPlace(p.Value.Left, p.Value.Top, p.Value.Width, p.Value.Height)));
        return GetDisplays();
    }

    private JsonNode SetEdge(string[] args)
    {
        RequireValues(args, 3, "edge <display> <left|top|right|bottom> <mm|default>");
        Panel panel = FindPanel(args[0]);
        if (!Enum.TryParse(args[1], true, out Side side) || !Enum.IsDefined(side) || char.IsDigit(args[1][0]))
        {
            throw new ControlException(Reply.BadUse, "The edge is left, top, right or bottom.");
        }

        double? own = args[2] == "default" ? null : ParseNumber(args[2], 0, 100);
        engine.ChangeSettings(s =>
        {
            s.Edge.Own.RemoveAll(e => e.Display == panel.Id && e.Side == side);
            if (own is { } value)
            {
                s.Edge.Own.Add(new OwnEdge(panel.Id, side, value));
            }
        });
        return new JsonObject { ["display"] = panel.Model, ["edge"] = side.ToString().ToLowerInvariant(), ["resistance"] = own ?? engine.Settings.Edge.Resistance };
    }

    private JsonNode ResetDesk()
    {
        string key = engine.Desk.Key;
        engine.ChangeSettings(s => s.Desks.Remove(key));
        return GetDisplays();
    }

    private JsonNode SetBrightness(string[] args)
    {
        Panel[] panels = args.Length == 0 || args[0] == "all" ? SortPanels(engine.Desk) : [FindPanel(args[0])];
        if (args.Length > 1)
        {
            int percent = (int)ParseNumber(args[1], 0, 100);
            int? before = panels.Length == 1 && engine.Settings.Displays.LinkBrightness ? engine.Brightness.GetBrightness(panels[0]) : null;
            if (panels.Count(p => engine.Brightness.SetBrightness(p, percent)) == 0)
            {
                throw new ControlException(Reply.Failed, "The display does not let programs change its brightness. Look for DDC/CI in its own menu.");
            }

            if (before is { } old)
            {
                foreach (Panel other in engine.Desk.Panels.Where(p => p.Id != panels[0].Id))
                {
                    if (engine.Brightness.GetBrightness(other) is { } level)
                    {
                        engine.Brightness.SetBrightness(other, Math.Clamp(level + percent - old, 0, 100));
                    }
                }
            }
        }

        return new JsonObject
        {
            ["displays"] = new JsonArray(panels.Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.Id,
                ["model"] = p.Model,
                ["brightness"] = engine.Brightness.GetBrightness(p),
            }).ToArray()),
        };
    }

    private JsonNode WakeDisplays()
    {
        (int dark, int woken) = engine.WakeDisplays();
        if (dark > 0 && woken == 0)
        {
            throw new ControlException(Reply.Failed, "The display is connected but still does not answer. Turn it off and on with its own button.");
        }

        return new JsonObject { ["dark"] = dark, ["woken"] = woken };
    }

    private JsonNode SetWallpaper(string[] args)
    {
        if (args.Length > 0)
        {
            RequireValues(args, 1, "wallpaper [file|off]");
            string picture = args[0] == "off" ? string.Empty : args[0];
            if (picture.Length > 0 && !Path.IsPathFullyQualified(picture))
            {
                throw new ControlException(Reply.BadUse, "The picture needs its full path.");
            }

            engine.ChangeSettings(s => s.Wallpaper.Picture = picture);
        }

        return new JsonObject { ["picture"] = engine.Settings.Wallpaper.Picture };
    }

    private JsonNode KeepSound(string[] args)
    {
        RequireValues(args, 1, "sound-kept <output>");
        engine.SoundKept = args[0];
        return new JsonObject { ["output"] = args[0] };
    }

    private JsonNode ReportSound(string[] args)
    {
        RequireValues(args, 1, "sound-back <output>");
        engine.AddHistory("sound-back", args[0]);
        return new JsonObject { ["output"] = args[0] };
    }

    private JsonNode SendWindow(string[] args)
    {
        RequireValues(args, 1, "send <display|next>");
        string id = engine.SendWindow(from =>
        {
            Panel[] ordered = SortPanels(engine.Desk);
            return args[0] == "next" ? ordered[(Array.FindIndex(ordered, p => p.Id == from.Id) + 1) % ordered.Length] : FindPanel(args[0]);
        });
        return new JsonObject { ["display"] = engine.Desk.Panels.First(p => p.Id == id).Model };
    }

    public JsonNode FindCursor()
    {
        Panel main = engine.Desk.Main ?? throw new ControlException(Reply.Failed, "There is no display.");
        var middle = new PixelPoint(main.Pixels.Left + (main.Pixels.Width / 2), main.Pixels.Top + (main.Pixels.Height / 2));
        Native.SetCursorPos(middle.X, middle.Y);
        return new JsonObject { ["display"] = main.Model, ["x"] = middle.X, ["y"] = middle.Y };
    }

    private JsonNode GetRules() => new JsonObject
    {
        ["rules"] = new JsonArray(engine.Settings.Rules.Select(r => (JsonNode)new JsonObject
        {
            ["program"] = r.Program,
            ["action"] = ToCamelCase(r.Action),
            ["enabled"] = r.Enabled,
        }).ToArray()),
    };

    private JsonNode AddRule(string[] args)
    {
        RequireValues(args, 2, "rule-add <program> <correct|ignore|noWindows>");
        string program = ProgramRule.CleanProgramName(args[0]);
        if (program.Length == 0 || !Enum.TryParse(args[1], true, out RuleAction action) || !Enum.IsDefined(action))
        {
            throw new ControlException(Reply.BadUse, "Usage: seam rule-add <program> <correct|ignore|noWindows>");
        }

        engine.ChangeSettings(s =>
        {
            s.Rules.RemoveAll(r => r.Program.Equals(program, StringComparison.OrdinalIgnoreCase));
            s.Rules.Add(new ProgramRule { Program = program, Action = action });
        });
        return GetRules();
    }

    private JsonNode RemoveRule(string[] args)
    {
        RequireValues(args, 1, "rule-remove <program>");
        string program = ProgramRule.CleanProgramName(args[0]);
        if (!engine.Settings.Rules.Exists(r => r.Program.Equals(program, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ControlException(Reply.BadUse, $"There is no rule for {program}.");
        }

        engine.ChangeSettings(s => s.Rules.RemoveAll(r => r.Program.Equals(program, StringComparison.OrdinalIgnoreCase)));
        return GetRules();
    }

    private JsonNode GetHistory(string[] args) => new JsonObject
    {
        ["events"] = new JsonArray(engine.GetHistory(args.Length > 0 ? (int)ParseNumber(args[0], 1, 200) : 30).Select(h => (JsonNode)new JsonObject
        {
            ["at"] = h.At.ToString("yyyy-MM-dd HH:mm:ss"),
            ["kind"] = h.Kind,
            ["detail"] = h.Detail,
        }).ToArray()),
    };

    private JsonNode ReloadSettings()
    {
        engine.OnDisplaysChanged();
        engine.ReadDisplays(false);
        engine.RefreshDisplays();
        return engine.GetStatus();
    }

    private JsonNode ImportSettings(string[] args)
    {
        RequireValues(args, 1, "import <file>");
        SeamSettings incoming;
        try
        {
            incoming = SettingsFile.ParseImportedSettings(args[0]);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new ControlException(Reply.BadUse, $"This is not a settings file: {ex.Message}");
        }

        string[] kept = [];
        engine.ChangeSettings(s =>
        {
            kept = SettingList.KeepProtectedSettings(s, incoming);
            s.Enabled = incoming.Enabled;
            (s.Cursor, s.Edge, s.Windows, s.Games, s.Displays, s.Wallpaper, s.LockScreen, s.Sound, s.Keys, s.App, s.Rules, s.Desks) =
                (incoming.Cursor, incoming.Edge, incoming.Windows, incoming.Games, incoming.Displays, incoming.Wallpaper, incoming.LockScreen, incoming.Sound, incoming.Keys, incoming.App, incoming.Rules, incoming.Desks);
        });
        return new JsonObject { ["kept"] = CreateList(kept) };
    }

    private JsonNode QuitProgram()
    {
        quit();
        return new JsonObject { ["stopping"] = true };
    }

    public static JsonNode OpenWindow(string arguments)
    {
        string program = Path.Combine(AppContext.BaseDirectory, PipeServer.WindowProgram);
        if (!File.Exists(program))
        {
            throw new ControlException(Reply.Failed, $"{PipeServer.WindowProgram} is missing beside ScreenSeam.exe.");
        }

        Startup.StartAsUser(program, arguments);
        return new JsonObject { ["opened"] = true };
    }

    private static Panel[] SortPanels(DeskMap desk) => [.. desk.Panels.OrderBy(p => p.Desk.Middle.X).ThenBy(p => p.Desk.Middle.Y)];

    private Panel FindPanel(string name)
    {
        Panel[] ordered = SortPanels(engine.Desk);
        if (name.Equals("main", StringComparison.OrdinalIgnoreCase) && engine.Desk.Main is { } main)
        {
            return main;
        }

        if (int.TryParse(name, out int number) && number >= 1 && number <= ordered.Length)
        {
            return ordered[number - 1];
        }

        Panel[] fitting = ordered.Where(p => p.Id == name).ToArray();
        if (fitting.Length == 0)
        {
            fitting = ordered.Where(p => $"{BrandList.FindBrand(p.Maker, p.Model).Name} {p.Model}".Contains(name, StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        return fitting.Length switch
        {
            1 => fitting[0],
            0 => throw new ControlException(Reply.BadUse, $"No display matches '{name}'. Run 'seam displays'."),
            _ => throw new ControlException(Reply.BadUse, $"'{name}' matches more displays: {string.Join(", ", fitting.Select(p => p.Model))}."),
        };
    }

    private static double ParseNumber(string text, double min, double max) =>
        Setting.ParseNumber(text) is { } value && value >= min && value <= max
            ? value
            : throw new ControlException(Reply.BadUse, FormattableString.Invariant($"'{text}' is not a number from {min} to {max}."));

    private static void RequireValues(string[] args, int count, string usage)
    {
        if (args.Length != count)
        {
            throw new ControlException(Reply.BadUse, $"Usage: seam {usage}");
        }
    }

    private static JsonArray CreateList(IEnumerable<string> items) => new(items.Select(i => (JsonNode)i).ToArray());

    private static string ToCamelCase(RuleAction action) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(action.ToString());
}
