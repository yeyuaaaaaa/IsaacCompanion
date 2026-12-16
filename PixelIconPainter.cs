using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal enum PixelSymbol
{
    Passive, Active, Familiar, Trinket, Card, Rune, Soul,
    Heart, Cross, Underworld, Frame, Negative, Star, BlueFace, Coin, Void, Knife, Beast, Brimstone,
    Cat, Fly, Mother, Book, Angel, Demon, Lock
}

internal static class PixelIconPainter
{
    // Original 8 x 8 silhouettes. Palette indices define shadow, body and highlight.
    static readonly string[] Patterns = {
        "...33... ..3223.. .322223. 32222223 32222223 .322223. ..3223.. ...33...", // passive diamond
        "....23.. ...223.. ..223... .222233. ...223.. ..223... .223.... .3......", // active bolt
        "..3..3.. .322223. 32222223 32.22.23 32222223 .322223. .3....3. ........", // familiar
        "..3333.. .322223. 32....23 32.33.23 32.22.23 .322223. ..3223.. ...33...", // trinket ring
        ".333333. .322223. .32..23. .32.323. .323223. .32..23. .322223. .333333.", // card
        "..3333.. .322223. 3223.223 323..223 3223.223 322.3223 .322223. ..3333..", // rune
        "...23... ..223... .22223.. .222223. 322.2223 32222223 .322223. ...33...", // soul
        ".33..33. 32233223 32222223 32222223 .322223. ..3223.. ...33... ........",
        "...33... ...23... .332233. .322223. ...23... ...23... ...23... ...33...",
        "...33... ...23... ...23... ...23... .322223. .332233. ...23... ...33...",
        "33333333 32222223 32323223 32222223 32223323 32232223 33333333 ........",
        "33333333 32....23 32.22.23 32.22.23 32....23 32222223 33333333 ........",
        "...23... ...23... 33322333 .322223. ..3223.. .323323. .33..33. ........",
        "..3333.. .322223. 32.22.23 32222223 32233223 32.22.23 .322223. ..3333..",
        "..3333.. .322223. 32233223 32232223 32223223 32233223 .322223. ..3333..",
        "..3333.. .322..3. 32223323 322..223 32.33223 322.2223 .322223. ..3333..",
        "......33 .....223 ....223. ...223.. .3223... ..33.... .33..... 33......",
        "33....33 323..323 .322223. 32.22.23 32222223 .32..23. ..3223.. ...33...",
        ".3....3. .32..23. .322223. ..3223.. ..3223.. .322223. .32..23. .3....3.",
        "33....33 323..323 32233223 32222223 32.22.23 32222223 .322223. ..3333..",
        "........ 33....33 32322323 .322223. ..3223.. .323323. ..3223.. ...33...",
        "..3333.. .32..23. 322..223 32233223 32222223 .32..23. .323323. ..3..3..",
        "........ 333..333 32233223 32233223 32322323 32233223 33333333 ........",
        "..3333.. ..3223.. ...33... 33....33 32233223 .322223. ..3223.. ...33...",
        "33....33 32....23 .322223. 32.22.23 32222223 .322223. ..3223.. ...33...",
        "..3333.. .33..33. .33..33. 33333333 32233223 32233223 32222223 33333333"
    };
    static readonly Bitmap[] Symbols = new Bitmap[Patterns.Length];
    static readonly Color[] Tints = {
        Color.FromArgb(142, 183, 100), Color.FromArgb(244, 163, 61), Color.FromArgb(242, 130, 124),
        Color.FromArgb(104, 208, 190), Color.FromArgb(233, 176, 111), Color.FromArgb(183, 119, 240), Color.FromArgb(144, 184, 252)
    };

    static Bitmap Sprite(PixelSymbol symbol)
    {
        int index = (int)symbol;
        if (Symbols[index] != null) return Symbols[index];
        var pixels = new Bitmap(8, 8, PixelFormat.Format32bppArgb);
        Color body = index < Tints.Length ? Tints[index] : symbol == PixelSymbol.BlueFace || symbol == PixelSymbol.Fly ? Color.SkyBlue
            : symbol == PixelSymbol.Cat || symbol == PixelSymbol.Mother || symbol == PixelSymbol.Demon ? Color.Salmon : DungeonTheme.Paper;
        var palette = new[] { Color.Transparent, Color.Black, body, ControlPaintLight(body) };
        string[] lines = Patterns[index].Split(' ');
        for (int y = 0; y < 8; y++)
        for (int x = 0; x < 8; x++)
        {
            char value = lines[y][x];
            if (value != '.') pixels.SetPixel(x, y, palette[value - '0']);
        }
        return Symbols[index] = pixels;
    }

    static Color ControlPaintLight(Color color)
    {
        return Color.FromArgb((color.R + 255) / 2, (color.G + 255) / 2, (color.B + 255) / 2);
    }

    public static void Draw(Graphics graphics, PixelSymbol symbol, Rectangle bounds)
    {
        DrawImage(graphics, Sprite(symbol), bounds);
    }

    public static void DrawImage(Graphics graphics, Image image, Rectangle bounds)
    {
        float scale = Math.Min((float)bounds.Width / image.Width, (float)bounds.Height / image.Height);
        int width = Math.Max(1, (int)(image.Width * scale)), height = Math.Max(1, (int)(image.Height * scale));
        var fit = new Rectangle(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.DrawImage(image, fit, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel);
        graphics.Restore(state);
    }

    public static void Mark(Graphics graphics, PixelSymbol symbol, Rectangle bounds, Color color)
    {
        var bitmap = Sprite(symbol);
        for (int y = 0; y < bitmap.Height; y++)
        for (int x = 0; x < bitmap.Width; x++)
        {
            if (bitmap.GetPixel(x, y).A == 0) continue;
            int left = bounds.Left + x * bounds.Width / 8, top = bounds.Top + y * bounds.Height / 8;
            using (var brush = new SolidBrush(color))
                graphics.FillRectangle(brush, left, top, bounds.Left + (x + 1) * bounds.Width / 8 - left,
                    bounds.Top + (y + 1) * bounds.Height / 8 - top);
        }
    }
}
