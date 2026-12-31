using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

namespace ScreenSeam.Ui.Glass;

internal sealed class GlassEffect : ShaderEffect
{
    public static readonly DependencyProperty BehindProperty = RegisterPixelShaderSamplerProperty("Behind", typeof(GlassEffect), 0);

    public static readonly DependencyProperty ShapeProperty = RegisterValue("Shape", 0, new Point4D(100, 100, 20, 1));

    public static readonly DependencyProperty TintProperty = RegisterValue("Tint", 1, new Point4D(1, 1, 1, 0.6));

    public static readonly DependencyProperty LookProperty = RegisterValue("Look", 2, new Point4D(20, 26, 1, 0.16));

    private static readonly PixelShader Shader = new() { UriSource = new Uri("pack://application:,,,/ScreenSeamWindow;component/Glass/glass.ps") };

    public GlassEffect()
    {
        PixelShader = Shader;
        UpdateShaderValue(BehindProperty);
        UpdateShaderValue(ShapeProperty);
        UpdateShaderValue(TintProperty);
        UpdateShaderValue(LookProperty);
    }

    public Point4D Shape
    {
        set => SetValue(ShapeProperty, value);
    }

    public Point4D Tint
    {
        set => SetValue(TintProperty, value);
    }

    public Point4D Look
    {
        set => SetValue(LookProperty, value);
    }

    private static DependencyProperty RegisterValue(string name, int register, Point4D value) => DependencyProperty.Register(
        name, typeof(Point4D), typeof(GlassEffect), new UIPropertyMetadata(value, PixelShaderConstantCallback(register)));
}
