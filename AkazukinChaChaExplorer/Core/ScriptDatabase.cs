using System.Text;

namespace AkazukinChaChaExplorer.Core;

/// <summary>A pointer to text outside the script blocks (found by search, or split in code).</summary>
public sealed class TextPointer
{
    public int Location { get; init; }
    public int Target { get; init; }
    public string Type { get; init; } = "";
    public bool Uncertain { get; init; }
    /// <summary>For pointers built from two operands: where the bank byte is.</summary>
    public int? BankLocation { get; init; }
    public string? Note { get; init; }
}

/// <summary>A JUMP / CHOICE / TEST FLAG argument that names a label: From is the string holding the tag.</summary>
public sealed record ScriptReference(ScriptString From, Token Token, int Target, string TargetLabel, string TagText);

public sealed class ScriptBlock
{
    public required BlockConfig Config { get; init; }
    public required List<ScriptString> Strings { get; init; }
    public string Name => Config.Name;
}

/// <summary>The decoded script: blocks, strings, labels and the pointers into them
/// (port of tools/extract_script.py).</summary>
public sealed class ScriptDatabase
{
    public List<ScriptBlock> Blocks { get; } = new();
    public Dictionary<int, List<int>> Refs { get; private set; } = new();
    public HashSet<int> EntryPoints { get; } = new();
    public List<TextPointer> Pointers { get; } = new();
    public List<string> Warnings { get; } = new();
    public Dictionary<string, ScriptString> ByLabel { get; } = new();
    /// <summary>Every label (string starts and inner labels) and the string holding it.</summary>
    public Dictionary<string, (ScriptString Owner, int Offset)> Labels { get; } = new();

    /// <summary>Label target (file offset) -> the tags in the script that point at it.</summary>
    private readonly Dictionary<int, List<ScriptReference>> incoming = new();

    private readonly RomImage rom;
    private readonly ScriptConfig cfg;
    private readonly Dictionary<int, string> speakerTags;

    public ScriptDatabase(RomImage rom, ScriptConfig cfg, CharTable table)
    {
        this.rom = rom;
        this.cfg = cfg;
        speakerTags = cfg.Speakers.ToDictionary(s => s.Id, s => s.Tag);

        var dec = new ScriptDecoder(rom, table, cfg);
        foreach (var b in cfg.Blocks)
            Blocks.Add(new ScriptBlock { Config = b, Strings = dec.DecodeBlock(b) });

        var all = Blocks.SelectMany(b => b.Strings).ToList();
        var starts = all.Select(s => s.Offset).ToHashSet();
        var tokenOffsets = all.SelectMany(s => s.Tokens).Select(t => t.Offset).ToHashSet();
        var jumpTargets = all.SelectMany(s => s.Tokens).SelectMany(t => t.Targets).ToHashSet();
        foreach (var t in jumpTargets.Where(t => !tokenOffsets.Contains(t)).OrderBy(t => t))
        {
            if (rom[t] == 0xFF && rom[t + 1] == 0x00) continue;   // empty string outside the blocks
            dec.Warnings.Add($"jump target ${t:X6} is not on a token boundary");
        }

        // Event scripts can start a dialogue right after a [PAUSE]: these become labels only when a pointer
        // to them is found (as do the extraEntryPoints below).  (Text after a [CHOICEn] is its own string: CHOICEn is a terminator in the config.)
        var afterPause = new HashSet<int>();
        foreach (var s in all)
            for (int i = 0; i < s.Tokens.Count - 1; i++)
                if (s.Tokens[i].IsControl(0x09)) afterPause.Add(s.Tokens[i + 1].Offset);

        // Other places checked by hand where an event or record starts the text part-way through a string.
        foreach (var e in cfg.ExtraEntryPoints)
        {
            if (tokenOffsets.Contains(e.Offset)) afterPause.Add(e.Offset);
            else dec.Warnings.Add($"extra entry point ${e.Offset:X6} is not on a token boundary");
        }

        var targets = new HashSet<int>(starts);
        targets.UnionWith(jumpTargets);
        targets.UnionWith(afterPause);
        Refs = FindPointers(targets, cfg.PointerSearchStart, cfg.PointerSearchEnd,
                            cfg.IgnorePointers.Select(i => i.Location).ToHashSet());

        EntryPoints.UnionWith(jumpTargets);
        foreach (var o in afterPause)
            if (Refs.TryGetValue(o, out var l) && l.Count > 0) EntryPoints.Add(o);

        foreach (var s in all) Describe(s);
        foreach (var s in all)
            foreach (var r in OutgoingRefs(s))
            {
                if (!incoming.TryGetValue(r.Target, out var list)) incoming[r.Target] = list = new();
                list.Add(r);
            }

        // External pointers (the ones an inserter must rewrite besides the text itself).
        foreach (var (target, locs) in Refs)
            foreach (var loc in locs)
                Pointers.Add(new TextPointer { Location = loc, Target = target, Type = Classify(loc),
                    Uncertain = loc < 0x10000 && !cfg.PointerTables.Any(t => t.Contains(loc)) });   // bank $C0 match outside the known tables
        foreach (var sp in cfg.SplitPointers)
        {
            int target = RomImage.ToFile(rom.Word(sp.Low) | (rom[sp.Bank] << 16));
            Pointers.Add(new TextPointer { Location = sp.Low, Target = target, Type = "code_split", BankLocation = sp.Bank, Note = sp.Note });
        }
        Pointers.Sort((a, b) => a.Location.CompareTo(b.Location));
        Warnings.AddRange(dec.Warnings.Distinct());
    }

    /// <summary>The labels this string's tags point at, in order.</summary>
    public List<ScriptReference> OutgoingRefs(ScriptString s)
    {
        var list = new List<ScriptReference>();
        foreach (var tok in s.Tokens)
            foreach (var t in tok.Targets)
                list.Add(new ScriptReference(s, tok, t, LabelName(t), FormatToken(tok)));
        return list;
    }

    /// <summary>The tags elsewhere in the script that point at this string's start or one of its inner labels.</summary>
    public List<ScriptReference> IncomingRefs(ScriptString s)
    {
        var list = new List<ScriptReference>();
        if (incoming.TryGetValue(s.Offset, out var a)) list.AddRange(a);
        foreach (var (off, _) in s.InnerLabels)
            if (incoming.TryGetValue(off, out var b)) list.AddRange(b);
        return list;
    }

    /// <summary>The string holding a file offset, if the offset is inside a script block.</summary>
    public ScriptString? StringAt(int offset)
    {
        foreach (var b in Blocks)
        {
            if (!b.Config.Contains(offset)) continue;
            foreach (var s in b.Strings)
                if (offset >= s.Offset && offset < s.End) return s;
        }
        return null;
    }

    /// <summary>Resolves what the user typed in Go To: "@C62099", "C62099", "$C62099" (CPU) or "062099" / "0x62099" (file offset).
    /// Returns the string and the offset to show, preferring an exact label, else the string containing the address.</summary>
    public (ScriptString String, int Offset)? Resolve(string text)
    {
        var t = text.Trim().TrimStart('@', '$', '[').TrimEnd(']');
        if (t.StartsWith("LABEL ", StringComparison.OrdinalIgnoreCase)) t = t[6..].Trim().TrimStart('@', '$');
        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) t = t[2..];
        if (!int.TryParse(t, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int v))
            return null;
        int offset = v >= 0x400000 ? RomImage.ToFile(v) : v;
        if (Labels.TryGetValue(LabelName(offset), out var exact)) return (exact.Owner, exact.Offset);
        var s = StringAt(offset);
        return s != null ? (s, offset) : null;
    }

    public bool InScript(int offset) => cfg.Blocks.Any(b => b.Contains(offset));

    /// <summary>"@C62099" inside the script blocks (a label), "$C3E25E" outside (fixed address).</summary>
    public string LabelName(int offset) => (InScript(offset) ? "@" : "$") + Hex.X6(rom.ToCpu(offset));

    private void Describe(ScriptString s)
    {
        s.Label = LabelName(s.Offset);
        s.Refs = Refs.TryGetValue(s.Offset, out var r) ? r : new List<int>();
        ByLabel[s.Label] = s;
        Labels[s.Label] = (s, s.Offset);

        var dump = new StringBuilder();
        var tmpl = new StringBuilder();
        foreach (var tok in s.Tokens)
        {
            if (tok.Offset != s.Offset && EntryPoints.Contains(tok.Offset))
            {
                var name = LabelName(tok.Offset);
                s.InnerLabels.Add((tok.Offset, name));
                Labels[name] = (s, tok.Offset);
                var lr = Refs.TryGetValue(tok.Offset, out var l2) && l2.Count > 0 ? " refs: " + FormatRefs(l2) : "";
                dump.Append($"\n[LABEL {name}{lr}]\n");
                tmpl.Append($"\n[LABEL {name}]\n");
            }
            var f = FormatToken(tok);
            dump.Append(f);
            tmpl.Append(f);
            if (tok.Kind == TokenKind.Control && (tok.Code == 0x01 || tok.Code == 0x09))
            {
                dump.Append('\n');
                tmpl.Append('\n');
            }
        }
        s.DumpText = Tidy(dump.ToString());
        s.TemplateText = Tidy(tmpl.ToString());
        s.FlatText = s.DumpText.Replace("\n", "");
    }

    private static string Tidy(string text)
    {
        while (text.Contains("\n\n")) text = text.Replace("\n\n", "\n");
        return text.Trim('\n');
    }

    public static string FormatRefs(IEnumerable<int> ptrs)
        => string.Join(" ", ptrs.Select(p => Hex.X6(p) + (p < 0x10000 ? "?" : "")));

    public string FormatToken(Token tok)
    {
        if (tok.Kind == TokenKind.Text) return tok.Text;
        if (tok.Kind == TokenKind.Raw) return tok.Code > 0xFF ? $"[{tok.Code:X4}]" : $"[{tok.Code:X2}]";

        var tag = tok.Tag;
        if (tok.ArgKind == "speak")
        {
            int sid = tok.Args[0];
            return speakerTags.TryGetValue(sid, out var st) ? $"[{st}]" : $"[{tag} {sid:X4}]";
        }
        if (tok.ArgKind == "word")
        {
            int v = tok.Args[0];
            return v <= 0xFF ? $"[{tag} {v:X2}]" : $"[{tag} {v:X4}]";
        }
        if (tok.ArgKind == "flag") return $"[{tag} &H{tok.Args[0]:X},{tok.Args[1]}]";
        if (tok.ArgKind == "flagp") return $"[{tag} &H{tok.Args[0]:X},{tok.Args[1]} {LabelName(tok.Targets[0])}]";
        if (tok.Targets.Length > 0) return $"[{tag} " + string.Join(" ", tok.Targets.Select(LabelName)) + "]";
        if (tok.Args.Length > 0) return $"[{tag} " + string.Join(" ", tok.Args.Select(a => a.ToString("X2"))) + "]";
        return $"[{tag}]";
    }

    /// <summary>Raw byte search for 24-bit pointers to the targets, leaving out the locations in `ignore`.</summary>
    private Dictionary<int, List<int>> FindPointers(HashSet<int> targets, int lo, int hi, HashSet<int> ignore)
    {
        var want = new Dictionary<int, int>();
        foreach (var t in targets) want[rom.ToCpu(t)] = t;
        var found = targets.ToDictionary(t => t, _ => new List<int>());
        var d = rom.Data;
        for (int i = lo; i < hi - 2 && i + 2 < d.Length; i++)
        {
            int v = d[i] | (d[i + 1] << 8) | (d[i + 2] << 16);
            if (want.TryGetValue(v, out int t) && !ignore.Contains(i)) found[t].Add(i);
        }
        return found.Where(kv => kv.Value.Count > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    /// <summary>Guess what kind of data a pointer sits in (README 7).</summary>
    private string Classify(int loc)
    {
        var table = cfg.PointerTables.FirstOrDefault(t => t.Type != null && t.Contains(loc) && (loc - t.Start) % t.EntrySize == 0);
        if (table != null) return table.Type!;
        int prev = loc >= 2 ? rom[loc - 2] | (rom[loc - 1] << 8) : -1;
        int bank = loc >> 16;
        if (bank == 0x00) return "code_c0?";
        if (bank == 0x01) return "c1_table";
        if (prev == 0x0006) return "event_0006";
        if (bank == 0x02 && loc >= 4 && (rom[loc - 4] | (rom[loc - 3] << 8)) == 0x0007 && rom[loc - 1] == 0x00) return "event_0007";
        if (bank == 0x03 && (prev == 0x0000 || prev == 0x0002 || prev == 0x0004)) return "c3_record";
        return "other?";
    }
}
