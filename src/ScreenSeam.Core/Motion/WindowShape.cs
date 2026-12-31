using ScreenSeam.Desk;

namespace ScreenSeam.Motion;

public static class WindowShape
{
    public static DeskPoint GetNaturalSize(DeskPoint points, Panel panel) => new(
            points.X * panel.Scale * panel.MmPerPixel.X, points.Y * panel.Scale * panel.MmPerPixel.Y);

    public static Area GetDraggedArea(DeskPoint points, DeskPoint grip, DeskPoint cursor, Panel under, DeskMap desk)
    {
        DeskPoint size = GetNaturalSize(points, under);
        for (int round = 0; round < 4; round++)
        {
            Area window = GetAreaAroundCursor(cursor, grip, size);
            double seen = 0;
            var mixed = default(DeskPoint);
            foreach (Panel panel in desk.Panels)
            {
                double part = window.GetCommonArea(panel.Desk).Size;
                mixed += GetNaturalSize(points, panel) * part;
                seen += part;
            }

            if (seen <= 0)
            {
                break;
            }

            size = mixed * (1 / seen);
        }

        return GetAreaAroundCursor(cursor, grip, size);
    }

    public static Area GetAreaAroundCursor(DeskPoint cursor, DeskPoint grip, DeskPoint size) =>
            Area.CreateArea(new DeskPoint(cursor.X - (grip.X * size.X), cursor.Y - (grip.Y * size.Y)), size.X, size.Y);

    public static Area FitToDisplay(Area window, Panel home, Area room, DeskMap desk, bool resize)
    {
        if (!IsOverEdge(window, home, desk))
        {
            return window;
        }

        double width = resize ? Math.Min(window.Width, room.Width) : window.Width;
        double height = resize ? Math.Min(window.Height, room.Height) : window.Height;
        window = Area.CreateArea(new DeskPoint(window.Left, Math.Max(window.Top, room.Top)), width, height);
        double x = Math.Max(room.Left, Math.Min(window.Left, room.Right - width)) - window.Left;
        double y = Math.Max(room.Top, Math.Min(window.Top, room.Bottom - height)) - window.Top;
        Area sideways = window.MoveBy(x, 0);
        Area upDown = window.MoveBy(0, y);
        return !IsOverEdge(sideways, home, desk) ? sideways : !IsOverEdge(upDown, home, desk) ? upDown : window.MoveBy(x, y);
    }

    private static bool IsOverEdge(Area window, Panel home, DeskMap desk)
    {
        foreach (Panel panel in desk.Panels)
        {
            if (panel.Id != home.Id && window.Overlaps(panel.Pixels.ToArea(), 0.99))
            {
                return true;
            }
        }

        return false;
    }
}
