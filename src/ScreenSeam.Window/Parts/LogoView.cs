using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;

namespace ScreenSeam.Ui.Parts;

internal sealed class LogoView : FrameworkElement
{
    private static readonly Dictionary<string, Geometry?> Known = [];

    private Geometry? _logo;
    private string _name = string.Empty;

    public double Balance { get; init; } = 0.62;

    public Brush? Ink { get; set; }

    public bool FromLeft { get; init; }

    public void ShowLogo(string? logo, string name)
    {
        _logo = logo is null ? null : FindLogo(logo);
        _name = name;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 120 : available.Width, double.IsInfinity(available.Height) ? 40 : available.Height);

    protected override void OnRender(DrawingContext canvas)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 4 || height < 4)
        {
            return;
        }

        Brush ink = Ink ?? Appearance.GetBrush("Text");
        if (_logo is { } logo)
        {
            Rect box = logo.Bounds;
            double scale = Math.Min(width / box.Width, height / box.Height);
            double share = box.Width * box.Height * scale * scale / (width * height);
            if (share > Balance)
            {
                scale *= Math.Sqrt(Balance / share);
            }

            canvas.PushTransform(new MatrixTransform(
                scale, 0, 0, scale, FromLeft ? -box.X * scale : (width / 2) - ((box.X + (box.Width / 2)) * scale), (height / 2) - ((box.Y + (box.Height / 2)) * scale)));
            canvas.DrawGeometry(ink, null, logo);
            canvas.Pop();
            return;
        }

        if (_name.Length == 0)
        {
            return;
        }

        var text = new FormattedText(
            _name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            Math.Max(9, height * 0.62), ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (text.Width > width)
        {
            text.SetFontSize(Math.Max(8, height * 0.62 * width / text.Width));
        }

        canvas.DrawText(text, new Point(FromLeft ? 0 : (width - text.Width) / 2, (height - text.Height) / 2));
    }

    private static Geometry? FindLogo(string key)
    {
        if (Known.TryGetValue(key, out Geometry? known))
        {
            return known;
        }

        using Stream? stream = typeof(LogoView).Assembly.GetManifestResourceStream("logo." + key);
        Geometry? logo = null;
        if (stream is not null)
        {
            string path = string.Join(' ', XDocument.Load(stream).Descendants().Where(e => e.Name.LocalName == "path").Select(e => (string?)e.Attribute("d")));
            logo = Geometry.Parse("F1 " + path);
            logo.Freeze();
        }

        return Known[key] = logo;
    }
}
