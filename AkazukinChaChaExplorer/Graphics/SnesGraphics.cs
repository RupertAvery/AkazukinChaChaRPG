using AkazukinChaChaExplorer.Core;

namespace AkazukinChaChaExplorer.Graphics;

public static class SnesPalette
{
    /// <summary>15-bit BGR word to ARGB.</summary>
    public static uint ToArgb(int w)
    {
        int r = w & 31, g = (w >> 5) & 31, b = (w >> 10) & 31;
        return PixelBuffer.Argb((byte)((r << 3) | (r >> 2)), (byte)((g << 3) | (g >> 2)), (byte)((b << 3) | (b >> 2)));
    }

    /// <summary>All 256 colours of ROM palette set n ($150000 + n * $200).</summary>
    public static uint[] PaletteSet(RomImage rom, RomConfig cfg, int set)
    {
        var colours = new uint[256];
        int at = cfg.PaletteBase + Math.Clamp(set, 0, cfg.PaletteSetCount - 1) * 0x200;
        for (int i = 0; i < 256; i++) colours[i] = ToArgb(rom.Word(at + 2 * i));
        return colours;
    }

    public static uint[] FromCgram(byte[] cg)
    {
        var colours = new uint[256];
        for (int i = 0; i < 256; i++) colours[i] = ToArgb(cg[2 * i] | (cg[2 * i + 1] << 8));
        return colours;
    }

    /// <summary>The colours of sub-palette <paramref name="sub"/> for a tile of <paramref name="bpp"/> bits.</summary>
    public static uint[] Sub(uint[] set, int sub, int bpp)
    {
        int n = 1 << bpp;
        var c = new uint[n];
        for (int i = 0; i < n; i++) c[i] = set[(sub * n + i) & 0xFF];
        return c;
    }

    public static uint[] Gray(int bpp)
    {
        int n = 1 << bpp;
        var c = new uint[n];
        for (int i = 0; i < n; i++)
        {
            byte v = (byte)(n == 1 ? 0 : i * 255 / (n - 1));
            c[i] = PixelBuffer.Argb(v, v, v);
        }
        return c;
    }
}

public static class TileDecoder
{
    public static int BppOf(string format) => format switch
    {
        "1bpp" => 1, "2bpp" => 2, "3bpp" => 3, "4bpp" => 4, "8bpp" => 8,
        _ => 1,
    };

    public static int TileBytes(string format) => format switch
    {
        "font16x14" => 28,
        "font8x14" => 14,
        _ => 8 * BppOf(format),
    };

    public static (int W, int H) TileSize(string format) => format switch
    {
        "font16x14" => (16, 14),
        "font8x14" => (8, 14),
        _ => (8, 8),
    };

    /// <summary>One SNES planar 8x8 tile (planes stored in interleaved pairs).</summary>
    public static byte[,] Planar(ReadOnlySpan<byte> data, int offset, int bpp)
    {
        var t = new byte[8, 8];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                int bit = 7 - x, v = 0;
                for (int p = 0; p < bpp; p++)
                {
                    int idx = bpp == 3 && p == 2 ? 16 + y : (p / 2) * 16 + y * 2 + (p & 1);
                    if (bpp == 1) idx = y;
                    int at = offset + idx;
                    if (at < data.Length) v |= ((data[at] >> bit) & 1) << p;
                }
                t[y, x] = (byte)v;
            }
        }
        return t;
    }

    /// <summary>Original font glyph: 14 rows of 2 bytes, inverted (0 = ink).  Returns 1 for ink.</summary>
    public static byte[,] Font16x14(ReadOnlySpan<byte> data, int offset)
    {
        var g = new byte[14, 16];
        for (int y = 0; y < 14; y++)
            for (int x = 0; x < 16; x++)
            {
                int at = offset + 2 * y + (x >> 3);
                int bit = at < data.Length ? (data[at] >> (7 - (x & 7))) & 1 : 1;
                g[y, x] = (byte)(bit == 0 ? 1 : 0);
            }
        return g;
    }

    /// <summary>Translated font glyph: 14 bytes, one per row, inverted (0 = ink).  Returns 1 for ink.</summary>
    public static byte[,] Font8x14(ReadOnlySpan<byte> data, int offset)
    {
        var g = new byte[14, 8];
        for (int y = 0; y < 14; y++)
            for (int x = 0; x < 8; x++)
            {
                int at = offset + y;
                int bit = at < data.Length ? (data[at] >> (7 - x)) & 1 : 1;
                g[y, x] = (byte)(bit == 0 ? 1 : 0);
            }
        return g;
    }

    public static byte[,] Decode(ReadOnlySpan<byte> data, int offset, string format) => format switch
    {
        "font16x14" => Font16x14(data, offset),
        "font8x14" => Font8x14(data, offset),
        _ => Planar(data, offset, BppOf(format)),
    };
}
