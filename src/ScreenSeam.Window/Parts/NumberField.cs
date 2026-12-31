using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using ScreenSeam.Settings;

namespace ScreenSeam.Ui.Parts;

internal sealed class NumberField : Grid
{
    private readonly TextBox _box = new();
    private readonly double _min;
    private readonly double _max;
    private double? _value;

    public NumberField(string name, string unit, double min, double max)
    {
        _min = min;
        _max = max;
        _box.SetResourceReference(StyleProperty, "Field");
        _box.Padding = new Thickness(10, 0, unit.Length > 0 ? 34 : 10, 0);
        AutomationProperties.SetName(_box, name);
        Children.Add(_box);
        Children.Add(UiFactory.CreateText(unit, 13, "Muted").SetAlignment(HorizontalAlignment.Right, VerticalAlignment.Center).SetMargin(right: 11));
        Children[1].IsHitTestVisible = false;
        _box.LostKeyboardFocus += (_, _) => ConfirmValue();
        _box.GotKeyboardFocus += (_, _) => _box.SelectAll();
        _box.PreviewKeyDown += OnKeyPressed;
    }

    public string? Common { get; init; }

    public event Action<double?>? Entered;

    public double? Value
    {
        get => _value;
        set
        {
            _value = value;
            _box.Text = value?.ToString("0.#", CultureInfo.CurrentCulture) ?? string.Empty;
            _box.Tag = Common;
        }
    }

    private void OnKeyPressed(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                ConfirmValue();
                _box.SelectAll();
                break;
            case Key.Escape when _box.Text != (_value?.ToString("0.#", CultureInfo.CurrentCulture) ?? string.Empty):
                Value = _value;
                break;
            case Key.Up or Key.Down:
                double step = (Keyboard.Modifiers == ModifierKeys.Shift ? 10 : 1) * (e.Key == Key.Up ? 1 : -1);
                _box.Text = Math.Clamp((Setting.ParseNumber(_box.Text) ?? 0) + step, _min, _max).ToString("0.#", CultureInfo.CurrentCulture);
                ConfirmValue();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void ConfirmValue()
    {
        double? entered = _box.Text.Trim().Length == 0 && Common is not null ? null : Setting.ParseNumber(_box.Text);
        if (entered is null && !(Common is not null && _box.Text.Trim().Length == 0))
        {
            Value = _value;
            return;
        }

        if (entered is { } number)
        {
            entered = Math.Round(Math.Clamp(number, _min, _max), 1);
        }

        if (entered != (_value is { } old ? Math.Round(old, 1) : null))
        {
            Value = entered;
            Entered?.Invoke(entered);
        }
        else
        {
            Value = _value;
        }
    }
}
