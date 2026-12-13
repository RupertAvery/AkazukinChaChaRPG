using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AkazukinChaChaExplorer.Graphics;

/// <summary>A 32-bit BGRA image built in memory, turned into a frozen BitmapSource.</summary>
public sealed class PixelBuffer
{
    public int Width { get; }
    public int Height { get; }
    public uint[] Pixels { get; }

    public PixelBuffer(int width, int height, uint fill = 0)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        Pixels = new uint[Width * Height];
        if (fill != 0) Array.Fill(Pixels, fill);
    }

    public void Set(int x, int y, uint argb)
    {
        if ((uint)x < (uint)Width && (uint)y < (uint)Height) Pixels[y * Width + x] = argb;
    }

    public uint Get(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height ? Pixels[y * Width + x] : 0;

    public void FillRect(int x0, int y0, int w, int h, uint argb)
    {
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
                Set(x, y, argb);
    }

    /// <summary>Draws an 8x8 (or larger) tile of colour indices; index 0 is skipped when transparent0.</summary>
    public void DrawIndexed(byte[,] tile, int x0, int y0, uint[] colours, bool hflip = false, bool vflip = false, bool transparent0 = false)
    {
        int h = tile.GetLength(0), w = tile.GetLength(1);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int sx = hflip ? w - 1 - x : x;
                int sy = vflip ? h - 1 - y : y;
                int v = tile[sy, sx];
                if (v == 0 && transparent0) continue;
                Set(x0 + x, y0 + y, v < colours.Length ? colours[v] : 0xFFFF00FF);
            }
        }
    }

    public BitmapSource ToBitmap()
    {
        var bmp = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgra32, null, Pixels, Width * 4);
        bmp.Freeze();
        return bmp;
    }

    public static uint Argb(byte r, byte g, byte b, byte a = 255) => ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
}
