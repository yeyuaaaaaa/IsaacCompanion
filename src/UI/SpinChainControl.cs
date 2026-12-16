using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class SpinChainControl : Control
{
    internal sealed class Node
    {
        public Entry Entry;
        public bool Missing, High, Concealed;
        public int Step;
        public string Description;
    }
    readonly ToolTip tips = new ToolTip { InitialDelay = 275, AutoPopDelay = 7500 };
    Node[] nodes = new Node[0];
    int hover = -1;
    public SpriteAssetManager Sprites;
    public Func<Entry, int> ItemType;
    public event Action<Entry> ItemClicked;
    public bool HasChain { get { return nodes.Length != 0; } }
    public bool HasHighlight { get { return nodes.Skip(1).Any(node => node.High || node.Missing); } }

    public SpinChainControl()
    {
        Dock = DockStyle.Fill;
        BackColor = DungeonTheme.Night;
        ForeColor = DungeonTheme.Paper;
        Margin = new Padding(0, 2, 0, 2);
        AccessibleName = "计数骰图标链";
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }

    public void Bind(Node[] value)
    {
        if (nodes.Length == value.Length && nodes.Select(node => node.Description).SequenceEqual(value.Select(node => node.Description))) return;
        nodes = value;
        hover = -1;
        tips.SetToolTip(this, "");
        AccessibleDescription = String.Join("；", nodes.Select(node => node.Description));
        Invalidate();
    }

    Rectangle Tile(int index)
    {
        const int gap = 19, title = 19;
        int size = Math.Max(16, Math.Min(35, Math.Min(Height - title - 18, (Width - 24 - 3 * gap) / 4)));
        int total = nodes.Length * size + Math.Max(0, nodes.Length - 1) * gap;
        return new Rectangle((Width - total) / 2 + index * (size + gap), title + Math.Max(3, (Height - title - size - 13) / 2), size, size);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (nodes.Length > 0) DungeonTheme.Text(e.Graphics, "计数骰子推演（ID 递减）", DungeonTheme.LabelType, DungeonTheme.Important, new Rectangle(4, 1, Math.Max(1, Width - 8), 18));
        for (int i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            var tile = Tile(i);
            bool highlight = node.High || node.Missing;
            using (var fill = new SolidBrush(hover == i ? DungeonTheme.TableSelection : DungeonTheme.TableBase))
                e.Graphics.FillRectangle(fill, tile);
            using (var outline = new Pen(highlight ? DungeonTheme.Important : DungeonTheme.Edge, highlight ? 2 : 1))
                e.Graphics.DrawRectangle(outline, tile);
            if (node.Entry != null) Sprites.Draw(e.Graphics, node.Entry, ItemType(node.Entry), Rectangle.Inflate(tile, -4, -4));
            else DungeonTheme.Text(e.Graphics, node.Concealed ? "?" : "×", DungeonTheme.CardType, DungeonTheme.Muted, tile, TextFormatFlags.HorizontalCenter);
            DungeonTheme.Text(e.Graphics, i == 0 ? "底座" : "−" + node.Step, DungeonTheme.LabelType, DungeonTheme.Paper,
                new Rectangle(tile.Left, tile.Bottom - 1, tile.Width + 2, 15), TextFormatFlags.HorizontalCenter);
            if (i < nodes.Length - 1) DungeonTheme.Text(e.Graphics, "→", DungeonTheme.LabelType, DungeonTheme.Important,
                new Rectangle(tile.Right, tile.Y, 19, tile.Height), TextFormatFlags.HorizontalCenter);
        }
    }

    int Hit(Point point)
    {
        for (int i = 0; i < nodes.Length; i++) if (Tile(i).Contains(point)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = Hit(e.Location);
        if (hover == index) return;
        hover = index;
        tips.SetToolTip(this, index < 0 ? "" : nodes[index].Description);
        Cursor = index < 0 || nodes[index].Entry == null ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = -1;
        tips.SetToolTip(this, "");
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int index = Hit(e.Location);
        if (index >= 0 && e.Button == MouseButtons.Left && nodes[index].Entry != null && ItemClicked != null) ItemClicked(nodes[index].Entry);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tips.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed partial class PanelWindow
{
    readonly SpinChainControl roomSpin = new SpinChainControl(), compactSpin = new SpinChainControl();
    TableLayoutPanel roomToolsPane;

    void SetupSpinChain(SpinChainControl chain, bool compact)
    {
        chain.Sprites = sprites;
        chain.ItemType = ItemTypeForIcon;
        chain.ItemClicked += entry => { if (compact) OpenCompactItem(entry.Id); else OpenLibraryItem(entry.Id); };
    }

    SpinChainControl.Node[] SpinNodes(int id, AdvancedRoom advice)
    {
        int[] steps;
        if (id < 0) return new SpinChainControl.Node[0];
        if (id == 0) return new[] { new SpinChainControl.Node { Concealed = true, Description = "问号道具 · 身份隐藏" } };
        if (advice == null || !advice.Rolls.TryGetValue(id, out steps)) steps = null;
        var items = new int[4];
        items[0] = id;
        if (steps != null) Array.Copy(steps, 0, items, 1, Math.Min(3, steps.Length));
        return items.Take(steps == null ? 1 : Math.Min(4, steps.Length + 1)).Select((item, step) => {
            var entry = GuideItem(item);
            if (entry == null && item > 0) entry = new Entry { Id = item, Item = true, Name = "道具 #" + item };
            int quality;
            bool high = step > 0 && item > 0 && (advice != null && advice.Quality.TryGetValue(item, out quality) ? quality : sprites.Quality(entry)) == 4;
            bool missing = item > 0 && save != null && save.Collected(item) == false;
            string label = step == 0 ? "当前底座" : "计数骰 −" + step;
            return new SpinChainControl.Node { Entry = entry, Step = step, High = high, Missing = missing,
                Description = label + " · " + (entry == null ? "底座消失" : entry.Display + " · ID " + entry.Id + "\r\n" + (entry.Effect ?? "")) + (missing ? " · 缺件" : "") + (high ? " · T4" : "") };
        }).ToArray();
    }

    void RefreshRoomSpin()
    {
        if (roomToolsPane == null) return;
        var room = ActiveRoom();
        var advice = CurrentAdvice;
        int selected = roomGrid.SelectedRows.Count == 1 && roomGrid.SelectedRows[0].Tag is int ? (int)roomGrid.SelectedRows[0].Tag : -1;
        int id = selected >= 0 || room == null || advice == null ? selected : room.Ids.FirstOrDefault(item => advice.Rolls.ContainsKey(item));
        roomSpin.Bind(SpinNodes(quietMode.Checked ? -1 : id, advice));
        roomSpin.Visible = roomSpin.HasChain;
        roomToolsPane.RowStyles[1].Height = roomSpin.HasChain ? 83 : 0;
    }

    void RefreshCompactSpin(RoomSnapshot room)
    {
        var advice = CurrentAdvice;
        if (quietMode.Checked || room == null) { compactSpin.Bind(new SpinChainControl.Node[0]); return; }
        var chains = room.Ids.Where(id => id > 0).Distinct().Select(id => SpinNodes(id, advice)).ToArray();
        var chain = chains.FirstOrDefault(nodes => nodes.Any(node => node.High || node.Missing)) ?? chains.FirstOrDefault();
        compactSpin.Bind(chain ?? SpinNodes(room.Ids.Contains(0) ? 0 : -1, advice));
    }
}
