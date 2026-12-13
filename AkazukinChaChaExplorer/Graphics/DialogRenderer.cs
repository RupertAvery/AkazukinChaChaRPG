using AkazukinChaChaExplorer.Core;

namespace AkazukinChaChaExplorer.Graphics;

public sealed class DialogGlyph
{
    public required byte[,] Bitmap { get; init; }
    public int Width { get; init; }
    public bool IsSpace { get; init; }
}

/// <summary>One balloon of text: everything between two [PAUSE]s.</summary>
public sealed class DialogPage
{
    public required BlurbConfig Blurb { get; set; }
    public string? Speaker { get; set; }
    public List<List<DialogGlyph>> Lines { get; } = new() { new List<DialogGlyph>() };
    public bool HasGlyphs => Lines.Any(l => l.Count > 0);
    public int LineWidth(int i) => Lines[i].Sum(g => g.Width);
    public int MaxLineWidth => Lines.Count == 0 ? 0 : Enumerable.Range(0, Lines.Count).Max(LineWidth);

    public void TrimTrailingEmptyLines()
    {
        while (Lines.Count > 1 && Lines[^1].Count == 0) Lines.RemoveAt(Lines.Count - 1);
    }
}

public sealed class BalloonTemplate
{
    public string[,] Cells { get; }
    public int Palette { get; }
    private readonly List<int> stretchCols, stretchRows;

    public BalloonTemplate(BalloonTemplateConfig cfg)
    {
        var rows = cfg.Rows.Select(r => r.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
        int w = rows.Count == 0 ? 0 : rows.Max(r => r.Length);
        Cells = new string[rows.Count, w];
        for (int y = 0; y < rows.Count; y++)
            for (int x = 0; x < w; x++)
                Cells[y, x] = x < rows[y].Length ? rows[y][x] : "100";
        Palette = cfg.Palette;
        stretchCols = cfg.StretchColumns;
        stretchRows = cfg.StretchRows;
    }

    public int TextColumns
    {
        get
        {
            for (int y = 0; y < Cells.GetLength(0); y++)
            {
                int n = 0;
                for (int x = 0; x < Cells.GetLength(1); x++) if (Cells[y, x] == "T") n++;
                if (n > 0) return n;
            }
            return 0;
        }
    }

    public int TextRows
    {
        get
        {
            int n = 0;
            for (int y = 0; y < Cells.GetLength(0); y++)
                for (int x = 0; x < Cells.GetLength(1); x++)
                    if (Cells[y, x] == "T") { n++; break; }
            return n;
        }
    }

    /// <summary>The template with its text area resized to cols x rows tiles.</summary>
    public string[,] Resize(int cols, int rows)
    {
        var colOrder = Axis(Cells.GetLength(1), cols - TextColumns, stretchCols);
        var rowOrder = Axis(Cells.GetLength(0), rows - TextRows, stretchRows);
        var result = new string[rowOrder.Count, colOrder.Count];
        for (int y = 0; y < rowOrder.Count; y++)
            for (int x = 0; x < colOrder.Count; x++)
                result[y, x] = Cells[rowOrder[y], colOrder[x]];
        return result;
    }

    private static List<int> Axis(int count, int delta, List<int> stretch)
    {
        var order = Enumerable.Range(0, count).ToList();
        if (delta == 0 || stretch.Count == 0) return order;
        if (delta < 0)
        {
            foreach (var i in stretch.Take(-delta)) order.Remove(i);
            return order;
        }
        var dup = new Dictionary<int, int>();
        for (int k = 0; k < delta; k++)
        {
            int idx = stretch[k % stretch.Count];
            dup[idx] = dup.GetValueOrDefault(idx) + 1;
        }
        var result = new List<int>();
        foreach (var i in order)
        {
            result.Add(i);
            for (int k = 0; k < dup.GetValueOrDefault(i); k++) result.Add(i);
        }
        return result;
    }

    public static (int Tile, bool H, bool V) ParseCell(string cell)
    {
        int i = 0;
        while (i < cell.Length && Uri.IsHexDigit(cell[i]) && !(cell[i] is 'h' or 'v')) i++;
        int tile = i > 0 ? Convert.ToInt32(cell[..i], 16) : 0;
        var flags = cell[i..];
        return (tile, flags.Contains('h'), flags.Contains('v'));
    }
}

/// <summary>Lays out dialogue into balloons and draws them like BG3 does (README 5.4).</summary>
public sealed class DialogRenderer
{
    private readonly ExplorerConfig cfg;
    private readonly RomImage rom;
    private readonly JapaneseFont jp;
    private readonly CharTable table;
    private readonly Dictionary<int, BlurbConfig> blurbs;
    private readonly Dictionary<string, BalloonTemplate> templates;
    private readonly Dictionary<int, string> speakerNames;
    private readonly Dictionary<string, string> speakerByTag;
    private readonly uint[] paletteSet;

    public EnglishFont? English { get; set; }

    public DialogRenderer(ExplorerConfig cfg, RomImage rom, JapaneseFont jp, CharTable table)
    {
        this.cfg = cfg;
        this.rom = rom;
        this.jp = jp;
        this.table = table;
        blurbs = cfg.Dialog.Blurbs.ToDictionary(b => b.Code);
        templates = cfg.Dialog.Templates.ToDictionary(kv => kv.Key, kv => new BalloonTemplate(kv.Value));
        speakerNames = cfg.Script.Speakers.ToDictionary(s => s.Id, s => s.Name);
        speakerByTag = cfg.Script.Speakers.ToDictionary(s => s.Tag.ToUpperInvariant(), s => s.Name);
        paletteSet = SnesPalette.PaletteSet(rom, cfg.Rom, cfg.Dialog.PaletteSet);
    }

    public IReadOnlyCollection<BlurbConfig> Blurbs => blurbs.Values;

    private BlurbConfig Blurb(int code) => blurbs.TryGetValue(code, out var b) ? b
        : blurbs.TryGetValue(cfg.Dialog.DefaultBlurb, out var d) ? d
        : new BlurbConfig { Code = code, Name = $"BLURB {code:X2}" };

    private DialogPage NewPage(DialogPage? previous) => new()
    {
        Blurb = previous?.Blurb ?? Blurb(cfg.Dialog.DefaultBlurb),
        Speaker = previous?.Speaker,
    };

    private static List<DialogPage> Finish(List<DialogPage> pages)
    {
        foreach (var p in pages) p.TrimTrailingEmptyLines();
        return pages.Where(p => p.HasGlyphs).ToList();
    }

    // ---------------------------------------------------------------- Japanese

    public List<DialogPage> LayoutJapanese(ScriptString s)
    {
        var pages = new List<DialogPage>();
        var page = NewPage(null);
        pages.Add(page);
        int set = 0;
        foreach (var tok in s.Tokens)
        {
            if (tok.Kind == TokenKind.Text)
            {
                var g = jp.Glyph(jp.GlyphFor(tok.Code, set));
                page.Lines[^1].Add(new DialogGlyph { Bitmap = g, Width = JapaneseFont.Width, IsSpace = tok.Code == 0xC0 });
                continue;
            }
            if (tok.Kind != TokenKind.Control) continue;
            switch (tok.Code)
            {
                case 0x01: page.Lines.Add(new List<DialogGlyph>()); break;
                case 0x09: page = NewPage(page); pages.Add(page); set = 0; break;
                case 0x13: set = 0; break;
                case 0x14: set = jp.BoldOffset; break;
                case 0x15: set = jp.LazyOffset; break;
                case >= 0x20 and <= 0x27: page.Blurb = Blurb(tok.Code); break;
                case 0x28:
                    page.Speaker = speakerNames.TryGetValue(tok.Args[0], out var n) ? n : $"character {tok.Args[0]:X2}";
                    break;
                case 0x00: case 0x03: case >= 0x18 and <= 0x1B:
                    return Finish(pages);
            }
        }
        return Finish(pages);
    }

    // ---------------------------------------------------------------- English

    private abstract record Atom;
    private sealed record GlyphAtom(DialogGlyph Glyph) : Atom;
    private sealed record BreakAtom : Atom;
    private sealed record PauseAtom : Atom;
    private sealed record BlurbAtom(int Code) : Atom;
    private sealed record SpeakerAtom(string Name) : Atom;
    private sealed record StopAtom : Atom;

    public List<DialogPage> LayoutEnglish(string text, bool autoWrap)
    {
        var f = English;
        var pages = new List<DialogPage>();
        if (f == null) return pages;
        var atoms = new List<Atom>();
        int set = 0;
        void AddGlyph(int g, bool space = false)
            => atoms.Add(new GlyphAtom(new DialogGlyph { Bitmap = f.Glyph(g + set), Width = f.WidthOf(g), IsSpace = space }));

        foreach (var item in TagParser.Parse(text))
        {
            if (item is TextItem t)
            {
                var s = t.Text;
                foreach (var (from, to) in cfg.EnglishFont.Aliases) s = s.Replace(from, to);
                for (int i = 0; i < s.Length;)
                {
                    if (f.TryGlyph(s[i], out int g)) { AddGlyph(g, s[i] == ' '); i++; continue; }
                    int len = table.MatchAt(s, i, out int code);     // Japanese left in the text
                    if (len > 0)
                    {
                        atoms.Add(new GlyphAtom(new DialogGlyph { Bitmap = jp.Glyph(jp.GlyphFor(code, 0)), Width = JapaneseFont.Width }));
                        i += len;
                        continue;
                    }
                    i++;
                }
                continue;
            }
            var tag = (TagItem)item;
            var name = tag.Name;
            if (f.TryTagGlyph(name, out int tg)) { AddGlyph(tg); continue; }
            if (speakerByTag.TryGetValue(name, out var spk)) { atoms.Add(new SpeakerAtom(spk)); continue; }
            switch (name)
            {
                case "BREAK": atoms.Add(new BreakAtom()); break;
                case "PAUSE": atoms.Add(new PauseAtom()); set = 0; break;
                case "NORMAL": set = 0; break;
                case "BOLD": set = f.BoldOffset; break;
                case "LAZY": case "SMALL": case "ITALIC": set = f.SmallOffset; break;
                case "TAB": for (int k = 0; k < 4; k++) if (f.TryGlyph(' ', out int sp)) AddGlyph(sp, true); break;
                case "SPEAKER":
                    atoms.Add(new SpeakerAtom(tag.Args.Length > 0 && Hex.TryParse(tag.Args[0], out int id, true) && speakerNames.TryGetValue(id, out var sn)
                        ? sn : "character " + (tag.Args.Length > 0 ? tag.Args[0] : "?")));
                    break;
                case "END": case "JUMP": case "CHOICE2": case "CHOICE3": case "CHOICE4": case "CHOICE5":
                    atoms.Add(new StopAtom()); break;
                default:
                    if (name.StartsWith("BLURB") && int.TryParse(name[5..], out int bn) && bn is >= 1 and <= 8)
                        atoms.Add(new BlurbAtom(0x1F + bn));
                    break;
            }
            if (atoms.Count > 0 && atoms[^1] is StopAtom) break;
        }

        var page = NewPage(null);
        pages.Add(page);
        int x = 0;
        for (int i = 0; i < atoms.Count; i++)
        {
            switch (atoms[i])
            {
                case GlyphAtom ga:
                {
                    int areaW = page.Blurb.Columns * 8;
                    if (ga.Glyph.IsSpace && autoWrap && x > 0)
                    {
                        int word = 0;
                        for (int j = i + 1; j < atoms.Count; j++)
                        {
                            if (atoms[j] is GlyphAtom g2) { if (g2.Glyph.IsSpace) break; word += g2.Glyph.Width; }
                            else if (atoms[j] is BreakAtom or PauseAtom or StopAtom) break;
                        }
                        if (word > 0 && x + ga.Glyph.Width + word > areaW)
                        {
                            page.Lines.Add(new List<DialogGlyph>());
                            x = 0;
                            break;
                        }
                    }
                    page.Lines[^1].Add(ga.Glyph);
                    x += ga.Glyph.Width;
                    break;
                }
                case BreakAtom:
                    page.Lines.Add(new List<DialogGlyph>());
                    x = 0;
                    break;
                case PauseAtom:
                    page = NewPage(page);
                    pages.Add(page);
                    x = 0;
                    break;
                case BlurbAtom b:
                    page.Blurb = Blurb(b.Code);
                    break;
                case SpeakerAtom s:
                    page.Speaker = s.Name;
                    break;
                case StopAtom:
                    return Finish(pages);
            }
        }
        return Finish(pages);
    }

    // ---------------------------------------------------------------- Drawing

    public sealed class RenderedPage
    {
        public required PixelBuffer Image { get; init; }
        public required DialogPage Page { get; init; }
        public List<string> Problems { get; } = new();
    }

    public RenderedPage Render(DialogPage page)
    {
        var d = cfg.Dialog;
        var blurb = page.Blurb;
        int areaW = blurb.Columns * 8;
        int lines = page.Lines.Count;
        int maxW = page.MaxLineWidth;
        int textCols = Math.Max(blurb.Columns, (maxW + 7) / 8);
        int textRows = Math.Max(blurb.Lines, lines) * (d.LineHeight / 8);

        var tmplName = templates.ContainsKey(blurb.Template) ? blurb.Template : templates.Keys.FirstOrDefault();
        string[,] grid;
        int palette = 0;
        if (tmplName != null)
        {
            var tmpl = templates[tmplName];
            grid = tmpl.Resize(textCols, textRows);
            palette = tmpl.Palette;
        }
        else
        {
            grid = new string[textRows, textCols];
            for (int y = 0; y < textRows; y++) for (int x = 0; x < textCols; x++) grid[y, x] = "T";
        }

        int rows = grid.GetLength(0), cols = grid.GetLength(1);
        var img = new PixelBuffer(cols * 8, rows * 8);
        var frame = SnesPalette.Sub(paletteSet, palette, 2);
        var text = SnesPalette.Sub(paletteSet, d.TextPalette, 2);
        uint ink = text[d.InkColor & 3], paper = text[d.PaperColor & 3];

        int tx = -1, ty = -1;
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                var cell = grid[y, x];
                if (cell == "T")
                {
                    if (tx < 0) { tx = x * 8; ty = y * 8; }
                    img.FillRect(x * 8, y * 8, 8, 8, paper);
                    continue;
                }
                var (tile, h, v) = BalloonTemplate.ParseCell(cell);
                int idx = tile - d.TileBase;
                if (idx < 0) continue;
                var t = TileDecoder.Planar(rom.Data, d.UiTiles + idx * 16, 2);
                img.DrawIndexed(t, x * 8, y * 8, frame, h, v, transparent0: true);
            }
        }
        if (tx < 0) { tx = 0; ty = 0; }

        for (int li = 0; li < lines; li++)
        {
            int gx = tx;
            int gy = ty + li * d.LineHeight;
            foreach (var g in page.Lines[li])
            {
                var bm = g.Bitmap;
                int gh = bm.GetLength(0), gw = bm.GetLength(1);
                for (int yy = 0; yy < gh; yy++)
                    for (int xx = 0; xx < Math.Min(gw, Math.Max(g.Width, gw)); xx++)
                        if (bm[yy, xx] != 0) img.Set(gx + xx, gy + yy, ink);
                gx += g.Width;
            }
        }

        var r = new RenderedPage { Image = img, Page = page };
        if (lines > blurb.Lines) r.Problems.Add($"{lines} lines; {blurb.Name} holds {blurb.Lines}.");
        if (maxW > areaW) r.Problems.Add($"A line is {maxW} px wide; {blurb.Name} holds {areaW} px ({blurb.Columns} columns).");
        return r;
    }
}
