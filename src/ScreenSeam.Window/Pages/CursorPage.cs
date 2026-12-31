using System.Windows;

namespace ScreenSeam.Ui.Pages;

internal sealed class CursorPage : Page
{
    public CursorPage(ProgramLink link)
        : base(link, App.Words["cursor.title"])
    {
        var sketch = new Sketch(false) { Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Left };
        AddRefresh(() => sketch.ShowSketch(link.IsOn("cursor.align")));
        AddElement(sketch);
        AddSwitch("cursor.align");
        SetNeeded(AddSwitch("cursor.corners"), () => link.IsOn("cursor.align"));
        AddSwitch("cursor.evenSpeed");
        AddChoice("cursor.wrap");

        AddSection(App.Words["cursor.edges"]);
        AddAmount("edge.resistance", 50, 1, "unit.mm");
        SetNeeded(AddSwitch("edge.fastPassesEasier"), () => link.GetNumber("edge.resistance") > 0);
        SetNeeded(AddAmount("edge.fastFrom", 2000, 50, "unit.speed"), () => link.GetNumber("edge.resistance") > 0 && link.IsOn("edge.fastPassesEasier"));
    }
}
