using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace ScreenSeam.Ui.Glass;

internal sealed class GlassPane : Grid
{
    private const double Reach = 48;

    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(
        nameof(Radius), typeof(double), typeof(GlassPane), new PropertyMetadata(24.0, (d, _) => ((GlassPane)d).UpdateShape()));

    private readonly Rectangle _picture = new() { Margin = new Thickness(-Reach) };
    private readonly VisualBrush _brush = new() { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
    private readonly GlassEffect? _glass;
    private readonly Grid _surface = new();
    private readonly Border _plain = new() { BorderThickness = new Thickness(1) };
    private readonly Border _shadow = new() { IsHitTestVisible = false };
    private readonly ContentPresenter _content = new();
    private Visual? _behind;
    private Rect _seen;

    public GlassPane()
    {
        _shadow.Background = new SolidColorBrush(Colors.Black);
        _shadow.Effect = new BlurEffect { Radius = 30, RenderingBias = RenderingBias.Performance };
        _shadow.Margin = new Thickness(2, 9, 2, -9);
        _shadow.SetResourceReference(OpacityProperty, "GlassShadow");
        Children.Add(_shadow);

        if (Available)
        {
            _glass = new GlassEffect();
            _picture.Fill = _brush;
            _picture.Effect = new BlurEffect { Radius = 26, RenderingBias = RenderingBias.Performance };
            var clip = new Grid { ClipToBounds = true };

            var ground = new Rectangle();
            ground.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Ground");
            clip.Children.Add(ground);
            clip.Children.Add(_picture);
            _surface.Children.Add(clip);
            _surface.Effect = _glass;
            _surface.IsHitTestVisible = false;
            Children.Add(_surface);
            LayoutUpdated += (_, _) => UpdateBackground();
        }
        else
        {
            _plain.SetResourceReference(Border.BackgroundProperty, "Surface");
            _plain.SetResourceReference(Border.BorderBrushProperty, "Line");
            Children.Add(_plain);
        }

        Background = Brushes.Transparent;
        Children.Add(_content);
        SizeChanged += (_, _) => UpdateShape();
        Loaded += (_, _) =>
        {
            Appearance.Changed -= UpdateShape;
            Appearance.Changed += UpdateShape;
            UpdateShape();
        };
        Unloaded += (_, _) => Appearance.Changed -= UpdateShape;
    }

    public static bool Available { get; } =
        RenderCapability.Tier >> 16 >= 2 && RenderCapability.IsPixelShaderVersionSupported(3, 0) && !SystemParameters.HighContrast &&
        !SystemParameters.IsRemoteSession && Appearance.TransparencyOn;

    public double Radius
    {
        get => (double)GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    public Visual? Behind
    {
        get => _behind;
        set
        {
            _behind = value;
            _brush.Visual = value;
            UpdateBackground();
        }
    }

    public bool? Dark { get; init; }

    public double Cover { get; init; } = 0.62;

    public UIElement? Child
    {
        get => _content.Content as UIElement;
        set => _content.Content = value;
    }

    public void AnimateMove(DependencyProperty way, DoubleAnimation animation)
    {
        void Step(object? sender, EventArgs e) => UpdateBackground();
        CompositionTarget.Rendering += Step;
        animation.Completed += (_, _) =>
        {
            CompositionTarget.Rendering -= Step;
            UpdateBackground();
        };
        RenderTransform.BeginAnimation(way, animation);
    }

    private void UpdateShape()
    {
        double radius = Math.Min(Radius, Math.Min(ActualWidth, ActualHeight) / 2);
        _shadow.CornerRadius = _plain.CornerRadius = new CornerRadius(radius);
        if (_glass is null || ActualWidth <= 0)
        {
            return;
        }

        bool dark = Dark ?? Appearance.Dark;
        _glass.Shape = new Point4D(ActualWidth, ActualHeight, radius, VisualTreeHelper.GetDpi(this).DpiScaleX);
        _glass.Tint = dark ? new Point4D(0.125, 0.125, 0.135, Cover) : new Point4D(0.99, 0.99, 0.995, Cover);
        _glass.Look = dark ? new Point4D(18, 26, 0.55, 0.05) : new Point4D(18, 26, 1.0, -0.17);
    }

    private void UpdateBackground()
    {
        if (_behind is not UIElement behind || ActualWidth <= 0 || !IsVisible || PresentationSource.FromVisual(this) is null)
        {
            return;
        }

        if (Window.GetWindow(this) is not { } window || !window.IsAncestorOf(behind))
        {
            return;
        }

        Point corner = behind.TransformToAncestor(window).Inverse?.Transform(TransformToAncestor(window).Transform(default)) ?? default;
        var seen = new Rect(corner.X - Reach, corner.Y - Reach, ActualWidth + (2 * Reach), ActualHeight + (2 * Reach));
        if (seen != _seen)
        {
            _seen = seen;
            _brush.Viewbox = seen;
        }
    }
}
