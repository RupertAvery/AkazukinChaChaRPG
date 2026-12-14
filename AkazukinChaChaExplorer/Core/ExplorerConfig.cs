using System.Text.Json;

namespace AkazukinChaChaExplorer.Core;

/// <summary>Everything the explorer knows about the game, loaded from Config/*.json.</summary>
public sealed class ExplorerConfig
{
    public RomConfig Rom { get; set; } = new();
    public string GraphicsFile { get; set; } = "graphics.json";
    public string MapsFile { get; set; } = "maps.json";
    public TableConfig Table { get; set; } = new();
    public ScriptConfig Script { get; set; } = new();
    public JapaneseFontConfig JapaneseFont { get; set; } = new();
    public EnglishFontConfig EnglishFont { get; set; } = new();
    public DialogConfig Dialog { get; set; } = new();
    public LayoutConfig Layout { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore] public GraphicsConfig Graphics { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public MapsConfig Maps { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public string BaseDirectory { get; set; } = "";

    public static ExplorerConfig Load(string path)
    {
        var cfg = Read<ExplorerConfig>(path);
        cfg.BaseDirectory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var g = cfg.ResolvePath(cfg.GraphicsFile);
        if (g != null) cfg.Graphics = Read<GraphicsConfig>(g);
        var m = cfg.ResolvePath(cfg.MapsFile);
        if (m != null) cfg.Maps = Read<MapsConfig>(m);
        return cfg;
    }

    private static T Read<T>(string path) where T : new()
    {
        var text = File.ReadAllText(path);
        return JsonSerializer.Deserialize<T>(text, Json.ConfigOptions) ?? new T();
    }

    /// <summary>Finds a file named in the config: absolute, next to the config, next to the exe,
    /// or in any parent folder of those (so repository paths work from bin/).</summary>
    public string? ResolvePath(string? relative)
    {
        if (string.IsNullOrWhiteSpace(relative)) return null;
        if (Path.IsPathRooted(relative)) return File.Exists(relative) ? relative : null;
        foreach (var start in new[] { BaseDirectory, AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, relative);
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
        }
        return null;
    }
}

public sealed class RomConfig
{
    public int Size { get; set; } = 0x180000;
    public int CpuBase { get; set; } = 0xC00000;
    public int TitleOffset { get; set; } = 0xFFC0;
    public string Title { get; set; } = "SFC CHA CHA";
    public int PaletteBase { get; set; } = 0x150000;
    public int PaletteSetCount { get; set; } = 64;
    public List<string> DefaultFiles { get; set; } = new();
}

public sealed class TableConfig
{
    public string File { get; set; } = "";
    public Dictionary<string, string> Fixes { get; set; } = new();
}

public sealed class ScriptConfig
{
    public List<BlockConfig> Blocks { get; set; } = new();
    public int PointerSearchStart { get; set; }
    public int PointerSearchEnd { get; set; } = 0x03E27A;
    public List<SplitPointerConfig> SplitPointers { get; set; } = new();
    public List<ControlCodeConfig> ControlCodes { get; set; } = new();
    public List<SpeakerConfig> Speakers { get; set; } = new();
    public List<string> FormattingTags { get; set; } = new();
    /// <summary>Known tables of text pointers, shown under Scripts > Pointer tables.</summary>
    public List<PointerTableConfig> PointerTables { get; set; } = new();
    /// <summary>What each pointer type (TextPointer.Type) is, shown under Scripts > Pointers by type.</summary>
    public List<PointerTypeConfig> PointerTypes { get; set; } = new();
    /// <summary>Byte-search matches that are not pointers (checked by hand): never listed or rewritten.</summary>
    public List<IgnoredPointerConfig> IgnorePointers { get; set; } = new();
    /// <summary>Offsets inside strings where something outside the script starts the text, though they
    /// follow no [PAUSE]: searched for pointers and made labels like the after-[PAUSE] ones.</summary>
    public List<EntryPointConfig> ExtraEntryPoints { get; set; } = new();
}

public sealed class IgnoredPointerConfig
{
    /// <summary>File offset of the 3 bytes that look like a pointer.</summary>
    public int Location { get; set; }
    public string Note { get; set; } = "";
}

public sealed class EntryPointConfig
{
    /// <summary>File offset of the token where the text starts.</summary>
    public int Offset { get; set; }
    public string Note { get; set; } = "";
}

public sealed class PointerTableConfig
{
    public string Name { get; set; } = "";
    /// <summary>Pointer type given to the table's pointers, if set (otherwise the usual guess).</summary>
    public string? Type { get; set; }
    /// <summary>File offset of the first entry's pointer (entries are EntrySize bytes apart).</summary>
    public int Start { get; set; }
    public int Count { get; set; }
    /// <summary>Bytes per entry: the 3-byte pointer comes first.</summary>
    public int EntrySize { get; set; } = 3;
    /// <summary>Name of each entry; {n} is its number from 1.</summary>
    public string EntryName { get; set; } = "Entry {n}";
    public string Description { get; set; } = "";
    /// <summary>The code that reads the table, and how.</summary>
    public string ReadBy { get; set; } = "";
    public int End => Start + Count * EntrySize - 1;
    public bool Contains(int offset) => offset >= Start && offset <= End;
}

public sealed class PointerTypeConfig
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class BlockConfig
{
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public int Start { get; set; }
    public int End { get; set; }
    public int? InsertStart { get; set; }
    public int? InsertEnd { get; set; }
    public bool Contains(int offset) => offset >= Start && offset <= End;
}

/// <summary>How translated text is placed in the ROM.</summary>
public sealed class LayoutConfig
{
    public string Default { get; set; } = "inPlace";
    public List<LayoutStrategyConfig> Strategies { get; set; } = new();

    public LayoutStrategyConfig Get(string? id) =>
        Strategies.FirstOrDefault(s => s.Id == id)
        ?? Strategies.FirstOrDefault(s => s.Id == Default)
        ?? Strategies.FirstOrDefault()
        ?? new LayoutStrategyConfig { Id = "inPlace", Title = "In place" };
}

public sealed class LayoutStrategyConfig
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Size of the patched ROM.</summary>
    public int RomSize { get; set; } = 0x180000;
    /// <summary>Where strings are placed, in order.  Empty: every block is packed into its own range.</summary>
    public List<RegionConfig> Regions { get; set; } = new();
    public bool Relocates => Regions.Count > 0;
}

public sealed class RegionConfig
{
    public string Name { get; set; } = "";
    public int Start { get; set; }
    /// <summary>Last usable byte (inclusive).</summary>
    public int End { get; set; }
}

public sealed class SplitPointerConfig
{
    public int Low { get; set; }
    public int Bank { get; set; }
    public string Note { get; set; } = "";
}

public sealed class ControlCodeConfig
{
    public int Code { get; set; }
    public string Tag { get; set; } = "";
    public string Args { get; set; } = "none";
    public int Count { get; set; }
    public bool Terminator { get; set; }
    public string? Note { get; set; }
}

public sealed class SpeakerConfig
{
    public int Id { get; set; }
    public string Tag { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class JapaneseFontConfig
{
    public int Offset { get; set; } = 0x158000;
    public int GlyphCount { get; set; } = 1024;
    public int KanjiBase { get; set; } = 0x280;
    public int KanjiFirstCode { get; set; } = 0xFD80;
    public int BoldOffset { get; set; } = 0x100;
    public int LazyOffset { get; set; } = 0x200;
}

public sealed class EnglishFontConfig
{
    public string VariableWidthFile { get; set; } = "";
    public string FixedWidthFile { get; set; } = "";
    public int GlyphHeight { get; set; } = 14;
    public int FullWidth { get; set; } = 8;
    public int HalfWidth { get; set; } = 4;
    public List<int> HalfWidthGlyphs { get; set; } = new();
    public int BoldOffset { get; set; } = 0x80;
    public int SmallOffset { get; set; } = 0x100;
    public int GlyphByteBase { get; set; } = 0x80;
    public List<GlyphRunConfig> Glyphs { get; set; } = new();
    public Dictionary<string, int> TagGlyphs { get; set; } = new();
    public Dictionary<string, string> Aliases { get; set; } = new();
    public List<DictionaryEntryConfig> Dictionary { get; set; } = new();
}

public sealed class GlyphRunConfig
{
    public int First { get; set; }
    public string Chars { get; set; } = "";
}

public sealed class DictionaryEntryConfig
{
    public int Code { get; set; }
    public string Text { get; set; } = "";
    public string? Tag { get; set; }
}

public sealed class DialogConfig
{
    public int UiTiles { get; set; } = 0x0E0000;
    public int TileBase { get; set; } = 0x100;
    public int PaletteSet { get; set; } = 4;
    public int TextPalette { get; set; } = 2;
    public int InkColor { get; set; } = 1;
    public int PaperColor { get; set; } = 3;
    public int LineHeight { get; set; } = 16;
    public int DefaultBlurb { get; set; } = 0x20;
    public List<BlurbConfig> Blurbs { get; set; } = new();
    public Dictionary<string, BalloonTemplateConfig> Templates { get; set; } = new();
}

public sealed class BlurbConfig
{
    public int Code { get; set; }
    public string Name { get; set; } = "";
    public int Columns { get; set; } = 16;
    public int Lines { get; set; } = 3;
    public string Template { get; set; } = "round";
    public string? Note { get; set; }
}

public sealed class BalloonTemplateConfig
{
    public string? Source { get; set; }
    public int Palette { get; set; }
    public List<int> StretchColumns { get; set; } = new();
    public List<int> StretchRows { get; set; } = new();
    public List<string> Rows { get; set; } = new();
}

public sealed class GraphicsConfig
{
    public List<SheetGroupConfig> Groups { get; set; } = new();
}

public sealed class SheetGroupConfig
{
    public string Name { get; set; } = "";
    public List<SheetConfig> Sheets { get; set; } = new();
    public List<SheetGroupConfig> Groups { get; set; } = new();
}

public sealed class SheetConfig
{
    public string Name { get; set; } = "";
    public string? File { get; set; }
    public int Offset { get; set; }
    public int Length { get; set; }
    public string Format { get; set; } = "4bpp";
    public int Columns { get; set; } = 16;
    public int PaletteSet { get; set; } = 4;
    public int Palette { get; set; }
    public string? Notes { get; set; }
    public List<PaletteRangeConfig> PaletteRanges { get; set; } = new();
}

public sealed class PaletteRangeConfig
{
    public int Offset { get; set; }
    public int Length { get; set; }
    public int PaletteSet { get; set; } = 4;
    public int Palette { get; set; }
}

public sealed class MapsConfig
{
    public int MapTable { get; set; } = 0x070000;
    public int MapCount { get; set; } = 60;
    public int TilesetTable { get; set; } = 0x004D11;
    public int AreaTable { get; set; } = 0x004CF1;
    public int LoadRecords { get; set; } = 18;
    public int AreaWidth { get; set; } = 256;
    public int AreaHeight { get; set; } = 128;
    public List<NamedConfig> Areas { get; set; } = new();
    public List<NamedConfig> Maps { get; set; } = new();
}

public sealed class NamedConfig
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Notes { get; set; }
}
