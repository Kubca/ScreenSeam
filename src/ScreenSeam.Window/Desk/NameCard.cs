using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ScreenSeam.Control;
using ScreenSeam.Desk;
using ScreenSeam.Ui.Glass;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Desk;

internal sealed class NameCard : ScreenWindow
{
    private const double CardWidth = 440;
    private const double CardHeight = 268;
    private const double Around = 44;

    private NameCard(DisplayItem display, PixelArea place, BitmapSource? behind)
        : base(place, false)
    {
        var ground = new Image { Source = behind, Stretch = Stretch.Fill };
        bool dark = behind is null ? Appearance.Dark : IsDark(behind);
        ResourceDictionary colors = Appearance.LoadColors(dark);
        Resources.MergedDictionaries.Add(colors);
        var logo = new LogoView { Height = 52, Width = 200, Ink = (Brush)colors["Text"] };
        logo.ShowLogo(display.Logo, display.Maker);
        StackPanel words = UiFactory.CreateColumn(
            0, logo, UiFactory.CreateText(display.Name, 22, strong: true).SetAlignment(HorizontalAlignment.Center).SetMargin(top: 22),
            UiFactory.CreateText($"{display.Pixels.Width} × {display.Pixels.Height}, {Math.Round(display.Hz)} Hz", 15, "Muted").SetAlignment(HorizontalAlignment.Center).SetMargin(top: 4));
        words.VerticalAlignment = VerticalAlignment.Center;
        words.Margin = new Thickness(28, 22, 28, 0);
        var inside = new Grid();
        inside.Children.Add(UiFactory.CreateText(display.Number.ToString(), 26, "Accent", strong: true).SetAlignment(HorizontalAlignment.Left, VerticalAlignment.Top).SetMargin(24, 16));
        inside.Children.Add(words);
        var card = new GlassPane { Behind = ground, Dark = dark, Cover = 0.84, Radius = 34, Width = CardWidth, Height = CardHeight, Child = inside };
        card.SetAlignment(HorizontalAlignment.Center, VerticalAlignment.Center);
        var all = new Grid();
        all.Children.Add(ground);
        all.Children.Add(card);
        Content = all;
        Title = "ScreenSeam";
        if (Appearance.Motion)
        {
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            var scale = new ScaleTransform(0.94, 0.94);
            card.RenderTransform = scale;
            var grow = new DoubleAnimation(1, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        }
    }

    private static bool IsDark(BitmapSource picture)
    {
        var small = new FormatConvertedBitmap(new TransformedBitmap(picture, new ScaleTransform(16.0 / picture.PixelWidth, 16.0 / picture.PixelHeight)), PixelFormats.Gray8, null, 0);
        var points = new byte[small.PixelWidth * small.PixelHeight];
        small.CopyPixels(points, small.PixelWidth, 0);
        return points.Average(p => (double)p) < 118;
    }

    public static async void ShowNames(Action done)
    {
        DisplayItem[] displays;
        try
        {
            Reply look = await SeamClient.SendCommand("get", ["app.look"]);
            Reply language = await SeamClient.SendCommand("get", ["app.language"]);
            Appearance.SetTheme((string)look.Data!["value"]!);
            App.SetLanguage((string)language.Data!["value"]!);
            displays = ProgramLink.ParseDisplays((await SeamClient.SendCommand("displays", [])).Data!);
        }
        catch (Exception ex) when (ex is ControlException || SeamClient.IsConnectionProblem(ex))
        {
            done();
            return;
        }

        var cards = new List<NameCard>();
        foreach (DisplayItem display in displays)
        {
            int width = Math.Min(display.Pixels.Width, (int)((CardWidth + (2 * Around)) * display.Scale));
            int height = Math.Min(display.Pixels.Height, (int)((CardHeight + (2 * Around)) * display.Scale));
            var place = new PixelArea(display.Pixels.Left + ((display.Pixels.Width - width) / 2), display.Pixels.Top + ((display.Pixels.Height - height) / 2), width, height);
            cards.Add(new NameCard(display, place, CapturePicture(place)));
        }

        foreach (NameCard card in cards)
        {
            card.MouseDown += (_, _) => done();
            card.Show();
        }

        var time = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        time.Tick += (_, _) => done();
        time.Start();
    }
}
