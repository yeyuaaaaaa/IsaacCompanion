using System;
using System.Reflection;
using System.Windows.Forms;

internal sealed class BufferedGrid : DataGridView
{
    public BufferedGrid()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}

internal static class BufferedControls
{
    static readonly PropertyInfo Buffer = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance);

    public static void EnableTree(Control control)
    {
        // Native edit and combo controls own their painting. WinForms containers and custom controls benefit from buffering.
        if (control is Panel || control is Form || control is DataGridView || control is UserControl)
            Buffer.SetValue(control, true, null);
        foreach (Control child in control.Controls) EnableTree(child);
    }
}
