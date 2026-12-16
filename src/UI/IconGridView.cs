using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class IconGridView : ScrollableControl
{
    const int Tile = 56, Gap = 6, Inset = 7;
    readonly ToolTip tip = new ToolTip { AutoPopDelay = 7000, InitialDelay = 300 };
    Entry[] entries = new Entry[0];
    int active = -1, hovered = -1;
    public int Columns { get; private set; }
    public SpriteAssetManager Sprites;
    public Func<Entry, int> ItemType, Quality;
    public Func<Entry, bool> Missing, Locked, Starred;
    public event Action<Entry> Activated;

    public IconGridView()
    {
        Dock = DockStyle.Fill;
        BackColor = DungeonTheme.Night;
        ForeColor = DungeonTheme.Linen;
        AccessibleName = "道具图标网格，方向键选择";
        TabStop = true;
        AutoScroll = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        DarkControls.NativeTheme(this);
    }

    public void Bind(Entry[] values, Entry selected)
    {
        bool same = entries.SequenceEqual(values);
        entries = values;
        active = Array.IndexOf(entries, selected);
        if (!same)
        {
            ResetHover();
            AutoScrollPosition = Point.Empty;
        }
        UpdateColumns();
        RevealActive();
        Invalidate();
    }

    public void ShowSelection(Entry selected)
    {
        int index = Array.IndexOf(entries, selected);
        if (active == index) return;
        active = index;
        RevealActive();
        Invalidate();
    }

    void RevealActive()
    {
        if (active < 0 || Columns == 0 || ClientSize.Height == 0) return;
        Rectangle tile = BoundsFor(active);
        int offset = -AutoScrollPosition.Y;
        if (tile.Top < 0) AutoScrollPosition = new Point(0, offset + tile.Top);
        else if (tile.Bottom > ClientSize.Height) AutoScrollPosition = new Point(0, offset + tile.Bottom - ClientSize.Height);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateColumns();
        RevealActive();
    }

    void UpdateColumns()
    {
        int usable = ClientSize.Width + (VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0);
        int columns = Math.Max(1, (usable - 2 * Inset + Gap) / (Tile + Gap));
        if (RequiredHeight(columns) > ClientSize.Height)
            columns = Math.Max(1, (usable - SystemInformation.VerticalScrollBarWidth - 2 * Inset + Gap) / (Tile + Gap));
        Columns = columns;
        var wait = new Size(0, entries.Length == 0 ? 0 : RequiredHeight(columns));
        if (AutoScrollMinSize != wait) AutoScrollMinSize = wait;
    }

    int RequiredHeight(int columns) { return 2 * Inset + (entries.Length + columns - 1) / columns * (Tile + Gap); }

    Rectangle BoundsFor(int index)
    {
        return new Rectangle(Inset + index % Columns * (Tile + Gap), Inset + index / Columns * (Tile + Gap) + AutoScrollPosition.Y, Tile, Tile);
    }

    int Hit(Point point)
    {
        if (Columns == 0 || point.X < Inset || point.Y < Inset + AutoScrollPosition.Y) return -1;
        int col = (point.X - Inset) / (Tile + Gap), row = (point.Y - Inset - AutoScrollPosition.Y) / (Tile + Gap);
        int index = row * Columns + col;
        return col < Columns && index < entries.Length && BoundsFor(index).Contains(point) ? index : -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (entries.Length == 0)
        {
            DungeonTheme.Text(e.Graphics, "没有符合条件的道具", DungeonTheme.RailType, DungeonTheme.Muted,
                ClientRectangle, TextFormatFlags.HorizontalCenter);
            return;
        }
        if (Columns == 0) return;
        int first = Math.Max(0, (-AutoScrollPosition.Y - Inset) / (Tile + Gap)) * Columns;
        int end = Math.Min(entries.Length, first + (ClientSize.Height / (Tile + Gap) + 2) * Columns);
        for (int index = first; index < end; index++)
        {
            var entry = entries[index];
            var tile = BoundsFor(index);
            bool locked = Locked(entry), missing = Missing(entry), selected = index == active;
            Color accent = missing ? DungeonTheme.Important : selected ? DungeonTheme.Glow : DungeonTheme.Edge;
            using (var fill = new SolidBrush(selected ? DungeonTheme.TableSelection : index == hovered ? DungeonTheme.TableAlternate : DungeonTheme.TableBase))
                e.Graphics.FillRectangle(fill, tile);
            Sprites.Draw(e.Graphics, entry, ItemType(entry), Rectangle.Inflate(tile, -8, -8));
            if (locked)
            {
                using (var shade = new SolidBrush(Color.FromArgb(156, DungeonTheme.Night))) e.Graphics.FillRectangle(shade, tile);
                PixelIconPainter.Draw(e.Graphics, PixelSymbol.Lock, new Rectangle(tile.Right - 17, tile.Bottom - 17, 14, 14));
            }
            using (var border = new Pen(accent, missing || selected ? 2 : 1))
                e.Graphics.DrawRectangle(border, tile.X + 1, tile.Y + 1, tile.Width - 2, tile.Height - 2);
            int quality = Quality(entry);
            if (quality >= 0)
            {
                using (var dot = new SolidBrush(SpriteAssetManager.QualityColor(quality))) e.Graphics.FillRectangle(dot, tile.X + 4, tile.Y + 4, 6, 6);
            }
            if (Starred(entry)) DungeonTheme.Text(e.Graphics, "★", DungeonTheme.LabelType, DungeonTheme.Important,
                new Rectangle(tile.Right - 15, tile.Y + 2, 13, 13));
        }
    }

    protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); ResetHover(); Invalidate(); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = Hit(e.Location);
        if (index == hovered) return;
        hovered = index;
        var item = index < 0 ? null : entries[index];
        string effect = item == null ? "" : item.Effect ?? "";
        if (effect.Length > 106) effect = effect.Substring(0, 103) + "…";
        tip.SetToolTip(this, item == null ? "" : item.Display + "  #" + item.Id + "\r\n" + effect);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); ResetHover(); Invalidate(); }
    void ResetHover() { hovered = -1; tip.SetToolTip(this, ""); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Hit(e.Location) >= 0) SelectIndex(Hit(e.Location));
    }

    protected override bool IsInputKey(Keys keyData)
    {
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right: case Keys.Home: case Keys.End: return true;
            default: return base.IsInputKey(keyData);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (entries.Length == 0) return;
        int index = Math.Max(0, active);
        switch (e.KeyCode)
        {
            case Keys.Left: if (active >= 0) index--; break;
            case Keys.Right: if (active >= 0) index++; break;
            case Keys.Up: if (active >= 0) index -= Columns; break;
            case Keys.Down: if (active >= 0) index += Columns; break;
            case Keys.Home: index = 0; break;
            case Keys.End: index = entries.Length - 1; break;
            default: return;
        }
        SelectIndex(Math.Max(0, Math.Min(entries.Length - 1, index)));
        e.Handled = true;
    }

    void SelectIndex(int index)
    {
        Focus();
        active = index;
        AccessibleDescription = entries[index].Display;
        RevealActive();
        Invalidate();
        if (Activated != null) Activated(entries[index]);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }
}
