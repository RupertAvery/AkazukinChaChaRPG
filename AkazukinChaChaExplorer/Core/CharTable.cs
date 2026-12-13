using System.Text;

namespace AkazukinChaChaExplorer.Core;

/// <summary>Japanese character table: code (1 byte, or FDxx/FExx) to text.</summary>
public sealed class CharTable
{
    private readonly Dictionary<int, string> map = new();
    private readonly Dictionary<string, int> reverse = new();
    private int longestValue = 1;

    public static CharTable Load(string path, IReadOnlyDictionary<string, string> fixes)
    {
        var raw = File.ReadAllBytes(path);
        string text;
        if ((raw.Length >= 2 && ((raw[0] == 0xFF && raw[1] == 0xFE) || (raw[0] == 0xFE && raw[1] == 0xFF)))
            || (raw.Length >= 2 && raw[1] == 0))
            text = DecodeUtf16(raw);
        else
            text = new UTF8Encoding(false).GetString(raw).TrimStart('﻿');

        var table = new CharTable();
        foreach (var line0 in text.Replace("\0", "").Split('\n'))
        {
            var line = line0.Trim('\r', '\n', '﻿');
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            if (!Hex.TryParse(line[..eq].Trim(), out int code, bareIsHex: true)) continue;
            table.map[code] = line[(eq + 1)..];
        }
        foreach (var (k, v) in fixes)
            if (Hex.TryParse(k, out int code, bareIsHex: true))
                table.map[code] = v;
        table.BuildReverse();
        return table;
    }

    private static string DecodeUtf16(byte[] raw)
    {
        if (raw[0] == 0xFE && raw[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(raw, 2, raw.Length - 2);
        int skip = raw[0] == 0xFF && raw[1] == 0xFE ? 2 : 0;
        return Encoding.Unicode.GetString(raw, skip, raw.Length - skip);
    }

    private void BuildReverse()
    {
        // Prefer the lowest code for duplicates (normal font before bold/lazy copies).
        foreach (var (code, value) in map.OrderBy(kv => kv.Key))
        {
            if (value.Length == 0 || value.StartsWith('^')) continue;
            reverse.TryAdd(value, code);
            longestValue = Math.Max(longestValue, value.Length);
        }
    }

    public bool TryGet(int code, out string text) => map.TryGetValue(code, out text!);

    /// <summary>Longest table entry that starts at <paramref name="index"/>; returns its length or 0.</summary>
    public int MatchAt(string s, int index, out int code)
    {
        for (int len = Math.Min(longestValue, s.Length - index); len >= 1; len--)
        {
            if (reverse.TryGetValue(s.Substring(index, len), out code)) return len;
        }
        code = 0;
        return 0;
    }
}
