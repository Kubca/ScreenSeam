using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using ScreenSeam.Desk;

namespace ScreenSeam.Ui.Desk;

internal sealed class DeskView : Canvas
{
    private const double GridStep = 100;

    private readonly Dictionary<string, Tile> _tiles = [];
    private readonly Canvas _under = new() { IsHitTestVisible = false };
    private readonly Canvas _over = new() { IsHitTestVisible = false };
    private readonly Ellipse _cursor = new() { Width = 13, Height = 13, StrokeThickness = 2.5, Stroke = Brushes.White, Visibility = Visibility.Hidden };
    private readonly DispatcherTimer _follow = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(25) };
    private readonly Stopwatch _way = new();

    private DisplayItem[] _displays = [];
    private Area[] _areas = [];
    private List<Seam> _seams = [];
    private double _scale = 1;
    private DeskPoint _origin;
    private (double Scale, DeskPoint Origin, Area[] Areas) _from;
    private double _roomRight;
    private bool _working;
    private int _cursorOn = -1;

    private int _dragged = -1;
    private Point _grab;
    private Area _start;
    private bool _moved;
    private double? _lineX;
    private double? _lineY;

    public DeskView()
    {
        ClipToBounds = true;
        Background = Brushes.Transparent;
        _cursor.SetResourceReference(Shape.FillProperty, "Accent");
        _cursor.Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = 0.35 };
        SetZIndex(_under, 0);
        SetZIndex(_over, 20);
        Children.Add(_under);
        Children.Add(_over);
        _over.Children.Add(_cursor);
        SizeChanged += (_, _) => FitDesk(false);
        Appearance.Changed += InvalidateVisual;
        _follow.Tick += (_, _) => FollowCursor();
        IsVisibleChanged += (_, _) => _follow.IsEnabled = IsVisible;
        MouseLeftButtonDown += (_, _) => Chosen?.Invoke(null);
    }

    public event Action<DisplayItem?>? Chosen;

    public event Action<Area[]>? Placed;

    public event Action<DisplayItem, Area>? Moving;

    public double RoomRight
    {
        set
        {
            _roomRight = value;
            FitDesk(true);
        }
    }

    public Area[] Areas => _areas;

    public void ShowDisplays(DisplayItem[] displays, bool working)
    {
        if (_dragged >= 0)
        {
            return;
        }

        _working = working;
        bool same = displays.Select(d => d.Id).SequenceEqual(_displays.Select(d => d.Id));
        _displays = displays;
        Area[] areas = displays.Select(d => d.Desk).ToArray();
        if (!same)
        {
            foreach (Tile old in _tiles.Values)
            {
                Children.Remove(old);
            }

            _tiles.Clear();
            for (int i = 0; i < displays.Length; i++)
            {
                AddTile(displays[i], i);
            }

            _areas = areas;
            FitDesk(false);
        }
        else
        {
            Area[] before = _areas;
            _areas = areas;
            FitDesk(!before.SequenceEqual(areas), before);
        }

        foreach (DisplayItem display in displays)
        {
            _tiles[display.Id].ShowDisplay(display);
        }
    }

    public void SelectDisplay(string? id)
    {
        foreach ((string key, Tile tile) in _tiles)
        {
            tile.Selected = key == id;
        }
    }

    protected override void OnRender(DrawingContext canvas)
    {
        base.OnRender(canvas);
        if (_displays.Length == 0)
        {
            return;
        }

        double step = GridStep * _scale;
        Brush dot = Appearance.GetBrush("Line");
        double startX = _origin.X % step;
        double startY = _origin.Y % step;
        for (double x = startX - step; x < ActualWidth + step; x += step)
        {
            for (double y = startY - step; y < ActualHeight + step; y += step)
            {
                canvas.DrawEllipse(dot, null, new Point(x, y), 1.4, 1.4);
            }
        }
    }

    private void AddTile(DisplayItem display, int index)
    {
        var tile = new Tile();
        tile.ShowDisplay(display);
        SetZIndex(tile, 5);
        tile.MouseLeftButtonDown += (_, e) => StartDrag(index, tile, e);
        tile.MouseMove += (_, e) => DragTile(index, e);
        tile.MouseLeftButtonUp += (_, _) => EndDrag(index, tile);
        tile.LostMouseCapture += (_, _) => EndDrag(index, tile);
        tile.Pressed += () => Chosen?.Invoke(_displays[index]);
        tile.KeyDown += (_, e) => MoveTileByKey(index, e);
        _tiles[display.Id] = tile;
        Children.Add(tile);
    }

    private void FitDesk(bool animate, Area[]? before = null)
    {
        if (_areas.Length == 0 || ActualWidth < 100 || ActualHeight < 100)
        {
            return;
        }

        _from = (_scale, _origin, before ?? _areas);
        Area all = DeskLayout.GetBounds(_areas);
        double width = ActualWidth - _roomRight - 128;
        double height = ActualHeight - 260;
        _scale = Math.Clamp(Math.Min(width / all.Width, height / all.Height), 0.05, 0.95);
        _origin = new DeskPoint(
            64 + ((width - (all.Width * _scale)) / 2) - (all.Left * _scale),
            124 + ((height - (all.Height * _scale)) / 2) - (all.Top * _scale));
        CompositionTarget.Rendering -= AnimateTiles;
        if (animate && Appearance.Motion && IsVisible)
        {
            _way.Restart();
            CompositionTarget.Rendering += AnimateTiles;
        }
        else
        {
            ArrangeTiles(1);
        }
    }

    private void AnimateTiles(object? sender, EventArgs e)
    {
        double t = Math.Min(1, _way.Elapsed.TotalMilliseconds / 260);
        if (t >= 1)
        {
            CompositionTarget.Rendering -= AnimateTiles;
        }

        ArrangeTiles(1 - Math.Pow(1 - t, 3));
    }

    private void ArrangeTiles(double t)
    {
        double scale = _from.Scale + ((_scale - _from.Scale) * t);
        DeskPoint origin = _from.Origin + ((_origin - _from.Origin) * t);
        for (int i = 0; i < _areas.Length; i++)
        {
            Area a = _areas[i];
            if (t < 1 && i < _from.Areas.Length)
            {
                Area f = _from.Areas[i];
                a = new Area(f.Left + ((a.Left - f.Left) * t), f.Top + ((a.Top - f.Top) * t), f.Right + ((a.Right - f.Right) * t), f.Bottom + ((a.Bottom - f.Bottom) * t));
            }

            Tile tile = _tiles[_displays[i].Id];
            SetLeft(tile, Math.Round((a.Left * scale) + origin.X, 1) + 2);
            SetTop(tile, Math.Round((a.Top * scale) + origin.Y, 1) + 2);
            tile.Width = Math.Max(10, (a.Width * scale) - 4);
            tile.Height = Math.Max(10, (a.Height * scale) - 4);
        }

        if (t >= 1)
        {
            DrawSeams();
        }
        else
        {
            _under.Children.Clear();
        }

        InvalidateVisual();
    }

    private Point ToView(double x, double y) => new((x * _scale) + _origin.X, (y * _scale) + _origin.Y);

    private void DrawSeams()
    {
        _seams = DeskLayout.FindSeams(_areas);
        _under.Children.Clear();
        SetZIndex(_under, _dragged >= 0 ? 0 : 10);
        foreach (Seam seam in _seams)
        {
            double ends = Math.Min(9 / _scale, (seam.End - seam.Start) / 3);
            Point from = seam.Upright ? ToView(seam.At, seam.Start + ends) : ToView(seam.Start + ends, seam.At);
            Point to = seam.Upright ? ToView(seam.At, seam.End - ends) : ToView(seam.End - ends, seam.At);
            var line = new System.Windows.Shapes.Line
            {
                X1 = from.X,
                Y1 = from.Y,
                X2 = to.X,
                Y2 = to.Y,
                StrokeThickness = 3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            };
            line.SetResourceReference(Shape.StrokeProperty, _working ? "Accent" : "Faint");
            _under.Children.Add(line);
        }

        if (_dragged >= 0)
        {
            ShowGuide(_lineX, true);
            ShowGuide(_lineY, false);
        }
    }

    private void ShowGuide(double? place, bool upright)
    {
        if (place is not { } at)
        {
            return;
        }

        Point p = ToView(at, at);
        var line = new System.Windows.Shapes.Line
        {
            X1 = upright ? p.X : 0,
            X2 = upright ? p.X : ActualWidth,
            Y1 = upright ? 0 : p.Y,
            Y2 = upright ? ActualHeight : p.Y,
            StrokeThickness = 1,
            StrokeDashArray = [4, 4],
        };
        line.SetResourceReference(Shape.StrokeProperty, "Accent");
        _under.Children.Add(line);
    }

    private void StartDrag(int index, Tile tile, MouseButtonEventArgs e)
    {
        e.Handled = true;
        tile.Focus();
        CompositionTarget.Rendering -= AnimateTiles;
        ArrangeTiles(1);
        _dragged = index;
        _moved = false;
        _grab = e.GetPosition(this);
        _start = _areas[index];
        SetZIndex(tile, 6);
        tile.CaptureMouse();
    }

    private void DragTile(int index, MouseEventArgs e)
    {
        if (_dragged != index)
        {
            return;
        }

        Point now = e.GetPosition(this);
        Vector way = now - _grab;
        if (!_moved && way.Length < 4)
        {
            return;
        }

        _moved = true;
        Area wanted = _start.MoveBy(way.X / _scale, way.Y / _scale);
        Area[] others = _areas.Where((_, i) => i != index).ToArray();
        _lineX = _lineY = null;
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            wanted = DeskLayout.SnapArea(wanted, others, 9 / _scale, out _lineX, out _lineY);
        }

        _areas = _areas.Select((a, i) => i == index ? wanted : a).ToArray();
        ArrangeTiles(1);
        Moving?.Invoke(_displays[index], wanted);
    }

    private void EndDrag(int index, Tile tile)
    {
        if (_dragged != index)
        {
            return;
        }

        _dragged = -1;
        _lineX = _lineY = null;
        SetZIndex(tile, 5);
        tile.ReleaseMouseCapture();
        if (!_moved)
        {
            Chosen?.Invoke(_displays[index]);
            return;
        }

        FinishMove(index);
    }

    private void MoveTileByKey(int index, KeyEventArgs e)
    {
        double step = Keyboard.Modifiers == ModifierKeys.Shift ? 10 : 1;
        (double x, double y) = e.Key switch
        {
            Key.Left => (-step, 0.0),
            Key.Right => (step, 0.0),
            Key.Up => (0.0, -step),
            Key.Down => (0.0, step),
            _ => (0.0, 0.0),
        };
        if (e.Key is Key.Enter or Key.Space)
        {
            Chosen?.Invoke(_displays[index]);
        }
        else if (x != 0 || y != 0)
        {
            _areas = _areas.Select((a, i) => i == index ? a.MoveBy(x, y) : a).ToArray();
            FinishMove(index);
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void FinishMove(int index)
    {
        Area[] before = _areas;
        Area free = DeskLayout.FindFreePlace(_areas[index], _areas.Where((_, i) => i != index).ToArray());
        Area[] placed = _areas.Select((a, i) => i == index ? free : a).ToArray();

        int main = Math.Max(0, Array.FindIndex(_displays, d => d.Main));
        double x = placed[main].Left;
        double y = placed[main].Top;
        _areas = placed.Select(a => a.MoveBy(-x, -y)).ToArray();
        _from = default;
        DeskPoint old = _origin;
        double oldScale = _scale;
        FitDesk(true, before.Select(a => a.MoveBy(-x, -y)).ToArray());
        if (_way.IsRunning)
        {
            _from = (oldScale, new DeskPoint(old.X + (x * oldScale), old.Y + (y * oldScale)), _from.Areas!);
        }

        Placed?.Invoke(_areas);
    }

    private void FollowCursor()
    {
        if (_dragged >= 0 || !GetCursorPos(out PixelPoint at))
        {
            _cursor.Visibility = Visibility.Hidden;
            return;
        }

        int on = Array.FindIndex(_displays, d => d.Pixels.Contains(at));
        if (on < 0 || on >= _areas.Length)
        {
            return;
        }

        DisplayItem display = _displays[on];
        Area area = _areas[on];
        Point place = ToView(
            area.Left + ((at.X - display.Pixels.Left + 0.5) / display.Pixels.Width * area.Width), area.Top + ((at.Y - display.Pixels.Top + 0.5) / display.Pixels.Height * area.Height));
        _cursor.Visibility = Visibility.Visible;
        SetLeft(_cursor, place.X - 6.5);
        SetTop(_cursor, place.Y - 6.5);
        if (_cursorOn >= 0 && _cursorOn != on && _working)
        {
            AnimateCrossing(_cursorOn, on, place);
        }

        _cursorOn = on;
    }

    private void AnimateCrossing(int from, int to, Point place)
    {
        int index = _seams.FindIndex(s => (s.From == from && s.To == to) || (s.From == to && s.To == from));
        if (index < 0 || !Appearance.Motion)
        {
            return;
        }

        Seam seam = _seams[index];
        Point middle = seam.Upright ? new Point(ToView(seam.At, 0).X, place.Y) : new Point(place.X, ToView(0, seam.At).Y);
        Color color = Appearance.GetColor("Accent");
        var glow = new Ellipse
        {
            Width = 120,
            Height = 120,
            IsHitTestVisible = false,
            Fill = new RadialGradientBrush(Color.FromArgb(190, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B)),
        };
        SetLeft(glow, middle.X - 60);
        SetTop(glow, middle.Y - 60);
        _over.Children.Insert(0, glow);
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(650)) { EasingFunction = new QuadraticEase() };
        fade.Completed += (_, _) => _over.Children.Remove(glow);
        glow.BeginAnimation(OpacityProperty, fade);
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PixelPoint point);
}
