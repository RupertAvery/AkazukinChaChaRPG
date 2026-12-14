using System.Text;

namespace AkazukinChaChaExplorer.Core;

/// <summary>Converts romaji ("arimasen", "shi", "kyou", "kitte", "kan'i", "ra-men") to hiragana or katakana.
/// Accepts Hepburn and Kunrei spellings (shi/si, chi/ti, tsu/tu, fu/hu, ji/zi), "nn" or "n'" for ん,
/// doubled consonants for っ ("nn" before a vowel is ん + n: "onna" = おんな), "-" for ー, and x/l prefixes for small kana (xa = ぁ, ltsu = っ).</summary>
public static class Romaji
{
    private static readonly Dictionary<string, string> Table = Build();
    private const string Vowels = "aiueo";

    private static Dictionary<string, string> Build()
    {
        var t = new Dictionary<string, string>();
        void Row(string consonant, string kana)
        {
            for (int i = 0; i < 5 && i < kana.Length; i++)
                if (kana[i] != ' ') t[consonant + Vowels[i]] = kana[i].ToString();
        }
        Row("", "あいうえお");
        Row("k", "かきくけこ"); Row("g", "がぎぐげご");
        Row("s", "さしすせそ"); Row("z", "ざじずぜぞ");
        Row("t", "たちつてと"); Row("d", "だぢづでど");
        Row("n", "なにぬねの"); Row("h", "はひふへほ");
        Row("b", "ばびぶべぼ"); Row("p", "ぱぴぷぺぽ");
        Row("m", "まみむめも"); Row("y", "や ゆ よ");
        Row("r", "らりるれろ"); Row("l", "らりるれろ");
        Row("w", "わ  を"); Row("x", "ぁぃぅぇぉ");
        t["wo"] = "を"; t["wi"] = "うぃ"; t["we"] = "うぇ";
        t["shi"] = "し"; t["chi"] = "ち"; t["tsu"] = "つ"; t["fu"] = "ふ"; t["ji"] = "じ";
        t["xya"] = "ゃ"; t["xyu"] = "ゅ"; t["xyo"] = "ょ"; t["xtsu"] = "っ"; t["xtu"] = "っ"; t["xwa"] = "ゎ";
        t["lya"] = "ゃ"; t["lyu"] = "ゅ"; t["lyo"] = "ょ"; t["ltsu"] = "っ"; t["ltu"] = "っ"; t["lwa"] = "ゎ";
        t["la"] = "ぁ"; t["li"] = "ぃ"; t["lu"] = "ぅ"; t["le"] = "ぇ"; t["lo"] = "ぉ";
        t["dzu"] = "づ"; t["dji"] = "ぢ";

        // Contracted sounds: kya kyu kyo ...
        foreach (var (c, i) in new[] { ("k", "き"), ("g", "ぎ"), ("n", "に"), ("h", "ひ"), ("b", "び"), ("p", "ぴ"),
                                        ("m", "み"), ("r", "り"), ("s", "し"), ("z", "じ"), ("t", "ち"), ("d", "ぢ"), ("j", "じ") })
        {
            t[c + "ya"] = i + "ゃ"; t[c + "yu"] = i + "ゅ"; t[c + "yo"] = i + "ょ"; t[c + "ye"] = i + "ぇ";
        }
        foreach (var (c, i) in new[] { ("sh", "し"), ("ch", "ち"), ("j", "じ") })
        {
            t[c + "a"] = i + "ゃ"; t[c + "u"] = i + "ゅ"; t[c + "o"] = i + "ょ"; t[c + "e"] = i + "ぇ";
        }
        t["cha"] = "ちゃ"; t["chu"] = "ちゅ"; t["cho"] = "ちょ"; t["che"] = "ちぇ";
        t["fa"] = "ふぁ"; t["fi"] = "ふぃ"; t["fe"] = "ふぇ"; t["fo"] = "ふぉ";
        t["va"] = "ゔぁ"; t["vi"] = "ゔぃ"; t["vu"] = "ゔ"; t["ve"] = "ゔぇ"; t["vo"] = "ゔぉ";
        t["ti"] = "ち"; t["tu"] = "つ"; t["hu"] = "ふ"; t["si"] = "し"; t["zi"] = "じ"; t["di"] = "ぢ"; t["du"] = "づ";
        t["thi"] = "てぃ"; t["dhi"] = "でぃ"; t["tsa"] = "つぁ";
        t["-"] = "ー"; t["~"] = "～"; t["."] = "。"; t["?"] = "？"; t["!"] = "！"; t[" "] = "　";
        return t;
    }

    /// <summary>True when the text looks like romaji: only ASCII letters, apostrophes, hyphens, spaces and punctuation.</summary>
    public static bool LooksLikeRomaji(string text)
        => text.Length > 0 && text.Any(char.IsAsciiLetter) && text.All(c => c < 0x80);

    /// <summary>Hiragana for the romaji, or null when part of it does not spell kana.</summary>
    public static string? ToHiragana(string romaji)
    {
        var s = romaji.ToLowerInvariant();
        var sb = new StringBuilder();
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '\'') { i++; continue; }

            // ん: "nn", "n'", or n not followed by a vowel or y.
            if (c == 'n')
            {
                char next = i + 1 < s.Length ? s[i + 1] : '\0';
                if (next == 'n')
                {
                    // "onna", "konnichiha": the second n starts the next syllable; "kanna" / "nn" at the end: both make ん.
                    char after = i + 2 < s.Length ? s[i + 2] : '\0';
                    sb.Append('ん');
                    i += Vowels.IndexOf(after) >= 0 || after == 'y' ? 1 : 2;
                    continue;
                }
                if (next == '\'') { sb.Append('ん'); i += 2; continue; }
                if (Vowels.IndexOf(next) < 0 && next != 'y') { sb.Append('ん'); i++; continue; }
            }
            // っ: doubled consonant (kk, ss, tt, pp; "tch" as in "matcha").
            if (i + 1 < s.Length && char.IsAsciiLetter(c) && Vowels.IndexOf(c) < 0 && c != 'n' && c != 'm'
                && (s[i + 1] == c || (c == 't' && s[i + 1] == 'c')))
            {
                sb.Append('っ');
                i++;
                continue;
            }
            // m before b/p/m is ん in Hepburn ("shimbun", "ammari").
            if (c == 'm' && i + 1 < s.Length && "bpm".IndexOf(s[i + 1]) >= 0)
            {
                sb.Append('ん');
                i++;
                continue;
            }

            bool matched = false;
            for (int len = Math.Min(4, s.Length - i); len >= 1; len--)
            {
                if (Table.TryGetValue(s.Substring(i, len), out var kana))
                {
                    sb.Append(kana);
                    i += len;
                    matched = true;
                    break;
                }
            }
            if (!matched) return null;
        }
        return sb.ToString();
    }

    public static string ToKatakana(string hiragana)
    {
        var sb = new StringBuilder(hiragana.Length);
        foreach (char c in hiragana)
            sb.Append(c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 0x60) : c);
        return sb.ToString();
    }

    /// <summary>Folds the spellings romaji cannot tell apart, for searching: katakana to hiragana, づ to ず, ぢ to じ.
    /// Keeps the length, so match positions stay valid.</summary>
    public static string FoldForSearch(string text)
    {
        var sb = new StringBuilder(ToHiraganaFromKatakana(text));
        for (int i = 0; i < sb.Length; i++)
            sb[i] = sb[i] switch { 'づ' => 'ず', 'ぢ' => 'じ', _ => sb[i] };
        return sb.ToString();
    }

    public static string ToHiraganaFromKatakana(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
            sb.Append(c is >= 'ァ' and <= 'ヶ' && c != 'ヵ' && c != 'ヶ' ? (char)(c - 0x60) : c);
        return sb.ToString();
    }
}
