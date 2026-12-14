namespace AkazukinChaChaExplorer.Core;

/// <summary>A translated string encoded for the patched game, with its label definitions and
/// the 3-byte pointers still to fill in once every string has an address.</summary>
public sealed class EncodedString
{
    public List<byte> Bytes { get; } = new();
    public List<(string Label, int At)> Definitions { get; } = new();
    public List<(int At, string Target)> Fixups { get; } = new();
    public List<string> Errors { get; } = new();
    public int Length => Bytes.Count;
}

/// <summary>Encodes translation text with the translated ("hacked") encoding (README 5.3):
/// control codes without the FF prefix, $31-$3A dictionary, glyphs from $80.</summary>
public sealed class HackedEncoder
{
    private readonly Dictionary<string, ControlCodeConfig> byTag;
    private readonly Dictionary<string, int> speakers;
    private readonly Dictionary<char, int> glyphBytes = new();
    private readonly Dictionary<string, int> tagGlyphBytes = new();
    private readonly Dictionary<string, string> aliases;
    private readonly List<DictionaryEntryConfig> dictionary;
    private readonly int cpuBase;

    public HackedEncoder(ExplorerConfig cfg)
    {
        byTag = cfg.Script.ControlCodes.GroupBy(c => c.Tag.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());
        speakers = cfg.Script.Speakers.ToDictionary(s => s.Tag.ToUpperInvariant(), s => s.Id);
        var f = cfg.EnglishFont;
        foreach (var run in f.Glyphs)
            for (int i = 0; i < run.Chars.Length; i++)
                glyphBytes.TryAdd(run.Chars[i], f.GlyphByteBase + run.First + i);
        foreach (var (tag, g) in f.TagGlyphs) tagGlyphBytes[tag.ToUpperInvariant()] = f.GlyphByteBase + g;
        aliases = f.Aliases;
        dictionary = f.Dictionary.Where(d => d.Text.Length > 0 && d.Tag == null).OrderByDescending(d => d.Text.Length).ToList();
        TabCode = f.Dictionary.FirstOrDefault(d => string.Equals(d.Tag, "TAB", StringComparison.OrdinalIgnoreCase))?.Code;
        cpuBase = cfg.Rom.CpuBase;
    }

    public int? TabCode { get; }

    public EncodedString Encode(string text, bool useDictionary)
    {
        var e = new EncodedString();
        foreach (var item in TagParser.Parse(text))
        {
            if (item is TextItem t) EncodeText(e, t.Text, useDictionary);
            else if (item is TagItem tag) EncodeTag(e, tag, useDictionary);
        }
        return e;
    }

    public string ApplyAliases(string s)
    {
        foreach (var (from, to) in aliases) s = s.Replace(from, to);
        return s;
    }

    private void EncodeText(EncodedString e, string text, bool useDictionary)
    {
        text = ApplyAliases(text);
        int i = 0;
        while (i < text.Length)
        {
            if (useDictionary)
            {
                var d = dictionary.FirstOrDefault(d => string.CompareOrdinal(text, i, d.Text, 0, d.Text.Length) == 0);
                if (d != null) { e.Bytes.Add((byte)d.Code); i += d.Text.Length; continue; }
            }
            char c = text[i];
            if (glyphBytes.TryGetValue(c, out int b)) e.Bytes.Add((byte)b);
            else e.Errors.Add($"Character '{c}' (U+{(int)c:X4}) is not in the English font.");
            i++;
        }
    }

    private void EncodeTag(EncodedString e, TagItem tag, bool useDictionary)
    {
        if (tag.RawBytes != null)
        {
            e.Bytes.AddRange(tag.RawBytes);
            return;
        }
        string name = tag.Name;
        switch (name)
        {
            case "LABEL":
                if (tag.Args.Length > 0) e.Definitions.Add((tag.Args[0], e.Bytes.Count));
                else e.Errors.Add("[LABEL] without a name.");
                return;
            case "SMALL":
            case "ITALIC":
                name = "LAZY"; break;
            case "PAWS":
                name = "PAW"; break;
            case "TAB":
                if (useDictionary && TabCode.HasValue) e.Bytes.Add((byte)TabCode.Value);
                else EncodeText(e, "    ", false);
                return;
        }

        if (tagGlyphBytes.TryGetValue(name, out int gb)) { e.Bytes.Add((byte)gb); return; }
        if (speakers.TryGetValue(name, out int sid) && byTag.TryGetValue("SPEAKER", out var sp))
        {
            e.Bytes.Add((byte)sp.Code);
            AddWord(e, sid);
            return;
        }
        if (!byTag.TryGetValue(name, out var def))
        {
            e.Errors.Add($"Unknown tag {tag.Source}.");
            return;
        }

        e.Bytes.Add((byte)def.Code);
        try
        {
            switch (def.Args)
            {
                case "none": break;
                case "word":
                case "speak":
                    AddWord(e, Hex.Parse(Arg(tag, 0), bareIsHex: true));
                    break;
                case "flag":
                    AddWord(e, ParseFlag(Arg(tag, 0)));
                    break;
                case "flagp":
                    AddWord(e, ParseFlag(Arg(tag, 0)));
                    AddPointer(e, Arg(tag, 1));
                    break;
                case "ptr":
                    AddPointer(e, Arg(tag, 0));
                    break;
                case "choice":
                {
                    int cnt = def.Count > 0 ? def.Count : def.Code - 0x16;
                    if (tag.Args.Length != cnt) e.Errors.Add($"{tag.Source} needs {cnt} labels.");
                    for (int i = 0; i < cnt; i++) AddPointer(e, Arg(tag, i));
                    break;
                }
                case "raw2":
                case "raw4":
                {
                    int n = def.Args == "raw2" ? 2 : 4;
                    for (int i = 0; i < n; i++) e.Bytes.Add((byte)Hex.Parse(Arg(tag, i), bareIsHex: true));
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException)
        {
            e.Errors.Add($"Bad arguments in {tag.Source}: {ex.Message}");
        }
    }

    private static string Arg(TagItem tag, int i)
        => i < tag.Args.Length ? tag.Args[i] : throw new ArgumentException($"missing argument {i + 1}");

    /// <summary>"$20,4" = flag byte $20, bit 4 = word $104.</summary>
    private static int ParseFlag(string s)
    {
        if (s.Equals("FLAG", StringComparison.OrdinalIgnoreCase) || s.StartsWith("&H", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("this is the old form: write [SET $20,4], [CLEAR $20,4], [TEST $20,4 @label] or [TEST B $20,4 @label]");
        var parts = s.Split(',');
        if (parts.Length != 2 || !parts[0].StartsWith('$') || parts[0].Length < 2
            || !int.TryParse(parts[0][1..], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int b)
            || !int.TryParse(parts[1], out int bit) || bit is < 0 or > 7 || b > 0x1FFF)
            throw new FormatException($"flag '{s}' should be $byte,bit, such as $20,4");
        return b * 8 + bit;
    }

    private void AddPointer(EncodedString e, string target)
    {
        if (target.StartsWith('$'))
        {
            int cpu = Hex.Parse(target);
            e.Bytes.Add((byte)cpu); e.Bytes.Add((byte)(cpu >> 8)); e.Bytes.Add((byte)(cpu >> 16));
            return;
        }
        e.Fixups.Add((e.Bytes.Count, target));
        e.Bytes.Add(0); e.Bytes.Add(0); e.Bytes.Add(0);
    }

    private static void AddWord(EncodedString e, int w)
    {
        e.Bytes.Add((byte)w);
        e.Bytes.Add((byte)(w >> 8));
    }

    public int CpuBase => cpuBase;
}
