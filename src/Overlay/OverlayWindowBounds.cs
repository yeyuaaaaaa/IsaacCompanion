using System;
using System.Drawing;

internal static class OverlayWindowBounds
{
    public static Rectangle Fit(Point anchor,Size requested,Rectangle area)
    {
        int width=Math.Min(Math.Max(1,requested.Width),Math.Max(1,area.Width));
        int height=Math.Min(Math.Max(1,requested.Height),Math.Max(1,area.Height));
        return new Rectangle(Math.Max(area.Left,Math.Min(anchor.X,area.Right-width)),Math.Max(area.Top,Math.Min(anchor.Y,area.Bottom-height)),width,height);
    }
}
