using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using ScreenSeam.Desk;
using ScreenSeam.Settings;

namespace ScreenSeam;

internal sealed class TrayPanel : IDisposable
{
    private const int Margin = 26;
    private const int Width = 296;
    private const int HeadHeight = 60;
    private const int SliderHeight = 46;
    private const int RowHeight = 38;
    private const int Pad = 8;

    private readonly Engine _engine;
    private readonly Words _words;
    private readonly bool _dark;
    private readonly double _scale;
    private readonly Action<string> _choose;
    private readonly List<(string Command, string Text)> _rows = [];
    private readonly nint _window;
    private readonly Bitmap _glass;
    private readonly int _w;
    private readonly int _h;
    private readonly int _x;
    private readonly int _y;

    private bool _slider;
    private int? _level;
    private int?[] _levels;
    private int _hot = -1;
    private bool _sliding;
    private int _wanted = -1;
    private int _setting;
    private bool _closed;

    public TrayPanel(Engine engine, Words words, bool dark, Native.RECT icon, bool anyDark, Action<string> choose)
    {
        _engine = engine;
        _words = words;
        _dark = dark;
        _choose = choose;
        nint monitor = Native.MonitorFromPoint(new Native.POINT(icon.Left, icon.Top), 2);
        _scale = Native.GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;

        _rows.Add(("show", words["tray.open"]));
        _rows.Add(("identify", words["tray.identify"]));
        if (anyDark)
        {
            _rows.Add(("wake", words["tray.wake"]));
        }

        _rows.Add(("quit", words["tray.quit"]));
        Panel[] panels = engine.Desk.Panels;
        _levels = panels.Select(engine.Brightness.GetKnownBrightness).ToArray();
        _slider = panels.Any(p => !engine.Brightness.IsNotSupported(p));
        _level = GetAverage(_levels);

        _w = ScaleToPixels(Width + (2 * Margin));
        _h = ScaleToPixels(HeadHeight + (_slider ? SliderHeight : 0) + (_rows.Count * RowHeight) + (2 * Pad) + (2 * Margin));
        (_x, _y) = GetPanelPosition(monitor, icon);
        using (Bitmap behind = CaptureScreen(_x, _y, _w, _h))
        {
            _glass = GlassPainter.DrawGlass(behind, ScaleToPixels(Margin), 22 * _scale, _scale, dark);
        }

        _window = Native.CreateWindowExW(
            Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST, "ScreenSeam.Panel", "ScreenSeam", Native.WS_POPUP, _x, _y, _w, _h, 0, 0, Native.GetModuleHandleW(null), 0);
    }

    public bool Closed => _closed;

    public void ShowPanel()
    {
        bool animate = !SystemParametersInfoW(0x1042, 0, out int on, 0) || on != 0;
        using Bitmap picture = DrawPanel();
        UpdatePicture(picture, animate ? (byte)0 : (byte)255, 0);
        Native.ShowWindow(_window, 5);
        Native.SetForegroundWindow(_window);
        long start = Environment.TickCount64;
        for (double done = 0; animate && done < 1;)
        {
            done = Math.Min(1, (Environment.TickCount64 - start) / 140.0);
            double k = 1 - Math.Pow(1 - done, 3);
            UpdatePicture(picture, (byte)(255 * k), (int)(ScaleToPixels(10) * (1 - k)));
            Native.DwmFlush();
        }

        if (_slider && _level is null)
        {
            Panel[] panels = _engine.Desk.Panels;
            Task.Run(() =>
            {
                _levels = panels.AsParallel().AsOrdered().Select(p => _engine.Brightness.GetBrightness(p)).ToArray();
                _level = GetAverage(_levels);
                Native.PostMessageW(_window, Native.WM_APP, 0, 0);
            });
        }
    }

    public nint? OnMessage(uint message, nint w, nint l)
    {
        const uint activate = 0x0006, keyDown = 0x0100, mouseLeave = 0x02A3, buttonDown = 0x0201;
        int x = (short)(l & 0xFFFF);
        int y = (short)((l >> 16) & 0xFFFF);
        switch (message)
        {
            case activate when (w & 0xFFFF) == 0:
                ClosePanel();
                return 0;
            case Native.WM_APP:
                RedrawPanel();
                return 0;
            case Native.WM_MOUSEMOVE:
                if (_sliding)
                {
                    MoveSlider(x);
                    return 0;
                }

                TrackMouse();
                HighlightRow(GetRowAt(x, y));
                return 0;
            case mouseLeave:
                HighlightRow(-1);
                return 0;
            case buttonDown when GetRowAt(x, y) == SliderRow:
                _sliding = true;
                SetCapture(_window);
                MoveSlider(x);
                return 0;
            case Native.WM_LBUTTONUP:
                if (_sliding)
                {
                    _sliding = false;
                    ReleaseCapture();
                    return 0;
                }

                RunRow(GetRowAt(x, y));
                return 0;
            case keyDown:
                OnKey((int)w);
                return 0;
            default:
                return null;
        }
    }

    private const int HeadRow = 100;
    private const int SliderRow = 101;

    private int[] Order => [HeadRow, .. _slider ? new[] { SliderRow } : [], .. Enumerable.Range(0, _rows.Count)];

    private void OnKey(int key)
    {
        const int enter = 0x0D, escape = 0x1B, space = 0x20, left = 0x25, up = 0x26, right = 0x27, down = 0x28, tab = 0x09;
        int[] order = Order;
        int at = Array.IndexOf(order, _hot);
        switch (key)
        {
            case escape:
                ClosePanel();
                break;
            case down or tab:
                HighlightRow(order[(at + 1) % order.Length]);
                break;
            case up:
                HighlightRow(order[(Math.Max(at, 0) + order.Length - 1) % order.Length]);
                break;
            case left or right when _hot == SliderRow && _level is { } level:
                SetBrightness(Math.Clamp(level + (key == left ? -5 : 5), 0, 100));
                break;
            case enter or space:
                RunRow(_hot);
                break;
        }
    }

    private void RunRow(int row)
    {
        if (row == HeadRow)
        {
            _engine.ChangeSettings(s => s.Enabled = !s.Enabled);
            RedrawPanel();
        }
        else if (row >= 0 && row < _rows.Count)
        {
            string command = _rows[row].Command;
            ClosePanel();
            _choose(command);
        }
    }

    private void MoveSlider(int x)
    {
        (float left, float right, _) = GetSliderTrack(0);
        SetBrightness((int)Math.Round(Math.Clamp((x - left) / (right - left), 0, 1) * 100));
    }

    private void SetBrightness(int level)
    {
        _level = level;
        RedrawPanel();
        Volatile.Write(ref _wanted, level);

        if (Interlocked.Exchange(ref _setting, 1) == 0)
        {
            Panel[] panels = _engine.Desk.Panels;
            int?[] levels = _levels;
            int middle = GetAverage(levels) ?? level;
            Task.Run(() =>
            {
                int sent = -1;
                while (Volatile.Read(ref _wanted) is var now && now != sent)
                {
                    sent = now;
                    Parallel.For(0, Math.Min(panels.Length, levels.Length), i =>
                    {
                        if (levels[i] is { } own)
                        {
                            _engine.Brightness.SetBrightness(panels[i], Math.Clamp(own + sent - middle, 0, 100));
                        }
                    });
                }

                Volatile.Write(ref _setting, 0);
            });
        }
    }

    private void HighlightRow(int row)
    {
        if (row != _hot)
        {
            _hot = row;
            RedrawPanel();
        }
    }

    private int GetRowAt(int x, int y)
    {
        int top = ScaleToPixels(Margin + Pad);
        if (x < ScaleToPixels(Margin) || x > _w - ScaleToPixels(Margin) || y < ScaleToPixels(Margin) || y > _h - ScaleToPixels(Margin))
        {
            return -1;
        }

        if (y < top + ScaleToPixels(HeadHeight))
        {
            return HeadRow;
        }

        top += ScaleToPixels(HeadHeight);
        if (_slider)
        {
            if (y < top + ScaleToPixels(SliderHeight))
            {
                return SliderRow;
            }

            top += ScaleToPixels(SliderHeight);
        }

        int row = (y - top) / ScaleToPixels(RowHeight);
        return row < _rows.Count ? row : -1;
    }

    private void RedrawPanel()
    {
        if (!_closed)
        {
            using Bitmap picture = DrawPanel();
            UpdatePicture(picture, 255, 0);
        }
    }

    private Bitmap DrawPanel()
    {
        var picture = (Bitmap)_glass.Clone();
        using Graphics g = Graphics.FromImage(picture);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Color text = _dark ? Color.FromArgb(244, 244, 245) : Color.FromArgb(23, 23, 23);
        Color muted = _dark ? Color.FromArgb(178, 178, 182) : Color.FromArgb(82, 82, 86);
        Color accent = _dark ? Color.FromArgb(206, 160, 110) : Color.FromArgb(160, 110, 62);
        using var strong = new Font("Segoe UI Semibold", ScaleValue(15), FontStyle.Regular, GraphicsUnit.Pixel);
        using var normal = new Font("Segoe UI", ScaleValue(14), FontStyle.Regular, GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", ScaleValue(12.5), FontStyle.Regular, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(text);
        using var quiet = new SolidBrush(muted);
        using var one = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center };

        float left = ScaleValue(Margin + 20);
        float right = _w - ScaleValue(Margin + 20);
        float y = ScaleValue(Margin + Pad);
        bool on = _engine.Settings.Enabled;
        Hover(HeadRow, y, HeadHeight);
        g.DrawString("ScreenSeam", strong, ink, new RectangleF(left, y + ScaleValue(9), right - left - ScaleValue(56), ScaleValue(22)), one);
        string reason = _engine.GetStatus()["reason"]!.GetValue<string>();
        g.DrawString(_words.GetStateText(reason), small, quiet, new RectangleF(left, y + ScaleValue(30), right - left - ScaleValue(56), ScaleValue(20)), one);
        DrawSwitch(g, right - ScaleValue(42), y + ScaleValue(18), on, accent);
        y += ScaleValue(HeadHeight);

        if (_slider)
        {
            Hover(SliderRow, y, SliderHeight);
            (float from, float to, float middle) = GetSliderTrack(y);
            DrawSun(g, left + ScaleValue(8), middle, muted);
            using var rail = new Pen(Color.FromArgb(_dark ? 70 : 46, text), ScaleValue(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(rail, from, middle, to, middle);
            if (_level is { } level)
            {
                float knob = from + ((to - from) * level / 100f);
                using var full = new Pen(accent, ScaleValue(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(full, from, middle, knob, middle);
                using var shade = new SolidBrush(Color.FromArgb(38, 0, 0, 0));
                g.FillEllipse(shade, knob - ScaleValue(9), middle - ScaleValue(8), ScaleValue(18), ScaleValue(18));
                g.FillEllipse(Brushes.White, knob - ScaleValue(8), middle - ScaleValue(8), ScaleValue(16), ScaleValue(16));
            }

            using var end = new StringFormat(one) { Alignment = StringAlignment.Far };
            g.DrawString(_level is { } shown ? $"{shown} %" : "…", small, quiet, new RectangleF(right - ScaleValue(44), middle - ScaleValue(10), ScaleValue(44), ScaleValue(20)), end);
            y += ScaleValue(SliderHeight);
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            Hover(i, y, RowHeight);
            g.DrawString(_rows[i].Text, normal, ink, new RectangleF(left, y, right - left, ScaleValue(RowHeight)), one);
            y += ScaleValue(RowHeight);
        }

        return picture;

        void Hover(int row, float top, int height)
        {
            if (row == _hot)
            {
                using var light = new SolidBrush(_dark ? Color.FromArgb(34, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0));
                using GraphicsPath shape = CreateRoundPath(ScaleValue(Margin + Pad), top + ScaleValue(1), _w - (2 * ScaleValue(Margin + Pad)), ScaleValue(height - 2), ScaleValue(13));
                g.FillPath(light, shape);
            }
        }
    }

    private void DrawSwitch(Graphics g, float x, float y, bool on, Color accent)
    {
        using var body = new SolidBrush(on ? accent : _dark ? Color.FromArgb(90, 255, 255, 255) : Color.FromArgb(70, 0, 0, 0));
        using GraphicsPath shape = CreateRoundPath(x, y, ScaleValue(42), ScaleValue(24), ScaleValue(12));
        g.FillPath(body, shape);
        g.FillEllipse(Brushes.White, x + ScaleValue(on ? 21 : 3), y + ScaleValue(3), ScaleValue(18), ScaleValue(18));
    }

    private void DrawSun(Graphics g, float x, float y, Color color)
    {
        using var pen = new Pen(color, ScaleValue(1.5)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(pen, x - ScaleValue(3.4), y - ScaleValue(3.4), ScaleValue(6.8), ScaleValue(6.8));
        for (int i = 0; i < 8; i++)
        {
            (double sin, double cos) = Math.SinCos(i * Math.PI / 4);
            g.DrawLine(pen, x + (float)(cos * ScaleValue(6)), y + (float)(sin * ScaleValue(6)), x + (float)(cos * ScaleValue(7.6)), y + (float)(sin * ScaleValue(7.6)));
        }
    }

    private (float From, float To, float Middle) GetSliderTrack(float top) => (ScaleValue(Margin + 50), _w - ScaleValue(Margin + 72), top + ScaleValue(SliderHeight / 2.0));

    private static GraphicsPath CreateRoundPath(float x, float y, float width, float height, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static int? GetAverage(int?[] levels) => levels.Any(l => l is not null) ? (int)Math.Round(levels.Where(l => l is not null).Average(l => l!.Value)) : null;

    private int ScaleToPixels(double value) => (int)Math.Round(value * _scale);

    private float ScaleValue(double value) => (float)(value * _scale);

    private (int X, int Y) GetPanelPosition(nint monitor, Native.RECT icon)
    {
        Native.RECT work = Native.GetWorkArea(monitor);
        int gap = ScaleToPixels(10) - ScaleToPixels(Margin);
        int x = icon.Left + (icon.Width / 2) - (_w / 2);
        int y = icon.Top < work.Top ? work.Top + gap : icon.Top >= work.Bottom ? work.Bottom - _h - gap : icon.Top - _h - gap;
        return (Math.Clamp(x, work.Left + gap, Math.Max(work.Left + gap, work.Right - _w - gap)),
            Math.Clamp(y, work.Top + gap, Math.Max(work.Top + gap, work.Bottom - _h - gap)));
    }

    private static Bitmap CaptureScreen(int x, int y, int width, int height)
    {
        var picture = new Bitmap(width, height, PixelFormat.Format32bppRgb);
        using Graphics g = Graphics.FromImage(picture);
        g.CopyFromScreen(x, y, 0, 0, new Size(width, height));
        return picture;
    }

    private void UpdatePicture(Bitmap picture, byte opacity, int lower)
    {
        nint screen = GetDC(0);
        nint memory = CreateCompatibleDC(screen);
        nint bitmap = picture.GetHbitmap(Color.FromArgb(0));
        nint old = SelectObject(memory, bitmap);
        var at = new Native.POINT(_x, _y + lower);
        var size = new Native.POINT(_w, _h);
        var from = new Native.POINT(0, 0);
        uint blend = ((uint)opacity << 16) | 0x01000000;
        UpdateLayeredWindow(_window, screen, at, size, memory, from, 0, blend, 2);
        SelectObject(memory, old);
        DeleteObject(bitmap);
        DeleteDC(memory);
        ReleaseDC(0, screen);
    }

    private void TrackMouse()
    {
        var ask = new TrackRequest { Size = Marshal.SizeOf<TrackRequest>(), Flags = 2, Window = _window };
        TrackMouseEvent(ref ask);
    }

    public void ClosePanel()
    {
        if (!_closed)
        {
            _closed = true;
            Native.DestroyWindow(_window);
        }
    }

    public void Dispose()
    {
        ClosePanel();
        _glass.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackRequest
    {
        public int Size;
        public uint Flags;
        public nint Window;
        public uint Hover;
    }

    [DllImport("user32.dll")]
    private static extern bool TrackMouseEvent(ref TrackRequest request);

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out int value, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(
        nint window, nint screen, in Native.POINT at, in Native.POINT size, nint source, in Native.POINT from, uint key, in uint blend, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint dc);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint dc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint dc, nint item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint item);
}
