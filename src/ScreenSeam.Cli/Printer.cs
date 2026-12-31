using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ScreenSeam.Cli;

internal static class Printer
{
    public static void PrintResult(string command, JsonNode data, TextWriter to)
    {
        switch (command)
        {
            case "displays" or "move" or "size" or "place" or "replan":
                foreach (JsonNode? display in data["displays"]!.AsArray())
                {
                    JsonNode d = display!;
                    JsonNode desk = d["desk"]!;
                    JsonNode pixels = d["pixels"]!;
                    to.WriteLine($"{d["number"]}  {GetFullName(d)}{((bool)d["main"]! ? "  (main)" : string.Empty)}");
                    to.WriteLine(FormatInvariant($"   {pixels["width"]} x {pixels["height"]}, {(double)d["scale"]!:P0}, {d["hz"]} Hz, {d["connection"]}"));
                    to.WriteLine(FormatInvariant($"   on the desk {desk["width"]} x {desk["height"]} mm at {desk["x"]}, {desk["y"]}"));
                }

                if ((int)data["dark"]! > 0)
                {
                    to.WriteLine($"{data["dark"]} connected but black. 'seam wake' restarts it.");
                }

                break;
            case "get" when data["settings"] is JsonArray settings:
                PrintTable(settings.Select(s => new[]
                {
                    FormatValue(s!["key"]), FormatValue(s["value"]),
                    s["choices"] is JsonArray choices ? string.Join('|', choices.Select(FormatValue)) : s["max"] is { } max ? $"{s["min"]}-{max}" : string.Empty,
                    FormatValue(s["meaning"]),
                }), to);
                break;
            case "commands":
                PrintTable(data["commands"]!.AsArray().Select(c => new[] { FormatValue(c!["usage"]), FormatValue(c["meaning"]) }), to);
                break;
            case "history":
                PrintTable(data["events"]!.AsArray().Select(e => new[] { FormatValue(e!["at"]), FormatValue(e["kind"]), FormatValue(e["detail"]) }), to);
                break;
            case "log":
                foreach (JsonNode? line in data["lines"]!.AsArray())
                {
                    to.WriteLine(FormatValue(line));
                }

                break;
            case "rules" or "rule-add" or "rule-remove":
                JsonArray rules = data["rules"]!.AsArray();
                if (rules.Count == 0)
                {
                    to.WriteLine("No rules.");
                }

                PrintTable(rules.Select(r => new[] { FormatValue(r!["program"]), FormatValue(r["action"]), (bool)r["enabled"]! ? string.Empty : "off" }), to);
                break;
            case "brightness":
                PrintTable(data["displays"]!.AsArray().Select(d => new[] { FormatValue(d!["model"]), d["brightness"] is { } level ? $"{level} %" : "not supported" }), to);
                break;
            default:
                PrintTable(data.AsObject().Where(p => p.Value is not null).Select(p => new[] { p.Key, FormatValue(p.Value) }), to);
                break;
        }
    }

    private static string GetFullName(JsonNode display)
    {
        string brand = FormatValue(display["brand"]);
        string model = FormatValue(display["model"]);
        return model.StartsWith(brand, StringComparison.OrdinalIgnoreCase) ? model : $"{brand} {model}";
    }

    private static string FormatInvariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string FormatValue(JsonNode? node) => node switch
    {
        null => string.Empty,
        JsonArray list => list.Count == 0 ? "none" : string.Join(", ", list.Select(FormatValue)),
        JsonValue value when value.GetValueKind() is JsonValueKind.True => "on",
        JsonValue value when value.GetValueKind() is JsonValueKind.False => "off",
        JsonValue value when value.TryGetValue(out string? text) => text,
        _ => node.ToJsonString(),
    };

    private static void PrintTable(IEnumerable<string[]> rows, TextWriter to)
    {
        string[][] all = rows.ToArray();
        if (all.Length == 0)
        {
            return;
        }

        int[] widths = Enumerable.Range(0, all[0].Length).Select(c => Math.Min(40, all.Max(r => r[c].Length))).ToArray();
        foreach (string[] row in all)
        {
            to.WriteLine(string.Join("  ", row.Select((cell, c) => c == row.Length - 1 ? cell : cell.PadRight(widths[c]))).TrimEnd());
        }
    }
}
