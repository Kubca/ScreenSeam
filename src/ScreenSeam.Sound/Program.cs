using System.Text.Json;
using System.Text.Json.Nodes;
using ScreenSeam.Control;
using ScreenSeam.Settings;
using ScreenSeam.Sound;

using var only = new Mutex(true, @"Local\ScreenSeamSound", out bool first);
if (!first)
{
    return 0;
}

string file = Path.Combine(SettingsFile.UserFolder, "sound.json");
Dictionary<string, string> kept = ReadKept();
var keepers = new Dictionary<string, SoundKeeper>();
ISoundMixer[] mixers = [new WindowsMixer(), new SonarMixer()];
string reported = string.Empty;

try
{
    await foreach (JsonNode state in SeamClient.WatchStatus(CancellationToken.None))
    {
        if (state["sound"] is null || !(bool)state["sound"]!)
        {
            return 0;
        }

        foreach (ISoundMixer mixer in mixers)
        {
            await CheckMixer(mixer);
        }

        Dictionary<string, string> now = keepers.Where(k => k.Value.Kept.Length > 0).ToDictionary(k => k.Key, k => k.Value.Kept);
        if (now.Count != kept.Count || now.Any(k => kept.GetValueOrDefault(k.Key) != k.Value))
        {
            kept = now;
            File.WriteAllText(file, JsonSerializer.Serialize(kept));
        }

        string names = string.Join(", ", kept.Values.Distinct());
        if (names != reported)
        {
            reported = names;
            await SeamClient.SendCommand("sound-kept", [names]);
        }
    }
}
catch (Exception ex) when (ex is ControlException || SeamClient.IsConnectionProblem(ex))
{
}

return 0;

async Task CheckMixer(ISoundMixer mixer)
{
    try
    {
        if (await mixer.ReadChannels() is not { } channels)
        {
            return;
        }

        foreach ((string channel, string current) in channels.Current)
        {
            if (!keepers.TryGetValue(channel, out SoundKeeper? keeper))
            {
                keepers[channel] = keeper = new SoundKeeper(kept.GetValueOrDefault(channel) ?? string.Empty, Environment.TickCount64);
            }

            if (keeper.CheckOutputs(channels.Outputs, current, Environment.TickCount64) is { } wanted)
            {
                await mixer.SetOutput(channel, wanted);
                await SeamClient.SendCommand("sound-back", [keeper.Kept]);
            }
        }
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException or KeyNotFoundException or FormatException)
    {
        mixer.Forget();
    }
}

Dictionary<string, string> ReadKept()
{
    try
    {
        return File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? [] : [];
    }
    catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
    {
        return [];
    }
}
