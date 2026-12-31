namespace ScreenSeam.Health;

public sealed class DisplayReturnWatch
{
    public const long ForgetMs = 60_000;

    private readonly object _gate = new();
    private string _arrangement = string.Empty;
    private int _count;
    private int _lowest = int.MaxValue;
    private bool _noticed;
    private long _grown;

    public void ReportDisplayCount(int count)
    {
        lock (_gate)
        {
            if (count < _count)
            {
                _noticed = true;
                _lowest = Math.Min(_lowest, count);
            }
        }
    }

    public bool? CheckDisplays(string arrangement, int count, bool known, long now)
    {
        lock (_gate)
        {
            if (arrangement == _arrangement && !_noticed)
            {
                return null;
            }

            bool first = _count == 0;
            if (count < _count)
            {
                _lowest = Math.Min(_lowest, count);
            }
            else if (count > _count)
            {
                _lowest = Math.Min(_lowest, _count);
                _grown = now;
            }
            else if (_lowest != int.MaxValue && !_noticed && now - _grown > ForgetMs)
            {
                _lowest = int.MaxValue;
            }

            bool back = !first && known && count > _lowest;
            if (first || back)
            {
                _lowest = int.MaxValue;
            }

            _noticed = false;
            _arrangement = arrangement;
            _count = count;
            return back;
        }
    }
}
