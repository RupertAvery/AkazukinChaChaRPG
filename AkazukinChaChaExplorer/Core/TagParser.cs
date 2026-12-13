using System.Text;
using System.Text.RegularExpressions;

namespace AkazukinChaChaExplorer.Core;

public abstract record ScriptItem;
public sealed record TextItem(string Text) : ScriptItem;
/// <summary>A [TAG args] item.  Name is upper case; Args are the remaining words.</summary>
public sealed record TagItem(string Name, string[] Args, string Source) : ScriptItem
{
    /// <summary>Raw hex form such as [0F 04 00 14 00] or [FF0B]: the bytes to write.</summary>
    public byte[]? RawBytes { get; init; }
}

/// <summary>Splits dump/translation text into text runs and [tags].  Newlines are cosmetic.</summary>
public static class TagParser
{
    private static readonly string[] MultiWord =
    {
        "TEST FLAG A", "TEST FLAG B", "SET FLAG A", "CLEAR FLAG A", "GIVE ITEM",
    };

    public static List<ScriptItem> Parse(string text)
    {
        var items = new List<ScriptItem>();
        var sb = new StringBuilder();
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c == '[')
            {
                int close = text.IndexOf(']', i + 1);
                if (close > i)
                {
                    if (sb.Length > 0) { items.Add(new TextItem(sb.ToString())); sb.Clear(); }
                    items.Add(ParseTag(text.Substring(i + 1, close - i - 1)));
                    i = close + 1;
                    continue;
                }
            }
            if (c != '\r' && c != '\n') sb.Append(c);
            i++;
        }
        if (sb.Length > 0) items.Add(new TextItem(sb.ToString()));
        return items;
    }

    public static TagItem ParseTag(string content)
    {
        var src = "[" + content + "]";
        var words = content.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return new TagItem("", Array.Empty<string>(), src);

        var upper = content.Trim().ToUpperInvariant();
        foreach (var m in MultiWord)
        {
            if (upper == m || upper.StartsWith(m + " "))
            {
                var rest = content.Trim()[m.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return new TagItem(m, rest, src);
            }
        }

        // Raw hex: [0F 04 00 14 00], [FF0B], [FD80], [0B]
        if (words.All(w => Regex.IsMatch(w, "^[0-9A-Fa-f]{2}([0-9A-Fa-f]{2})?$")))
        {
            var bytes = new List<byte>();
            var first = words[0];
            if (first.Length == 4 && first.StartsWith("FF", StringComparison.OrdinalIgnoreCase))
                bytes.Add(Convert.ToByte(first[2..], 16));            // FFxx control code: hacked encoding drops FF
            else if (first.Length == 4)
            {
                bytes.Add(Convert.ToByte(first[..2], 16));
                bytes.Add(Convert.ToByte(first[2..], 16));
            }
            else bytes.Add(Convert.ToByte(first, 16));
            foreach (var w in words.Skip(1))
            {
                if (w.Length == 4) { bytes.Add(Convert.ToByte(w[..2], 16)); bytes.Add(Convert.ToByte(w[2..], 16)); }
                else bytes.Add(Convert.ToByte(w, 16));
            }
            return new TagItem(first.ToUpperInvariant(), words.Skip(1).ToArray(), src) { RawBytes = bytes.ToArray() };
        }

        return new TagItem(words[0].ToUpperInvariant(), words.Skip(1).ToArray(), src);
    }
}

/// <summary>Compares the logic tags of a translation with its original (port of check_translation.py).</summary>
public static class LogicCheck
{
    private static readonly Regex TagRx = new(@"\[([^\]]*)\]", RegexOptions.Compiled);

    public static List<string> LogicTags(string text, ISet<string> formatting)
    {
        var list = new List<string>();
        foreach (Match m in TagRx.Matches(text))
        {
            var t = TagParser.ParseTag(m.Groups[1].Value);
            if (formatting.Contains(t.Name)) continue;
            if (t.Name == "LABEL")
            {
                list.Add("[LABEL " + (t.Args.Length > 0 ? t.Args[0] : "") + "]");
                continue;
            }
            list.Add(Normalize(m.Value));
        }
        return list;
    }

    private static string Normalize(string tag) => Regex.Replace(tag.ToUpperInvariant(), @"\s+", " ");

    public static List<string> Compare(string original, string translation, ISet<string> formatting)
    {
        var msgs = new List<string>();
        var a = LogicTags(original, formatting);
        var b = LogicTags(translation, formatting);
        int n = Math.Min(a.Count, b.Count);
        for (int i = 0; i < n; i++)
        {
            if (a[i] != b[i])
            {
                msgs.Add($"Logic tag {i + 1} should be {a[i]}, found {b[i]}.");
                return msgs;
            }
        }
        if (a.Count > b.Count) msgs.Add($"Missing logic tag {n + 1}: {a[n]}" + (a.Count - n > 1 ? $" (and {a.Count - n - 1} more)" : "") + ".");
        else if (b.Count > a.Count) msgs.Add($"Extra logic tag {n + 1}: {b[n]}.");
        return msgs;
    }
}
