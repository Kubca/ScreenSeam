using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using ScreenSeam.Settings;

namespace ScreenSeam.Ui.Parts;

internal sealed class ShortcutField : StackPanel
{
    private readonly Button _keys;
    private readonly Button _clear;
    private string _value = string.Empty;
    private bool _listening;

    public ShortcutField(string name)
    {
        Orientation = Orientation.Horizontal;
        _keys = UiFactory.CreateButton(string.Empty, StartListening);
        _keys.MinWidth = 180;
        AutomationProperties.SetName(_keys, name);
        _keys.PreviewKeyDown += OnKeyPressed;
        _keys.LostKeyboardFocus += (_, _) => StopListening();
        _clear = UiFactory.CreateIconButton("\uE711", App.Words["app.keys.clear"], () => Entered?.Invoke(string.Empty));
        Children.Add(_clear);
        Children.Add(_keys.SetMargin(left: 4));
    }

    public event Action<string>? Entered;

    public string Value
    {
        get => _value;
        set
        {
            _value = value;
            _clear.Visibility = value.Length > 0 ? Visibility.Visible : Visibility.Hidden;
            StopListening();
        }
    }

    private void StartListening()
    {
        _listening = true;
        _keys.Content = App.Words["app.keys.press"];
        _keys.SetResourceReference(Button.BorderBrushProperty, "Accent");
    }

    private void StopListening()
    {
        _listening = false;
        _keys.Content = _value.Length > 0 ? _value : App.Words["app.keys.none"];
        _keys.SetResourceReference(Button.ForegroundProperty, _value.Length > 0 ? "Text" : "Muted");
        _keys.SetResourceReference(Button.BorderBrushProperty, "Line");
    }

    private void OnKeyPressed(object sender, KeyEventArgs e)
    {
        if (!_listening)
        {
            return;
        }

        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            StopListening();
            return;
        }

        string name = key switch
        {
            >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            _ => key.ToString(),
        };
        ModifierKeys with = Keyboard.Modifiers;
        bool win = Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin);
        var shortcut = new Shortcut(with.HasFlag(ModifierKeys.Control), with.HasFlag(ModifierKeys.Alt), with.HasFlag(ModifierKeys.Shift), win, name.ToUpperInvariant());
        if (Shortcut.ParseShortcut(shortcut.ToString()) is { } good)
        {
            _value = good.ToString();
            StopListening();
            Entered?.Invoke(_value);
        }
    }
}
