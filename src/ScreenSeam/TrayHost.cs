using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ScreenSeam.Control;
using ScreenSeam.Desk;
using ScreenSeam.Displays;
using ScreenSeam.Health;
using ScreenSeam.Settings;

namespace ScreenSeam;

internal sealed unsafe class TrayHost
{
    private const uint TrayMessage = Native.WM_APP + 10;
    private const uint QuitMessage = Native.WM_APP + 11;
    private const uint RefreshMessage = Native.WM_APP + 12;
    private const nint SettleTimer = 1;
    private const uint IconNumber = 1;
    private const uint AddIcon = 0;
    private const uint ChangeIcon = 1;
    private const uint DeleteIcon = 2;
    private const uint SetIconVersion = 4;

    private static TrayHost? s_host;

    private readonly Engine _engine;
    private readonly string _windowFile;
    private readonly uint _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private readonly List<nint> _watchers = [];
    private readonly Dictionary<int, string> _keys = [];
    private WindowEvent? _onWindowEvent;
    private nint _window;
    private nint _icon;
    private bool _iconShown;
    private string _iconLook = string.Empty;
    private string _keysSet = "\0";
    private TrayPanel? _panel;
    private long _panelClosed;

    public TrayHost(Engine engine, string folder)
    {
        _engine = engine;
        _windowFile = Path.Combine(folder, "tray.txt");
        s_host = this;
        RegisterWindowClass("ScreenSeam.Host", &OnHostMessage);
        RegisterWindowClass("ScreenSeam.Panel", &OnPanelMessage);
        _window = Native.CreateWindowExW(Native.WS_EX_TOOLWINDOW, "ScreenSeam.Host", "ScreenSeam", Native.WS_POPUP, 0, 0, 0, 0, 0, 0, Native.GetModuleHandleW(null), 0);
        WTSRegisterSessionNotification(_window, 0);

        ChangeWindowMessageFilterEx(_window, _taskbarCreated, 1, 0);

        _onWindowEvent = OnWindowEvent;
        const uint foreground = 3, moveStart = 10, outOfProcess = 0;
        _watchers.Add(SetWinEventHook(foreground, foreground, 0, _onWindowEvent, 0, 0, outOfProcess));
        _watchers.Add(SetWinEventHook(moveStart, moveStart, 0, _onWindowEvent, 0, 0, outOfProcess));
        engine.Changed += () => Native.PostMessageW(_window, RefreshMessage, 0, 0);
        RemoveForgottenIcon();
        RefreshIcon();
    }

    public Commands? Commands { get; set; }

    public static void RemoveIcon() => s_host?.SetIconVisible(false);

    public void Quit() => Native.PostMessageW(_window, QuitMessage, 0, 0);

    public void Run()
    {
        while (Native.GetMessageW(out Native.MSG message, 0, 0, 0) > 0)
        {
            Native.TranslateMessage(message);
            Native.DispatchMessageW(message);
        }

        _panel?.Dispose();
        _watchers.ForEach(w => UnhookWinEvent(w));
        SetIconVisible(false);
        GC.KeepAlive(_onWindowEvent);
    }

    private Words Words => Words.SelectLanguage(_engine.Settings.App.Language, GetWindowsLanguage());

    private static string GetWindowsLanguage()
    {
        char* name = stackalloc char[85];
        int length = LCIDToLocaleName(GetUserDefaultUILanguage(), name, 85, 0);
        return length > 2 ? new string(name, 0, 2) : "en";
    }

    private nint? OnMessage(uint message, nint w, nint l)
    {
        if (message == _taskbarCreated)
        {
            _iconShown = false;
            RefreshIcon();
            return 0;
        }

        switch (message)
        {
            case TrayMessage:
                OnIcon((uint)(l & 0xFFFF));
                return 0;
            case RefreshMessage:
                RefreshIcon();
                return 0;
            case QuitMessage:
                PostQuitMessage(0);
                return 0;
            case Native.WM_ENDSESSION when w != 0:
                PostQuitMessage(0);
                return 0;
            case Native.WM_DISPLAYCHANGE:
                _engine.OnDisplaysChanged();
                return 0;
            case Native.WM_SETTINGCHANGE:
                RefreshIcon();
                return 0;
            case Native.WM_POWERBROADCAST when w is 7 or 18:
                SetTimer(_window, SettleTimer, 1500, 0);
                return 1;
            case Native.WM_TIMER when w == SettleTimer:
                KillTimer(_window, SettleTimer);
                _engine.Log.WriteInfo("The computer woke up");
                _engine.RefreshDisplays();
                return 0;
            case Native.WM_WTSSESSION_CHANGE:
                const int locked = 7, unlocked = 8, disconnected = 4, connected = 3;
                if (w is locked or disconnected)
                {
                    _engine.SetLocked(true);
                }
                else if (w is unlocked or connected)
                {
                    _engine.SetLocked(false);
                }

                return 0;
            case Native.WM_HOTKEY when _keys.TryGetValue((int)w, out string? command):
                RunCommand(command);
                return 0;
            default:
                return null;
        }
    }

    private void OnWindowEvent(nint hook, uint kind, nint window, int item, int child, uint thread, uint time)
    {
        if (window == 0 || item != 0)
        {
            return;
        }

        if (kind == 3)
        {
            _engine.UpdateState();
        }
        else
        {
            _engine.OnWindowDragged(window);
        }
    }

    private void OnIcon(uint action)
    {
        const uint select = 0x0400, keySelect = 0x0401, contextMenu = 0x007B;
        switch (action)
        {
            case select or keySelect:
                RunCommand("show");
                break;
            case contextMenu:
                if (Environment.TickCount64 - _panelClosed > 250)
                {
                    OpenPanel();
                }

                break;
        }
    }

    private void OpenPanel()
    {
        Words words = Words;
        bool dark = DisplayWaker.ReadOutputs().Exists(s => s.Dark);
        if (NeedsPlainMenu())
        {
            ShowPlainMenu(words, dark);
            return;
        }

        _panel?.Dispose();
        var id = new IconId { Size = sizeof(IconId), Window = _window, Id = IconNumber };
        if (Shell_NotifyIconGetRect(id, out Native.RECT icon) != 0)
        {
            Native.GetCursorPos(out Native.POINT at);
            icon = new Native.RECT { Left = at.X, Top = at.Y, Right = at.X + 1, Bottom = at.Y + 1 };
        }

        _panel = new TrayPanel(_engine, words, IsDark(_engine.Settings.App.Look, "AppsUseLightTheme"), icon, dark, RunCommand);
        _panel.ShowPanel();
    }

    private void ShowPlainMenu(Words words, bool dark)
    {
        var items = new List<(string Command, string Text)>
        {
            (_engine.Settings.Enabled ? "off" : "on", words[_engine.Settings.Enabled ? "tray.off" : "tray.on"]),
            ("show", words["tray.open"]), ("identify", words["tray.identify"]),
        };
        if (dark)
        {
            items.Add(("wake", words["tray.wake"]));
        }

        items.Add(("quit", words["tray.quit"]));
        nint menu = CreatePopupMenu();
        for (int i = 0; i < items.Count; i++)
        {
            AppendMenuW(menu, 0, i + 1, items[i].Text);
        }

        Native.GetCursorPos(out Native.POINT at);
        Native.SetForegroundWindow(_window);
        const uint returnCommand = 0x0100, rightButton = 2;
        int chosen = TrackPopupMenuEx(menu, returnCommand | rightButton, at.X, at.Y, _window, 0);
        DestroyMenu(menu);
        if (chosen > 0)
        {
            RunCommand(items[chosen - 1].Command);
        }
    }

    private void RunCommand(string command)
    {
        string[] parts = command.Split(' ');
        Commands!.RunInBackground(new Request(parts[0], parts[1..]));
    }

    private void RefreshIcon()
    {
        SeamSettings settings = _engine.Settings;
        SetIconVisible(settings.App.TrayIcon);

        string wanted = string.Join('|', settings.Keys.Toggle, settings.Keys.FindCursor, settings.Keys.NextDisplay, settings.Keys.Wake, settings.Enabled);
        if (wanted == _keysSet)
        {
            return;
        }

        _keysSet = wanted;
        foreach (int id in _keys.Keys)
        {
            UnregisterHotKey(_window, id);
        }

        _keys.Clear();
        var busy = new List<string>();
        (string Keys, string Command)[] all =
        [
            (settings.Keys.Toggle, settings.Enabled ? "off" : "on"), (settings.Keys.FindCursor, "find"),
            (settings.Keys.NextDisplay, "send next"), (settings.Keys.Wake, "wake"),
        ];
        for (int i = 0; i < all.Length; i++)
        {
            if (Shortcut.ParseShortcut(all[i].Keys) is { } keys)
            {
                uint with = (keys.Alt ? 1u : 0) | (keys.Ctrl ? 2u : 0) | (keys.Shift ? 4u : 0) | (keys.Win ? 8u : 0) | 0x4000;
                if (RegisterHotKey(_window, i + 1, with, keys.Code))
                {
                    _keys[i + 1] = all[i].Command;
                }
                else
                {
                    busy.Add(keys.ToString());
                    _engine.Log.WriteWarning($"Shortcut {keys} is taken by another program.");
                }
            }
        }

        _engine.SetBusyKeys([.. busy]);
    }

    private void RemoveForgottenIcon()
    {
        try
        {
            if (File.Exists(_windowFile) && nint.TryParse(File.ReadAllText(_windowFile), out nint window) && !IsWindow(window))
            {
                var icon = new IconData { Size = sizeof(IconData), Window = window, Id = IconNumber };
                if (Shell_NotifyIconW(DeleteIcon, ref icon))
                {
                    _engine.Log.WriteInfo("Removed an icon left by the previous run");
                }
            }

            File.WriteAllText(_windowFile, _window.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _engine.Log.WriteWarning($"Icon: {ex.Message}");
        }
    }

    private void SetIconVisible(bool wanted)
    {
        var icon = new IconData { Size = sizeof(IconData), Window = _window, Id = IconNumber, Callback = TrayMessage, Version = 4 };
        if (!wanted)
        {
            if (_iconShown)
            {
                Shell_NotifyIconW(DeleteIcon, ref icon);
                _iconShown = false;
            }

            return;
        }

        bool working = _engine.GetStatus()["working"]!.GetValue<bool>();
        string look = $"{(IsDark(ThemeMode.Auto, "SystemUsesLightTheme") ? "white" : "black")}{(working ? string.Empty : "-off")}";
        string tip = $"ScreenSeam\n{Words.GetStateText(_engine.GetStatus()["reason"]!.GetValue<string>())}";
        if (_iconShown && look + tip == _iconLook)
        {
            return;
        }

        nint picture = LoadIcon($"tray-{look}.ico");
        const uint hasMessage = 1, hasIcon = 2, hasTip = 4, showTip = 0x80;
        icon.Flags = hasMessage | hasIcon | hasTip | showTip;
        icon.Icon = picture;
        tip.AsSpan(0, Math.Min(tip.Length, 127)).CopyTo(new Span<char>(icon.Tip, 128));
        _iconShown = _iconShown
            ? Shell_NotifyIconW(ChangeIcon, ref icon)
            : Shell_NotifyIconW(AddIcon, ref icon) && Shell_NotifyIconW(SetIconVersion, ref icon);
        _iconLook = look + tip;
        if (_icon != 0)
        {
            DestroyIcon(_icon);
        }

        _icon = picture;
    }

    private static nint LoadIcon(string name)
    {
        const int smallWidth = 49;
        int size = GetSystemMetricsForDpi(smallWidth, GetDpiForSystem());
        using Stream stream = typeof(TrayHost).Assembly.GetManifestResourceStream(name)!;
        var file = new byte[stream.Length];
        stream.ReadExactly(file);
        int count = BitConverter.ToUInt16(file, 4);
        int best = 0;
        for (int i = 0; i < count; i++)
        {
            int width = file[6 + (i * 16)] is 0 ? 256 : file[6 + (i * 16)];
            int bestWidth = file[6 + (best * 16)] is 0 ? 256 : file[6 + (best * 16)];
            if (width >= size && (bestWidth < size || width < bestWidth))
            {
                best = i;
            }
        }

        int length = BitConverter.ToInt32(file, 6 + (best * 16) + 8);
        int offset = BitConverter.ToInt32(file, 6 + (best * 16) + 12);
        return CreateIconFromResourceEx(file.AsSpan(offset, length).ToArray(), length, true, 0x00030000, size, size, 0);
    }

    private static bool IsDark(ThemeMode look, string windowsValue)
    {
        if (look != ThemeMode.Auto)
        {
            return look == ThemeMode.Dark;
        }

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue(windowsValue) is 0;
    }

    private static bool NeedsPlainMenu()
    {
        const uint getScreenReader = 0x46, getHighContrast = 0x42;
        SystemParametersInfoW(getScreenReader, 0, out int reader, 0);
        var contrast = new HighContrast { Size = sizeof(HighContrast) };
        SystemParametersInfoW(getHighContrast, (uint)sizeof(HighContrast), ref contrast, 0);
        return reader != 0 || (contrast.Flags & 1) != 0;
    }

    private static void RegisterWindowClass(string name, delegate* unmanaged<nint, uint, nint, nint, nint> procedure)
    {
        fixed (char* text = name)
        {
            var type = new WindowClass { Size = sizeof(WindowClass), Procedure = procedure, Instance = Native.GetModuleHandleW(null), Name = text, Cursor = LoadCursorW(0, 32512) };
            RegisterClassExW(type);
        }
    }

    [UnmanagedCallersOnly]
    private static nint OnHostMessage(nint window, uint message, nint w, nint l)
    {
        try
        {
            return s_host?.OnMessage(message, w, l) ?? DefWindowProcW(window, message, w, l);
        }
        catch (Exception ex)
        {
            s_host?._engine.Log.WriteWarning($"Message {message:X}: {ex}");
            return DefWindowProcW(window, message, w, l);
        }
    }

    [UnmanagedCallersOnly]
    private static nint OnPanelMessage(nint window, uint message, nint w, nint l)
    {
        TrayHost? host = s_host;
        if (message == Native.WM_DESTROY && host is not null)
        {
            host._panelClosed = Environment.TickCount64;
        }

        try
        {
            return host?._panel is { Closed: false } panel && panel.OnMessage(message, w, l) is { } answer ? answer : DefWindowProcW(window, message, w, l);
        }
        catch (Exception ex)
        {
            host?._engine.Log.WriteWarning($"Panel {message:X}: {ex}");
            return DefWindowProcW(window, message, w, l);
        }
    }

    private delegate void WindowEvent(nint hook, uint kind, nint window, int item, int child, uint thread, uint time);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public int Size;
        public uint Style;
        public delegate* unmanaged<nint, uint, nint, nint, nint> Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public char* Menu;
        public char* Name;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public int Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint Callback;
        public nint Icon;
        public fixed char Tip[128];
        public uint State;
        public uint StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconId
    {
        public int Size;
        public nint Window;
        public uint Id;
        public Guid Guid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HighContrast
    {
        public int Size;
        public uint Flags;
        public nint Scheme;
    }

    [DllImport("user32.dll")]
    private static extern ushort RegisterClassExW(in WindowClass type);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint window, uint message, nint w, nint l);

    [DllImport("user32.dll")]
    private static extern nint LoadCursorW(nint instance, nint name);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int code);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string name);

    [DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilterEx(nint window, uint message, uint action, nint result);

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint first, uint last, nint module, WindowEvent callback, uint process, uint thread, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(nint hook);

    [DllImport("wtsapi32.dll")]
    private static extern bool WTSRegisterSessionNotification(nint window, uint scope);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint SetTimer(nint window, nint id, uint time, nint callback);

    [DllImport("user32.dll")]
    private static extern bool KillTimer(nint window, nint id);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint with, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint action, ref IconData data);

    [DllImport("shell32.dll")]
    private static extern int Shell_NotifyIconGetRect(in IconId id, out Native.RECT area);

    [DllImport("user32.dll")]
    private static extern nint CreateIconFromResourceEx(byte[] data, int length, bool icon, uint version, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(nint menu);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(nint menu, uint flags, nint id, string text);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint area);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out int value, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, ref HighContrast value, uint flags);

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();

    [DllImport("kernel32.dll")]
    private static extern int LCIDToLocaleName(uint locale, char* name, int length, uint flags);
}
