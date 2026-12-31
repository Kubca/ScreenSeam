using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenSeam.Desk;
using ScreenSeam.Ui.Glass;
using ScreenSeam.Ui.Parts;
using ScreenSeam.Wallpaper;

namespace ScreenSeam.Ui.Desk;

internal sealed class LinesWindow : ScreenWindow
{
    private static List<LinesWindow> s_open = [];
    private static Area[] s_areas = [];
    private static BitmapSource? s_picture;
    private static PicturePlan s_plan;
    private static bool s_showPicture;

    private readonly DisplayItem[] _displays;
    private readonly int _index;
    private readonly Action<Area[]> _save;
    private readonly Lines _lines;
    private readonly TextBlock _offset = UiFactory.CreateText(string.Empty, 15, "Muted");
    private PixelPoint _grab;
    private Area _start;

    private LinesWindow(DisplayItem[] displays, int index, Action<Area[]> save)
        : base(displays[index].Pixels, displays[index].Main)
    {
        _displays = displays;
        _index = index;
        _save = save;
        DisplayItem display = displays[index];
        _lines = new Lines(() => s_areas[_index]);

        TextBlock title = UiFactory.CreateText(string.Empty, 24, strong: true);
        TextBlock how = UiFactory.CreateText(string.Empty, 15, "Muted", wrap: true);
        Border ways = UiFactory.CreateSegments(
            App.Words["lines.title"], [("picture", App.Words["lines.picture"]), ("lines", App.Words["lines.lines"])], ShowWay, out Action<string> select);
        ways.HorizontalAlignment = HorizontalAlignment.Left;
        ways.Visibility = s_picture is null ? Visibility.Collapsed : Visibility.Visible;
        select(s_showPicture ? "picture" : "lines");
        ShowWords();

        Button primary = UiFactory.CreateButton(App.Words["lines.save"], SaveLines, "BarPrimary");
        StackPanel words = display.Main
            ? UiFactory.CreateColumn(
                0, title, how.SetMargin(top: 8),
                UiFactory.CreateText(App.Words["lines.fixed"], 15, "Muted", wrap: true).SetMargin(top: 8),
                ways.SetMargin(top: 16),
                UiFactory.CreateRow(8, primary, UiFactory.CreateButton(App.Words["lines.cancel"], CloseLines, "Bar")).SetMargin(top: 20))
            : UiFactory.CreateColumn(0, UiFactory.CreateText(display.Name, 18, strong: true), _offset.SetMargin(top: 4));
        words.Margin = new Thickness(28, 22, 28, 24);
        var card = new GlassPane { Behind = _lines, Cover = 0.88, Radius = 28, Child = words };
        if (display.Main)
        {
            card.Width = 440;
        }

        card.SetAlignment(HorizontalAlignment.Center, VerticalAlignment.Center);
        var all = new Grid();
        all.Children.Add(_lines);
        all.Children.Add(card);
        Content = all;
        Title = App.Words["lines.title"];
        Cursor = display.Main ? Cursors.Arrow : Cursors.SizeAll;
        ShowOffset();
        if (!display.Main)
        {
            MouseLeftButtonDown += StartDrag;
            MouseMove += DragLines;
            MouseLeftButtonUp += (_, _) => ReleaseMouseCapture();
        }

        PreviewKeyDown += OnKeyPressed;

        void ShowWay(string way)
        {
            s_showPicture = way == "picture";
            s_open.ForEach(w => w._lines.InvalidateVisual());
            ShowWords();
        }

        void ShowWords()
        {
            title.Text = App.Words[s_showPicture ? "lines.title.picture" : "lines.title"];
            how.Text = App.Words[s_showPicture ? "lines.how.picture" : "lines.how"];
        }
    }

    public static void OpenLines(DisplayItem[] displays, BitmapSource? picture, Action<Area[]> save)
    {
        if (s_open.Count > 0 || displays.Length < 2)
        {
            return;
        }

        s_areas = displays.Select(d => d.Desk).ToArray();
        s_picture = picture;
        s_showPicture = picture is not null;
        s_plan = picture is null ? default : PicturePlan.CoverDesk(s_areas, picture.PixelWidth, picture.PixelHeight);
        s_open = displays.Select((_, i) => new LinesWindow(displays, i, save)).ToList();
        s_open.ForEach(w => w.Show());
        s_open.FirstOrDefault(w => w._displays[w._index].Main)?.Activate();
    }

    private static void CloseLines()
    {
        List<LinesWindow> open = s_open;
        s_open = [];
        s_picture = null;
        open.ForEach(w => w.Close());
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        CloseLines();
    }

    private void SaveLines()
    {
        CloseLines();
        int main = Math.Max(0, Array.FindIndex(_displays, d => d.Main));
        double x = s_areas[main].Left;
        double y = s_areas[main].Top;
        _save(s_areas.Select(a => a.MoveBy(-x, -y)).ToArray());
    }

    private void StartDrag(object sender, MouseButtonEventArgs e)
    {
        GetCursorPos(out _grab);
        _start = s_areas[_index];
        CaptureMouse();
        Activate();
    }

    private void DragLines(object sender, MouseEventArgs e)
    {
        if (!IsMouseCaptured)
        {
            return;
        }

        GetCursorPos(out PixelPoint now);
        DisplayItem d = _displays[_index];

        MoveLines(_start.MoveBy((_grab.X - now.X) * _start.Width / d.Pixels.Width, (_grab.Y - now.Y) * _start.Height / d.Pixels.Height));
    }

    private void OnKeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseLines();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && Keyboard.FocusedElement is not Button)
        {
            SaveLines();
            e.Handled = true;
            return;
        }

        if (_displays[_index].Main)
        {
            return;
        }

        double step = Keyboard.Modifiers == ModifierKeys.Shift ? 1 : 0.1;
        (double x, double y) = e.Key switch
        {
            Key.Left => (step, 0.0),
            Key.Right => (-step, 0.0),
            Key.Up => (0.0, step),
            Key.Down => (0.0, -step),
            _ => (0.0, 0.0),
        };
        if (x != 0 || y != 0)
        {
            MoveLines(s_areas[_index].MoveBy(x, y));
            e.Handled = true;
        }
    }

    private void MoveLines(Area wanted)
    {
        s_areas[_index] = DeskLayout.FindFreePlace(wanted, s_areas.Where((_, i) => i != _index).ToArray());
        _lines.InvalidateVisual();
        ShowOffset();
    }

    private void ShowOffset()
    {
        Area a = s_areas[_index];
        _offset.Text = string.Format(CultureInfo.CurrentCulture, "{0:0.0} × {1:0.0} mm", a.Left, a.Top);
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PixelPoint point);

    private sealed class Lines : FrameworkElement
    {
        private readonly Func<Area> _place;

        public Lines(Func<Area> place)
        {
            _place = place;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        protected override void OnRender(DrawingContext canvas)
        {
            Area area = _place();
            double x = ActualWidth / area.Width;
            double y = ActualHeight / area.Height;
            canvas.DrawRectangle(Appearance.GetBrush("Ground"), null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (ActualWidth < 10)
            {
                return;
            }

            canvas.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            if (s_showPicture && s_picture is { } picture)
            {
                canvas.DrawImage(picture, new Rect(
                    (s_plan.Corner.X - area.Left) * x, (s_plan.Corner.Y - area.Top) * y, picture.PixelWidth / s_plan.PixelsPerMm * x, picture.PixelHeight / s_plan.PixelsPerMm * y));
                canvas.Pop();
                return;
            }

            var fine = new Pen(Appearance.GetBrush("Faint"), 0.4 * x);
            var strong = new Pen(Appearance.GetBrush("Text"), 0.7 * x);
            var accent = new Pen(Appearance.GetBrush("Accent"), 1.1 * x);

            const double slant = 160;
            for (double c = Math.Floor((area.Left - area.Bottom) / slant) * slant; c < area.Right - area.Top; c += slant)
            {
                Draw(fine, area.Top + c, area.Top, area.Bottom + c, area.Bottom);
            }

            for (double c = Math.Floor((area.Left + area.Top) / slant) * slant; c < area.Right + area.Bottom; c += slant)
            {
                Draw(fine, c - area.Top, area.Top, c - area.Bottom, area.Bottom);
            }

            const double level = 40;
            for (int i = (int)Math.Ceiling(area.Top / level); i * level < area.Bottom; i++)
            {
                Draw(i % 4 == 0 ? accent : strong, area.Left, i * level, area.Right, i * level);
            }

            for (int i = (int)Math.Ceiling(area.Left / slant); i * slant < area.Right; i++)
            {
                Draw(strong, i * slant, area.Top, i * slant, area.Bottom);
            }

            canvas.Pop();

            void Draw(Pen pen, double x1, double y1, double x2, double y2) => canvas.DrawLine(
                pen, new Point((x1 - area.Left) * x, (y1 - area.Top) * y), new Point((x2 - area.Left) * x, (y2 - area.Top) * y));
        }

        protected override Size MeasureOverride(Size available) => available;

    }
}
