using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class CompletionPostItControl : Control
{
    static readonly PixelSymbol[] Symbols = { PixelSymbol.Heart, PixelSymbol.Cross, PixelSymbol.Underworld,
        PixelSymbol.Star, PixelSymbol.Frame, PixelSymbol.Negative, PixelSymbol.Brimstone, PixelSymbol.Coin,
        PixelSymbol.BlueFace, PixelSymbol.Void, PixelSymbol.Knife, PixelSymbol.Beast };
    static readonly Color Parchment = Color.FromArgb(181, 154, 124);
    readonly ToolTip tips = new ToolTip { InitialDelay = 300, AutoPopDelay = 10000 };
    int hover = -1, selected = -1;
    int?[] values = new int?[CompletionMarks.MarkCount];
    public Func<int, string> Detail;
    public event Action<int> MarkSelected;

    public CompletionPostItControl()
    {
        Dock = DockStyle.Fill;
        BackColor = DungeonTheme.Night;
        AccessibleName = "通关标记便签";
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    public void SetMarks(int?[] marks)
    {
        values = marks;
        hover = selected = -1;
        tips.SetToolTip(this, "");
        Invalidate();
    }

    int Cell { get { return Math.Max(26, Math.Min(96, Math.Min((Width - 36) / 4, (Height - 38) / 3))); } }
    Rectangle Tile(int index)
    {
        int side = Cell;
        int left = (Width - side * 4) / 2, top = (Height - side * 3) / 2;
        return new Rectangle(left + index % 4 * side, top + index / 4 * side, side, side);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var first = Tile(0);
        var note = new Rectangle(first.Left - 10, first.Top - 10, first.Width * 4 + 20, first.Height * 3 + 20);
        using (var shadow = new SolidBrush(DungeonTheme.Edge)) e.Graphics.FillRectangle(shadow, new Rectangle(note.X + 4, note.Y + 5, note.Width, note.Height));
        using (var fill = new SolidBrush(Parchment)) e.Graphics.FillRectangle(fill, note);
        for (int i = 0; i < values.Length; i++)
        {
            var tile = Tile(i);
            var edge = Rectangle.Inflate(tile, -2, -2);
            using (var border = new Pen(Color.FromArgb(115, 75, 58, 49))) e.Graphics.DrawRectangle(border, edge);
            if (selected == i || hover == i)
            {
                using (var border = new Pen(selected == i ? DungeonTheme.ImportantInk : DungeonTheme.TableSelection, 2))
                    e.Graphics.DrawRectangle(border, edge);
            }
            int side = Math.Max(12, Math.Min(40, tile.Width - 14));
            side -= side % 4;
            var icon = new Rectangle(tile.X + (tile.Width - side) / 2, tile.Y + (tile.Height - side) / 2, side, side);
            if (values[i] == 2)
            {
                var outline = Color.FromArgb(144, 30, 33);
                foreach (var offset in new[] { new Point(-2, 0), new Point(2, 0), new Point(0, -2), new Point(0, 2) })
                    PixelIconPainter.Mark(e.Graphics, Symbols[i], new Rectangle(icon.X + offset.X, icon.Y + offset.Y, icon.Width, icon.Height), outline);
            }
            Color ink = values[i].GetValueOrDefault() > 0 ? Color.FromArgb(25, 19, 19) : Color.FromArgb(118, 90, 77, 72);
            PixelIconPainter.Mark(e.Graphics, Symbols[i], icon, ink);
            if (!values[i].HasValue) DungeonTheme.Text(e.Graphics, "?", DungeonTheme.LabelType, Color.FromArgb(110, 88, 75),
                new Rectangle(tile.Right - 17, tile.Bottom - 17, 13, 13));
        }
    }

    int Hit(Point point)
    {
        for (int i = 0; i < values.Length; i++) if (Tile(i).Contains(point)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = Hit(e.Location);
        if (hover == index) return;
        hover = index;
        tips.SetToolTip(this, index < 0 || Detail == null ? "" : Detail(index));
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
        if (index < 0 || e.Button != MouseButtons.Left) return;
        Focus();
        SelectMark(index);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.KeyCode)
        {
            case Keys.Left: SelectMark(Math.Max(0, selected - 1)); break;
            case Keys.Right: SelectMark(Math.Min(values.Length - 1, selected + 1)); break;
            case Keys.Up: SelectMark(Math.Max(0, selected - 4)); break;
            case Keys.Down: SelectMark(Math.Min(values.Length - 1, selected + 4)); break;
            default: return;
        }
        e.Handled = true;
    }

    void SelectMark(int index)
    {
        selected = index;
        AccessibleDescription = Detail == null ? CompletionMarks.Names[index] : Detail(index);
        Invalidate();
        if (MarkSelected != null) MarkSelected(index);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tips.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed partial class PanelWindow
{
    readonly CompletionPostItControl postIt = new CompletionPostItControl();
    readonly ComboBox postItCharacter = new DungeonComboBox();
    readonly TextBox postItDetails = new TextBox();
    bool showMarkTable;
    SaveState postItSave;
    int postItRenderedCharacter = -1;

    Control BuildPostItPage()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty };
        postItCharacter.Width = 142;
        postItCharacter.DropDownStyle = ComboBoxStyle.DropDownList;
        postItCharacter.AccessibleName = "便签角色";
        for (int i = 0; i < CompletionMarks.CharacterCount; i++) postItCharacter.Items.Add(CompletionMarks.CharacterName(i));
        postItCharacter.SelectedIndex = 0;
        StyleInput(postItCharacter);
        postItCharacter.SelectedIndexChanged += delegate { RefreshPostIt(); };
        bar.Controls.Add(postItCharacter);
        var toggle = new DungeonButton { Width = 115, Height = 29 };
        Style(toggle, "表格总览", Glyph.Book);
        toggle.Click += delegate {
            showMarkTable = !showMarkTable;
            marksGrid.Visible = showMarkTable;
            postIt.Visible = !showMarkTable;
            AdjustMarkTargetSplit();
            postItCharacter.Enabled = !showMarkTable;
            toggle.Text = showMarkTable ? "角色便签" : "表格总览";
            RefreshRunView();
            if (showMarkTable && marksGrid.CurrentCell != null) ShowMarkDetails(marksGrid.CurrentCell.RowIndex, marksGrid.CurrentCell.ColumnIndex);
        };
        bar.Controls.Add(toggle);
        layout.Controls.Add(bar, 0, 0);
        var display = new Panel { Dock = DockStyle.Fill };
        display.Controls.Add(postIt);
        display.Controls.Add(marksGrid);
        marksGrid.Visible = false;
        layout.Controls.Add(BuildMarkTargetSplit(display), 0, 1);
        StyleInput(postItDetails);
        postItDetails.Dock = DockStyle.Fill;
        postItDetails.Multiline = postItDetails.ReadOnly = true;
        postItDetails.ScrollBars = ScrollBars.Vertical;
        layout.Controls.Add(postItDetails, 0, 2);
        postIt.Detail = index => MarkDetails(postItCharacter.SelectedIndex, index);
        postIt.MarkSelected += index => postItDetails.Text = MarkDetails(postItCharacter.SelectedIndex, index);
        return layout;
    }

    void RefreshPostIt()
    {
        int character = Math.Max(0, postItCharacter.SelectedIndex);
        RefreshMissingMarkTargets();
        if (postItSave == save && postItRenderedCharacter == character) return;
        postItSave = save;
        postItRenderedCharacter = character;
        var values = new int?[CompletionMarks.MarkCount];
        if (save != null)
            for (int i = 0; i < values.Length; i++) values[i] = save.Mark(character, i);
        postIt.SetMarks(values);
        postItDetails.Text = "点击便签图标查看 Boss、通关状态和解锁奖励。";
    }
}
