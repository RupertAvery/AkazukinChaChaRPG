using AkazukinChaChaExplorer.Core;

namespace AkazukinChaChaExplorer.Graphics;

/// <summary>The original 16x14 dialogue font in the ROM (README 4).</summary>
public sealed class JapaneseFont
{
    private readonly RomImage rom;
    private readonly JapaneseFontConfig cfg;
    private readonly Dictionary<int, byte[,]> cache = new();

    public JapaneseFont(RomImage rom, JapaneseFontConfig cfg)
    {
        this.rom = rom;
        this.cfg = cfg;
    }

    public const int Width = 16;
    public const int Height = 14;

    /// <summary>Glyph number for a character code with the current font set offset.</summary>
    public int GlyphFor(int code, int setOffset)
    {
        if (code >= 0x100) return cfg.KanjiBase + (code - cfg.KanjiFirstCode);
        return code + setOffset;
    }

    public byte[,] Glyph(int index)
    {
        if (!cache.TryGetValue(index, out var g))
        {
            g = index >= 0 && index < cfg.GlyphCount
                ? TileDecoder.Font16x14(rom.Data, cfg.Offset + index * 28)
                : new byte[14, 16];
            cache[index] = g;
        }
        return g;
    }

    public int BoldOffset => cfg.BoldOffset;
    public int LazyOffset => cfg.LazyOffset;
}

/// <summary>The translation's 8x14 font, loaded from its .BIN file and read the way the
/// patched game reads it (glyph g = 14 bytes at g * 14).</summary>
public sealed class EnglishFont
{
    private readonly byte[] data;
    private readonly EnglishFontConfig cfg;
    private readonly HashSet<int> half;
    private readonly Dictionary<char, int> glyphs = new();
    private readonly Dictionary<string, int> tagGlyphs;
    private readonly Dictionary<int, byte[,]> cache = new();

    public bool VariableWidth { get; }
    public string SourcePath { get; }

    public EnglishFont(string path, EnglishFontConfig cfg, bool variableWidth)
    {
        data = File.ReadAllBytes(path);
        SourcePath = path;
        this.cfg = cfg;
        VariableWidth = variableWidth;
        half = cfg.HalfWidthGlyphs.ToHashSet();
        foreach (var run in cfg.Glyphs)
            for (int i = 0; i < run.Chars.Length; i++)
                glyphs.TryAdd(run.Chars[i], run.First + i);
        tagGlyphs = cfg.TagGlyphs.ToDictionary(kv => kv.Key.ToUpperInvariant(), kv => kv.Value);
    }

    public int Height => cfg.GlyphHeight;
    public int BoldOffset => cfg.BoldOffset;
    public int SmallOffset => cfg.SmallOffset;

    public bool TryGlyph(char c, out int glyph) => glyphs.TryGetValue(c, out glyph);
    public bool TryTagGlyph(string tag, out int glyph) => tagGlyphs.TryGetValue(tag, out glyph);

    /// <summary>Width in pixels of a base glyph (0-127) in this font.</summary>
    public int WidthOf(int glyph)
        => VariableWidth && half.Contains(glyph & 0x7F) ? cfg.HalfWidth : cfg.FullWidth;

    /// <summary>A glyph of 14 zero bytes would be solid ink: it is the files' zero padding, i.e. a glyph
    /// the font doesn't have (FONT8X14.BIN has no bold or small set).</summary>
    public bool Has(int index)
    {
        int at = index * cfg.GlyphHeight;
        if (at < 0 || at + cfg.GlyphHeight > data.Length) return false;
        for (int i = 0; i < cfg.GlyphHeight; i++) if (data[at + i] != 0) return true;
        return false;
    }

    /// <summary>The glyph to draw; a missing bold/small glyph falls back to the normal set.</summary>
    public byte[,] Glyph(int index)
    {
        if (!cache.TryGetValue(index, out var g))
        {
            if (Has(index)) g = TileDecoder.Font8x14(data, index * cfg.GlyphHeight);
            else if (index >= 0x80 && Has(index & 0x7F)) g = TileDecoder.Font8x14(data, (index & 0x7F) * cfg.GlyphHeight);
            else g = new byte[cfg.GlyphHeight, 8];
            cache[index] = g;
        }
        return g;
    }
}
