using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using ScreenSeam.Desk;
using ScreenSeam.Ui.Glass;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Desk;

internal sealed class DeskPage
{
    private const double PanelWidth = 324;

    private readonly ProgramLink _link;
    private readonly DeskView _view = new();
    private readonly Inspector _inspector;
    private readonly GlassPane _panel;
    private readonly GlassPane _bar;
    private readonly GlassPane _notice;
    private readonly TextBlock _noticeText = UiFactory.CreateText(string.Empty, 14, wrap: true);
    private readonly Button _wake;
    private readonly Button _undo;
    private readonly Button _lines;
    private readonly Button _replan;
    private readonly Stack<string[]> _past = [];
    private string? _chosen;
    private bool _waking;

    public DeskPage(ProgramLink link, Visual ground)
    {
        _link = link;
        _inspector = new Inspector(link);
        _inspector.Closed += () => SelectDisplay(null);
        _inspector.Placed += (display, area) => PlaceDisplays(link.Displays.Select(d => d.Id == display.Id ? area : d.Desk).ToArray(), display);
        _panel = new GlassPane { Behind = ground, Child = _inspector, Radius = 26, Width = PanelWidth, Visibility = Visibility.Collapsed };
        _panel.SetAlignment(HorizontalAlignment.Right).SetMargin(top: 72, right: 16, bottom: 16);

        _undo = UiFactory.CreateButton(App.Words["desk.undo"], UndoMove, "Bar");
        _lines = UiFactory.CreateButton(App.Words["desk.lines"], () => OpenLines(null, null), "Bar");
        _replan = UiFactory.CreateButton(App.Words["desk.replan"], ResetDesk, "Bar");
        _bar = new GlassPane
        {
            Behind = ground,
            Radius = 24,
            Height = 48,
            Child = UiFactory.CreateRow(2, UiFactory.CreateButton(App.Words["desk.identify"], async () => await _link.SendCommand("identify"), "Bar"), _lines, _replan, _undo).SetMargin(6, 6, 6, 6),
        };
        _bar.SetAlignment(HorizontalAlignment.Center, VerticalAlignment.Bottom).SetMargin(bottom: 24);

        _wake = UiFactory.CreateButton(App.Words["desk.wake"], WakeDisplays, "BarPrimary");
        _noticeText.VerticalAlignment = VerticalAlignment.Center;
        _noticeText.MaxWidth = 560;
        _notice = new GlassPane { Behind = ground, Radius = 24, MinHeight = 48, Child = UiFactory.CreateRow(16, _noticeText, _wake).SetMargin(20, 6, 6, 6) };
        _notice.SetAlignment(HorizontalAlignment.Center, VerticalAlignment.Top).SetMargin(top: 72);

        foreach (GlassPane pane in new[] { _panel, _bar, _notice })
        {
            pane.RenderTransform = new TranslateTransform();
        }

        Float.Children.Add(_notice);
        Float.Children.Add(_bar);
        Float.Children.Add(_panel);
        _view.Chosen += display => SelectDisplay(display);
        _view.Placed += areas => PlaceDisplays(areas, null);
        _view.Moving += (display, area) =>
        {
            if (display.Id == _chosen)
            {
                _inspector.ShowPlace(area);
            }
        };
    }

    public UIElement Ground => _view;

    public Grid Float { get; } = new();

    public void Refresh()
    {
        bool working = (bool?)_link.State["enabled"] == true;
        _view.ShowDisplays(_link.Displays, working);
        if (_chosen is not null && _link.Displays.FirstOrDefault(d => d.Id == _chosen) is { } display)
        {
            _inspector.ShowDisplay(display);
        }
        else if (_chosen is not null)
        {
            SelectDisplay(null);
        }

        bool more = _link.Displays.Length > 1;
        _lines.Visibility = _replan.Visibility = more ? Visibility.Visible : Visibility.Collapsed;
        _undo.Visibility = _past.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowNotice();
    }

    public bool CloseInspector()
    {
        bool open = _chosen is not null;
        SelectDisplay(null);
        return open;
    }

    public void SelectDisplay(int number)
    {
        if (_link.Displays.FirstOrDefault(d => d.Number == number) is { } display)
        {
            SelectDisplay(display);
        }
    }

    public async void UndoMove()
    {
        if (_past.TryPop(out string[]? places))
        {
            await _link.SendCommand("place", places);
            Refresh();
        }
    }

    private void SelectDisplay(DisplayItem? display)
    {
        bool opening = display is not null && _chosen is null;
        bool closing = display is null && _chosen is not null;
        _chosen = display?.Id;
        _view.SelectDisplay(_chosen);
        if (display is not null)
        {
            _inspector.ShowDisplay(display);
        }

        if (opening || closing)
        {
            _view.RoomRight = opening ? PanelWidth + 16 : 0;
            double shift = opening ? (PanelWidth + 16) / -2 : 0;
            foreach (GlassPane pane in new[] { _bar, _notice })
            {
                pane.AnimateMove(TranslateTransform.XProperty, new DoubleAnimation(shift, TimeSpan.FromMilliseconds(Appearance.Motion ? 260 : 1)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }

            SlideInspector(opening);
        }
    }

    private void SlideInspector(bool open)
    {
        _panel.Visibility = Visibility.Visible;
        if (!Appearance.Motion)
        {
            _panel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        var move = new DoubleAnimation(open ? PanelWidth + 40 : 0, open ? 0 : PanelWidth + 40, TimeSpan.FromMilliseconds(open ? 280 : 200))
        {
            EasingFunction = new CubicEase { EasingMode = open ? EasingMode.EaseOut : EasingMode.EaseIn },
        };
        move.Completed += (_, _) =>
        {
            if (_chosen is null)
            {
                _panel.Visibility = Visibility.Collapsed;
            }
        };
        _panel.AnimateMove(TranslateTransform.XProperty, move);
    }

    private void ShowNotice()
    {
        string[] rivals = _link.State["rivals"]?.AsArray().Select(r => (string)r!).ToArray() ?? [];
        bool dark = _link.Dark > 0 || _waking;
        string text =
            _waking ? App.Words["desk.waking"] :
            _link.Dark == 1 ? App.Words["desk.dark.one"] :
            _link.Dark > 1 ? App.Words.FormatText("desk.dark.more", _link.Dark) :
            rivals.Length > 0 ? App.Words.FormatText("desk.rival", string.Join(", ", rivals)) :
            _link.Displays.Length == 1 ? App.Words["desk.single"] :
            _link.Displays.Length > 1 && !_link.Displays.Any(d => d.Placed) ? App.Words["desk.hint"] : string.Empty;
        _noticeText.Text = text;
        _noticeText.Margin = new Thickness(0, 7, dark && !_waking ? 0 : 14, 7);
        _wake.Visibility = dark && !_waking ? Visibility.Visible : Visibility.Collapsed;
        _notice.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void PlaceDisplays(Area[] areas, DisplayItem? typed)
    {
        DisplayItem[] displays = _link.Displays;
        if (typed is not null)
        {
            int index = Array.FindIndex(displays, d => d.Id == typed.Id);
            areas[index] = DeskLayout.FindFreePlace(areas[index], areas.Where((_, i) => i != index).ToArray());
            int main = Math.Max(0, Array.FindIndex(displays, d => d.Main));
            double x = areas[main].Left;
            double y = areas[main].Top;
            areas = areas.Select(a => a.MoveBy(-x, -y)).ToArray();
        }

        RememberPlaces();
        if (await _link.SendCommand("place", CreatePlaceCommand(displays, areas)) is null)
        {
            _past.TryPop(out _);
        }

        Refresh();
    }

    private async void ResetDesk()
    {
        RememberPlaces();
        if (await _link.SendCommand("replan") is not null)
        {
            Told?.Invoke(App.Words["desk.taken"]);
        }
    }

    public event Action<string>? Told;

    private async void WakeDisplays()
    {
        _waking = true;
        ShowNotice();
        await _link.TrySendCommand("event.wake-failed", "wake");
        _waking = false;
        ShowNotice();
    }

    public void OpenLines(BitmapSource? picture, Action? saved) => LinesWindow.OpenLines(_link.Displays, picture, async areas =>
    {
        RememberPlaces();
        await _link.SendCommand("place", CreatePlaceCommand(_link.Displays, areas));
        Refresh();
        saved?.Invoke();
    });

    private void RememberPlaces() => _past.Push(CreatePlaceCommand(_link.Displays, _link.Displays.Select(d => d.Desk).ToArray()));

    public static string[] CreatePlaceCommand(DisplayItem[] displays, Area[] areas) => displays.SelectMany((d, i) => new[]
    {
        d.Id, ProgramLink.FormatNumber(areas[i].Left), ProgramLink.FormatNumber(areas[i].Top), ProgramLink.FormatNumber(areas[i].Width), ProgramLink.FormatNumber(areas[i].Height),
    }).ToArray();
}
