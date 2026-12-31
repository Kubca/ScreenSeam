using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using ScreenSeam.Control;
using ScreenSeam.Ui.Desk;
using ScreenSeam.Ui.Glass;
using ScreenSeam.Ui.Pages;
using ScreenSeam.Ui.Parts;
using Page = ScreenSeam.Ui.Pages.Page;
using PixelPoint = ScreenSeam.Desk.PixelPoint;

namespace ScreenSeam.Ui;

internal sealed class MainWindow : Window
{
    private static readonly string[] Tabs = ["desk", "cursor", "windows", "wallpaper", "games", "extras", "history", "app"];

    private readonly ProgramLink _link = new();
    private readonly Grid _root = new();
    private readonly Grid _back = new();
    private readonly Border _veil = new() { Opacity = 0 };
    private readonly RoundFrame _frame;
    private readonly Grid _ground = new();
    private readonly Grid _float = new();
    private readonly Grid _gone = new();
    private readonly GlassPane _toast;
    private readonly TextBlock _toastText = UiFactory.CreateText(string.Empty, 14, wrap: true);

    private DeskPage? _desk;
    private Page?[] _pages = [];
    private OnOff _switch;
    private TextBlock _state = new();
    private GlassPane? _navigation;
    private TabBar? _tabs;
    private Button? _maximize;
    private int _open;
    private int _toastTurn;
    private string _language = string.Empty;

    public MainWindow()
    {
        _switch = CreateMainSwitch();
        Title = "ScreenSeam";
        Width = 1240 + (2 * RoundFrame.Room);
        Height = 800 + (2 * RoundFrame.Room);
        MinWidth = 1000;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/ScreenSeamWindow;component/icon.ico"));
        SetResourceReference(BackgroundProperty, "Ground");
        SetResourceReference(FontFamilyProperty, "Face");
        SetResourceReference(ForegroundProperty, "Text");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        UseLayoutRounding = true;
        var backdrop = new Border();
        backdrop.SetResourceReference(Border.BackgroundProperty, "Backdrop");
        _veil.SetResourceReference(Border.BackgroundProperty, "Veil");
        var vignette = new Border();
        vignette.SetResourceReference(Border.BackgroundProperty, "Vignette");
        _frame = new RoundFrame(this, _root, backdrop, _veil, vignette);
        _back.Children.Add(backdrop);
        _back.Children.Add(_veil);
        _back.Children.Add(vignette);
        _back.Children.Add(_ground);
        _toastText.MaxWidth = 520;
        _toast = new GlassPane { Behind = _back, Radius = 22, Child = _toastText.SetMargin(20, 11, 20, 12), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        _toast.SetAlignment(HorizontalAlignment.Center, VerticalAlignment.Bottom).SetMargin(bottom: 88);
        _root.Children.Add(_back);
        _root.Children.Add(_float);
        _root.Children.Add(_gone);
        _root.Children.Add(_toast);
        Content = _frame;
        CreateLayout();

        _link.StateChanged += ShowState;
        _link.Changed += OnStatusChanged;
        _link.Failed += text =>
        {
            ShowMessage(text);
            RefreshPage();
        };
        _link.StartLink();
        StateChanged += (_, _) =>
        {
            _maximize!.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        };
        Closed += (_, _) => _link.CloseLink();
    }

    private OnOff CreateMainSwitch() => new("ScreenSeam", async on => await _link.SendCommand(on ? "on" : "off"));

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    public async void ShowMessage(string text)
    {
        _toastText.Text = text;
        _toast.Visibility = Visibility.Visible;
        int mine = ++_toastTurn;
        if (Appearance.Motion)
        {
            _toast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        }

        await Task.Delay(4200);
        if (mine == _toastTurn)
        {
            _toast.Visibility = Visibility.Collapsed;
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key is >= Key.D1 and <= Key.D8)
        {
            OpenPage(e.Key - Key.D1);
        }
        else if (ctrl && e.Key == Key.Tab)
        {
            OpenPage((_open + (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? Tabs.Length - 1 : 1)) % Tabs.Length);
        }
        else if (ctrl && e.Key == Key.Z && _open == 0 && e.OriginalSource is not TextBox)
        {
            _desk?.UndoMove();
        }
        else if (e.Key == Key.Escape && _open == 0 && e.OriginalSource is not TextBox)
        {
            _desk?.CloseInspector();
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void CreateLayout()
    {
        _ground.Children.Clear();
        _float.Children.Clear();
        _gone.Children.Clear();

        _desk = new DeskPage(_link, _back);
        _desk.Told += ShowMessage;
        _pages = [null, new CursorPage(_link), new WindowsPage(_link), new WallpaperPage(_link, ShowMessage, _desk.OpenLines), new GamesPage(_link), new ExtrasPage(_link), new HistoryPage(_link), new AppPage(_link, ShowMessage)];
        _ground.Children.Add(new Grid { Children = { _desk.Ground } });
        foreach (Page? page in _pages)
        {
            if (page is not null)
            {
                _ground.Children.Add(new Grid { Children = { page } });
            }
        }

        _tabs = new TabBar(Tabs.Select(t => ("tab." + t, App.Words["nav." + t])).ToArray(), _open) { Margin = new Thickness(4) };
        _tabs.Chosen += OpenPage;
        _navigation = new GlassPane { Behind = _back, Radius = 22, Height = 44, Child = _tabs };
        _navigation.SetAlignment(HorizontalAlignment.Center, VerticalAlignment.Top).SetMargin(top: 14);

        _switch = CreateMainSwitch();
        _switch.LayoutTransform = new ScaleTransform(1.22, 1.22);
        _state = UiFactory.CreateText(string.Empty, 14);
        _state.VerticalAlignment = VerticalAlignment.Center;
        var status = new DockPanel { Height = 44 };
        status.Children.Add(_switch);
        status.Children.Add(_state.SetMargin(left: 14));
        status.SetAlignment(HorizontalAlignment.Left, VerticalAlignment.Top).SetMargin(20, 14);

        _maximize = UiFactory.CreateIconButton(WindowState == WindowState.Maximized ? "\uE923" : "\uE922", App.Words["window.maximize"], () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, "Caption");
        Button close = UiFactory.CreateIconButton("\uE8BB", App.Words["panel.close"], Close, "Caption");
        close.Tag = "close";
        StackPanel buttons = UiFactory.CreateRow(0, UiFactory.CreateIconButton("\uE921", App.Words["window.minimize"], () => WindowState = WindowState.Minimized, "Caption"), _maximize, close);
        buttons.SetAlignment(HorizontalAlignment.Right, VerticalAlignment.Top);

        _float.Children.Add(_desk.Float);
        _float.Children.Add(_navigation);
        _float.Children.Add(status);
        _float.Children.Add(buttons);
        SizeChanged += (_, _) => _state.MaxWidth = Math.Max(60, ((ActualWidth - _navigation.ActualWidth) / 2) - 128);
        _navigation.SizeChanged += (_, _) => _state.MaxWidth = Math.Max(60, ((ActualWidth - _navigation.ActualWidth) / 2) - 128);

        Button start = null!;
        start = UiFactory.CreateButton(App.Words["gone.start"], Start, "Primary");
        start.HorizontalAlignment = HorizontalAlignment.Center;
        StackPanel gone = UiFactory.CreateColumn(
            0, new Image { Source = new BitmapImage(new Uri("pack://application:,,,/ScreenSeamWindow;component/icon.png")), Width = 96, Height = 96 },
            UiFactory.CreateText(App.Words["gone.title"], 28, strong: true).SetAlignment(HorizontalAlignment.Center).SetMargin(top: 20),
            UiFactory.CreateText(App.Words["gone.more"], 15, "Muted").SetAlignment(HorizontalAlignment.Center).SetMargin(top: 6), start.SetMargin(top: 24));
        gone.VerticalAlignment = VerticalAlignment.Center;
        _gone.Children.Add(gone);
        _gone.Visibility = Visibility.Collapsed;
        ShowPage();
        ShowState();

        async void Start()
        {
            start.IsEnabled = false;
            start.Content = App.Words["gone.starting"];
            try
            {
                await SeamClient.StartProgram();
            }
            catch (Exception ex) when (ex is ControlException || SeamClient.IsConnectionProblem(ex))
            {
                ShowMessage(App.Words["word.failed"]);
            }

            start.IsEnabled = true;
            start.Content = App.Words["gone.start"];
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const uint nearest = 2;
        const uint keepOrderAndFocus = 0x0014;
        var display = new DisplayInfo { Size = Marshal.SizeOf<DisplayInfo>() };
        GetCursorPos(out PixelPoint cursor);
        nint monitor = MonitorFromPoint(cursor, nearest);
        if (!GetMonitorInfoW(monitor, ref display) || GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0)
        {
            return;
        }

        int roomX = display.WorkRight - display.WorkLeft;
        int roomY = display.WorkBottom - display.WorkTop;
        int width = Math.Min((int)(Width * dpi / 96), roomX);
        int height = Math.Min((int)(Height * dpi / 96), roomY);
        int left = display.WorkLeft + ((roomX - width) / 2);
        int top = display.WorkTop + ((roomY - height) / 2);
        _frame.OnWindowCreated();
        nint window = new WindowInteropHelper(this).Handle;
        SetWindowPos(window, 0, left, top, width, height, keepOrderAndFocus);
        SetWindowPos(window, 0, left, top, width, height, keepOrderAndFocus);
    }

    private void OpenPage(int index)
    {
        if (_open == index)
        {
            return;
        }

        int before = _open;
        _open = index;
        _tabs!.SelectTab(index);
        _veil.BeginAnimation(OpacityProperty, new DoubleAnimation(index == 0 ? 0 : 1, TimeSpan.FromMilliseconds(Appearance.Motion ? 420 : 0)));
        ShowPage();
        RefreshPage();
        if (Appearance.Motion && _link.Running)
        {
            SlidePages((Grid)_ground.Children[before], (Grid)_ground.Children[index], index > before ? 1 : -1);
        }
    }

    private void SlidePages(Grid from, Grid to, int way)
    {
        const double distance = 44;
        var soft = new CubicEase { EasingMode = EasingMode.EaseOut };
        var leave = new DoubleAnimation(0, TimeSpan.FromMilliseconds(130));
        from.Visibility = Visibility.Visible;
        from.IsHitTestVisible = false;
        to.IsHitTestVisible = true;
        leave.Completed += (_, _) =>
        {
            from.IsHitTestVisible = true;
            ShowPage();
        };
        from.BeginAnimation(OpacityProperty, leave);
        Move(from, 0, -way * distance / 2, 130);
        to.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = soft });
        Move(to, way * distance, 0, 340);
        if (_open == 0)
        {
            _desk!.Float.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        }

        void Move(Grid page, double start, double end, int ms)
        {
            var place = new TranslateTransform();
            page.RenderTransform = place;
            place.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(ms)) { EasingFunction = soft });
        }
    }

    private void ShowPage()
    {
        bool running = _link.Running;
        for (int i = 0; i < _ground.Children.Count; i++)
        {
            _ground.Children[i].Visibility = running && i == _open ? Visibility.Visible : Visibility.Collapsed;
        }

        _desk!.Float.Visibility = running && _open == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnStatusChanged()
    {
        Appearance.SetTheme(_link.GetText("app.look"));
        if (_link.GetText("app.language") is { } language && language != _language)
        {
            bool first = _language.Length == 0;
            string before = App.Words.Language;
            _language = language;
            App.SetLanguage(language);
            if (!first || App.Words.Language != before)
            {
                CreateLayout();
            }
        }

        ShowPage();
        RefreshPage();
    }

    private void RefreshPage()
    {
        if (!_link.Running)
        {
            return;
        }

        if (_open == 0)
        {
            _desk!.Refresh();
        }
        else
        {
            _pages[_open]!.RefreshPage();
        }
    }

    private void ShowState()
    {
        bool running = _link.Running;
        _switch.IsChecked = running && (bool?)_link.State["enabled"] == true;
        _switch.IsEnabled = running;
        _state.Text = running ? App.Words.GetStateText((string)_link.State["reason"]!) : string.Empty;
        _state.ToolTip = _state.Text.Length > 24 ? _state.Text : null;
        _navigation!.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        ((UIElement)_switch.Parent).Visibility = _navigation.Visibility;
        _gone.Visibility = running || !_link.Tried ? Visibility.Collapsed : Visibility.Visible;
        if (!running)
        {
            ShowPage();
        }
        else if (_open == 0)
        {
            _desk!.Refresh();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayInfo
    {
        public int Size;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int WorkLeft;
        public int WorkTop;
        public int WorkRight;
        public int WorkBottom;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PixelPoint point);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(PixelPoint point, uint otherwise);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref DisplayInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
