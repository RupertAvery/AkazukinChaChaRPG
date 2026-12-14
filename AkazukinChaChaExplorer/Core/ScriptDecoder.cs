namespace AkazukinChaChaExplorer.Core;

public enum TokenKind { Text, Control, Raw }

public sealed class Token
{
    public int Offset { get; init; }
    public TokenKind Kind { get; init; }
    public string Text { get; init; } = "";
    public int Code { get; init; }
    public string Tag { get; init; } = "";
    public string ArgKind { get; init; } = "none";
    public int[] Args { get; set; } = Array.Empty<int>();
    public int[] Targets { get; set; } = Array.Empty<int>();
    public int[] TargetLocations { get; set; } = Array.Empty<int>();
    public int Length { get; set; } = 1;

    public bool IsControl(int code) => Kind == TokenKind.Control && Code == code;
}

public sealed class ScriptString
{
    public required string Block { get; init; }
    public required int Offset { get; init; }
    public required int End { get; init; }
    public required List<Token> Tokens { get; init; }
    public int Length => End - Offset;

    // Filled in by ScriptDatabase
    public string Label { get; set; } = "";
    public string DumpText { get; set; } = "";
    public string TemplateText { get; set; } = "";
    public string FlatText { get; set; } = "";
    public List<int> Refs { get; set; } = new();
    /// <summary>Entry points inside the string (offset, label), excluding the start.</summary>
    public List<(int Offset, string Label)> InnerLabels { get; set; } = new();
}

/// <summary>Decodes the original Japanese text (port of tools/akatext.py).</summary>
public sealed class ScriptDecoder
{
    private readonly RomImage rom;
    private readonly CharTable table;
    private readonly Dictionary<int, ControlCodeConfig> codes;
    private readonly HashSet<int> terminators;
    public List<string> Warnings { get; } = new();

    public ScriptDecoder(RomImage rom, CharTable table, ScriptConfig cfg)
    {
        this.rom = rom;
        this.table = table;
        codes = cfg.ControlCodes.ToDictionary(c => c.Code);
        terminators = cfg.ControlCodes.Where(c => c.Terminator).Select(c => c.Code).ToHashSet();
    }

    public Token DecodeToken(int pos)
    {
        var r = rom.Data;
        int b = r[pos];
        if (b == 0xFF)
        {
            int code = r[pos + 1];
            if (!codes.TryGetValue(code, out var def))
            {
                Warnings.Add($"unknown control FF {code:X2} at ${pos:X6}");
                return new Token { Offset = pos, Kind = TokenKind.Control, Code = code, Tag = $"FF{code:X2}", Length = 2 };
            }
            int a = pos + 2;
            var tok = new Token { Offset = pos, Kind = TokenKind.Control, Code = code, Tag = def.Tag, ArgKind = def.Args };
            int n = 0;
            switch (def.Args)
            {
                case "raw2": tok.Args = new int[] { r[a], r[a + 1] }; n = 2; break;
                case "raw4": tok.Args = new int[] { r[a], r[a + 1], r[a + 2], r[a + 3] }; n = 4; break;
                case "flag":
                {
                    int w = rom.Word(a);
                    tok.Args = new[] { w >> 3, w & 7 }; n = 2; break;
                }
                case "flagp":
                {
                    int w = rom.Word(a);
                    tok.Args = new[] { w >> 3, w & 7 };
                    tok.Targets = new[] { RomImage.ToFile(rom.Long(a + 2)) };
                    tok.TargetLocations = new[] { a + 2 };
                    n = 5; break;
                }
                case "ptr":
                    tok.Targets = new[] { RomImage.ToFile(rom.Long(a)) };
                    tok.TargetLocations = new[] { a };
                    n = 3; break;
                case "choice":
                {
                    int cnt = def.Count > 0 ? def.Count : code - 0x16;
                    tok.Targets = Enumerable.Range(0, cnt).Select(i => RomImage.ToFile(rom.Long(a + 3 * i))).ToArray();
                    tok.TargetLocations = Enumerable.Range(0, cnt).Select(i => a + 3 * i).ToArray();
                    n = 3 * cnt; break;
                }
                case "speak":
                case "word":
                    tok.Args = new[] { rom.Word(a) }; n = 2; break;
            }
            tok.Length = 2 + n;
            return tok;
        }

        if (b == 0xFD || b == 0xFE)
        {
            int code = (b << 8) | r[pos + 1];
            if (!table.TryGet(code, out var ch))
            {
                Warnings.Add($"unknown kanji {code:X4} at ${pos:X6}");
                return new Token { Offset = pos, Kind = TokenKind.Raw, Code = code, Length = 2 };
            }
            return new Token { Offset = pos, Kind = TokenKind.Text, Text = ch, Code = code, Length = 2 };
        }

        if (!table.TryGet(b, out var c))
        {
            Warnings.Add($"unknown byte {b:X2} at ${pos:X6}");
            return new Token { Offset = pos, Kind = TokenKind.Raw, Code = b, Length = 1 };
        }
        return new Token { Offset = pos, Kind = TokenKind.Text, Text = c, Code = b, Length = 1 };
    }

    /// <summary>Splits a block into strings ending at a terminator ([END] / [JUMP] / [CHOICEn]);
    /// FF FF padding ends the block.</summary>
    public List<ScriptString> DecodeBlock(BlockConfig block)
    {
        var list = new List<ScriptString>();
        int pos = block.Start;
        var r = rom.Data;
        while (pos <= block.End)
        {
            if (r[pos] == 0xFF && r[pos + 1] == 0xFF) break;
            int start = pos;
            var tokens = new List<Token>();
            while (pos <= block.End)
            {
                var tok = DecodeToken(pos);
                tokens.Add(tok);
                pos += tok.Length;
                if (tok.Kind == TokenKind.Control && terminators.Contains(tok.Code)) break;
            }
            list.Add(new ScriptString { Block = block.Name, Offset = start, End = pos, Tokens = tokens });
        }
        return list;
    }
}
