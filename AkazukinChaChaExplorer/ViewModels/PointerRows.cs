using System.Text;
using System.Text.RegularExpressions;
using AkazukinChaChaExplorer.Core;

namespace AkazukinChaChaExplorer.ViewModels;

/// <summary>One pointer on a pointer page: where it is, where it goes, and the text there.</summary>
public sealed class PointerRow
{
    public required string Name { get; init; }
    public required int Location { get; init; }
    public string LocationText => "$" + Hex.X6(Location);
    public string CpuText => "$" + Hex.X2((Location >> 16) + 0xC0) + ":" + Hex.X4(Location & 0xFFFF);
    public required int Target { get; init; }
    public string TargetLabel { get; init; } = "";
    /// <summary>String start, inside @X, empty string, or outside the script.</summary>
    public string Kind { get; init; } = "";
    public string Type { get; init; } = "";
    public string Context { get; init; } = "";
    public string Original { get; init; } = "";
    public string Translation { get; init; } = "";
    public string Note { get; init; } = "";
    public ScriptString? GoString { get; init; }
    public int GoOffset { get; init; }
    public bool IsLink => GoString != null;
}

public static class PointerRows
{
    private static readonly Regex Tags = new(@"\[[^\]]*\]", RegexOptions.Compiled);

    /// <summary>The entries of a configured table, read from the ROM.</summary>
    public static List<PointerRow> ForTable(AppState st, PointerTableConfig t)
    {
        var rom = st.Rom!;
        var types = st.Script!.Pointers.GroupBy(p => p.Location).ToDictionary(g => g.Key, g => g.First());
        var rows = new List<PointerRow>();
        for (int i = 0; i < t.Count; i++)
        {
            int loc = t.Start + i * t.EntrySize;
            int target = RomImage.ToFile(rom[loc] | (rom[loc + 1] << 8) | (rom[loc + 2] << 16));
            rows.Add(Make(st, t.EntryName.Replace("{n}", (i + 1).ToString()), loc, target,
                types.TryGetValue(loc, out var p) ? p.Type : "", p?.Note ?? ""));
        }
        return rows;
    }

    /// <summary>Every found pointer of one type.</summary>
    public static List<PointerRow> ForType(AppState st, string type)
    {
        var tables = st.Config.Script.PointerTables;
        return st.Script!.Pointers.Where(p => p.Type == type).Select(p =>
        {
            var table = tables.FirstOrDefault(t => t.Contains(p.Location));
            var name = table != null
                ? table.Name + ", " + table.EntryName.Replace("{n}", ((p.Location - table.Start) / table.EntrySize + 1).ToString())
                : p.Uncertain ? "unchecked (may be accidental)" : "";
            return Make(st, name, p.Location, p.Target, p.Type, p.Note ?? "");
        }).ToList();
    }

    /// <summary>The pointers from outside the script that reach a string (its start or an inner label).</summary>
    public static List<TextPointer> Into(ScriptDatabase db, ScriptString s)
    {
        var offsets = new HashSet<int> { s.Offset };
        foreach (var (o, _) in s.InnerLabels) offsets.Add(o);
        return db.Pointers.Where(p => offsets.Contains(p.Target)).ToList();
    }

    private static PointerRow Make(AppState st, string name, int loc, int target, string type, string note)
    {
        var db = st.Script!;
        var rom = st.Rom!;
        string kind, label = db.LabelName(target);
        ScriptString? go = null;
        string original = "", translation = "";
        if (db.ByLabel.TryGetValue(label, out var s))
        {
            kind = "string start";
            go = s;
        }
        else if (db.Labels.TryGetValue(label, out var inner))
        {
            kind = "inside " + inner.Owner.Label;
            go = inner.Owner;
        }
        else if (db.StringAt(target) is { } owner)
        {
            kind = "inside " + owner.Label + " (no label)";
            go = owner;
        }
        else kind = target + 1 < rom.Data.Length && rom[target] == 0xFF && rom[target + 1] == 0x00 ? "empty string" : "outside the script";

        if (go != null)
        {
            original = Snippet(TextFrom(go.DumpText, go.Offset == target ? null : label));
            translation = Snippet(TextFrom(st.Translation.GetText(go.Label), go.Offset == target ? null : label));
        }
        return new PointerRow
        {
            Name = name, Location = loc, Target = target, TargetLabel = label, Kind = kind, Type = type,
            Context = ContextBytes(rom, loc), Original = original, Translation = translation, Note = note,
            GoString = go, GoOffset = go == null ? 0 : (db.Labels.TryGetValue(label, out var l) ? l.Offset : go.Offset),
        };
    }

    /// <summary>The text from a [LABEL] on, or all of it.</summary>
    private static string TextFrom(string text, string? label)
    {
        if (label == null || text.Length == 0) return text;
        int at = text.IndexOf("[LABEL " + label, StringComparison.Ordinal);
        if (at < 0) return text;
        int close = text.IndexOf(']', at);
        return close >= 0 ? text[(close + 1)..] : text;
    }

    private static string Snippet(string text)
    {
        var t = Tags.Replace(text.Replace("\n", " "), " ");
        t = Regex.Replace(t, @"\s+", " ").Trim();
        return t.Length > 60 ? t[..60] + "…" : t;
    }

    /// <summary>The 4 bytes before the pointer and the pointer itself: "04 00 [2C 1C C6]".</summary>
    private static string ContextBytes(RomImage rom, int loc)
    {
        var sb = new StringBuilder();
        for (int i = Math.Max(0, loc - 4); i < loc; i++) sb.Append(Hex.X2(rom[i])).Append(' ');
        sb.Append('[').Append(Hex.X2(rom[loc])).Append(' ').Append(Hex.X2(rom[loc + 1])).Append(' ').Append(Hex.X2(rom[loc + 2])).Append(']');
        return sb.ToString();
    }
}
