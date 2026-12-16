using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class DungeonTheme
{
    public static readonly Color CompactEdge = Color.FromArgb(139, 94, 56);
    public static readonly Color TableBase = Color.FromArgb(32, 26, 24);
    public static readonly Color TableAlternate = Color.FromArgb(39, 32, 30);
    public static readonly Color TableSelection = Color.FromArgb(74, 37, 34);
    public static readonly Color Night = Color.FromArgb(27, 22, 21);
    public static readonly Color Surface = Color.FromArgb(34, 28, 26);
    public static readonly Color Edge = Color.FromArgb(61, 50, 46);
    public static readonly Color Ink = Color.FromArgb(31, 25, 23);
    public static readonly Color Paper = Color.FromArgb(225, 209, 190);
    public static readonly Color Linen = Color.FromArgb(237, 228, 216);
    public static readonly Color Muted = Color.FromArgb(181, 166, 154);
    public static readonly Color ShortcutInactive = Color.FromArgb(139, 132, 125);
    public static readonly Color ShortcutActive = Color.FromArgb(0x6e, 0xe7, 0xb7);
    public static readonly Color ShortcutLocked = Color.FromArgb(0xfb, 0xbf, 0x24);
    public static readonly Color Red = Color.FromArgb(125, 52, 48);
    public static readonly Color Glow = Color.FromArgb(221, 136, 111);
    public static readonly Color Green = Color.FromArgb(159, 189, 139);
    public static readonly Font RailType = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
    public static readonly Font LabelType = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
    public static readonly Font CardType = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
    public static readonly Font CardSmallType = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
    public static readonly Font PageType = new Font("Microsoft YaHei UI", 19f, FontStyle.Bold);
    public static readonly Font BrandType = new Font("Microsoft YaHei UI", 23f, FontStyle.Bold);

    public static readonly Color Important = Color.FromArgb(242, 194, 117);
    public static readonly Color WarningSurface = Color.FromArgb(118, 39, 38);
    public static readonly Color WarningText = Color.FromArgb(255, 180, 163);
    public static readonly Color Success = Color.FromArgb(168, 210, 136);
    public static readonly Color SuccessInk = Color.FromArgb(37, 89, 43);
    public static readonly Color ImportantInk = Color.FromArgb(126, 66, 15);

    public static void Text(Graphics graphics, string text, Font font, Color color, Rectangle bounds, TextFormatFlags extra = 0)
    {
        TextRenderer.DrawText(graphics, text, font, bounds, color, TextFormatFlags.NoPadding |
            TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | extra);
    }
}

internal enum Glyph { None, Candle, Heart, Shield, Bolt, Coin, Bomb, Key, Clock, Boot, Charge, Stairs, Book, Chest, Link, Cross, Pin, Search, Trophy, Eye, Tear }

internal static class DungeonIcons
{
    static PointF P(float x, float y) { return new PointF(x, y); }

    public static void Paint(Graphics graphics, Glyph glyph, Rectangle bounds, Color accent, Color outline)
    {
        if (glyph == Glyph.None || bounds.Width <= 0 || bounds.Height <= 0) return;
        GraphicsState state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TranslateTransform(bounds.Left, bounds.Top);
        graphics.ScaleTransform(bounds.Width / 32f, bounds.Height / 32f);
        using (var line = new Pen(outline, 1.65f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var highlight = new Pen(accent, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var fill = new SolidBrush(accent))
        using (var dark = new SolidBrush(outline))
        {
            switch (glyph)
            {
                case Glyph.Candle:
                    Shape(graphics, fill, line, P(10, 26), P(11, 15), P(15, 14), P(18, 16), P(22, 14), P(23, 26));
                    Shape(graphics, fill, line, P(16, 2), P(20, 7), P(20, 10), P(17, 13), P(13, 11), P(12, 8));
                    graphics.DrawLine(highlight, 6, 28, 27, 28); graphics.DrawLine(line, 16, 18, 15, 23);
                    break;
                case Glyph.Heart:
                    using (var path = new GraphicsPath())
                    {
                        path.AddBezier(16, 27, 10, 23, 2, 16, 4, 10);
                        path.AddBezier(4, 10, 6, 5, 13, 5, 16, 10);
                        path.AddBezier(16, 10, 20, 5, 27, 5, 29, 11);
                        path.AddBezier(29, 11, 30, 17, 21, 23, 16, 27);
                        path.CloseFigure(); graphics.FillPath(fill, path); graphics.DrawPath(line, path);
                    }
                    graphics.DrawLines(line, new[] { P(7, 13), P(9, 10), P(12, 10) });
                    break;
                case Glyph.Shield:
                    Shape(graphics, fill, line, P(16, 3), P(27, 7), P(26, 19), P(22, 24), P(16, 29), P(9, 24), P(5, 19), P(5, 7));
                    graphics.DrawLine(line, 16, 9, 16, 22); graphics.DrawLine(line, 11, 14, 21, 14);
                    break;
                case Glyph.Bolt:
                case Glyph.Charge:
                    if (glyph == Glyph.Charge)
                    {
                        graphics.DrawRectangle(highlight, 7, 7, 18, 22); graphics.FillRectangle(fill, 12, 4, 8, 4);
                        graphics.ScaleTransform(.72f, .72f); graphics.TranslateTransform(6, 8);
                    }
                    Shape(graphics, fill, line, P(18, 3), P(8, 17), P(15, 17), P(12, 29), P(25, 13), P(17, 13));
                    break;
                case Glyph.Coin:
                    graphics.FillEllipse(fill, 5, 4, 22, 24); graphics.DrawEllipse(line, 5, 4, 22, 24);
                    graphics.DrawEllipse(line, 9, 8, 14, 16); graphics.DrawLines(line, new[] { P(14, 13), P(17, 11), P(17, 21) });
                    break;
                case Glyph.Bomb:
                    graphics.FillEllipse(fill, 5, 11, 20, 17); graphics.DrawEllipse(line, 5, 11, 20, 17);
                    Shape(graphics, fill, line, P(14, 11), P(16, 7), P(22, 9), P(21, 13));
                    graphics.DrawBezier(highlight, 21, 8, 22, 3, 26, 9, 27, 4); graphics.DrawLine(highlight, 27, 1, 28, 3);
                    graphics.DrawArc(line, 8, 15, 10, 10, 175, 65);
                    break;
                case Glyph.Key:
                    Shape(graphics, fill, line, P(7, 23), P(16, 13), P(20, 16), P(11, 27), P(8, 28), P(6, 26));
                    graphics.FillEllipse(fill, 15, 3, 13, 13); graphics.DrawEllipse(line, 15, 3, 13, 13); graphics.FillEllipse(dark, 19, 7, 5, 5);
                    graphics.DrawLine(line, 10, 22, 14, 24);
                    break;
                case Glyph.Clock:
                    graphics.FillEllipse(fill, 5, 6, 22, 23); graphics.DrawEllipse(line, 5, 6, 22, 23);
                    graphics.DrawLines(line, new[] { P(17, 11), P(16, 18), P(21, 21) }); graphics.DrawLine(highlight, 13, 3, 20, 3);
                    break;
                case Glyph.Boot:
                    Shape(graphics, fill, line, P(7, 6), P(17, 5), P(17, 16), P(21, 20), P(27, 20), P(29, 24), P(26, 28), P(8, 28), P(5, 24));
                    graphics.DrawLine(line, 9, 12, 15, 12); graphics.DrawLine(line, 9, 16, 15, 16); graphics.DrawLine(line, 8, 24, 24, 24);
                    break;
                case Glyph.Stairs:
                    Shape(graphics, fill, line, P(3, 23), P(3, 18), P(10, 18), P(10, 13), P(17, 13), P(17, 8), P(27, 8), P(27, 25), P(3, 25));
                    graphics.DrawLine(line, 8, 21, 13, 21); graphics.DrawLine(line, 19, 17, 23, 17);
                    break;
                case Glyph.Book:
                    Shape(graphics, fill, line, P(5, 7), P(13, 5), P(17, 8), P(23, 5), P(28, 7), P(28, 25), P(23, 23), P(17, 27), P(12, 24), P(5, 25));
                    graphics.DrawLine(line, 17, 8, 17, 26); graphics.DrawLine(line, 9, 12, 13, 12); graphics.DrawLine(line, 21, 12, 24, 11);
                    graphics.DrawLine(line, 9, 16, 13, 16); graphics.DrawLine(line, 21, 16, 24, 15);
                    break;
                case Glyph.Chest:
                    Shape(graphics, fill, line, P(4, 12), P(8, 6), P(24, 6), P(28, 12), P(27, 26), P(5, 26));
                    graphics.DrawLine(line, 5, 14, 27, 14); graphics.FillRectangle(dark, 13, 12, 6, 7); graphics.FillEllipse(fill, 15, 14, 2, 2);
                    break;
                case Glyph.Link:
                    graphics.DrawArc(highlight, 4, 11, 16, 15, 52, 271); graphics.DrawArc(highlight, 12, 5, 16, 15, 230, 275);
                    graphics.DrawLine(highlight, 13, 19, 20, 12);
                    break;
                case Glyph.Cross:
                    graphics.DrawLine(highlight, 8, 8, 24, 24); graphics.DrawLine(highlight, 24, 8, 8, 24);
                    break;
                case Glyph.Pin:
                    Shape(graphics, fill, line, P(11, 5), P(23, 5), P(21, 10), P(22, 16), P(11, 16), P(13, 10));
                    graphics.DrawLine(highlight, 16, 16, 14, 27);
                    break;
                case Glyph.Search:
                    graphics.DrawEllipse(highlight, 5, 5, 15, 15); graphics.DrawLine(highlight, 18, 18, 27, 27);
                    break;
                case Glyph.Trophy:
                    Shape(graphics, fill, line, P(8, 5), P(24, 5), P(23, 14), P(20, 20), P(12, 20), P(9, 14));
                    graphics.DrawLines(highlight, new[] { P(9, 9), P(4, 9), P(5, 15), P(11, 17) });
                    graphics.DrawLines(highlight, new[] { P(23, 9), P(28, 9), P(27, 15), P(21, 17) });
                    graphics.DrawLine(highlight, 16, 20, 16, 26); graphics.DrawLine(highlight, 10, 27, 22, 27);
                    break;
                case Glyph.Eye:
                    Shape(graphics, fill, line, P(3, 16), P(10, 10), P(16, 8), P(22, 10), P(29, 16), P(22, 22), P(16, 24), P(10, 22));
                    graphics.FillEllipse(dark, 12, 12, 8, 8);
                    break;
                case Glyph.Tear:
                    using (var tear = new GraphicsPath())
                    {
                        tear.AddBezier(16, 3, 12, 9, 8, 13, 8, 18);
                        tear.AddBezier(8, 24, 13, 28, 16, 28, 20, 24);
                        tear.AddBezier(24, 19, 20, 12, 16, 3, 16, 3);
                        tear.CloseFigure();
                        graphics.FillPath(fill, tear); graphics.DrawPath(line, tear);
                    }
                    graphics.DrawLine(highlight, 13, 14, 11, 19);
                    break;
            }
        }
        graphics.Restore(state);
    }

    static void Shape(Graphics graphics, Brush fill, Pen outline, params PointF[] points)
    {
        graphics.FillPolygon(fill, points); graphics.DrawPolygon(outline, points);
    }
}

internal enum DungeonButtonKind { Navigation, Card, Primary, Quiet }

internal sealed class DungeonButton : Button
{
    public Glyph Emblem { get; set; }
    public DungeonButtonKind Kind { get; set; }
    public Color Accent { get; set; }
    public string Detail { get; set; }
    public bool IsLit { get; set; }
    public bool IconOnly { get; set; }
    public bool CompactBadge { get; set; }
    CompassState pointer;
    enum CompassState { Rest, Hover, Down }

    public DungeonButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        Accent = DungeonTheme.Glow;
        Detail = "";
        BackColor = DungeonTheme.Night;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); pointer = CompassState.Hover; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); pointer = CompassState.Rest; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pointer = CompassState.Down; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pointer = ClientRectangle.Contains(e.Location) ? CompassState.Hover : CompassState.Rest; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        var rect = Rectangle.Inflate(ClientRectangle, -1, -1);
        if (rect.Width <= 4 || rect.Height <= 4) return;
        switch (Kind)
        {
            case DungeonButtonKind.Card: DrawCard(e.Graphics, rect); break;
            case DungeonButtonKind.Navigation: DrawNavigation(e.Graphics, rect); break;
            default: DrawAction(e.Graphics, rect); break;
        }
        if (Focused && ShowFocusCues && Enabled) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(rect, -4, -4));
    }

    void DrawNavigation(Graphics graphics, Rectangle rect)
    {
        Color backdrop = IsLit ? DungeonTheme.Red : pointer != CompassState.Rest ? DungeonTheme.Surface : DungeonTheme.Night;
        Fill(graphics, backdrop, rect);
        if (IsLit) Fill(graphics, DungeonTheme.Glow, new Rectangle(rect.X, rect.Y, 3, rect.Height));
        DungeonIcons.Paint(graphics, Emblem, new Rectangle(rect.Left + 12, rect.Top + (rect.Height - 23) / 2, 23, 23), IsLit ? DungeonTheme.Linen : DungeonTheme.Muted, backdrop);
        DungeonTheme.Text(graphics, Text, DungeonTheme.RailType, IsLit ? DungeonTheme.Linen : DungeonTheme.Muted, new Rectangle(rect.Left + 46, rect.Top, rect.Width - 50, rect.Height));
    }

    void DrawAction(Graphics graphics, Rectangle rect)
    {
        Color background = Kind == DungeonButtonKind.Primary && Enabled ? DungeonTheme.Red : DungeonTheme.Surface;
        if (Enabled && pointer != CompassState.Rest) background = ControlPaint.Light(background, pointer == CompassState.Down ? .13f : .23f);
        Fill(graphics, background, rect);
        using (var pen = new Pen(Kind == DungeonButtonKind.Primary && Enabled ? DungeonTheme.Glow : DungeonTheme.Edge))
            graphics.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
        Color text = Enabled ? DungeonTheme.Linen : DungeonTheme.Muted;
        if (IconOnly)
        {
            DungeonTheme.Text(graphics, Text, DungeonTheme.CardType, text, rect, TextFormatFlags.HorizontalCenter);
            return;
        }
        if (CompactBadge)
        {
            var caption = Rectangle.Inflate(rect, -2, 0);
            if (Emblem != Glyph.None)
            {
                DungeonIcons.Paint(graphics, Emblem, new Rectangle(rect.Left + 6, rect.Top + (rect.Height - 17) / 2, 17, 17), ForeColor, background);
                caption.X += 23; caption.Width -= 23;
            }
            DungeonTheme.Text(graphics, Text, DungeonTheme.LabelType, ForeColor, caption, TextFormatFlags.HorizontalCenter);
            return;
        }
        int gutter = Emblem != Glyph.None ? 35 : 9;
        if (Emblem != Glyph.None)
            DungeonIcons.Paint(graphics, Emblem, new Rectangle(rect.Left + 10, rect.Top + (rect.Height - 19) / 2, 19, 19), text, background);
        DungeonTheme.Text(graphics, Text, DungeonTheme.RailType, text, new Rectangle(rect.Left + gutter, rect.Top, rect.Width - gutter - 8, rect.Height), Emblem == Glyph.None ? TextFormatFlags.HorizontalCenter : 0);
    }

    void DrawCard(Graphics graphics, Rectangle rect)
    {
        var leaf = new Rectangle(rect.Left, rect.Top, rect.Width - 3, rect.Height - 4);
        var shadow = leaf; shadow.Offset(2, 3);
        Fill(graphics, Color.FromArgb(12, 10, 11), shadow);
        Color paper = IsLit ? Color.FromArgb(88, 47, 32) : Enabled && pointer != CompassState.Rest ? Color.FromArgb(48, 40, 37) : Color.FromArgb(36, 30, 28);
        using (var brush = new LinearGradientBrush(leaf, paper, ControlPaint.Dark(paper, .08f), LinearGradientMode.Vertical))
        using (var border = new Pen(IsLit ? DungeonTheme.Important : DungeonTheme.Edge, IsLit ? 2 : 1))
        {
            Point[] outline = { new Point(leaf.Left + 4, leaf.Top), new Point(leaf.Right - 8, leaf.Top + 1),
                new Point(leaf.Right - 1, leaf.Top + 7), new Point(leaf.Right - 2, leaf.Bottom - 5),
                new Point(leaf.Right - 8, leaf.Bottom - 1), new Point(leaf.Left + 1, leaf.Bottom - 1), new Point(leaf.Left, leaf.Top + 7) };
            graphics.FillPolygon(brush, outline); graphics.DrawPolygon(border, outline);
        }
        int tile = Math.Min(48, Math.Max(34, leaf.Height - 27));
        var seal = new Rectangle(leaf.Left + 13, leaf.Top + (leaf.Height - tile) / 2, tile, tile);
        var spot = new Rectangle(seal.X + 2, seal.Y + 2, seal.Width - 4, seal.Height - 4);
        var previousSmoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var brush = new SolidBrush(DungeonTheme.Surface)) graphics.FillEllipse(brush, spot);
        using (var pen = new Pen(IsLit ? DungeonTheme.Red : Color.FromArgb(139, 98, 76))) graphics.DrawEllipse(pen, seal);
        graphics.SmoothingMode = previousSmoothing;
        DungeonIcons.Paint(graphics, Emblem, Rectangle.Inflate(seal, -7, -7), Accent, Color.FromArgb(33, 23, 24));
        int left = seal.Right + 10;
        int width = leaf.Right - left - 10;
        DungeonTheme.Text(graphics, Text, Text.Length >= 7 || width < 110 ? DungeonTheme.CardSmallType : DungeonTheme.CardType, IsLit ? DungeonTheme.Linen : DungeonTheme.Muted,
            new Rectangle(left, leaf.Top + Math.Max(24, (leaf.Height / 2) - 23), width, 23));
        var track = new Rectangle(left, leaf.Top + Math.Max(48, leaf.Height / 2 + 5), 25, 12);
        using (var brush = new SolidBrush(IsLit ? DungeonTheme.Important : Color.FromArgb(86, 75, 70))) graphics.FillEllipse(brush, track);
        using (var brush = new SolidBrush(IsLit ? DungeonTheme.Linen : DungeonTheme.Muted)) graphics.FillEllipse(brush, track.Left + (IsLit ? 13 : 3), track.Top + 2, 8, 8);
        DungeonTheme.Text(graphics, Detail, DungeonTheme.LabelType, IsLit ? DungeonTheme.Important : DungeonTheme.Muted, new Rectangle(track.Right + 6, track.Top - 4, width - 31, 20));
    }

    static void Fill(Graphics graphics, Color color, Rectangle bounds)
    {
        using (var brush = new SolidBrush(color)) graphics.FillRectangle(brush, bounds);
    }
}

internal sealed class DungeonSurface : TableLayoutPanel
{
    public DungeonSurface() { DoubleBuffered = true; ResizeRedraw = true; BackColor = DungeonTheme.Night; }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using (var brush = new LinearGradientBrush(ClientRectangle.IsEmpty ? new Rectangle(0, 0, 1, 1) : ClientRectangle,
            Color.FromArgb(56, 37, 35), DungeonTheme.Night, LinearGradientMode.Vertical))
            e.Graphics.FillRectangle(brush, ClientRectangle);
        using (var seam = new Pen(Color.FromArgb(57, 120, 78, 67)))
        {
            for (int y = 17, row = 0; y < Height; y += 42, row++)
            {
                e.Graphics.DrawLine(seam, 0, y, Width, y);
                for (int x = 19 + row % 2 * 36; x < Width; x += 81) e.Graphics.DrawLine(seam, x, Math.Max(0, y - 42), x + 2, y - 1);
            }
        }
    }
}
