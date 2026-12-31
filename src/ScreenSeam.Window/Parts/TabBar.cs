using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ScreenSeam.Ui.Parts;

internal sealed class TabBar : Grid
{
    private const double Corner = 18;

    private readonly List<RadioButton> _tabs = [];
    private readonly RectangleGeometry _pill = new(new Rect(0, 0, 0, 0)) { RadiusX = Corner, RadiusY = Corner };
    private readonly RectangleGeometry _light = new(new Rect(0, 0, 0, 0)) { RadiusX = Corner, RadiusY = Corner };
    private readonly Border _hover = new() { Opacity = 0, IsHitTestVisible = false };
    private int _open;

    public TabBar((string Id, string Text)[] tabs, int open)
    {
        _open = open;
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var words = new StackPanel { Orientation = Orientation.Horizontal };
        foreach ((string id, string text) in tabs)
        {
            int index = _tabs.Count;
            var tab = new RadioButton { Content = text, IsChecked = index == open, GroupName = "tabs" };
            tab.SetResourceReference(StyleProperty, "Tab");
            AutomationProperties.SetAutomationId(tab, id);
            tab.Checked += (_, _) => Chosen?.Invoke(index);
            tab.MouseEnter += (_, _) => ShowHover(index);
            _tabs.Add(tab);
            row.Children.Add(tab);

            TextBlock word = UiFactory.CreateText(text, 14, "InkText");
            word.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(word.SetMargin(15, 0, 15));
        }

        _hover.SetResourceReference(Border.BackgroundProperty, "Hot");
        _hover.Clip = _light;
        var ink = new Border { Clip = _pill, IsHitTestVisible = false };
        ink.SetResourceReference(Border.BackgroundProperty, "Ink");
        var gloss = new Border();
        gloss.SetResourceReference(Border.BackgroundProperty, "InkGloss");
        ink.Child = new Grid { Children = { gloss, words } };

        Children.Add(_hover);
        Children.Add(row);
        Children.Add(ink);
        row.MouseLeave += (_, _) => _hover.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)));
        SizeChanged += (_, _) => _pill.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(GetPlace(_open), TimeSpan.Zero));
    }

    public event Action<int>? Chosen;

    public void SelectTab(int index)
    {
        Rect from = _pill.Rect;
        Rect to = GetPlace(index);
        _open = index;
        _tabs[index].IsChecked = true;
        if (!Appearance.Motion || from.Width <= 0)
        {
            _pill.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(to, TimeSpan.Zero));
            return;
        }

        var stretched = Rect.Union(from, to);
        stretched.Inflate(0, -1.5);
        var flow = new RectAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(400) };
        flow.KeyFrames.Add(new EasingRectKeyFrame(stretched, KeyTime.FromPercent(0.36), new CubicEase { EasingMode = EasingMode.EaseOut }));
        flow.KeyFrames.Add(new EasingRectKeyFrame(to, KeyTime.FromPercent(1), new CubicEase { EasingMode = EasingMode.EaseOut }));
        _pill.BeginAnimation(RectangleGeometry.RectProperty, flow);
    }

    private void ShowHover(int index)
    {
        Rect to = GetPlace(index);
        bool visible = _hover.Opacity > 0.05 && Appearance.Motion;
        _light.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(to, TimeSpan.FromMilliseconds(visible ? 220 : 0)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        _hover.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
    }

    private Rect GetPlace(int index)
    {
        double left = _tabs.Take(index).Sum(t => t.ActualWidth);
        return new Rect(left, 0, _tabs[index].ActualWidth, Math.Max(0, ActualHeight));
    }
}
