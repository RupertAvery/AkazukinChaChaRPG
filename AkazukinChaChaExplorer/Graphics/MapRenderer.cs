using AkazukinChaChaExplorer.Core;

namespace AkazukinChaChaExplorer.Graphics;

public sealed class MapInfo
{
    public int Number { get; init; }
    public int LoadList { get; init; }
    public int Area { get; init; }
    public int Tileset { get; init; }
    public int Palette { get; init; }
    public int PaletteSet { get; init; }
}

/// <summary>Builds field maps from the ROM (port of tools/render_map.py, README 3.6).</summary>
public sealed class MapRenderer
{
    private readonly RomImage rom;
    private readonly MapsConfig cfg;
    private readonly RomConfig romCfg;

    public MapRenderer(RomImage rom, MapsConfig cfg, RomConfig romCfg)
    {
        this.rom = rom;
        this.cfg = cfg;
        this.romCfg = romCfg;
    }

    public MapInfo Info(int n)
    {
        int rec = cfg.MapTable + (n - 1) * 9;
        int pal = RomImage.ToFile(rom.Long(rec + 6));
        return new MapInfo
        {
            Number = n,
            LoadList = cfg.MapTable + rom.Word(rec),
            Area = rom.Word(rec + 2),
            Tileset = rom.Word(rec + 4),
            Palette = pal,
            PaletteSet = (pal - romCfg.PaletteBase) / 0x200,
        };
    }

    public List<(int Size, int Source, int Dest)> LoadRecords(MapInfo info)
    {
        var list = new List<(int, int, int)>();
        for (int k = 0; k < cfg.LoadRecords; k++)
        {
            int r = info.LoadList + 9 * k;
            list.Add((rom.Word(r), RomImage.ToFile(rom.Long(r + 2)), rom.Word(r + 5) * 2));
        }
        return list;
    }

    public byte[] BuildVram(MapInfo info)
    {
        var vram = new byte[0x10000];
        foreach (var (size, src, dst) in LoadRecords(info))
        {
            if (size > 0 && dst + size <= 0x10000 && src + size <= rom.Length)
                Array.Copy(rom.Data, src, vram, dst, size);
        }
        return vram;
    }

    public int[][] Metatiles(int tileset)
    {
        int b = RomImage.ToFile(rom.Long(cfg.TilesetTable + (tileset - 1) * 8));
        var list = new int[512][];
        for (int i = 0; i < 512; i++)
            list[i] = new[] { rom.Word(b + 8 * i), rom.Word(b + 8 * i + 2), rom.Word(b + 8 * i + 4), rom.Word(b + 8 * i + 6) };
        return list;
    }

    /// <summary>256 x 128 metatile numbers, 9 bits each, packed most significant bit first.</summary>
    public int[] AreaMap(int area)
    {
        int src = RomImage.ToFile(rom.Long(cfg.AreaTable + (area - 1) * 4));
        int count = cfg.AreaWidth * cfg.AreaHeight;
        var result = new int[count];
        long bitPos = 0;
        var d = rom.Data;
        for (int k = 0; k < count; k++)
        {
            int v = 0;
            for (int i = 0; i < 9; i++, bitPos++)
            {
                int at = src + (int)(bitPos >> 3);
                int bit = at < d.Length ? (d[at] >> (7 - (int)(bitPos & 7))) & 1 : 0;
                v = (v << 1) | bit;
            }
            result[k] = v;
        }
        return result;
    }

    public uint[] BgColours(MapInfo info)
    {
        var colours = new uint[256];
        for (int i = 0; i < 256; i++) colours[i] = SnesPalette.ToArgb(rom.Word(info.Palette + 2 * i));
        return colours;
    }

    public sealed class Rendered
    {
        public required PixelBuffer Image { get; init; }
        public int X0 { get; init; }
        public int Y0 { get; init; }
        public int X1 { get; init; }
        public int Y1 { get; init; }
    }

    public Rendered Render(MapInfo info, bool full)
    {
        var vram = BuildVram(info);
        var mts = Metatiles(info.Tileset);
        var amap = AreaMap(info.Area);
        var colours = BgColours(info);
        int aw = cfg.AreaWidth, ah = cfg.AreaHeight;

        int x0 = 0, y0 = 0, x1 = aw - 1, y1 = ah - 1;
        if (!full)
        {
            int minX = int.MaxValue, maxX = -1, minY = int.MaxValue, maxY = -1;
            for (int i = 0; i < amap.Length; i++)
            {
                if (amap[i] == 0) continue;
                int x = i % aw, y = i / aw;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
            if (maxX >= 0) { x0 = minX; x1 = maxX; y0 = minY; y1 = maxY; }
        }

        var tiles = new Dictionary<int, byte[,]>();
        byte[,] Tile(int n)
        {
            if (!tiles.TryGetValue(n, out var t)) tiles[n] = t = TileDecoder.Planar(vram, n * 32, 4);
            return t;
        }

        var img = new PixelBuffer((x1 - x0 + 1) * 16, (y1 - y0 + 1) * 16, colours[0]);
        var pals = Enumerable.Range(0, 8).Select(p => SnesPalette.Sub(colours, p, 4)).ToArray();
        for (int my = y0; my <= y1; my++)
        {
            for (int mx = x0; mx <= x1; mx++)
            {
                var m = mts[amap[my * aw + mx]];
                int px = (mx - x0) * 16, py = (my - y0) * 16;
                for (int q = 0; q < 4; q++)
                {
                    int w = m[q];
                    img.DrawIndexed(Tile(w & 0x3FF), px + (q & 1) * 8, py + (q >> 1) * 8, pals[(w >> 10) & 7],
                        (w & 0x4000) != 0, (w & 0x8000) != 0, transparent0: true);
                }
            }
        }
        return new Rendered { Image = img, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 };
    }

    /// <summary>The 1024 BG tiles of the map's VRAM, each in the first palette a metatile uses it with.</summary>
    public PixelBuffer RenderVramTiles(MapInfo info, int columns = 32)
    {
        var vram = BuildVram(info);
        var colours = BgColours(info);
        var palOf = new Dictionary<int, int>();
        foreach (var m in Metatiles(info.Tileset))
            foreach (var w in m)
                palOf.TryAdd(w & 0x3FF, (w >> 10) & 7);
        int rows = (1024 + columns - 1) / columns;
        var img = new PixelBuffer(columns * 8, rows * 8, PixelBuffer.Argb(32, 32, 32));
        for (int n = 0; n < 1024; n++)
        {
            int p = palOf.TryGetValue(n, out int pp) ? pp : 0;
            img.DrawIndexed(TileDecoder.Planar(vram, n * 32, 4), (n % columns) * 8, (n / columns) * 8, SnesPalette.Sub(colours, p, 4));
        }
        return img;
    }

    public PixelBuffer RenderMetatiles(MapInfo info, int columns = 16)
    {
        var vram = BuildVram(info);
        var colours = BgColours(info);
        var mts = Metatiles(info.Tileset);
        var pals = Enumerable.Range(0, 8).Select(p => SnesPalette.Sub(colours, p, 4)).ToArray();
        int rows = (mts.Length + columns - 1) / columns;
        var img = new PixelBuffer(columns * 17, rows * 17, PixelBuffer.Argb(32, 32, 32));
        for (int i = 0; i < mts.Length; i++)
        {
            int px = (i % columns) * 17, py = (i / columns) * 17;
            img.FillRect(px, py, 16, 16, colours[0]);
            for (int q = 0; q < 4; q++)
            {
                int w = mts[i][q];
                img.DrawIndexed(TileDecoder.Planar(vram, (w & 0x3FF) * 32, 4), px + (q & 1) * 8, py + (q >> 1) * 8,
                    pals[(w >> 10) & 7], (w & 0x4000) != 0, (w & 0x8000) != 0, transparent0: true);
            }
        }
        return img;
    }
}
