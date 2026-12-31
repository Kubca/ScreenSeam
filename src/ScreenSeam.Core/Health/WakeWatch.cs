namespace ScreenSeam.Health;

public readonly record struct DisplayOutput(long Key, uint Identity, bool Lit)
{
    public bool Dark => !Lit && Identity == 0;

    public bool Nameless => Lit && Identity == 0;
}

public enum DriverRestart { Never, Later, Allowed }

public enum WakeAction { Rest, Wait, Restart, RestartDriver, Restore, Awake, GiveUp }

public sealed class WakeWatch
{
    public const long PatienceMs = 4_000;
    public const long BetweenTriesMs = 8_000;
    public const long ForgetTriesMs = 600_000;
    public const int Tries = 3;

    private enum Phase { Calm, Suspicious, Restarting, RestartingDriver, Restoring }

    private readonly HashSet<long> _worked = [];
    private readonly List<long> _tries = [];
    private Phase _phase;
    private long _until;
    private long? _driverRestarted;
    private long? _hopeless;
    private long? _misplaced;

    public long Target { get; private set; }

    public void RememberOutputs(IReadOnlyCollection<DisplayOutput> sockets)
    {
        foreach (DisplayOutput socket in sockets)
        {
            if (socket is { Lit: true, Identity: not 0 })
            {
                _worked.Add(socket.Key);
                _hopeless = _hopeless == socket.Key ? null : _hopeless;
            }

            if (socket.Nameless && _worked.Contains(socket.Key))
            {
                _misplaced = socket.Key;
            }
        }
    }

    public WakeAction CheckOutputs(IReadOnlyCollection<DisplayOutput> sockets, long now, DriverRestart driver = DriverRestart.Allowed)
    {
        RememberOutputs(sockets);
        DisplayOutput target = default;
        DisplayOutput mute = default;
        DisplayOutput nameless = default;
        foreach (DisplayOutput socket in sockets)
        {
            if (socket.Key == Target)
            {
                target = socket;
            }

            if (socket.Dark && _worked.Contains(socket.Key))
            {
                mute = socket;
            }

            if (socket.Nameless && _worked.Contains(socket.Key))
            {
                nameless = socket;
            }
        }

        if (_phase == Phase.RestartingDriver && target.Identity != 0)
        {
            _phase = Phase.Restarting;
            return WakeAction.Wait;
        }

        if (_phase == Phase.Restarting && target.Identity != 0)
        {
            _misplaced = null;
            _phase = Phase.Restoring;
            return WakeAction.Restore;
        }

        if (_phase == Phase.Restoring && target is { Lit: true, Identity: not 0 })
        {
            _phase = Phase.Calm;
            return WakeAction.Awake;
        }

        if (_phase is Phase.Calm or Phase.Suspicious && _misplaced is { } found && sockets.Any(s => s.Key == found && s.Identity != 0))
        {
            _misplaced = null;
            _phase = Phase.Restarting;
            _until = now + BetweenTriesMs;
            Target = found;
            return WakeAction.Wait;
        }

        if (mute == default && nameless != default)
        {
            return CheckNameless(nameless.Key, now, driver);
        }

        if (mute == default)
        {
            bool still = _phase is Phase.Restarting or Phase.RestartingDriver or Phase.Restoring && now < _until;
            _phase = still ? _phase : Phase.Calm;
            return still ? WakeAction.Wait : WakeAction.Rest;
        }

        if (_phase == Phase.Calm)
        {
            _phase = Phase.Suspicious;
            _until = now + PatienceMs;
        }

        if (now < _until)
        {
            return WakeAction.Wait;
        }

        _tries.RemoveAll(t => now - t > ForgetTriesMs);
        if (_tries.Count >= Tries)
        {
            _phase = Phase.Calm;
            return WakeAction.GiveUp;
        }

        _tries.Add(now);
        _until = now + BetweenTriesMs;
        _phase = Phase.Restarting;
        Target = mute.Key;
        return WakeAction.Restart;
    }

    private WakeAction CheckNameless(long key, long now, DriverRestart driver)
    {
        bool possible = driver != DriverRestart.Never && (_driverRestarted is not { } last || now - last > ForgetTriesMs);
        if (_hopeless == key && !possible)
        {
            return WakeAction.Rest;
        }

        if (_phase == Phase.Calm)
        {
            _phase = Phase.Suspicious;
            _until = now + PatienceMs;
        }

        if (now < _until || (possible && driver == DriverRestart.Later))
        {
            return WakeAction.Wait;
        }

        if (!possible)
        {
            _phase = Phase.Calm;
            _hopeless = key;
            return WakeAction.GiveUp;
        }

        _driverRestarted = now;
        _until = now + BetweenTriesMs;
        _phase = Phase.RestartingDriver;
        Target = key;
        return WakeAction.RestartDriver;
    }
}
