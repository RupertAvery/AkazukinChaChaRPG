#!/usr/bin/env python3
"""
insert_translation.py - build a patched ROM from a translation JSON saved by
AkazukinChaChaExplorer (File > Save translation).

Usage:
    python tools/insert_translation.py translation-en.json [-o patched.sfc]
    python tools/insert_translation.py translation-en.json --base code-patched.sfc -o out.sfc
    python tools/insert_translation.py translation-en.json -o out.sfc --patch out.bps

The JSON is already fully resolved by the explorer's layout, so this tool
only writes bytes:

  1. Start from the base ROM (default: the clean "Akazukin Chacha (Japan).sfc";
     a 512-byte copier header is removed).  Grow it to layout.romSize, filling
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
  * a pointer whose base bytes are neither oldTarget nor newTarget.  Such a
    pointer is skipped: something else (for example the ASM patch in src/,
    which repoints the title-screen strings at $C0:B397 and $C0:B529) has
    already changed it.

Warnings only: the base ROM is not the ROM the translation was made from
(normal when the base already has the ASM patch), and "uncertain" pointers
(byte-search matches in bank $C0) are listed; --skip-uncertain leaves them out.

--patch FILE.ips|FILE.bps also writes a patch against the clean ROM with
flips.exe (looked up in the repository root and on PATH).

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


def find_flips() -> str | None:
    for name in ("flips.exe", "flips"):
        p = os.path.join(ROOT, name)
        if os.path.isfile(p):
            return p
    return shutil.which("flips") or shutil.which("flips.exe")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1],
                                 formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__)
    ap.add_argument("json", help="translation file saved by the explorer")
    ap.add_argument("-o", "--out", default=os.path.join(ROOT, "patched.sfc"), help="output ROM (default: patched.sfc)")
    ap.add_argument("--base", default=CLEAN_ROM, help="ROM to start from (default: the clean ROM)")
    ap.add_argument("--clean", default=CLEAN_ROM, help="clean ROM for --patch (default: the clean ROM)")
    ap.add_argument("--patch", metavar="FILE", help="also write an .ips or .bps patch against the clean ROM (needs flips)")
    ap.add_argument("--clear-freed", action="store_true", help="fill the freed original script ranges with $FF")
    ap.add_argument("--skip-uncertain", action="store_true", help="do not write uncertain (bank $C0 search) pointers")
    ap.add_argument("--force", action="store_true", help="build even when checks fail")
    ap.add_argument("-v", "--verbose", action="store_true")
    args = ap.parse_args()

    with open(args.json, encoding="utf-8") as f:
        tr = json.load(f)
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
    want_md5 = (tr.get("rom") or {}).get("md5", "")
    if want_md5 and base_md5 != want_md5.lower():
        warnings.append(f"base ROM md5 {base_md5} is not the translation's ROM ({want_md5}); "
                        "expected if the base already has the ASM patch")

    rom_size = hexint(layout["romSize"]) if layout.get("romSize") else len(rom)
    if rom_size < len(rom):
        errors.append(f"layout romSize ${rom_size:X} is smaller than the base ROM (${len(rom):X})")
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

    if args.patch:
        flips = find_flips()
        if not flips:
            print("error: --patch needs flips.exe (not found in the repository root or on PATH)")
            return 1
        kind = "--bps" if args.patch.lower().endswith(".bps") else "--ips"
        r = subprocess.run([flips, "--create", kind, args.clean, args.out, args.patch], capture_output=True, text=True)
        print((r.stdout + r.stderr).strip() or f"wrote {args.patch}")
        if r.returncode != 0:
            return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
