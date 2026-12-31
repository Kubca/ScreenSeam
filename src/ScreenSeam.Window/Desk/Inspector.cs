using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using ScreenSeam.Desk;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Desk;

internal sealed class Inspector : Grid
{
    private static readonly string[] Sides = ["left", "top", "right", "bottom"];

    private readonly ProgramLink _link;
    private readonly LogoView _logo = new() { Height = 40, Width = 150, Balance = 0.7, FromLeft = true };
    private readonly TextBlock _model = UiFactory.CreateText(string.Empty, 20, strong: true);
    private readonly TextBlock _role = UiFactory.CreateText(string.Empty, 13, "Muted");
    private readonly Grid _facts = new();
    private readonly TextBlock _advice = UiFactory.CreateText(string.Empty, 13, "AccentText", wrap: true).SetMargin(top: 12);
    private readonly Slider _bright = new() { Maximum = 100, SmallChange = 1, LargeChange = 10 };
    private readonly TextBlock _brightValue = UiFactory.CreateText(string.Empty, 13, "Muted");
    private readonly TextBlock _noBright = UiFactory.CreateText(App.Words["panel.nobrightness"], 13, "Muted", wrap: true);
    private readonly Grid _brightRow = new();
    private readonly OnOff _together;
    private readonly Grid _togetherRow = new();
    private readonly StackPanel _place;
    private readonly NumberField _x = new(App.Words["panel.x"], "mm", -20_000, 20_000);
    private readonly NumberField _y = new(App.Words["panel.y"], "mm", -20_000, 20_000);
    private readonly NumberField _width = new(App.Words["panel.width"], "mm", 50, 5000);
    private readonly NumberField _height = new(App.Words["panel.height"], "mm", 50, 5000);
    private readonly Button _auto;
    private readonly TextBlock _guessed = UiFactory.CreateText(App.Words["panel.guessed"], 13, "AccentText", wrap: true).SetMargin(top: 8);
    private readonly Dictionary<string, NumberField> _edges = [];
    private DisplayItem? _display;
    private bool _quiet;
    private int _turn;

    public Inspector(ProgramLink link)
    {
        _link = link;
        _logo.HorizontalAlignment = HorizontalAlignment.Left;
        _auto = UiFactory.CreateButton(App.Words["panel.auto"], async () => await _link.SendCommand("size", _display!.Id, "auto"), "Quiet");
        _auto.Padding = new Thickness(0);
        _auto.MinHeight = 30;
        _auto.HorizontalAlignment = HorizontalAlignment.Left;
        _auto.SetResourceReference(Button.ForegroundProperty, "AccentText");

        var head = new Grid();
        head.Children.Add(_logo);
        head.Children.Add(UiFactory.CreateIconButton("\uE711", App.Words["panel.close"], () => Closed?.Invoke()).SetAlignment(HorizontalAlignment.Right, VerticalAlignment.Top).SetMargin(top: -6, right: -8));

        _bright.SetResourceReference(StyleProperty, "Level");
        _bright.SetName(App.Words["panel.brightness"]);
        _bright.ValueChanged += (_, _) => SendBrightness();
        _brightRow.ColumnDefinitions.Add(new ColumnDefinition());
        _brightRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
        _brightValue.TextAlignment = TextAlignment.Right;
        _brightValue.VerticalAlignment = VerticalAlignment.Center;
        SetColumn(_brightValue, 1);
        _brightRow.Children.Add(_bright);
        _brightRow.Children.Add(_brightValue);

        _together = new OnOff(App.Words["set.displays.linkBrightness"], async on => await _link.SetSetting("displays.linkBrightness", on ? "on" : "off"))
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            ToolTip = App.Words["set.displays.linkBrightness.more"],
        };
        _togetherRow.Margin = new Thickness(0, 8, 0, 0);
        _togetherRow.Children.Add(UiFactory.CreateText(App.Words["set.displays.linkBrightness"]).SetAlignment(HorizontalAlignment.Left, VerticalAlignment.Center));
        _togetherRow.Children.Add(_together);

        _x.Entered += value => MoveDisplay(value, null);
        _y.Entered += value => MoveDisplay(null, value);
        _width.Entered += value => ResizeDisplay(value, null);
        _height.Entered += value => ResizeDisplay(null, value);
        _place = UiFactory.CreateColumn(0, CreateTitle("panel.place"), CreateFieldPair("panel.x", _x, "panel.y", _y));

        foreach (string side in Sides)
        {
            var field = new NumberField(App.Words["panel." + side], "mm", 0, 100) { Common = string.Empty };
            field.Entered += async value => await _link.SendCommand("edge", _display!.Id, side, value is { } own ? ProgramLink.FormatNumber(own) : "default");
            _edges[side] = field;
        }

        Button settings = UiFactory.CreateButton(App.Words["panel.settings"], () => Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true })?.Dispose());
        StackPanel all = UiFactory.CreateColumn(
            0, head, _model.SetMargin(top: 14), _role.SetMargin(top: 2), _facts.SetMargin(top: 18), _advice,
            CreateTitle("panel.brightness"), _brightRow, _noBright, _togetherRow,
            _place,
            CreateTitle("panel.size"), CreateFieldPair("panel.width", _width, "panel.height", _height), _guessed, _auto.SetMargin(top: 6),
            CreateTitle("panel.edges"), UiFactory.CreateText(App.Words["panel.edges.more"], 13, "Muted", wrap: true).SetMargin(top: -4, bottom: 10),
            CreateFieldPair("panel.left", _edges["left"], "panel.right", _edges["right"]), CreateFieldPair("panel.top", _edges["top"], "panel.bottom", _edges["bottom"]).SetMargin(top: 12),
            settings.SetMargin(top: 28));
        all.Margin = new Thickness(24, 24, 24, 24);
        Children.Add(new ScrollViewer { Content = all, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 6, 4, 6) });
    }

    public event Action? Closed;

    public event Action<DisplayItem, Area>? Placed;

    public async void ShowDisplay(DisplayItem display)
    {
        bool other = _display?.Id != display.Id;
        _display = display;
        _quiet = true;
        _logo.ShowLogo(display.Logo, display.Maker);
        _model.Text = display.ShortModel;
        _role.Text = App.Words["panel.main"];
        _role.Visibility = display.Main ? Visibility.Visible : Visibility.Collapsed;
        ShowFacts(display);
        ShowPlace(display.Desk);
        _place.Visibility = display.Main ? Visibility.Collapsed : Visibility.Visible;
        _auto.Visibility = display.SizeGuessed ? Visibility.Collapsed : Visibility.Visible;
        _guessed.Visibility = display.SizeGuessed ? Visibility.Visible : Visibility.Collapsed;
        foreach (string side in Sides)
        {
            _edges[side].Value = display.Edges.TryGetValue(side, out double own) ? own : null;
        }

        _together.IsChecked = _link.IsOn("displays.linkBrightness");
        _quiet = false;
        if (!other)
        {
            return;
        }

        ShowBrightness(null, true);
        if (await _link.TrySendCommand(null, "brightness", display.Id) is { } answer && _display.Id == display.Id)
        {
            ShowBrightness((int?)answer["displays"]?[0]?["brightness"], false);
        }
    }

    public void ShowPlace(Area place)
    {
        _x.Value = place.Left;
        _y.Value = place.Top;
        _width.Value = place.Width;
        _height.Value = place.Height;
    }

    private void ShowFacts(DisplayItem d)
    {
        _facts.Children.Clear();
        _facts.RowDefinitions.Clear();
        if (_facts.ColumnDefinitions.Count == 0)
        {
            _facts.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _facts.ColumnDefinitions.Add(new ColumnDefinition());
        }

        AddFact("panel.resolution", $"{d.Pixels.Width} × {d.Pixels.Height}, {Math.Round(d.Scale * 100)} %");
        AddFact("panel.refresh", $"{Math.Round(d.Hz)} Hz");
        AddFact("panel.density", $"{Math.Round(d.Density)} ppi");
        if (d.Connection.Length > 0)
        {
            AddFact("panel.connection", d.Connection == "built-in" ? App.Words["panel.internal"] : d.Connection);
        }

        if (d.Year is { } year)
        {
            AddFact("panel.year", year.ToString());
        }

        string advice = d.Native.X > d.Pixels.Width && d.Native.Y > 0 && d.Pixels.Width > d.Pixels.Height
            ? App.Words.FormatText("panel.native", d.Native.X, d.Native.Y)
            : d.MaxHz > d.Hz + 5 ? App.Words.FormatText("panel.below", Math.Round(d.MaxHz)) : string.Empty;
        _advice.Text = advice;
        _advice.Visibility = advice.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddFact(string name, string value)
    {
        int row = _facts.RowDefinitions.Count;
        _facts.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });
        TextBlock label = UiFactory.CreateText(App.Words[name], 14, "Muted").SetMargin(right: 20);
        TextBlock text = UiFactory.CreateText(value);
        SetRow(label, row);
        SetRow(text, row);
        SetColumn(text, 1);
        _facts.Children.Add(label);
        _facts.Children.Add(text);
    }

    private void ShowBrightness(int? level, bool waiting)
    {
        _quiet = true;
        _bright.Value = level ?? 0;
        _brightValue.Text = level is null ? string.Empty : $"{level} %";
        _quiet = false;
        _bright.IsEnabled = level is not null;
        _brightRow.Visibility = _togetherRow.Visibility = level is not null || waiting ? Visibility.Visible : Visibility.Collapsed;
        _noBright.Visibility = level is null && !waiting ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void SendBrightness()
    {
        if (_quiet || _display is not { } display)
        {
            return;
        }

        int level = (int)Math.Round(_bright.Value);
        _brightValue.Text = $"{level} %";
        int mine = ++_turn;
        await Task.Delay(120);
        if (mine == _turn)
        {
            await _link.SendCommand("brightness", display.Id, level.ToString());
        }
    }

    private void MoveDisplay(double? x, double? y)
    {
        Area d = _display!.Desk;
        Placed?.Invoke(_display, Area.CreateArea(new DeskPoint(x ?? d.Left, y ?? d.Top), d.Width, d.Height));
    }

    private void ResizeDisplay(double? width, double? height)
    {
        Area d = _display!.Desk;
        Placed?.Invoke(_display, Area.CreateArea(new DeskPoint(d.Left, d.Top), width ?? d.Width, height ?? d.Height));
    }

    private static TextBlock CreateTitle(string key) => UiFactory.CreateText(App.Words[key], 15, strong: true).SetMargin(top: 28, bottom: 10);

    private static Grid CreateFieldPair(string name1, NumberField field1, string name2, NumberField field2)
    {
        var pair = new Grid();
        pair.ColumnDefinitions.Add(new ColumnDefinition());
        pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        pair.ColumnDefinitions.Add(new ColumnDefinition());
        StackPanel left = UiFactory.CreateColumn(5, UiFactory.CreateText(App.Words[name1], 13, "Muted"), field1);
        StackPanel right = UiFactory.CreateColumn(5, UiFactory.CreateText(App.Words[name2], 13, "Muted"), field2);
        SetColumn(right, 2);
        pair.Children.Add(left);
        pair.Children.Add(right);
        return pair;
    }
}
