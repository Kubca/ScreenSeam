using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Pages;

internal abstract class Page : Grid
{
    private readonly List<Action> _refresh = [];
    private readonly StackPanel _column = new() { MaxWidth = 720, Margin = new Thickness(32, 112, 32, 72) };

    protected Page(ProgramLink link, string title)
    {
        Link = link;
        _column.Children.Add(UiFactory.CreateText(title, 32, strong: true).SetMargin(bottom: 24));
        Children.Add(new ScrollViewer
        {
            Content = _column,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false,
            OpacityMask = new LinearGradientBrush(
                [new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Color.FromArgb(90, 0, 0, 0), 0.5), new GradientStop(Colors.Black, 1)],
                new Point(0, 0), new Point(0, 96))
            { MappingMode = BrushMappingMode.Absolute },
        });
    }

    protected ProgramLink Link { get; }

    protected bool Quiet { get; private set; }

    public void RefreshPage()
    {
        Quiet = true;
        foreach (Action refresh in _refresh)
        {
            refresh();
        }

        Quiet = false;
    }

    public virtual void OnOpened()
    {
    }

    protected void AddRefresh(Action refresh) => _refresh.Add(refresh);

    protected void AddElement(FrameworkElement element) => _column.Children.Add(element);

    protected void AddSection(string title, string? more = null)
    {
        AddElement(UiFactory.CreateText(title, 20, strong: true).SetMargin(top: 48, bottom: more is null ? 8 : 4));
        if (more is not null)
        {
            AddElement(UiFactory.CreateText(more, 14, "Muted", wrap: true).SetMargin(bottom: 8));
        }
    }

    protected Grid AddRow(string title, string? more, FrameworkElement control)
    {
        var row = new Grid { Margin = new Thickness(0, 14, 0, 14) };
        Border plate = CreatePlate(row);
        SetColumnSpan(plate, 2);
        row.Children.Add(plate);
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel words = UiFactory.CreateColumn(3, UiFactory.CreateText(title, 15, wrap: true));
        if (more is not null)
        {
            words.Children.Add(UiFactory.CreateText(more, 13, "Muted", wrap: true).SetMargin(top: 3));
        }

        words.MaxWidth = 500;
        words.SetAlignment(HorizontalAlignment.Left, VerticalAlignment.Center);
        control.VerticalAlignment = VerticalAlignment.Center;
        control.Margin = new Thickness(32, 0, 0, 0);
        SetColumn(control, 1);
        row.Children.Add(words);
        row.Children.Add(control);
        if (_column.Children[^1] is Grid)
        {
            AddElement(UiFactory.CreateLine());
        }

        AddElement(row);
        return row;
    }

    private static Border CreatePlate(Grid row)
    {
        var plate = new Border { CornerRadius = new CornerRadius(18), Margin = new Thickness(-18, -13, -18, -13), BorderThickness = new Thickness(1), Opacity = 0 };
        plate.SetResourceReference(Border.BackgroundProperty, "Plate");
        plate.SetResourceReference(Border.BorderBrushProperty, "PlateRim");
        row.Background = Brushes.Transparent;
        row.MouseEnter += (_, _) => plate.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
        row.MouseLeave += (_, _) => plate.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)));
        return plate;
    }

    protected Grid AddSwitch(string key, string? failure = null)
    {
        OnOff box = CreateSwitch(key, failure);
        return AddRow(App.Words["set." + key], GetDescription(key), box);
    }

    protected OnOff CreateSwitch(string key, string? failure = null)
    {
        OnOff box = null!;
        box = new OnOff(App.Words["set." + key], async on =>
        {
            box.IsEnabled = false;
            await Link.SetSetting(key, on ? "on" : "off", failure);
            box.IsEnabled = true;
            box.IsChecked = Link.IsOn(key);
        });
        AddRefresh(() => box.IsChecked = Link.IsOn(key));
        return box;
    }

    protected Grid AddChoice(string key)
    {
        string[] choices = Link.GetChoices(key);
        Border segments = UiFactory.CreateSegments(
            App.Words["set." + key], choices.Select(c => (c, App.Words[$"choice.{key}.{c}"])).ToArray(), async value => await Link.SetSetting(key, value), out Action<string> select);
        AddRefresh(() => select(Link.GetText(key)));
        return AddRow(App.Words["set." + key], GetDescription(key), segments);
    }

    protected Grid AddAmount(string key, double max, double step, string unit)
    {
        TextBlock value = UiFactory.CreateText(string.Empty, 14, "Muted");
        value.MinWidth = 76;
        value.TextAlignment = TextAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        var slider = new Slider { Maximum = max, Width = 180, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 5 };
        slider.SetResourceReference(StyleProperty, "Level");
        slider.SetName(App.Words["set." + key]);
        int turn = 0;
        slider.ValueChanged += async (_, _) =>
        {
            value.Text = App.Words.FormatText(unit, slider.Value);
            if (Quiet)
            {
                return;
            }

            int mine = ++turn;
            await Task.Delay(180);
            if (mine == turn)
            {
                await Link.SetSetting(key, ProgramLink.FormatNumber(slider.Value));
            }
        };
        AddRefresh(() =>
        {
            if (!slider.IsMouseCaptureWithin)
            {
                slider.Value = Link.GetNumber(key);
                value.Text = App.Words.FormatText(unit, Link.GetNumber(key));
            }
        });
        return AddRow(App.Words["set." + key], GetDescription(key), UiFactory.CreateRow(0, slider, value));
    }

    protected void SetNeeded(Grid row, Func<bool> needed) => AddRefresh(() =>
    {
        row.IsEnabled = needed();
        row.Opacity = needed() ? 1 : 0.42;
    });

    private static string? GetDescription(string key) => App.Words[$"set.{key}.more"] is { } more && more != $"set.{key}.more" ? more : null;
}
