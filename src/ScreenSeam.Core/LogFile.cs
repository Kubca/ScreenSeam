using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace ScreenSeam;

public sealed class LogFile : IDisposable
{
    private const int KeepDays = 7;
    private const long LargestFile = 5_000_000;

    private readonly BlockingCollection<string> _waiting = new(4096);
    private readonly LinkedList<string> _latest = new();
    private readonly Thread _writer;
    private readonly string _folder;

    public LogFile(string folder)
    {
        _folder = Path.Combine(folder, "logs");
        _writer = new Thread(WriteLines) { IsBackground = true, Name = "Journal" };
        _writer.Start();
    }

    public bool Detailed { get; set; }

    public void WriteInfo(string text) => AddLine(' ', text);

    public void WriteWarning(string text) => AddLine('!', text);

    public void WriteDetail(string text)
    {
        if (Detailed)
        {
            AddLine('.', text);
        }
    }

    public string[] ReadLatest(int count)
    {
        lock (_latest)
        {
            return _latest.Skip(Math.Max(0, _latest.Count - count)).ToArray();
        }
    }

    private void AddLine(char mark, string text)
    {
        string line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {mark} {text.ReplaceLineEndings(" ")}");
        lock (_latest)
        {
            _latest.AddLast(line);
            if (_latest.Count > 1000)
            {
                _latest.RemoveFirst();
            }
        }

        if (!_waiting.IsAddingCompleted)
        {
            _waiting.TryAdd(line);
        }
    }

    private void WriteLines()
    {
        try
        {
            Directory.CreateDirectory(_folder);
            foreach (string old in Directory.GetFiles(_folder, "*.log").Where(f => File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-KeepDays)))
            {
                File.Delete(old);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        var batch = new StringBuilder();
        foreach (string first in _waiting.GetConsumingEnumerable())
        {
            batch.Clear().AppendLine(first);
            while (_waiting.TryTake(out string? next))
            {
                batch.AppendLine(next);
            }

            try
            {
                var file = new FileInfo(Path.Combine(_folder, $"{DateTime.Now:yyyy-MM-dd}.log"));
                if (!file.Exists || file.Length < LargestFile)
                {
                    File.AppendAllText(file.FullName, batch.ToString());
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public void Dispose()
    {
        _waiting.CompleteAdding();
        _writer.Join(1500);
    }
}
