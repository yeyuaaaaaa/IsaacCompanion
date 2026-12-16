using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    bool changingWindowMode;
    int compactAppliedWidth;
    const int HitLeft = 10, HitRight = 11;
    int dragEdge, dragOriginX;
    Rectangle dragBounds;

    void AttachWindowLayoutSettings()
    {
        Point saved = new Point(userSettings.WindowX, userSettings.WindowY);
        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        if (Array.Exists(Screen.AllScreens, screen => screen.WorkingArea.Contains(saved))) area = Screen.FromPoint(saved).WorkingArea;
        var size = new Size(Math.Max(MinimumSize.Width, Math.Min(area.Width, userSettings.WindowWidth)),
            Math.Max(MinimumSize.Height, Math.Min(area.Height, userSettings.WindowHeight)));
        if (userSettings.WindowX != Int32.MinValue && userSettings.WindowY != Int32.MinValue)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(ClampCompactLocation(saved, area, size), size);
        }
        else Size = size;
        if (userSettings.WindowMaximized) WindowState = FormWindowState.Maximized;

        ResizeEnd += delegate { RememberWindowLayout(); };
        SizeChanged += delegate {
            if (changingWindowMode || arrangingCompact || WindowState == FormWindowState.Minimized) return;
            if (!compactMode) RememberWindowLayout();
            else if (compactAppliedWidth != ClientSize.Width)
            {
                compactAppliedWidth = ClientSize.Width;
                compactAnchor = Location;
                RefreshCompact();
                RememberWindowLayout();
            }
        };
        FormClosing += delegate { RememberWindowLayout(); };
    }

    void RememberWindowLayout()
    {
        if (changingWindowMode || WindowState == FormWindowState.Minimized) return;
        if (compactMode)
        {
            int width = Math.Max(300, Math.Min(600, (int)Math.Round(Width / compactScale)));
            if (userSettings.CompactWidth == width) return;
            userSettings.CompactWidth = width;
        }
        else
        {
            var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            if (bounds.Width < MinimumSize.Width || bounds.Height < MinimumSize.Height) return;
            bool maximized = WindowState == FormWindowState.Maximized;
            if (bounds.Width == userSettings.WindowWidth && bounds.Height == userSettings.WindowHeight && bounds.X == userSettings.WindowX
                && bounds.Y == userSettings.WindowY && maximized == userSettings.WindowMaximized) return;
            userSettings.WindowWidth = bounds.Width;
            userSettings.WindowHeight = bounds.Height;
            userSettings.WindowX = bounds.X;
            userSettings.WindowY = bounds.Y;
            userSettings.WindowMaximized = maximized;
        }
        userSettings.Changed();
    }

    bool HandleCompactResize(ref Message message)
    {
        const int hitTest = 0x84, nonClientLeftDown = 0xA1, move = 0x200, leftUp = 0x202, captureChanged = 0x215;
        if (message.Msg == captureChanged) dragEdge = 0;
        if (!compactMode || compactPassThrough.Checked || WindowState != FormWindowState.Normal) return false;
        if (dragEdge != 0 && message.Msg == leftUp)
        {
            dragEdge = 0;
            Capture = false;
            RememberWindowLayout();
            return true;
        }
        if (dragEdge != 0 && message.Msg == move)
        {
            int delta = PointToScreen(MouseCoordinates(message.LParam)).X - dragOriginX;
            int width = dragBounds.Width + (dragEdge == HitRight ? delta : -delta);
            width = Math.Max(MinimumSize.Width, Math.Min(MaximumSize.Width, width));
            int left = dragEdge == HitLeft ? dragBounds.Right - width : dragBounds.Left;
            SetBounds(left, Top, width, Height);
            return true;
        }
        if (message.Msg == nonClientLeftDown && (message.WParam.ToInt32() == HitLeft || message.WParam.ToInt32() == HitRight))
        {
            // A borderless WinForms window has no native sizing frame to handle the drag.
            dragEdge = message.WParam.ToInt32();
            dragOriginX = MouseCoordinates(message.LParam).X;
            dragBounds = Bounds;
            Capture = true;
            return true;
        }
        if (message.Msg != hitTest) return false;
        var local = PointToClient(MouseCoordinates(message.LParam));
        if (local.Y < 0 || local.Y >= ClientSize.Height) return false;
        int edge = Math.Max(5, CompactPixels(6));
        if (local.X >= 0 && local.X < edge) { message.Result = (IntPtr)HitLeft; return true; }
        if (local.X < ClientSize.Width && local.X >= ClientSize.Width - edge) { message.Result = (IntPtr)HitRight; return true; }
        return false;
    }

    static Point MouseCoordinates(IntPtr lParam)
    {
        long packed = lParam.ToInt64();
        return new Point((short)(packed & 0xffff), (short)((packed >> 16) & 0xffff));
    }
}
