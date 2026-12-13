#!/usr/bin/env python3
"""
bmp2font.py - convert a font BMP (res/) into the 1bpp 8x14 font binary
used by the translation patch (src/rsrc/*.BIN, inserted at ROM $158000).

Usage:
    python tools/bmp2font.py                       # check all known BMP -> BIN pairs
    python tools/bmp2font.py IN.BMP -o OUT.BIN     # convert
    python tools/bmp2font.py IN.BMP --check REF.BIN

Image layout (53x896 in the existing art)
-----------------------------------------
    6 columns of 8 px, 64 glyphs per column, 14 px per glyph, black = ink.
    column 0  glyphs $00-$3F  A-Z a-z 0-9 space space    } normal set
    column 1  glyphs $40-$7F  . , ; : ! ? " ' ~ @ ...    }
    column 2-3  glyphs $80-$FF   bold set
    column 4-5  glyphs $100-$17F small/italic set
    The glyph order is the translated encoding's (README 5.3).

Binary format
-------------
    14 bytes per glyph, glyph g at g*14, one byte per row, MSB = leftmost
    pixel, bits inverted (0 = ink, 1 = background).  Glyphs run down each
    column, so column l starts at l*896.

    This reproduces the 2006 converter that made the existing binaries exactly,
    including its off-by-one: it writes each glyph's rows at index j-1, so
    every glyph is shifted up one row and its last byte is row 0 of the next
    glyph.  The very last byte comes from the pixels to the right of column
    5 (x 48-55, row 895).  Ink is exact RGB(0,0,0), as in the old converter.

    The existing .BIN files are zero-padded to a multiple of 4096 bytes
    (the files were copied that way); the converter writes only the data
    unless --pad is given.
"""

from __future__ import annotations

import argparse
import os
import struct
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

GLYPH_H = 14
GLYPHS_PER_COL = 64
COL_BYTES = GLYPH_H * GLYPHS_PER_COL      # 896

# Known sources of the binaries in src/rsrc (only those that reproduce).
KNOWN_PAIRS = [
    ("res/FONTVFW2.BMP", "src/rsrc/FONTVFW.BIN", 6),
]

# Binaries with no matching source art in res/ (made from older art).
NO_SOURCE = ["src/rsrc/FONT8X14.BIN", "src/rsrc/FONT.BIN", "src/rsrc/FONTDATA.BIN"]


def load_bmp(path: str) -> tuple[int, int, list[list[bool]]]:
    """Return (width, height, ink[y][x]) for an uncompressed 1/4/8/24/32-bpp BMP."""
    d = open(path, "rb").read()
    if d[:2] != b"BM":
        raise ValueError(f"{path}: not a BMP")
    off, = struct.unpack_from("<I", d, 10)
    hdr_size, w, h, _planes, bpp, comp = struct.unpack_from("<IiiHHI", d, 14)
    if comp not in (0, 3) or bpp not in (1, 4, 8, 24, 32):
        raise ValueError(f"{path}: unsupported BMP ({bpp} bpp, compression {comp})")
    bottom_up = h > 0
    h = abs(h)
    stride = ((w * bpp + 31) // 32) * 4
    palette = []
    if bpp <= 8:
        n_colors, = struct.unpack_from("<I", d, 46)
        n_colors = n_colors or (1 << bpp)
        pal_at = 14 + hdr_size
        palette = [d[pal_at + 4 * i: pal_at + 4 * i + 3] for i in range(n_colors)]

    black = b"\x00\x00\x00"
    ink = []
    for y in range(h):
        row_at = off + (h - 1 - y if bottom_up else y) * stride
        r = d[row_at: row_at + stride]
        line = []
        for x in range(w):
            if bpp == 24:
                c = r[3 * x: 3 * x + 3]
            elif bpp == 32:
                c = r[4 * x: 4 * x + 3]
            elif bpp == 8:
                c = palette[r[x]]
            elif bpp == 4:
                c = palette[(r[x // 2] >> (4 * (1 - x % 2))) & 0x0F]
            else:
                c = palette[(r[x // 8] >> (7 - x % 8)) & 1]
            line.append(c == black)
        ink.append(line)
    return w, h, ink


def convert(path: str, columns: int = 6) -> bytes:
    w, h, ink = load_bmp(path)
    if h < COL_BYTES:
        raise ValueError(f"{path}: image is {h} px tall, need {COL_BYTES}")

    def row_byte(x0: int, y: int) -> int:
        b = 0xFF
        for i in range(8):
            x = x0 + i
            if 0 <= x < w and ink[y][x]:
                b &= ~(0x80 >> i)
        return b

    out = bytearray(columns * COL_BYTES)
    for l in range(columns):
        for k in range(GLYPHS_PER_COL):
            base = k * GLYPH_H + l * COL_BYTES
            # Same order as the old converter: the 8 px to the right of the
            # column first, at j ...
            for j in range(GLYPH_H):
                out[base + j] = row_byte(l * 8 + 8, j + k * GLYPH_H)
            # ... then the column itself at j - 1 (index -1 is skipped).
            for j in range(GLYPH_H):
                if base + j - 1 >= 0:
                    out[base + j - 1] = row_byte(l * 8, j + k * GLYPH_H)
    return bytes(out)


def compare(data: bytes, ref_path: str) -> bool:
    ref = open(ref_path, "rb").read()
    n = len(data)
    head_ok = ref[:n] == data
    tail = ref[n:]
    tail_zero = all(b == 0 for b in tail)
    if head_ok and tail_zero:
        pad = f" + {len(tail)} bytes zero padding" if tail else ""
        print(f"  MATCH  {os.path.relpath(ref_path, ROOT)}: {n} bytes identical{pad}")
        return True
    if not head_ok:
        diffs = [i for i in range(min(n, len(ref))) if ref[i] != data[i]]
        glyphs = sorted({i // GLYPH_H for i in diffs})
        print(f"  DIFFER {os.path.relpath(ref_path, ROOT)}: {len(diffs)} bytes in "
              f"{len(glyphs)} glyphs (first at byte {diffs[0]:#x})" if diffs else
              f"  DIFFER {os.path.relpath(ref_path, ROOT)}: reference is shorter ({len(ref)} bytes)")
    else:
        print(f"  DIFFER {os.path.relpath(ref_path, ROOT)}: data matches but "
              f"{sum(1 for b in tail if b)} non-zero bytes follow it")
    return False


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1],
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("bmp", nargs="?", help="font image; omit to check all known pairs")
    ap.add_argument("-o", "--out", help="write the binary here")
    ap.add_argument("--check", metavar="REF", help="compare with an existing binary")
    ap.add_argument("--columns", type=int, default=6, help="8 px glyph columns (default 6)")
    ap.add_argument("--pad", type=int, default=0, metavar="N",
                    help="zero-pad the output to a multiple of N bytes (4096 = like the originals)")
    args = ap.parse_args()

    if not args.bmp:
        ok = True
        for src, ref, cols in KNOWN_PAIRS:
            print(f"{src} -> {ref}")
            ok &= compare(convert(os.path.join(ROOT, src), cols), os.path.join(ROOT, ref))
        for ref in NO_SOURCE:
            print(f"{ref}: no source image in res/ (made from older art); not checked")
        return 0 if ok else 1

    data = convert(args.bmp, args.columns)
    if args.out:
        out = data
        if args.pad:
            out += bytes(-len(out) % args.pad)
        with open(args.out, "wb") as f:
            f.write(out)
        print(f"wrote {len(out)} bytes ({len(data) // GLYPH_H} glyphs) -> {args.out}")
    if args.check:
        return 0 if compare(data, args.check) else 1
    if not args.out:
        print(f"{len(data)} bytes ({len(data) // GLYPH_H} glyphs); use -o to write or --check to compare")
    return 0


if __name__ == "__main__":
    sys.exit(main())
