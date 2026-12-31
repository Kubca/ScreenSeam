using System.Windows.Automation;
using System.Windows.Controls;

namespace ScreenSeam.Ui.Parts;

internal sealed class OnOff : CheckBox
{
    public OnOff(string name, Func<bool, Task> flipped)
    {
        SetResourceReference(StyleProperty, "Switch");
        AutomationProperties.SetName(this, name);
        _flipped = flipped;
    }

    private readonly Func<bool, Task> _flipped;

    protected override void OnToggle()
    {
        base.OnToggle();
        _ = _flipped(IsChecked == true);
    }
}
