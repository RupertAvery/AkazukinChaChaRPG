using System.Text;

namespace AkazukinChaChaExplorer.Core;

public enum SearchField { Label = 0, Original = 1, Translation = 2 }

/// <summary>One match.  Start and Length index the text as shown in the page's boxes
/// (the original's DumpText, the translation as typed).</summary>
public sealed record SearchHit(int Block, int Index, SearchField Field, int Start, int Length, ScriptString String)
    : IComparable<SearchHit>
{
    public int CompareTo(SearchHit? o)
    {
        if (o == null) return 1;
        int c = Block.CompareTo(o.Block);
        if (c == 0) c = Index.CompareTo(o.Index);
        if (c == 0) c = Field.CompareTo(o.Field);
        if (c == 0) c = Start.CompareTo(o.Start);
        return c;
    }
}

public sealed class SearchOptions
{
    public string Query { get; set; } = "";
    public bool MatchCase { get; set; }
    /// <summary>Read the query as romaji and search the original for its kana, matching hiragana and katakana alike.</summary>
    public bool Romaji { get; set; }
    /// <summary>Ignore line breaks and [tags] inside the text, so "ありません" matches "あり[BREAK]\nません".</summary>
    public bool IgnoreTags { get; set; } = true;
    public bool InLabels { get; set; } = true;
    public bool InOriginal { get; set; } = true;
    public bool InTranslation { get; set; } = true;
    /// <summary>Only this block, or every block when null.</summary>
    public int? Block { get; set; }
}

public static class TextSearch
{
    /// <summary>What the original is searched for: the kana spelling of a romaji query, else the query.</summary>
    public static string OriginalNeedle(SearchOptions o, out bool converted)
    {
        converted = false;
        var q = o.Query;
        if (o.Romaji)
        {
            if (Romaji.LooksLikeRomaji(q) && Romaji.ToHiragana(q) is { } kana)
            {
                converted = true;
                return Romaji.FoldForSearch(kana);
            }
            return Romaji.FoldForSearch(q);
        }
        return q;
    }

    public static List<SearchHit> FindAll(ScriptDatabase db, TranslationProject tp, SearchOptions o)
    {
        var hits = new List<SearchHit>();
        if (string.IsNullOrEmpty(o.Query)) return hits;
        var cmp = o.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        // A query with brackets is looking for tags, so tags must stay in the text.
        bool skipTags = o.IgnoreTags && o.Query.IndexOfAny(new[] { '[', ']' }) < 0;
        var plain = Strip(o.Query, false, out _).Text;
        var kana = Strip(OriginalNeedle(o, out _), false, out _).Text;

        for (int b = 0; b < db.Blocks.Count; b++)
        {
            if (o.Block is { } only && only != b) continue;
            var strings = db.Blocks[b].Strings;
            for (int i = 0; i < strings.Count; i++)
            {
                var s = strings[i];
                if (o.InLabels && s.Label.Contains(o.Query.Trim(), StringComparison.OrdinalIgnoreCase))
                    hits.Add(new SearchHit(b, i, SearchField.Label, 0, 0, s));
                if (o.InOriginal)
                    Scan(s.DumpText, kana, skipTags, o.Romaji, cmp, (st, len) => hits.Add(new SearchHit(b, i, SearchField.Original, st, len, s)));
                if (o.InTranslation && tp.GetText(s.Label) is { Length: > 0 } tr)
                    Scan(tr, plain, skipTags, false, cmp, (st, len) => hits.Add(new SearchHit(b, i, SearchField.Translation, st, len, s)));
            }
        }
        return hits;
    }

    private static void Scan(string text, string needle, bool skipTags, bool foldKana, StringComparison cmp, Action<int, int> add)
    {
        if (needle.Length == 0) return;
        var (hay, map) = Strip(text, skipTags, out _);
        if (foldKana) hay = Romaji.FoldForSearch(hay);
        int from = 0;
        while (from <= hay.Length - needle.Length)
        {
            int at = hay.IndexOf(needle, from, cmp);
            if (at < 0) break;
            int start = map[at];
            int end = map[at + needle.Length - 1] + 1;
            add(start, end - start);
            from = at + Math.Max(1, needle.Length);
        }
    }

    /// <summary>The text without line breaks (and [tags] when asked), with each kept character's index in the input.</summary>
    private static (string Text, int[] Map) Strip(string text, bool skipTags, out int removed)
    {
        var sb = new StringBuilder(text.Length);
        var map = new List<int>(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '\r' or '\n') continue;
            if (skipTags && c == '[')
            {
                int close = text.IndexOf(']', i + 1);
                if (close > i) { i = close; continue; }
            }
            sb.Append(c);
            map.Add(i);
        }
        removed = text.Length - sb.Length;
        return (sb.ToString(), map.ToArray());
    }
}
