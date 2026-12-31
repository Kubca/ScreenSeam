using System.Windows;

namespace ScreenSeam.Ui.Pages;

internal sealed class WindowsPage : Page
{
    public WindowsPage(ProgramLink link)
        : base(link, App.Words["windows.title"])
    {
        var sketch = new Sketch(true) { Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Left };
        AddRefresh(() => sketch.ShowSketch(link.IsOn("windows.seamless")));
        AddElement(sketch);
        AddSwitch("windows.seamless");
        AddSwitch("windows.settle");
        AddChoice("windows.size");
        SetNeeded(AddSwitch("windows.skipOld"), () => link.GetText("windows.size") == "real");

        AddSection(App.Words["windows.after"]);
        AddSwitch("windows.restore");
        AddSwitch("displays.wake");
        AddSwitch("displays.restartDriver");
    }
}
