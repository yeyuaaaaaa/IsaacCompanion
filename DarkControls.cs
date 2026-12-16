using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal class DungeonForm : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int enabled, int size);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int enabled = 1;
        try
        {
            if (DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int)) != 0)
                DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
            Color frame = DungeonTheme.Night;
            int caption = frame.R | frame.G << 8 | frame.B << 16;
            DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
}

internal sealed class DungeonComboBox : ComboBox
{
    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        if (DropDownStyle != ComboBoxStyle.DropDownList || IsDisposed || !IsHandleCreated) return;
        if (message.Msg == 0x000F)
        {
            using (var graphics = CreateGraphics()) DrawFace(graphics);
        }
        else if ((message.Msg == 0x0317 || message.Msg == 0x0318) && message.WParam != IntPtr.Zero)
        {
            using (var graphics = Graphics.FromHdc(message.WParam)) DrawFace(graphics);
        }
    }

    void DrawFace(Graphics graphics)
    {
        var bounds = ClientRectangle;
        if (bounds.Width < 24 || bounds.Height < 8) return;
        int arrowWidth = Math.Max(17, SystemInformation.VerticalScrollBarWidth);
        int divider = bounds.Right - arrowWidth;
        bool active = Enabled && (Focused || DroppedDown);
        Color ink = Enabled ? DungeonTheme.Linen : DungeonTheme.Muted;
        using (var background = new SolidBrush(DungeonTheme.Night)) graphics.FillRectangle(background, bounds);
        using (var button = new SolidBrush(active ? DungeonTheme.TableSelection : DungeonTheme.Surface))
            graphics.FillRectangle(button, divider, 1, arrowWidth - 1, bounds.Height - 2);
        using (var edge = new Pen(active ? DungeonTheme.Important : DungeonTheme.Edge))
        {
            graphics.DrawRectangle(edge, 0, 0, bounds.Width - 1, bounds.Height - 1);
            graphics.DrawLine(edge, divider, 1, divider, bounds.Bottom - 2);
        }
        int x = divider + arrowWidth / 2, y = bounds.Height / 2;
        using (var arrow = new Pen(ink)) graphics.DrawLines(arrow,
            new[] { new Point(x - 3, y - 1), new Point(x, y + 2), new Point(x + 3, y - 1) });
        DungeonTheme.Text(graphics, Text, Font, ink, new Rectangle(5, 0, divider - 7, bounds.Height));
    }
}

internal static class DarkControls
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string id);
    public static void NativeTheme(Control control)
    {
        EventHandler apply = delegate { SetWindowTheme(control.Handle, "DarkMode_Explorer", null); };
        control.HandleCreated += apply;
        if (control.IsHandleCreated) apply(control, EventArgs.Empty);
    }

    public static void Input(Control field)
    {
        field.BackColor = DungeonTheme.Night;
        field.ForeColor = DungeonTheme.Linen;
        NativeTheme(field);
        var combo = field as ComboBox;
        if (combo != null)
        {
            combo.FlatStyle = FlatStyle.Flat;
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.ItemHeight = Math.Max(19, combo.Font.Height + 4);
            combo.DrawItem += DrawCombo;
        }
        var text = field as TextBoxBase;
        if (text != null) text.BorderStyle = BorderStyle.FixedSingle;
    }

    static void DrawCombo(object sender, DrawItemEventArgs e)
    {
        var combo = (ComboBox)sender;
        bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var fill = new SolidBrush(selected ? DungeonTheme.TableSelection : DungeonTheme.Night))
            e.Graphics.FillRectangle(fill, e.Bounds);
        string text = e.Index >= 0 && e.Index < combo.Items.Count ? combo.GetItemText(combo.Items[e.Index]) : combo.Text;
        DungeonTheme.Text(e.Graphics, text, combo.Font, combo.Enabled ? DungeonTheme.Linen : DungeonTheme.Muted,
            Rectangle.Inflate(e.Bounds, -4, 0));
        e.DrawFocusRectangle();
    }

    public static DataGridView Grid(DataGridView grid)
    {
        grid.EnableHeadersVisualStyles = false;
        grid.BackgroundColor = DungeonTheme.Night;
        grid.GridColor = DungeonTheme.Edge;
        grid.ColumnHeadersDefaultCellStyle.BackColor = DungeonTheme.Night;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = DungeonTheme.Linen;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = DungeonTheme.Night;
        grid.DefaultCellStyle.BackColor = DungeonTheme.TableBase;
        grid.AlternatingRowsDefaultCellStyle.BackColor = DungeonTheme.TableAlternate;
        grid.DefaultCellStyle.ForeColor = DungeonTheme.Linen;
        grid.DefaultCellStyle.SelectionBackColor = DungeonTheme.TableSelection;
        grid.DefaultCellStyle.SelectionForeColor = DungeonTheme.Linen;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        foreach (Control child in grid.Controls) if (child is ScrollBar) NativeTheme(child);
        grid.CellPainting += DrawBadge;
        return grid;
    }

    static void DrawBadge(object sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        string value = Convert.ToString(e.FormattedValue, CultureInfo.CurrentCulture);
        Color color;
        switch (value)
        {
            case "S": case "S 级": color = DungeonTheme.Important; break;
            case "A": case "A 级": color = Color.FromArgb(143, 199, 213); break;
            case "B": case "B 级": color = DungeonTheme.Muted; break;
            case "已解锁": case "已完成": case "已收集": color = DungeonTheme.Success; break;
            case "未解锁": case "未完成": case "未收集": color = DungeonTheme.WarningText; break;
            default: return;
        }
        int width = TextRenderer.MeasureText(value, DungeonTheme.LabelType).Width + 16;
        if (e.CellBounds.Width < width + 4 || e.CellBounds.Height < 24) return;
        e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
        var bounds = new Rectangle(e.CellBounds.X + 7, e.CellBounds.Y + (e.CellBounds.Height - 21) / 2, width, 20);
        using (var shape = new GraphicsPath())
        {
            shape.AddArc(bounds.Left, bounds.Top, 20, 20, 90, 180);
            shape.AddArc(bounds.Right - 20, bounds.Top, 20, 20, 270, 180);
            shape.CloseFigure();
            var old = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Color.FromArgb(33, color))) e.Graphics.FillPath(fill, shape);
            using (var pen = new Pen(Color.FromArgb(110, color))) e.Graphics.DrawPath(pen, shape);
            e.Graphics.SmoothingMode = old;
        }
        DungeonTheme.Text(e.Graphics, value, DungeonTheme.LabelType, color, bounds, TextFormatFlags.HorizontalCenter);
        e.Handled = true;
    }

    public static void FocusDialogButton(Form dialog, TextBox reportBox, Button closeButton)
    {
        reportBox.TabStop = false;
        dialog.ActiveControl = closeButton;
        dialog.Shown += delegate
        {
            reportBox.SelectionStart = 0;
            reportBox.SelectionLength = 0;
            reportBox.DeselectAll();
            closeButton.Focus();
        };
    }

    public static DialogResult Notice(IWin32Window owner, string body, string title, bool confirm = false)
    {
        using (var dialog = new DungeonForm { Text = title, ClientSize = new Size(490, 205), BackColor = DungeonTheme.Night,
            ForeColor = DungeonTheme.Linen, StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, Padding = new Padding(14) })
        {
            var text = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                BackColor = DungeonTheme.Night, ForeColor = DungeonTheme.Linen, ScrollBars = ScrollBars.Vertical, Text = body };
            NativeTheme(text);
            var row = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft };
            var close = new DungeonButton { Text = confirm ? "取消" : "确定", DialogResult = confirm ? DialogResult.No : DialogResult.OK, Size = new Size(106, 32) };
            row.Controls.Add(close);
            dialog.AcceptButton = dialog.CancelButton = close;
            if (confirm) row.Controls.Add(new DungeonButton { Text = "确认", Kind = DungeonButtonKind.Primary, DialogResult = DialogResult.Yes, Size = new Size(106, 32) });
            dialog.Controls.Add(text);
            dialog.Controls.Add(row);
            FocusDialogButton(dialog, text, close);
            return owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        }
    }
}
