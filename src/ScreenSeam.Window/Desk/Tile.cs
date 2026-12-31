using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Desk;

internal sealed class Tile : ContentControl
{
    private readonly Border _slab = new() { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1) };
    private readonly Border _ring = new() { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), Margin = new Thickness(-5), IsHitTestVisible = false };
    private readonly LogoView _logo = new() { Ink = new SolidColorBrush(Color.FromRgb(244, 244, 245)) };
    private readonly TextBlock _model = UiFactory.CreateText(string.Empty, 14, "SlabText", strong: true);
    private readonly TextBlock _mode = UiFactory.CreateText(string.Empty, 12, "SlabMuted");
    private readonly Border _taskbar = new() { Height = 4, VerticalAlignment = VerticalAlignment.Bottom, Background = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)), CornerRadius = new CornerRadius(0, 0, 5, 5) };
    private bool _selected;

    public Tile()
    {
        Focusable = true;
        Cursor = System.Windows.Input.Cursors.SizeAll;
        FocusVisualStyle = null;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        _model.TextAlignment = _mode.TextAlignment = TextAlignment.Center;
        _slab.SetResourceReference(Border.BorderBrushProperty, "SlabRim");
        _slab.Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 9, Direction = 270, Opacity = 0.2 };
        _ring.SetResourceReference(Border.BorderBrushProperty, "Accent");
        _ring.Visibility = Visibility.Hidden;

        var words = UiFactory.CreateColumn(4, _logo, _model.SetMargin(top: 10), _mode);
        words.VerticalAlignment = VerticalAlignment.Center;
        var all = new Grid();
        all.Children.Add(_slab);
        all.Children.Add(_taskbar);
        all.Children.Add(words);
        all.Children.Add(_ring);
        Content = all;
        UpdateColors();
        Appearance.Changed += UpdateColors;
        Unloaded += (_, _) => Appearance.Changed -= UpdateColors;
        GotKeyboardFocus += (_, _) => UpdateRing();
        LostKeyboardFocus += (_, _) => UpdateRing();
        SizeChanged += (_, _) => FitContent();
    }

    public event Action? Pressed;

    public DisplayItem? Display { get; private set; }

    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            UpdateRing();
        }
    }

    public void ShowDisplay(DisplayItem display)
    {
        Display = display;
        _logo.ShowLogo(display.Logo, display.Maker);
        _model.Text = display.ShortModel;
        _mode.Text = $"{display.Pixels.Width} × {display.Pixels.Height}, {Math.Round(display.Hz)} Hz";
        _taskbar.Visibility = display.Main ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(this, $"{display.Name}, {_mode.Text}{(display.Main ? ", " + App.Words["panel.main"] : string.Empty)}");
        FitContent();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(Tile tile) : FrameworkElementAutomationPeer(tile), IInvokeProvider
    {
        public void Invoke() => tile.Dispatcher.BeginInvoke(() => tile.Pressed?.Invoke());

        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke ? this : base.GetPattern(pattern);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;

        protected override string GetClassNameCore() => nameof(Tile);
    }

    private void FitContent()
    {
        double width = ActualWidth;
        double height = ActualHeight;
        _logo.Width = Math.Max(8, Math.Min(190, width * 0.52));
        _logo.Height = Math.Max(8, Math.Min(54, height * 0.27));
        _model.Visibility = width > 96 && height > 74 ? Visibility.Visible : Visibility.Collapsed;
        _mode.Visibility = width > 132 && height > 104 ? Visibility.Visible : Visibility.Collapsed;
        _model.MaxWidth = _mode.MaxWidth = Math.Max(0, width - 20);
        _model.FontSize = width > 260 ? 15 : 13;
    }

    private void UpdateRing() => _ring.Visibility = _selected || IsKeyboardFocused ? Visibility.Visible : Visibility.Hidden;

    private void UpdateColors() => _slab.Background = new LinearGradientBrush(Appearance.GetColor("SlabTop"), Appearance.GetColor("SlabBottom"), 90);
}
