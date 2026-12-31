using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace ScreenSeam.Ui.Parts;

internal static class UiFactory
{
    public static TextBlock CreateText(string text, double size = 14, string color = "Text", bool strong = false, bool wrap = false)
    {
        var block = new TextBlock { Text = text, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
        if (wrap)
        {
            block.TextWrapping = TextWrapping.Wrap;
            block.TextTrimming = TextTrimming.None;
            block.LineHeight = Math.Round(size * 1.45);
        }

        if (size >= 20)
        {
            block.SetResourceReference(TextBlock.FontFamilyProperty, "FaceLarge");
        }

        block.SetResourceReference(TextBlock.ForegroundProperty, color);
        return block;
    }

    public static Button CreateButton(string text, Action click, string style = "Button")
    {
        var button = new Button { Content = text };
        button.SetResourceReference(FrameworkElement.StyleProperty, style);
        button.Click += (_, _) => click();
        return button;
    }

    public static Button CreateIconButton(string sign, string name, Action click, string style = "Sign")
    {
        Button button = CreateButton(sign, click, style);
        button.ToolTip = name;
        AutomationProperties.SetName(button, name);
        return button;
    }

    public static StackPanel CreateRow(double gap, params UIElement[] items) => CreateStack(Orientation.Horizontal, gap, items);

    public static StackPanel CreateColumn(double gap, params UIElement[] items) => CreateStack(Orientation.Vertical, gap, items);

    public static T SetMargin<T>(this T element, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    public static T SetAlignment<T>(this T element, HorizontalAlignment x, VerticalAlignment y = VerticalAlignment.Stretch) where T : FrameworkElement
    {
        element.HorizontalAlignment = x;
        element.VerticalAlignment = y;
        return element;
    }

    public static T SetName<T>(this T element, string name) where T : DependencyObject
    {
        AutomationProperties.SetName(element, name);
        return element;
    }

    public static Border CreateLine()
    {
        var line = new Border { Height = 1, SnapsToDevicePixels = true };
        line.SetResourceReference(Border.BackgroundProperty, "Line");
        return line;
    }

    public static Border CreateSegments(string name, (string Value, string Text)[] choices, Action<string> chosen, out Action<string> select)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var buttons = new Dictionary<string, RadioButton>();
        bool quiet = false;
        foreach ((string value, string text) in choices)
        {
            var button = new RadioButton { Content = text, GroupName = name + row.GetHashCode() };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Segment");
            button.Checked += (_, _) =>
            {
                if (!quiet)
                {
                    chosen(value);
                }
            };
            buttons[value] = button;
            row.Children.Add(button);
        }

        select = value =>
        {
            quiet = true;
            foreach ((string key, RadioButton button) in buttons)
            {
                button.IsChecked = key == value;
            }

            quiet = false;
        };
        var frame = new Border { CornerRadius = new CornerRadius(17), Padding = new Thickness(2), Child = row, VerticalAlignment = VerticalAlignment.Center };
        frame.SetResourceReference(Border.BackgroundProperty, "Pressed");
        AutomationProperties.SetName(frame, name);
        return frame;
    }

    private static StackPanel CreateStack(Orientation way, double gap, UIElement[] items)
    {
        var panel = new StackPanel { Orientation = way };
        foreach (UIElement item in items)
        {
            if (item is FrameworkElement element && panel.Children.Count > 0)
            {
                Thickness margin = element.Margin;
                element.Margin = way == Orientation.Horizontal
                    ? new Thickness(margin.Left + gap, margin.Top, margin.Right, margin.Bottom)
                    : new Thickness(margin.Left, margin.Top + gap, margin.Right, margin.Bottom);
            }

            panel.Children.Add(item);
        }

        return panel;
    }
}
