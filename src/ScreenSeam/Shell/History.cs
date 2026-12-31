using System.Text.Json;
using ScreenSeam.Control;

namespace ScreenSeam;

internal sealed record HistoryEvent(DateTime At, string Kind, string Detail);

internal sealed class History(string folder)
{
    private const int Keep = 200;

    private readonly string _path = Path.Combine(folder, "history.json");
    private readonly List<HistoryEvent> _all = LoadEvents(Path.Combine(folder, "history.json"));

    public void AddEvent(string kind, string detail)
    {
        lock (_all)
        {
            _all.Add(new HistoryEvent(DateTime.Now, kind, detail));
            if (_all.Count > Keep)
            {
                _all.RemoveRange(0, _all.Count - Keep);
            }

            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(_path, JsonSerializer.Serialize(_all, ControlPipe.Json));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public HistoryEvent[] GetLatest(int count)
    {
        lock (_all)
        {
            return _all.AsEnumerable().Reverse().Take(count).ToArray();
        }
    }

    private static List<HistoryEvent> LoadEvents(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<List<HistoryEvent>>(File.ReadAllText(path), ControlPipe.Json) ?? [] : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }
}
