using System.Text.Json;

namespace AkazukinChaChaExplorer.Core;

/// <summary>The user's translation: new text per string label, plus layout (new offsets) and
/// pointer changes computed from it.  Saved as JSON.</summary>
public sealed class TranslationProject
{
    public const string FormatName = "AkazukinChaChaTranslation";

    public Dictionary<string, string> Texts { get; } = new();
    public Dictionary<string, string> Notes { get; } = new();
    public string Language { get; set; } = "en";
    public bool UseDictionary { get; set; } = true;
    /// <summary>Id of the layout strategy (explorer.json layout.strategies); null = the configured default.</summary>
    public string? LayoutStrategy { get; set; }
    public string? FilePath { get; set; }
    public bool Dirty { get; set; }

    public event EventHandler? Changed;

    public string GetText(string label) => Texts.TryGetValue(label, out var t) ? t : "";

    public bool IsTranslated(string label) => Texts.TryGetValue(label, out var t) && !string.IsNullOrWhiteSpace(t);

    public void SetText(string label, string text)
    {
        var old = GetText(label);
        if (old == text) return;
        if (string.IsNullOrWhiteSpace(text)) Texts.Remove(label);
        else Texts[label] = text;
        Dirty = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Moves text that belongs to another string now: a translation saved when a string ran on past
    /// a [CHOICEn] holds the next string's text after its [LABEL].  Cuts each text at every [LABEL] that is
    /// now a string start and gives the rest to that string.  Returns a note per split or conflict.</summary>
    public List<string> SplitAtStringStarts(ScriptDatabase db)
    {
        var notes = new List<string>();
        var rx = new System.Text.RegularExpressions.Regex(@"\[LABEL\s+(@[0-9A-Fa-f]{6})[^\]]*\]\r?\n?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var queue = new Queue<string>(Texts.Keys.ToList());
        while (queue.Count > 0)
        {
            var label = queue.Dequeue();
            if (!Texts.TryGetValue(label, out var text)) continue;
            var m = rx.Matches(text).FirstOrDefault(x =>
            {
                var l = x.Groups[1].Value.ToUpperInvariant();
                return l != label && db.ByLabel.ContainsKey(l);
            });
            if (m == null) continue;
            var target = m.Groups[1].Value.ToUpperInvariant();
            if (IsTranslated(target))
            {
                notes.Add($"{label}: has text for {target}, which already has its own translation; left as it is.");
                continue;
            }
            Texts[label] = text[..m.Index].TrimEnd('\r', '\n');
            Texts[target] = text[(m.Index + m.Length)..].TrimStart('\r', '\n');
            if (string.IsNullOrWhiteSpace(Texts[label])) Texts.Remove(label);
            if (string.IsNullOrWhiteSpace(Texts[target])) Texts.Remove(target);
            notes.Add($"{label}: the text after [LABEL {target}] moved to {target}.");
            Dirty = true;
            queue.Enqueue(label);    // there may be more than one
            queue.Enqueue(target);
        }
        if (notes.Count > 0) Changed?.Invoke(this, EventArgs.Empty);
        return notes;
    }

    // ------------------------------------------------------------------
    // Layout
    // ------------------------------------------------------------------

    public LayoutResult Layout(ScriptDatabase db, RomImage rom, HackedEncoder enc, LayoutStrategyConfig strategy)
    {
        var res = new LayoutResult { Strategy = strategy };
        var labelAddr = new Dictionary<string, int>();       // label -> new file offset
        var encoded = new Dictionary<string, EncodedString>();
        var placer = new Placer(strategy, res);

        foreach (var block in db.Blocks)
        {
            int start = block.Config.InsertStart ?? block.Config.Start;
            int end = block.Config.InsertEnd ?? block.Config.End;
            if (!strategy.Relocates) placer.Reset(start, end);
            var br = new BlockLayout { Name = block.Name, Start = start, End = end, Capacity = end - start + 1 };
            foreach (var s in block.Strings)
            {
                var sl = new StringLayout
                {
                    Label = s.Label, Block = block.Name, OriginalOffset = s.Offset, OriginalLength = s.Length,
                    Translated = IsTranslated(s.Label),
                };
                EncodedString? e = null;
                int len = s.Length;
                if (sl.Translated)
                {
                    e = enc.Encode(Texts[s.Label], UseDictionary);
                    encoded[s.Label] = e;
                    len = e.Length;
                    sl.Errors.AddRange(e.Errors);
                }

                int pos = placer.Place(len, sl.Errors);

                if (e != null)
                {
                    var defined = e.Definitions.Select(d => d.Label).ToHashSet();
                    foreach (var (_, inner) in s.InnerLabels)
                        if (!defined.Contains(inner)) sl.Errors.Add($"[LABEL {inner}] is missing; it will point at the start of the string.");
                    foreach (var (lab, at) in e.Definitions)
                    {
                        if (!db.Labels.TryGetValue(lab, out var owner) || owner.Owner != s)
                            sl.Errors.Add($"[LABEL {lab}] does not belong to this string.");
                        labelAddr[lab] = pos + at;
                        sl.InnerLabels.Add(new LabelLayout { Label = lab, NewOffset = pos + at });
                    }
                    foreach (var (_, inner) in s.InnerLabels)
                        if (!defined.Contains(inner)) labelAddr[inner] = pos;
                }
                else
                {
                    foreach (var (off, inner) in s.InnerLabels)
                    {
                        labelAddr[inner] = pos + (off - s.Offset);
                        sl.InnerLabels.Add(new LabelLayout { Label = inner, NewOffset = pos + (off - s.Offset) });
                    }
                }
                labelAddr[s.Label] = pos;
                sl.NewOffset = pos;
                sl.NewLength = len;
                br.Used += len;
                br.Strings.Add(sl);
            }
            if (br.Strings.Count > 0)
            {
                br.PlacedStart = br.Strings.Min(x => x.NewOffset);
                br.PlacedEnd = br.Strings.Max(x => x.NewOffset + x.NewLength) - 1;
            }
            if (!strategy.Relocates) br.Overflow = br.Used > br.Capacity;
            res.Blocks.Add(br);
        }

        // Resolve pointers inside the strings.  Translated strings: the encoder's fixups.
        // Untranslated strings: their original bytes, with JUMP / CHOICE / flag targets moved.
        foreach (var b in res.Blocks)
        {
            foreach (var sl in b.Strings)
            {
                byte[] bytes;
                List<(int At, string Target)> fixups;
                if (sl.Translated)
                {
                    var e = encoded[sl.Label];
                    bytes = e.Bytes.ToArray();
                    fixups = e.Fixups.ToList();
                }
                else
                {
                    var s = db.ByLabel[sl.Label];
                    bytes = rom.Slice(s.Offset, s.Length).ToArray();
                    fixups = new();
                    foreach (var t in s.Tokens)
                        for (int i = 0; i < t.TargetLocations.Length; i++)
                            fixups.Add((t.TargetLocations[i] - s.Offset, db.LabelName(t.Targets[i])));
                }
                bool changed = sl.Translated || sl.NewOffset != sl.OriginalOffset;
                foreach (var (at, target) in fixups)
                {
                    int off;
                    if (labelAddr.TryGetValue(target, out int moved)) off = moved;
                    else if (target.StartsWith('$')) off = RomImage.ToFile(Hex.Parse(target));
                    else
                    {
                        sl.Errors.Add($"Unknown label {target}.");
                        continue;
                    }
                    int cpu = rom.ToCpu(off);
                    if (bytes[at] != (byte)cpu || bytes[at + 1] != (byte)(cpu >> 8) || bytes[at + 2] != (byte)(cpu >> 16)) changed = true;
                    bytes[at] = (byte)cpu; bytes[at + 1] = (byte)(cpu >> 8); bytes[at + 2] = (byte)(cpu >> 16);
                }
                if (changed) sl.Data = Convert.ToHexString(bytes);
            }
        }

        // External pointers
        foreach (var p in db.Pointers)
        {
            var label = db.LabelName(p.Target);
            int newTarget = labelAddr.TryGetValue(label, out int o) ? o : p.Target;
            res.Pointers.Add(new PointerLayout
            {
                Location = p.Location, Label = label, Type = p.Type, Uncertain = p.Uncertain,
                BankLocation = p.BankLocation, OldTarget = rom.ToCpu(p.Target), NewTarget = rom.ToCpu(newTarget),
            });
        }

        if (strategy.Relocates)
            foreach (var block in db.Blocks)
                res.Freed.Add(new RegionLayout { Name = block.Name, Start = block.Config.Start, End = block.Config.End, Capacity = block.Config.End - block.Config.Start + 1 });
        res.LabelAddresses = labelAddr;
        return res;
    }

    /// <summary>Hands out space for strings: inside one block range (in place) or across the
    /// strategy's regions.  A string never crosses a bank boundary.</summary>
    private sealed class Placer
    {
        private readonly LayoutStrategyConfig strategy;
        private readonly LayoutResult res;
        private int region = -1, pos, end;
        private RegionLayout? current;

        public Placer(LayoutStrategyConfig strategy, LayoutResult res)
        {
            this.strategy = strategy;
            this.res = res;
            if (strategy.Relocates) NextRegion();
        }

        public void Reset(int start, int last) { pos = start; end = last; }

        private bool NextRegion()
        {
            if (region + 1 >= strategy.Regions.Count) return false;
            var r = strategy.Regions[++region];
            current = new RegionLayout { Name = r.Name, Start = r.Start, End = r.End, Capacity = r.End - r.Start + 1 };
            res.Regions.Add(current);
            pos = r.Start;
            end = r.End;
            current.Next = pos;
            return true;
        }

        public int Place(int len, List<string> errors)
        {
            if (len <= 0) return pos;
            if (!strategy.Relocates)
            {
                if ((pos >> 16) != ((pos + len - 1) >> 16)) errors.Add("The string crosses a bank boundary.");
                int at = pos; pos += len; return at;
            }
            while (true)
            {
                int start = pos;
                if ((start >> 16) != ((start + len - 1) >> 16)) start = (start | 0xFFFF) + 1;   // skip to the next bank
                if (start + len - 1 <= end)
                {
                    current!.Padding += start - pos;
                    current.Used += len;
                    pos = start + len;
                    current.Next = pos;
                    return start;
                }
                if (!NextRegion())
                {
                    // Out of space: keep going past the end so the layout stays complete.
                    errors.Add("The string does not fit in the layout regions.");
                    if (current != null) { current.Used += len; current.Overflow = true; }
                    int at = pos; pos += len; return at;
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // JSON
    // ------------------------------------------------------------------

    public void Save(string path, ScriptDatabase db, RomImage rom, HackedEncoder enc, LayoutStrategyConfig strategy)
    {
        var layout = Layout(db, rom, enc, strategy);
        var file = new TranslationFile
        {
            Format = FormatName,
            Version = 2,
            Language = Language,
            Rom = new RomInfoDto { Md5 = rom.Md5, Title = rom.InternalTitle },
            Saved = DateTime.Now.ToString("s"),
            Settings = new SettingsDto { UseDictionary = UseDictionary, Layout = strategy.Id },
            Layout = new LayoutDto
            {
                Strategy = strategy.Id,
                Title = strategy.Title,
                RomSize = Hex.X6(strategy.RomSize),
                Overflow = layout.HasOverflow,
                Regions = layout.Regions.Count > 0 ? layout.Regions.Select(ToDto).ToList() : null,
                Freed = layout.Freed.Count > 0 ? layout.Freed.Select(ToDto).ToList() : null,
            },
            Blocks = layout.Blocks.Select(b => new BlockDto
            {
                Name = b.Name, Start = Hex.X6(b.Start), End = Hex.X6(b.End),
                PlacedStart = b.Strings.Count > 0 ? Hex.X6(b.PlacedStart) : null,
                PlacedEnd = b.Strings.Count > 0 ? Hex.X6(b.PlacedEnd) : null,
                Used = b.Used, Free = strategy.Relocates ? null : b.Capacity - b.Used,
                Strings = b.Strings.Count, Translated = b.Strings.Count(s => s.Translated),
            }).ToList(),
            Strings = layout.Blocks.SelectMany(b => b.Strings).Select(s => new StringDto
            {
                Label = s.Label,
                Block = s.Block,
                OriginalOffset = Hex.X6(s.OriginalOffset),
                OriginalLength = s.OriginalLength,
                NewOffset = Hex.X6(s.NewOffset),
                NewLength = s.NewLength,
                Status = s.Translated ? "translated" : "original",
                Original = db.ByLabel[s.Label].TemplateText,
                Text = s.Translated ? Texts[s.Label] : null,
                Note = Notes.TryGetValue(s.Label, out var n) ? n : null,
                Data = s.Data,
                Labels = s.InnerLabels.Count > 0 ? s.InnerLabels.Select(l => new LabelDto { Label = l.Label, NewOffset = Hex.X6(l.NewOffset) }).ToList() : null,
                Errors = s.Errors.Count > 0 ? s.Errors : null,
            }).ToList(),
            Pointers = layout.Pointers.Select(p => new PointerDto
            {
                Location = Hex.X6(p.Location),
                BankLocation = p.BankLocation.HasValue ? Hex.X6(p.BankLocation.Value) : null,
                Label = p.Label,
                Type = p.Type,
                Uncertain = p.Uncertain ? true : null,
                OldTarget = Hex.X6(p.OldTarget),
                NewTarget = Hex.X6(p.NewTarget),
                Changed = p.OldTarget != p.NewTarget,
            }).ToList(),
        };
        File.WriteAllText(path, JsonSerializer.Serialize(file, Json.FileOptions));
        FilePath = path;
        Dirty = false;
    }

    private static RegionDto ToDto(RegionLayout r) => new()
    {
        Name = r.Name, Start = Hex.X6(r.Start), End = Hex.X6(r.End), Capacity = r.Capacity,
        Used = r.Used, Padding = r.Padding, Free = r.Free, Overflow = r.Overflow ? true : null,
    };

    public static TranslationProject Load(string path)
    {
        var file = JsonSerializer.Deserialize<TranslationFile>(File.ReadAllText(path), Json.FileOptions)
                   ?? throw new InvalidDataException("Empty translation file.");
        if (file.Format != FormatName) throw new InvalidDataException($"Not a translation file (format '{file.Format}').");
        var p = new TranslationProject
        {
            Language = file.Language ?? "en",
            UseDictionary = file.Settings?.UseDictionary ?? true,
            LayoutStrategy = file.Settings?.Layout,
            FilePath = path,
        };
        foreach (var s in file.Strings ?? new())
        {
            if (!string.IsNullOrWhiteSpace(s.Text)) p.Texts[s.Label] = s.Text!;
            if (!string.IsNullOrWhiteSpace(s.Note)) p.Notes[s.Label] = s.Note!;
        }
        return p;
    }
}

public sealed class LayoutResult
{
    public LayoutStrategyConfig Strategy { get; set; } = new();
    public List<BlockLayout> Blocks { get; } = new();
    /// <summary>Regions used by a relocating strategy.</summary>
    public List<RegionLayout> Regions { get; } = new();
    /// <summary>Original script ranges that a relocating strategy leaves free.</summary>
    public List<RegionLayout> Freed { get; } = new();
    public bool HasOverflow => Blocks.Any(b => b.Overflow) || Regions.Any(r => r.Overflow);
    public List<PointerLayout> Pointers { get; } = new();
    public Dictionary<string, int> LabelAddresses { get; set; } = new();
}

public sealed class BlockLayout
{
    public string Name { get; set; } = "";
    public int Start { get; set; }
    public int End { get; set; }
    public int Used { get; set; }
    public int Capacity { get; set; }
    public bool Overflow { get; set; }
    /// <summary>Where the block's strings ended up (first and last byte).</summary>
    public int PlacedStart { get; set; }
    public int PlacedEnd { get; set; }
    public List<StringLayout> Strings { get; } = new();
}

public sealed class RegionLayout
{
    public string Name { get; set; } = "";
    public int Start { get; set; }
    public int End { get; set; }
    public int Capacity { get; set; }
    public int Used { get; set; }
    /// <summary>Bytes skipped so that no string crosses a bank boundary.</summary>
    public int Padding { get; set; }
    /// <summary>First free byte after the placed strings.</summary>
    public int Next { get; set; }
    public bool Overflow { get; set; }
    public int Free => Capacity - Used - Padding;
}

public sealed class StringLayout
{
    public string Label { get; set; } = "";
    public string Block { get; set; } = "";
    public int OriginalOffset { get; set; }
    public int OriginalLength { get; set; }
    public int NewOffset { get; set; }
    public int NewLength { get; set; }
    public bool Translated { get; set; }
    public string? Data { get; set; }
    public List<LabelLayout> InnerLabels { get; } = new();
    public List<string> Errors { get; } = new();
}

public sealed class LabelLayout
{
    public string Label { get; set; } = "";
    public int NewOffset { get; set; }
}

public sealed class PointerLayout
{
    public int Location { get; set; }
    public int? BankLocation { get; set; }
    public string Label { get; set; } = "";
    public string Type { get; set; } = "";
    public bool Uncertain { get; set; }
    public int OldTarget { get; set; }
    public int NewTarget { get; set; }
}

// ---- JSON file shape -------------------------------------------------------

public sealed class TranslationFile
{
    public string Format { get; set; } = "";
    public int Version { get; set; }
    public string? Language { get; set; }
    public string? Saved { get; set; }
    public RomInfoDto? Rom { get; set; }
    public SettingsDto? Settings { get; set; }
    public LayoutDto? Layout { get; set; }
    public List<BlockDto>? Blocks { get; set; }
    public List<StringDto>? Strings { get; set; }
    public List<PointerDto>? Pointers { get; set; }
}

public sealed class RomInfoDto
{
    public string? Md5 { get; set; }
    public string? Title { get; set; }
}

public sealed class SettingsDto
{
    public bool UseDictionary { get; set; }
    public string? Layout { get; set; }
}

public sealed class LayoutDto
{
    public string Strategy { get; set; } = "";
    public string? Title { get; set; }
    /// <summary>Size of the patched ROM.</summary>
    public string RomSize { get; set; } = "";
    public bool Overflow { get; set; }
    public List<RegionDto>? Regions { get; set; }
    /// <summary>Original script ranges no longer used by the script.</summary>
    public List<RegionDto>? Freed { get; set; }
}

public sealed class RegionDto
{
    public string Name { get; set; } = "";
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public int Capacity { get; set; }
    public int Used { get; set; }
    public int Padding { get; set; }
    public int Free { get; set; }
    public bool? Overflow { get; set; }
}

public sealed class BlockDto
{
    public string Name { get; set; } = "";
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public string? PlacedStart { get; set; }
    public string? PlacedEnd { get; set; }
    public int Used { get; set; }
    public int? Free { get; set; }
    public int Strings { get; set; }
    public int Translated { get; set; }
}

public sealed class StringDto
{
    public string Label { get; set; } = "";
    public string? Block { get; set; }
    public string? OriginalOffset { get; set; }
    public int OriginalLength { get; set; }
    public string? NewOffset { get; set; }
    public int NewLength { get; set; }
    public string? Status { get; set; }
    public string? Original { get; set; }
    public string? Text { get; set; }
    public string? Note { get; set; }
    /// <summary>The encoded bytes (hex), pointers resolved to the new layout.</summary>
    public string? Data { get; set; }
    public List<LabelDto>? Labels { get; set; }
    public List<string>? Errors { get; set; }
}

public sealed class LabelDto
{
    public string Label { get; set; } = "";
    public string NewOffset { get; set; } = "";
}

public sealed class PointerDto
{
    public string Location { get; set; } = "";
    public string? BankLocation { get; set; }
    public string Label { get; set; } = "";
    public string? Type { get; set; }
    public bool? Uncertain { get; set; }
    public string OldTarget { get; set; } = "";
    public string NewTarget { get; set; } = "";
    public bool Changed { get; set; }
}
