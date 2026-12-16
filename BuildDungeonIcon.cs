using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

internal static class BuildDungeonIcon
{
    static void Main(string[] args)
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        var images = new List<byte[]>();
        foreach (int size in sizes)
        {
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var inner = new SolidBrush(DungeonTheme.Night))
            using (var border = new Pen(DungeonTheme.Glow, Math.Max(1, size / 24f)))
            using (var buffer = new MemoryStream())
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float inset = Math.Max(1, size / 18f);
                var disc = new RectangleF(inset, inset, size - inset * 2, size - inset * 2);
                graphics.FillEllipse(inner, disc);
                graphics.DrawEllipse(border, disc);
                int margin = Math.Max(2, size / 7);
                var glyph = Rectangle.Inflate(new Rectangle(0, 0, size, size), -margin, -margin);
                DungeonIcons.Paint(graphics, Glyph.Candle, glyph, DungeonTheme.Linen, DungeonTheme.Red);
                bitmap.Save(buffer, ImageFormat.Png);
                images.Add(buffer.ToArray());
            }
        }
        using (var output = new BinaryWriter(File.Create(args[0])))
        {
            output.Write((ushort)0);
            output.Write((ushort)1);
            output.Write((ushort)images.Count);
            int offset = 6 + 16 * images.Count;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte size = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
                output.Write(size);
                output.Write(size);
                output.Write((byte)0);
                output.Write((byte)0);
                output.Write((ushort)1);
                output.Write((ushort)32);
                output.Write(images[i].Length);
                output.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] image in images) output.Write(image);
        }
    }
}
