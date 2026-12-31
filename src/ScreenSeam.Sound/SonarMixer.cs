using System.Text.Json.Nodes;

namespace ScreenSeam.Sound;

internal sealed class SonarMixer : ISoundMixer
{
    private const string Prefix = "sonar.";
    private const int RestLooks = 15;

    private static readonly string Settings = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SteelSeries", "SteelSeries Engine 3", "coreProps.json");

    private readonly HttpClient _http = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false, ServerCertificateCustomValidationCallback = (request, _, _, _) => request.RequestUri!.IsLoopback })
    {
        Timeout = TimeSpan.FromSeconds(5),
    };

    private readonly WindowsMixer _windows = new();
    private string? _address;
    private int _rest;

    public async Task<SoundChannels?> ReadChannels()
    {
        if (_rest > 0)
        {
            _rest--;
            return null;
        }

        _address ??= await FindSonar();
        if (_address is null)
        {
            _rest = RestLooks;
            return null;
        }

        if ((await _http.GetStringAsync(_address + "/mode/")).Trim('"') != "classic")
        {
            return null;
        }

        HashSet<string> displays = _windows.ReadOutputs().Where(o => o.Display).Select(o => o.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        SoundOutput[] outputs = (await ReadList("/audioDevices"))
            .Where(d => (string?)d["dataFlow"] == "render" && (string?)d["state"] == "active")
            .Select(d => new SoundOutput((string)d["id"]!, (string)d["friendlyName"]!, displays.Contains((string)d["id"]!))).ToArray();
        Dictionary<string, string> current = (await ReadList("/classicRedirections"))
            .Where(r => (string?)r["id"] is "game" or "chat" or "media" or "aux")
            .ToDictionary(r => Prefix + (string)r["id"]!, r => (string?)r["deviceId"] ?? string.Empty);
        return new SoundChannels(outputs, current);
    }

    public async Task SetOutput(string channel, string output)
    {
        using HttpResponseMessage answer = await _http.PutAsync($"{_address}/classicRedirections/{channel[Prefix.Length..]}/deviceId/{Uri.EscapeDataString(output)}", null);
        answer.EnsureSuccessStatusCode();
    }

    public void Forget()
    {
        _address = null;
        _rest = RestLooks;
    }

    private async Task<string?> FindSonar()
    {
        if (!File.Exists(Settings) || (string?)JsonNode.Parse(await File.ReadAllTextAsync(Settings))!["ggEncryptedAddress"] is not { } core || !IsHere("https://" + core))
        {
            return null;
        }

        JsonNode apps = JsonNode.Parse(await _http.GetStringAsync($"https://{core}/subApps"))!;
        string? address = (string?)apps["subApps"]?["sonar"]?["metadata"]?["webServerAddress"];
        return address is { Length: > 0 } && IsHere(address) ? address : null;
    }

    private async Task<JsonNode[]> ReadList(string path) => JsonNode.Parse(await _http.GetStringAsync(_address + path))!.AsArray().Select(n => n!).ToArray();

    private static bool IsHere(string address) => Uri.TryCreate(address, UriKind.Absolute, out Uri? place) && place.IsLoopback;
}
