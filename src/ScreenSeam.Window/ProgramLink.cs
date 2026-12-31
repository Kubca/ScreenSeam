using System.Globalization;
using System.Text.Json.Nodes;
using ScreenSeam.Control;
using ScreenSeam.Desk;

namespace ScreenSeam.Ui;

internal sealed record DisplayItem(
    string Id, int Number, string Model, string Maker, string? Logo, bool Main, PixelArea Pixels, Area Desk, double Scale, double Hz, double MaxHz,
    PixelPoint Native, int? Year, string Connection, bool SizeGuessed, double Density, bool Placed, Dictionary<string, double> Edges)
{
    public string ShortModel => Model.Equals(Maker, StringComparison.OrdinalIgnoreCase) ? Maker : Prefix is { } prefix ? Model[prefix.Length..] : Model;

    public string Name => Model.Equals(Maker, StringComparison.OrdinalIgnoreCase) ? Maker : $"{Maker} {ShortModel}";

    private string? Prefix => new[] { Maker + " ", "DELL ", "ASUS " }.FirstOrDefault(p => Model.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}

internal sealed class ProgramLink
{
    private readonly CancellationTokenSource _closing = new();
    private int _revision = -1;

    public bool Running { get; private set; }

    public bool Tried { get; private set; }

    public JsonNode State { get; private set; } = new JsonObject();

    public DisplayItem[] Displays { get; private set; } = [];

    public int Dark { get; private set; }

    public string Picture { get; private set; } = string.Empty;

    public Dictionary<string, JsonNode> Settings { get; private set; } = [];

    public event Action? StateChanged;

    public event Action? Changed;

    public event Action<string>? Failed;

    public async void StartLink()
    {
        while (!_closing.IsCancellationRequested)
        {
            try
            {
                await foreach (JsonNode state in SeamClient.WatchStatus(_closing.Token))
                {
                    State = state;
                    bool fresh = !Running || (int)state["revision"]! != _revision;
                    Tried = true;
                    if (fresh)
                    {
                        _revision = (int)state["revision"]!;
                        await ReloadSettings();
                    }

                    Running = true;
                    StateChanged?.Invoke();
                    if (fresh)
                    {
                        Changed?.Invoke();
                    }
                }
            }
            catch (Exception ex) when (ex is ControlException || SeamClient.IsConnectionProblem(ex))
            {
            }

            if (Running || !Tried)
            {
                Running = false;
                Tried = true;
                StateChanged?.Invoke();
            }

            await Task.Delay(700);
        }
    }

    public void CloseLink() => _closing.Cancel();

    public Task<JsonNode?> SendCommand(string command, params string[] values) => TrySendCommand(null, command, values);

    public async Task<JsonNode?> TrySendCommand(string? failure, string command, params string[] values)
    {
        try
        {
            Reply reply = await SeamClient.SendCommand(command, values);
            if (reply.Ok)
            {
                return reply.Data ?? new JsonObject();
            }
        }
        catch (Exception ex) when (ex is ControlException || SeamClient.IsConnectionProblem(ex))
        {
        }

        Failed?.Invoke(App.Words[failure ?? "word.failed"]);
        return null;
    }

    public async Task SetSetting(string key, string value, string? failure = null)
    {
        if (await TrySendCommand(failure, "set", key, value) is { } done && Settings.TryGetValue(key, out JsonNode? setting))
        {
            setting["value"] = done["value"]?.DeepClone();
        }
    }

    public string[] GetChoices(string key) => Settings.GetValueOrDefault(key)?["choices"]?.AsArray().Select(c => (string)c!).ToArray() ?? [];

    public string GetText(string key) => Settings.GetValueOrDefault(key)?["value"]?.ToString() ?? string.Empty;

    public bool IsOn(string key) => Settings.GetValueOrDefault(key)?["value"] is JsonValue value && value.TryGetValue(out bool on) && on;

    public double GetNumber(string key) => Settings.GetValueOrDefault(key)?["value"] is JsonValue value && value.TryGetValue(out double number) ? number : 0;

    public static string FormatNumber(double number) => number.ToString("0.##", CultureInfo.InvariantCulture);

    private async Task ReloadSettings()
    {
        Reply settings = await SeamClient.SendCommand("get", []);
        Settings = settings.Data!["settings"]!.AsArray().ToDictionary(s => s!["key"]!.GetValue<string>(), s => s!);
        Picture = (string)(await SeamClient.SendCommand("wallpaper", [])).Data!["picture"]!;
        ReadStatus((await SeamClient.SendCommand("displays", [])).Data!);
    }

    private void ReadStatus(JsonNode data)
    {
        Dark = (int)data["dark"]!;
        Displays = ParseDisplays(data);
    }

    public static DisplayItem[] ParseDisplays(JsonNode data) => data["displays"]!.AsArray().Select(node =>
    {
        JsonNode d = node!;
        JsonNode pixels = d["pixels"]!;
        JsonNode desk = d["desk"]!;
        return new DisplayItem(
            (string)d["id"]!, (int)d["number"]!, (string)d["model"]!, (string)d["brand"]!, (bool)d["logo"]! ? (string)d["brandKey"]! : null, (bool)d["main"]!,
            new PixelArea((int)(double)pixels["x"]!, (int)(double)pixels["y"]!, (int)(double)pixels["width"]!, (int)(double)pixels["height"]!),
            Area.CreateArea(new DeskPoint((double)desk["x"]!, (double)desk["y"]!), (double)desk["width"]!, (double)desk["height"]!),
            (double)d["scale"]!, (double)d["hz"]!, (double)d["maxHz"]!, new PixelPoint((int)d["native"]!["width"]!, (int)d["native"]!["height"]!),
            (int?)d["year"], (string)d["connection"]!, d["reportedMm"] is null, (double)d["dotsPerInch"]!, (bool)d["placedByUser"]!,
            d["edges"]!.AsObject().ToDictionary(e => e.Key, e => (double)e.Value!));
    }).ToArray();
}
