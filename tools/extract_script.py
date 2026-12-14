#!/usr/bin/env python3
"""
extract_script.py - dump the Japanese script from the original
Akazukin Chacha (SFC) ROM.

Usage:
    python tools/extract_script.py [ROM] [-o OUTDIR] [--blocks 1,4] [--no-pointers]

Defaults: ROM = "Akazukin Chacha (Japan).sfc", OUTDIR = "script/extracted".

Writes, per script block:
    scriptN.txt   readable UTF-8 dump
    scriptN.tsv   one row per string: offset, cpu address, end, pointer
                  locations, first control code, text (for spreadsheets)

Dump format
-----------
    ; ==== script4  $060000-$063FB5 ====

    @C60000  refs: 02088A 020895 029CAE ...
    [BLURB1]ﾘｰﾔ...[BREAK]
    ...[END]

  @C60000         the string's *label*: named after its CPU address in the
                  original ROM.  Labels are IDs, the same in every
                  translation; the inserter gives each string a new address
                  and rewrites everything that points at the label.
  refs:           file offsets of 3-byte pointers found to this string
                  (raw byte search of $000000-$03E279; hits in bank $C0 are
                  marked "?" because they are often accidental matches)
Also writes pointers.tsv: every known pointer to text (see its header and
README section 6.4 for the columns).

  [LABEL @Cxxxxx] a place inside a string that a JUMP/CHOICE/TEST jumps to,
                  or that an event script points at directly (after a [PAUSE])
  [JUMP @Cxxxxx], [CHOICE2 @a @b], [TEST FLAG A &Hx,y @Cxxxxx]
                  references to labels
  $Cxxxxx         a fixed address outside the script, written unchanged.
                  $C3E25E (an empty string just before block 1) is the usual
                  "end conversation" target of flag tests.
  Strings end at [END] or [JUMP].
  [BREAK]         new line (the dump also starts a new line after it)
  [PAUSE]         wait for button / next balloon (also followed by a newline)
  [xx] / [FFxx]   byte or control code not in the table
See README.md section 5 for every tag.
"""

from __future__ import annotations

import argparse
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import akatext as ak  # noqa: E402

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))


def rel(path: str) -> str:
    try:
        return os.path.relpath(path, ROOT)
    except ValueError:          # different drive on Windows
        return path


def fmt_refs(ptrs: list[int]) -> str:
    """Pointer locations; hits in the code bank $C0 get a '?' since a raw
    byte search there often matches code or data by accident."""
    return " ".join(f"{p:06X}" + ("?" if p < 0x10000 else "") for p in ptrs)


def block_of(offset: int) -> str:
    for name, s, e in ak.SCRIPT_BLOCKS:
        if s <= offset <= e:
            return name
    return "-"


def context(rom: bytes, loc: int) -> str:
    """4 bytes before, the 3 pointer bytes in brackets, 2 bytes after."""
    return (rom[max(0, loc - 4):loc].hex(" ") + " [" + rom[loc:loc + 3].hex(" ") + "] "
            + rom[loc + 3:loc + 5].hex(" ")).upper()


def write_pointers(path, rom, decoded, refs, starts, after_pause) -> int:
    """Every known pointer to text: one row per pointer location."""
    rows = []

    def add(loc, target, ptype, note=""):
        if target in starts:
            tkind = "start"
        elif target in after_pause:
            tkind = "after_pause"
        elif rom[target:target + 2] == b"\xff\x00":
            tkind = "empty"
        else:
            tkind = "mid"
        rows.append((loc, target, ptype, tkind, note))

    # 1. pointers found by byte search outside the text
    for target, locs in refs.items():
        for loc in locs:
            add(loc, target, ak.classify_pointer(rom, loc))

    # 2. pointers inside the text (JUMP / CHOICE / TEST FLAG arguments)
    for ss in decoded.values():
        for s in ss:
            for tok in s.tokens:
                for loc, target in zip(tok.target_locs, tok.targets):
                    add(loc, target, "text_" + tok.tag.lower().replace(" ", "_"))

    # 3. pointers built from two operands in code (not found by search)
    for lo_at, bank_at, desc in ak.KNOWN_SPLIT_POINTERS:
        add(lo_at, ak.read_split_pointer(rom, lo_at, bank_at), "code_split",
            f"bank byte at {bank_at:06X}; {desc}")

    rows.sort()
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("ptr_offset\tptr_cpu\ttarget_offset\ttarget_cpu\ttarget_label\ttarget_block\t"
                "target_kind\ttype\tcontext\tnote\n")
        for loc, target, ptype, tkind, note in rows:
            ctx = "" if ptype == "code_split" else context(rom, loc)
            f.write(f"{loc:06X}\t{ak.to_cpu(loc):06X}\t{target:06X}\t{ak.to_cpu(target):06X}\t"
                    f"{ak.label_name(target)}\t{block_of(target)}\t{tkind}\t{ptype}\t{ctx}\t{note}\n")
    return len(rows)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1],
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("rom", nargs="?", default=os.path.join(ROOT, "Akazukin Chacha (Japan).sfc"))
    ap.add_argument("-o", "--out", default=os.path.join(ROOT, "script", "extracted"))
    ap.add_argument("-t", "--table", default=ak.DEFAULT_TABLE)
    ap.add_argument("--blocks", default="1,2,3,4", help="comma list of blocks to dump (1-4)")
    ap.add_argument("--no-pointers", action="store_true", help="skip the pointer search")
    args = ap.parse_args()

    rom = ak.load_rom(args.rom)
    table = ak.load_table(args.table)
    dec = ak.Decoder(rom, table)
    os.makedirs(args.out, exist_ok=True)

    wanted = {int(b) for b in args.blocks.split(",")}
    blocks = [(n, s, e) for i, (n, s, e) in enumerate(ak.SCRIPT_BLOCKS, 1) if i in wanted]

    # Pass 1: decode every block (all blocks, so cross-block jumps resolve).
    decoded = {n: dec.decode_block(s, e) for n, s, e in ak.SCRIPT_BLOCKS}

    starts = {s.offset for ss in decoded.values() for s in ss}
    token_offsets = {t.offset for ss in decoded.values() for s in ss for t in s.tokens}
    jump_targets = {tgt for ss in decoded.values() for s in ss
                    for t in s.tokens for tgt in t.targets}
    for tgt in sorted(jump_targets - token_offsets):
        if rom[tgt:tgt + 2] == b"\xff\x00":
            continue        # empty string outside the blocks (e.g. $C3E25E = "end talk")
        dec.warnings.append(f"jump target ${tgt:06X} is not on a token boundary")

    # Event scripts can also start a dialogue part-way through a string,
    # right after a [PAUSE] (e.g. $030E6C -> $C62882), so search those too.
    # (Text after a [CHOICEn] is its own string: see STRING_TERMINATORS.)
    after_pause = {s.tokens[i + 1].offset for ss in decoded.values() for s in ss
                   for i, t in enumerate(s.tokens[:-1])
                   if t.kind == "ctrl" and t.code == 0x09}
    # ... and at a few other places checked by hand (ak.EXTRA_ENTRY_POINTS).
    for o in sorted(ak.EXTRA_ENTRY_POINTS):
        if o in token_offsets:
            after_pause.add(o)
        else:
            dec.warnings.append(f"extra entry point ${o:06X} is not on a token boundary")

    refs = {} if args.no_pointers else ak.find_pointers(rom, starts | jump_targets | after_pause)
    entry_points = jump_targets | {o for o in after_pause if refs.get(o)}

    # Pass 2: write output.
    total = 0
    for name, start, end in blocks:
        strings = decoded[name]
        total += len(strings)
        txt_path = os.path.join(args.out, f"{name}.txt")
        tsv_path = os.path.join(args.out, f"{name}.tsv")
        with open(txt_path, "w", encoding="utf-8", newline="\n") as txt, \
             open(tsv_path, "w", encoding="utf-8", newline="\n") as tsv:
            txt.write(f"; ==== {name}  ${start:06X}-${end:06X}  ({len(strings)} strings) ====\n")
            tsv.write("offset\tcpu\tend\trefs\tfirst_code\ttext\n")
            for s in strings:
                r = refs.get(s.offset, [])
                header = ak.label_name(s.offset)
                if r:
                    header += "  refs: " + fmt_refs(r)
                txt.write("\n" + header + "\n")

                parts = []
                for tok in s.tokens:
                    if tok.offset != s.offset and tok.offset in entry_points:
                        lr = refs.get(tok.offset, [])
                        extra = (" refs: " + fmt_refs(lr)) if lr else ""
                        parts.append(f"\n[LABEL {ak.label_name(tok.offset)}{extra}]\n")
                    parts.append(ak.format_token(tok))
                    if tok.kind == "ctrl" and tok.code in (0x01, 0x09):
                        parts.append("\n")
                body = "".join(parts).replace("\n\n", "\n").strip("\n")
                txt.write(body + "\n")

                first = next((t for t in s.tokens if t.kind == "ctrl"), None)
                first_code = f"{first.code:02X}" if first else ""
                flat = body.replace("\n", "")
                tsv.write(f"{s.offset:06X}\t{ak.to_cpu(s.offset):06X}\t{s.end:06X}\t"
                          f"{fmt_refs(r)}\t{first_code}\t{flat}\n")
        print(f"{name}: {len(strings):5d} strings -> {rel(txt_path)}")

    print(f"total: {total} strings")

    if not args.no_pointers:
        n = write_pointers(os.path.join(args.out, "pointers.tsv"), rom, decoded,
                           refs, starts, after_pause)
        print(f"pointers: {n} rows -> {rel(os.path.join(args.out, 'pointers.tsv'))}")

    if dec.warnings:
        uniq = sorted(set(dec.warnings))
        warn_path = os.path.join(args.out, "warnings.txt")
        with open(warn_path, "w", encoding="utf-8") as f:
            f.write("\n".join(uniq) + "\n")
        print(f"{len(uniq)} warnings -> {rel(warn_path)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
