#!/usr/bin/env python3
"""
insert_translation.py - build a patched ROM from the code patch (patch.ips,
built from src/ by COMPILE.BAT) and a translation JSON saved by
AkazukinChaChaExplorer (File > Save translation).

Usage:
    python tools/insert_translation.py translation-en.json --ips patch.ips [-o patched.sfc]
    python tools/insert_translation.py --ips patch.ips -o code.sfc          (code patch only)
    python tools/insert_translation.py translation-en.json --base code-patched.sfc -o out.sfc
    python tools/insert_translation.py translation-en.json --ips patch.ips --patch out.ips

The JSON is already fully resolved by the explorer's layout, so this tool
only writes bytes:

  0. Start from the base ROM (default: the clean "Akazukin Chacha (Japan).sfc";
     a 512-byte copier header is removed) and apply each --ips patch to it.
  1. Grow it to layout.romSize, filling
     the new space with $FF.  The ROM-size byte at $FFD7 is raised if needed.
  2. Write "data" at "newOffset" for every string that has data (translated,
     moved, or with a moved JUMP/CHOICE/TEST FLAG target).
  3. Write "newTarget" at every pointer "location" (3 bytes, or a 2-byte low
     word plus the bank byte at "bankLocation" for the split pointers).
  4. Optionally fill the freed original script ranges with $FF (--clear-freed).
  5. Fix the header checksum.

Checks before writing (the build stops on any of them unless --force):

  * strings with "errors" in the JSON;
  * the layout reports an overflow;
  * a string outside the layout's regions (or, in place, outside its block),
    crossing a bank boundary, past the end of the ROM, or overlapping another;
  * a string that overlaps bytes written by an --ips patch;
  * a pointer whose base bytes are neither oldTarget nor newTarget.  Such a
    pointer is skipped: something else (for example the ASM patch in src/,
    which repoints the title-screen strings at $C0:B397 and $C0:B529) has
    already changed it;
  * two pointers that share a byte (one of them is a byte-search match that
    is not a pointer: add it to ignorePointers in explorer.json).

Warnings only: the base ROM is not the ROM the translation was made from
(normal when the base already has the ASM patch), and "uncertain" pointers
(byte-search matches in bank $C0) are listed; --skip-uncertain leaves them out.

--patch FILE.ips writes an IPS patch of the result against the clean ROM
(RLE records for the expansion fill).  --patch FILE.bps needs flips.exe
(looked up in the repository root and on PATH).

Exit code 1 if the build stopped, 0 otherwise.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
CLEAN_ROM = os.path.join(ROOT, "Akazukin Chacha (Japan).sfc")
CPU_BASE = 0xC00000
HDR_ROMSIZE = 0xFFD7
HDR_COMPLEMENT = 0xFFDC
HDR_CHECKSUM = 0xFFDE


def hexint(v) -> int:
    if isinstance(v, int):
        return v
    s = str(v).strip()
    for p in ("0x", "0X", "$", "&H", "&h"):
        if s.startswith(p):
            s = s[len(p):]
    return int(s, 16)


def load_rom(path: str) -> bytearray:
    data = bytearray(open(path, "rb").read())
    if len(data) % 0x8000 == 0x200:
        del data[:0x200]
    return data


def to_file(cpu: int) -> int:
    return cpu & 0x3FFFFF


def snes_checksum(rom: bytes) -> int:
    """Standard SNES checksum: a size that is not a power of two is summed as the
    largest power-of-two part plus the rest mirrored up to the same size."""
    size = len(rom)
    p = 1
    while p * 2 <= size:
        p *= 2
    total = sum(rom[:p])
    rest = rom[p:]
    if rest:
        r = 1
        while r < len(rest):
            r *= 2
        # pad the rest by mirroring it up to a power of two, then repeat to fill p
        mirrored = bytes(rest) * (r // len(rest)) + bytes(rest[: r % len(rest)])
        total += sum(mirrored) * (p // r)
    return total & 0xFFFF


def fix_checksum(rom: bytearray) -> int:
    rom[HDR_COMPLEMENT:HDR_COMPLEMENT + 4] = b"\xFF\xFF\x00\x00"
    c = snes_checksum(rom)
    rom[HDR_COMPLEMENT] = (c ^ 0xFFFF) & 0xFF
    rom[HDR_COMPLEMENT + 1] = ((c ^ 0xFFFF) >> 8) & 0xFF
    rom[HDR_CHECKSUM] = c & 0xFF
    rom[HDR_CHECKSUM + 1] = c >> 8
    return c


def rom_size_byte(size: int) -> int:
    n, kb = 0, 1
    while kb * 1024 < size:
        kb *= 2
        n += 1
    return n


def apply_ips(rom: bytearray, path: str) -> list[tuple[int, int]]:
    """Apply an IPS patch in place; return the (start, end) ranges it wrote."""
    data = open(path, "rb").read()
    if data[:5] != b"PATCH":
        raise ValueError(f"{path}: not an IPS file (starts with {data[:5]!r})")
    pos, ranges = 5, []
    while True:
        if data[pos:pos + 3] == b"EOF":
            pos += 3
            break
        if pos + 5 > len(data):
            raise ValueError(f"{path}: truncated (no EOF marker)")
        off = int.from_bytes(data[pos:pos + 3], "big")
        size = int.from_bytes(data[pos + 3:pos + 5], "big")
        pos += 5
        if size == 0:
            size = int.from_bytes(data[pos:pos + 2], "big")
            chunk = data[pos + 2:pos + 3] * size
            pos += 3
        else:
            chunk = data[pos:pos + size]
            pos += size
        if len(rom) < off + size:
            rom.extend(b"\xFF" * (off + size - len(rom)))
        rom[off:off + size] = chunk
        ranges.append((off, off + size - 1))
    if pos + 3 <= len(data):                      # optional truncation size
        del rom[int.from_bytes(data[pos:pos + 3], "big"):]
    return ranges


def diff_ranges(clean: bytes, new: bytes, gap: int = 6) -> list[tuple[int, int]]:
    """[start, end) ranges where new differs from clean (bytes past the end of
    clean always differ).  Equal gaps shorter than `gap` are merged."""
    def differs(i: int) -> bool:
        return i >= len(clean) or new[i] != clean[i]

    ranges, i, n = [], 0, len(new)
    while i < n:
        if not differs(i):
            i += 1
            continue
        j = i
        while j < n:
            if differs(j):
                j += 1
                continue
            k = j
            while k < n and not differs(k) and k - j < gap:
                k += 1
            if k - j >= gap or k >= n:
                break
            j = k
        ranges.append((i, j))
        i = j
    return ranges


def write_ips(clean: bytes, new: bytes, path: str) -> int:
    """Write an IPS patch turning clean into new; return the record count.
    Runs of more than 8 equal bytes become RLE records."""
    out = bytearray(b"PATCH")
    records = 0

    def record(off: int, chunk: bytes):
        nonlocal records
        if off == 0x454F46:                        # an offset that reads as "EOF"
            off -= 1
            chunk = new[off:off + 1] + chunk
        while chunk:
            part = chunk[:0xFFFF]
            if len(part) > 8 and part.count(part[0]) == len(part):
                out.extend(off.to_bytes(3, "big") + b"\0\0" + len(part).to_bytes(2, "big") + part[:1])
            else:
                out.extend(off.to_bytes(3, "big") + len(part).to_bytes(2, "big") + part)
            records += 1
            off += len(part)
            chunk = chunk[len(part):]

    for start, end in diff_ranges(clean, new):
        i = start
        while i < end:
            j = i                                  # find the next run of > 8 equal bytes
            while j < end:
                k = j
                while k < end and new[k] == new[j]:
                    k += 1
                if k - j > 8:
                    break
                j = k
            if j > i:
                record(i, bytes(new[i:j]))
            if j < end:
                k = j
                while k < end and new[k] == new[j]:
                    k += 1
                record(j, bytes(new[j:k]))
                j = k
            i = j
    out.extend(b"EOF")
    if len(new) < len(clean):
        out.extend(len(new).to_bytes(3, "big"))
    open(path, "wb").write(out)
    return records


def find_flips() -> str | None:
    for name in ("flips.exe", "flips"):
        p = os.path.join(ROOT, name)
        if os.path.isfile(p):
            return p
    return shutil.which("flips") or shutil.which("flips.exe")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1],
                                 formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__)
    ap.add_argument("json", nargs="?", help="translation file saved by the explorer (omit for a code-only build)")
    ap.add_argument("--ips", action="append", default=[], metavar="FILE",
                    help="IPS patch to apply to the base first, e.g. patch.ips from COMPILE.BAT (repeatable)")
    ap.add_argument("-o", "--out", default=os.path.join(ROOT, "patched.sfc"), help="output ROM (default: patched.sfc)")
    ap.add_argument("--base", default=CLEAN_ROM, help="ROM to start from (default: the clean ROM)")
    ap.add_argument("--clean", default=CLEAN_ROM, help="clean ROM for --patch (default: the clean ROM)")
    ap.add_argument("--patch", metavar="FILE", help="also write an .ips (or, with flips, .bps) patch against the clean ROM")
    ap.add_argument("--clear-freed", action="store_true", help="fill the freed original script ranges with $FF")
    ap.add_argument("--skip-uncertain", action="store_true", help="do not write uncertain (bank $C0 search) pointers")
    ap.add_argument("--force", action="store_true", help="build even when checks fail")
    ap.add_argument("-v", "--verbose", action="store_true")
    args = ap.parse_args()

    if args.json:
        with open(args.json, encoding="utf-8") as f:
            tr = json.load(f)
    else:
        tr = {"format": "AkazukinChaChaTranslation"}
    if tr.get("format") != "AkazukinChaChaTranslation":
        print(f"error: {args.json} is not a translation file", file=sys.stderr)
        return 1
    layout = tr.get("layout") or {}
    strings = tr.get("strings") or []
    pointers = tr.get("pointers") or []
    blocks = tr.get("blocks") or []

    errors: list[str] = []
    warnings: list[str] = []

    rom = load_rom(args.base)
    base_md5 = hashlib.md5(rom).hexdigest()
    ips_ranges: list[tuple[int, int, str]] = []
    for ips in args.ips:
        try:
            got = apply_ips(rom, ips)
        except (OSError, ValueError) as ex:
            print(f"error: {ex}")
            return 1
        ips_ranges += [(a, b, os.path.basename(ips)) for a, b in got]
        print(f"applied {ips}: {len(got)} records, {sum(b - a + 1 for a, b in got)} bytes")
    want_md5 = (tr.get("rom") or {}).get("md5", "")
    if want_md5 and base_md5 != want_md5.lower():
        warnings.append(f"base ROM md5 {base_md5} is not the translation's ROM ({want_md5}); "
                        "expected if the base already has the ASM patch")

    rom_size = hexint(layout["romSize"]) if layout.get("romSize") else len(rom)
    if rom_size < len(rom):
        errors.append(f"layout romSize ${rom_size:X} is smaller than the base ROM (${len(rom):X})")
    if args.json:
        strategy = layout.get("strategy", "inPlace (version 1 file)")
        print(f"{os.path.basename(args.json)}: strategy {strategy}, ROM ${len(rom):X} -> ${rom_size:X} bytes")

    # ---- checks on the JSON ---------------------------------------------------
    if layout.get("overflow"):
        errors.append("the layout overflows (see the ROM page in the explorer)")
    bad = [s for s in strings if s.get("errors")]
    for s in bad[:20]:
        errors.append(f"{s['label']}: {' '.join(s['errors'])}")
    if len(bad) > 20:
        errors.append(f"... and {len(bad) - 20} more strings with errors")

    regions = [(hexint(r["start"]), hexint(r["end"]), r.get("name", "")) for r in (layout.get("regions") or [])]
    block_ranges = {b["name"]: (hexint(b["start"]), hexint(b["end"])) for b in blocks}

    writes = []
    for s in strings:
        if not s.get("data"):
            continue
        off = hexint(s["newOffset"])
        data = bytes.fromhex(s["data"])
        end = off + len(data) - 1
        if regions:
            allowed = [(a, b) for a, b, _ in regions]
        elif s.get("block") in block_ranges:
            allowed = [block_ranges[s["block"]]]
        else:
            allowed = [(0, rom_size - 1)]
        if not any(a <= off and end <= b for a, b in allowed):
            errors.append(f"{s['label']}: ${off:06X}-${end:06X} is outside "
                          + ", ".join(f"${a:06X}-${b:06X}" for a, b in allowed))
        if data and (off >> 16) != (end >> 16):
            errors.append(f"{s['label']}: ${off:06X}-${end:06X} crosses a bank boundary")
        if end >= rom_size:
            errors.append(f"{s['label']}: ends at ${end:06X}, past the end of the ROM")
        writes.append((off, data, s["label"]))
    writes.sort()
    for (a, da, la), (b, _, lb) in zip(writes, writes[1:]):
        if a + len(da) > b:
            errors.append(f"{la} (${a:06X}, {len(da)} bytes) overlaps {lb} (${b:06X})")
    for off, data, label in writes:
        for a, b, name in ips_ranges:
            if off <= b and a <= off + len(data) - 1:
                errors.append(f"{label} (${off:06X}-${off + len(data) - 1:06X}) overlaps ${a:06X}-${b:06X} written by {name}")

    # ---- pointers against the base ---------------------------------------------
    grown = rom + b"\xFF" * (rom_size - len(rom)) if rom_size > len(rom) else bytearray(rom)
    ptr_writes = []
    skipped = []
    uncertain = []
    for p in pointers:
        loc = hexint(p["location"])
        bank_loc = hexint(p["bankLocation"]) if p.get("bankLocation") else None
        old, new = hexint(p["oldTarget"]), hexint(p["newTarget"])
        if p.get("uncertain"):
            uncertain.append(p)
            if args.skip_uncertain:
                continue
        if bank_loc is not None:
            cur = grown[loc] | (grown[loc + 1] << 8) | (grown[bank_loc] << 16)
        else:
            cur = grown[loc] | (grown[loc + 1] << 8) | (grown[loc + 2] << 16)
        if cur not in (old, new):
            skipped.append(f"${loc:06X} ({p.get('type', '')} -> {p['label']}): base has ${cur:06X}, "
                           f"expected ${old:06X}")
            continue
        ptr_writes.append((loc, bank_loc, new))

    # Two pointers sharing a byte means at least one is not a pointer (a byte-search match
    # shifted onto a real one): writing both would corrupt the real one.
    owner: dict[int, int] = {}
    for loc, bank_loc, _ in ptr_writes:
        for b in ((loc, loc + 1, bank_loc) if bank_loc is not None else (loc, loc + 1, loc + 2)):
            if b in owner:
                errors.append(f"pointers at ${owner[b]:06X} and ${loc:06X} overlap at ${b:06X}: one of them is "
                              "not a pointer (add it to ignorePointers in explorer.json)")
            else:
                owner[b] = loc

    if skipped:
        msg = f"{len(skipped)} pointers skipped because the base ROM already holds something else there:"
        warnings.append(msg + "".join("\n    " + x for x in skipped[:30])
                                                       + (f"\n    ... {len(skipped) - 30} more" if len(skipped) > 30 else ""))
    if uncertain:
        warnings.append(f"{len(uncertain)} uncertain pointers (bank $C0 search matches) "
                        + ("left out" if args.skip_uncertain else "written; check them by hand")
                        + ("" if not args.verbose else "".join(f"\n    ${hexint(p['location']):06X} {p['type']} -> {p['label']}" for p in uncertain)))

    for w in warnings:
        print("warning: " + w)
    if errors:
        for e in errors:
            print("error: " + e)
        if not args.force:
            print("Nothing written (use --force to build anyway).")
            return 1
        print("--force: building anyway.")

    # ---- build -----------------------------------------------------------------
    out = grown
    if rom_size > len(rom):
        need = rom_size_byte(rom_size)
        if out[HDR_ROMSIZE] < need:
            out[HDR_ROMSIZE] = need

    if args.clear_freed:
        for fr in layout.get("freed") or []:
            a, b = hexint(fr["start"]), hexint(fr["end"])
            out[a:b + 1] = b"\xFF" * (b - a + 1)
            if args.verbose:
                print(f"cleared ${a:06X}-${b:06X}")

    for off, data, _ in writes:
        out[off:off + len(data)] = data
    changed = 0
    for loc, bank_loc, new in ptr_writes:
        before = bytes(out[loc:loc + 3])
        out[loc] = new & 0xFF
        out[loc + 1] = (new >> 8) & 0xFF
        if bank_loc is not None:
            out[bank_loc] = (new >> 16) & 0xFF
        else:
            out[loc + 2] = (new >> 16) & 0xFF
        changed += bytes(out[loc:loc + 3]) != before
    checksum = fix_checksum(out)

    with open(args.out, "wb") as f:
        f.write(out)
    print(f"wrote {args.out}: {len(writes)} strings ({sum(len(d) for _, d, _ in writes)} bytes), "
          f"{len(ptr_writes)} pointers ({changed} changed), checksum ${checksum:04X}")

    if args.patch and not args.patch.lower().endswith(".bps"):
        n = write_ips(load_rom(args.clean), out, args.patch)
        print(f"wrote {args.patch}: {n} records, {os.path.getsize(args.patch)} bytes")
    elif args.patch:
        flips = find_flips()
        if not flips:
            print("error: a .bps patch needs flips.exe (not found in the repository root or on PATH); use .ips")
            return 1
        r = subprocess.run([flips, "--create", "--bps", args.clean, args.out, args.patch], capture_output=True, text=True)
        print((r.stdout + r.stderr).strip() or f"wrote {args.patch}")
        if r.returncode != 0:
            return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
