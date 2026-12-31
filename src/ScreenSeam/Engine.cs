using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using ScreenSeam.Desk;
using ScreenSeam.Displays;
using ScreenSeam.Health;
using ScreenSeam.Motion;
using ScreenSeam.Mouse;
using ScreenSeam.Settings;
using ScreenSeam.Windows;

namespace ScreenSeam;

internal sealed class Engine : IDisposable
{
    private readonly object _gate = new();
    private readonly SettingsFile _file;
    private readonly MouseHook _mouseHook;
    private readonly WindowDragger _windowDragger;
    private readonly WindowRestorer _windowRestorer;
    private readonly DisplayWaker _displayWaker;
    private readonly FlyoutScaler _flyoutScaler;
    private readonly History _history;
    private readonly Thread _watchThread;
    private readonly ManualResetEventSlim _closing = new();
    private readonly List<Channel<bool>> _followers = [];

    private SeamSettings _settings;
    private DeskMap _desk = DeskMap.Empty;
    private ProgramState _state;
    private bool _locked;
    private string _antiCheat = string.Empty;
    private volatile bool _newProgram;
    private string[] _rivals = [];
    private string _program = string.Empty;
    private bool _outOfReach;
    private int _revision;
    private string[] _busyKeys = [];
    private string _soundKept = string.Empty;
    private readonly HelperStart _wallpaper = new("--wallpaper");
    private readonly HelperStart _lockScreen = new("--lock-screen");
    private int _soundRest;

    public Engine(LogFile log, SettingsFile file)
    {
        Log = log;
        _file = file;
        _settings = file.LoadSettings(out string? problem);
        log.Detailed = _settings.App.DetailedLog;
        if (problem is not null)
        {
            log.WriteWarning($"Settings: {problem}");
        }

        _history = new History(file.Folder);
        _mouseHook = new MouseHook(log);
        _windowDragger = new WindowDragger(log);
        _windowRestorer = new WindowRestorer(AddHistory);
        _displayWaker = new DisplayWaker(log, AddHistory);
        _flyoutScaler = new FlyoutScaler(log);
        Brightness = new DisplayBrightness(log);

        int forgotten = WindowCloak.ShowForgottenWindows();
        if (forgotten > 0)
        {
            log.WriteWarning($"Windows: revealed {forgotten} window(s) left invisible by the previous run.");
        }

        ReadDisplays(false);
        AddHistory("started", string.Empty);
        _watchThread = new Thread(WatchSystem) { IsBackground = true, Name = "Watcher" };
        _watchThread.Start();
    }

    public LogFile Log { get; }

    public DisplayBrightness Brightness { get; }

    public event Action? Changed;

    public SeamSettings Settings
    {
        get
        {
            lock (_gate)
            {
                return _settings;
            }
        }
    }

    public DeskMap Desk
    {
        get
        {
            lock (_gate)
            {
                return _desk;
            }
        }
    }

    public ProgramState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public HistoryEvent[] GetHistory(int count) => _history.GetLatest(count);

    public JsonObject GetStatus()
    {
        lock (_gate)
        {
            return new JsonObject
            {
                ["version"] = typeof(Engine).Assembly.GetName().Version!.ToString(3),
                ["enabled"] = _settings.Enabled,
                ["working"] = _state.Mouse && _mouseHook.Attached,
                ["windows"] = _state.Windows,
                ["reason"] = _state.Mouse && _outOfReach ? "administrator:" + _program : _state.Reason,
                ["program"] = _program,
                ["administrator"] = Startup.Elevated,
                ["displays"] = _desk.Panels.Length,
                ["crossings"] = _mouseHook.Crossings,
                ["slowestMicroseconds"] = Math.Round(_mouseHook.SlowestMicroseconds),
                ["rivals"] = new JsonArray(_rivals.Select(r => (JsonNode)r).ToArray()),
                ["sound"] = _settings.Sound.Keep,
                ["soundKept"] = _soundKept,
                ["lockScreenPossible"] = LockScreenTask.Possible,
                ["busyKeys"] = new JsonArray(_busyKeys.Select(k => (JsonNode)k).ToArray()),
                ["revision"] = _revision,
            };
        }
    }

    public string SoundKept
    {
        set
        {
            lock (_gate)
            {
                _soundKept = value;
            }

            NotifyChanged();
        }
    }

    public void SetBusyKeys(string[] keys)
    {
        lock (_gate)
        {
            if (_busyKeys.SequenceEqual(keys))
            {
                return;
            }

            _busyKeys = keys;
        }

        NotifyChanged();
    }

    public void ChangeSettings(Action<SeamSettings> change)
    {
        lock (_gate)
        {
            SeamSettings next = SettingsFile.ParseSettings(SettingsFile.ToJson(_settings));
            change(next);
            _file.SaveSettings(next);
            _settings = next;
            Log.Detailed = next.App.DetailedLog;
        }

        ReadDisplays(true);
    }

    public void ReadDisplays(bool sameDisplays)
    {
        List<Panel> found = DisplayReader.ReadDisplays();
        lock (_gate)
        {
            string before = _desk.Key;
            var map = new DeskMap(found);
            _desk = DeskPlanner.CreateDesk(found, _settings.Desks.GetValueOrDefault(map.Key));
            if (!sameDisplays || _desk.Key != before)
            {
                Log.WriteInfo($"Displays: {string.Join(", ", _desk.Panels.Select(p => $"{p.Model} {p.Pixels.Width}x{p.Pixels.Height} at {p.Scale:P0}"))}");
            }

            _mouseHook.SetPilot(new CursorPilot(_desk, _settings.ToCursorOptions(_desk)));
            _windowDragger.SetOptions(_desk, _settings.Windows);
        }

        UpdateState();
        NotifyChanged();
    }

    public void SetLocked(bool locked)
    {
        lock (_gate)
        {
            _locked = locked;
        }

        UpdateState();
        if (!locked)
        {
            RefreshDisplays();
        }
    }

    public void RefreshDisplays()
    {
        _displayWaker.StartWatching();
        _mouseHook.AttachAgain();
    }

    public void OnDisplaysChanged()
    {
        _displayWaker.StartWatching();
        _windowRestorer.OnDisplaysChanged();
        Brightness.ClearValues();
    }

    public void OnWindowDragged(nint window)
    {
        if (State.Windows && (Native.GetWindowLong(window, Native.GWL_STYLE) & unchecked((nint)0x40000000)) == 0)
        {
            _windowDragger.StartDrag(window);
        }
    }

    public (int Dark, int Woken) WakeDisplays() => _displayWaker.WakeDisplays();

    public string SendWindow(Func<Panel, Panel> choose) => WindowSender.SendWindow(Desk, Settings.Windows, choose);

    public void UpdateState()
    {
        nint front = Native.GetForegroundWindow();
        string program = Native.GetProgramName(front);
        bool changed;
        lock (_gate)
        {
            var scene = new ScreenState(program, SystemState.IsFullScreenGame(), SystemState.IsBorderless(front), _antiCheat, _locked, MouseHook.IsCursorClipped());
            ProgramState next = ProgramState.GetProgramState(_settings, scene);
            bool outOfReach = SystemState.IsOutOfReach(front);
            changed = next != _state || outOfReach != _outOfReach;
            if (next.Mouse != _state.Mouse && next.Reason is not ("off" or "locked" or "held") && _state.Reason is not (null or "off" or "locked" or "held"))
            {
                AddHistory(next.Mouse ? "resumed" : "paused", next.Mouse ? string.Empty : next.Reason);
            }

            if (next != _state)
            {
                Log.WriteDetail($"State: {next.Reason}, in front {program}");
            }

            _newProgram |= program != _program;
            _program = program;
            _state = next;
            _outOfReach = outOfReach;
            _mouseHook.SetAttached(next.Mouse);
        }

        if (changed)
        {
            NotifyChanged();
        }
    }

    public async IAsyncEnumerable<JsonNode> WatchStatus([EnumeratorCancellation] CancellationToken stop)
    {
        var news = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        lock (_followers)
        {
            _followers.Add(news);
        }

        try
        {
            yield return GetStatus();
            while (!stop.IsCancellationRequested)
            {
                await Task.WhenAny(news.Reader.WaitToReadAsync(stop).AsTask(), Task.Delay(2000, stop)).ConfigureAwait(false);
                news.Reader.TryRead(out _);
                yield return GetStatus();
            }
        }
        finally
        {
            lock (_followers)
            {
                _followers.Remove(news);
            }
        }
    }

    private void NotifyChanged()
    {
        Interlocked.Increment(ref _revision);
        lock (_followers)
        {
            _followers.ForEach(f => f.Writer.TryWrite(true));
        }

        Changed?.Invoke();
    }

    public void AddHistory(string kind, string detail)
    {
        Log.WriteInfo($"Event: {kind} {detail}".TrimEnd());
        _history.AddEvent(kind, detail);
    }

    private void WatchSystem()
    {
        string layout = GetLayout();
        Dictionary<string, string> present = Desk.Panels.ToDictionary(p => p.Id, p => p.Model);
        bool unsettled = false;
        long tick = 0;
        long events = 0;
        Native.GetCursorPos(out Native.POINT cursor);
        int silent = 0;

        while (!_closing.Wait(1000))
        {
            try
            {
                string now = GetLayout();
                if (now != layout)
                {
                    layout = now;
                    unsettled = true;
                }
                else if (unsettled && now.Length > 0)
                {
                    unsettled = false;
                    ReadDisplays(false);
                    Dictionary<string, string> current = Desk.Panels.ToDictionary(p => p.Id, p => p.Model);
                    foreach ((string id, string model) in present.Where(p => !current.ContainsKey(p.Key)))
                    {
                        AddHistory("display-left", model);
                    }

                    foreach ((string id, string model) in current.Where(p => !present.ContainsKey(p.Key)))
                    {
                        AddHistory("display-back", model);
                    }

                    present = current;
                }

                if (tick++ % 3 == 0 || _newProgram)
                {
                    _newProgram = false;
                    (string antiCheat, string[] rivals) = SystemState.FindPrograms(Settings.Games);
                    bool different;
                    lock (_gate)
                    {
                        different = !rivals.SequenceEqual(_rivals);
                        _antiCheat = antiCheat;
                        _rivals = rivals;
                    }

                    if (different)
                    {
                        NotifyChanged();
                    }
                }

                UpdateState();
                SeamSettings settings = Settings;
                ProgramState state = State;
                bool mayTouch = settings.Enabled && !state.InGame;
                _windowRestorer.CheckWindows(mayTouch && settings.Windows.Restore && !unsettled && state.Reason != "locked");
                DriverRestart driver = !settings.Displays.RestartDriver ? DriverRestart.Never : state.Reason == "locked" ? DriverRestart.Later : DriverRestart.Allowed;
                _displayWaker.CheckDisplays(mayTouch && settings.Displays.Wake, driver);
                if (!unsettled && !state.InGame && state.Reason != "locked")
                {
                    CheckPictures(settings);
                }

                CheckSound(settings.Sound.Keep);
                if (mayTouch && !unsettled && state.Reason != "locked")
                {
                    _flyoutScaler.CheckFlyouts();
                }

                Native.GetCursorPos(out Native.POINT place);
                bool moved = place.X != cursor.X || place.Y != cursor.Y;
                silent = state.Mouse && !_outOfReach && moved && _mouseHook.Events == events ? silent + 1 : 0;
                cursor = place;
                events = _mouseHook.Events;
                if (silent >= 2)
                {
                    silent = 0;
                    Log.WriteWarning("Mouse: Windows stopped reporting movements, connecting again.");
                    _mouseHook.AttachAgain();
                }
            }
            catch (Exception ex)
            {
                Log.WriteWarning($"Watcher: {ex.Message}");
            }
        }
    }

    private void CheckPictures(SeamSettings settings)
    {
        string desk = string.Join(' ', Desk.Panels.Select(p => $"{p.Pixels} {p.Desk} {p.Main}"));
        _wallpaper.CheckState(settings.Wallpaper.Picture.Length == 0 ? string.Empty : $"{settings.Wallpaper.Picture} {desk}");
        _lockScreen.CheckState(settings.LockScreen.AllDisplays ? $"{settings.LockScreen.MainToo} {desk} {SystemState.ReadWallpaperTime()}" : string.Empty);
    }

    private void CheckSound(bool wanted)
    {
        const string program = "ScreenSeamSound.exe";
        const int restSeconds = 20;
        if (!wanted)
        {
            _soundKept = string.Empty;
            _soundRest = 0;
        }
        else if (--_soundRest < 0)
        {
            _soundRest = restSeconds;
            if (Mutex.TryOpenExisting(@"Local\ScreenSeamSound", out Mutex? running))
            {
                running.Dispose();
            }
            else
            {
                Startup.StartAsUser(Path.Combine(AppContext.BaseDirectory, program), string.Empty);
            }
        }
    }

    private static unsafe string GetLayout()
    {
        var text = new System.Text.StringBuilder();
        Native.EnumMonitorsCallback each = (monitor, _, area, _) =>
        {
            Native.GetDpiForMonitor(monitor, 0, out uint dpi, out _);
            text.Append($"{area->Left},{area->Top},{area->Right},{area->Bottom},{dpi} ");
            return true;
        };
        Native.EnumDisplayMonitors(0, 0, each, 0);
        GC.KeepAlive(each);
        return text.ToString();
    }

    public void Dispose()
    {
        _closing.Set();
        _mouseHook.Dispose();
        _windowDragger.Dispose();
        _watchThread.Join(1500);
    }
}
