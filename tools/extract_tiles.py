#!/usr/bin/env python3
"""
extract_tiles.py - rip graphics tiles from the Akazukin Chacha ROM (or from
the VRAM of a ZSNES save state) to PNG.  No third-party modules needed.

Usage:
    python tools/extract_tiles.py --list                       # show presets
    python tools/extract_tiles.py PRESET [PRESET ...]          # rip presets
    python tools/extract_tiles.py --all                        # rip every preset
    python tools/extract_tiles.py --start 0xE0000 --length 0x2000 --format 2bpp
    python tools/extract_tiles.py --scan 4bpp                  # whole ROM, one PNG per bank
    python tools/extract_tiles.py --vram rom/AKA.ZST --format 4bpp

Common options:
    --rom FILE        ROM (default: "Akazukin Chacha (Japan).sfc")
    -o DIR            output folder (default: gfx/extracted)
    --cols N          tiles per row (default 16)
    --zoom N          scale the PNG up N times (default 1)
    --palset N        take colours from ROM palette set N (0-63, $150000+N*$200) ...
    --zst FILE        ... or from this ZSNES save state's CGRAM ...
    --palette N       ... using sub-palette N (16 colours each for 4bpp,
                      4 colours each for 2bpp; 0-7 BG, 8-15 sprites).
    --gray            grayscale.
    Without --palset/--zst/--gray, ROM sheets use the *known palettes*:
    each tile gets the colours the game draws it with, as found in the field
    maps and save states (tools/palettes.py, README 3.7).  Tiles with no known
    palette stay grayscale.  The fonts are drawn in the dialogue text colours.

Formats
-------
    1bpp, 2bpp, 3bpp, 4bpp, 8bpp   SNES planar 8x8 tiles (8/16/24/32/64 bytes)
    font8x14     translated font: 14 bytes per 8x14 glyph, 1 bit/pixel,
                 inverted (0 = ink), glyphs laid out in columns of 64
    font16x14    original Japanese font: 28 bytes per 16x14 glyph, 14 rows of
                 2 bytes (left 8 px, right 8 px), inverted (0 = ink)
"""

from __future__ import annotations

import argparse
import os
import struct
import sys
import zlib

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
DEFAULT_ROM = os.path.join(ROOT, "Akazukin Chacha (Japan).sfc")
DEFAULT_OUT = os.path.join(ROOT, "gfx", "extracted")

ZST_CGRAM = 0x618        # ZSNES v0.6 save state: 512 bytes of CGRAM
ZST_VRAM = 0x20C13       # 64 KB of VRAM

# Palettes in the ROM: 64 full CGRAM images of 512 bytes (256 colours) each.
# README section 3.5.
PALSET_BASE = 0x150000
PALSET_COUNT = 64

TILE_BYTES = {"1bpp": 8, "2bpp": 16, "3bpp": 24, "4bpp": 32, "8bpp": 64}
BPP = {"1bpp": 1, "2bpp": 2, "3bpp": 3, "4bpp": 4, "8bpp": 8, "font8x14": 1, "font16x14": 1}

# name: (start, length, format, cols, description)
PRESETS = {
    # --- found by scanning the ROM (README section 3.4); (?) = guessed content ---
    "font_jp":    (0x158000, 0x7000, "font16x14", 16,
                   "Original 16x14 dialogue font: kana (normal/bold/lazy), then kanji from glyph $280"),
    "ui_2bpp":    (0x0E0000, 0x4000, "2bpp", 32,
                   "Menu/UI: small 8x8 font (SMALL.TBL), icons, name plates - has text to translate"),
    "sprites_0c": (0x0C0000, 0x10000, "4bpp", 32, "Sprite tiles (characters)"),
    "sprites_0d": (0x0D0000, 0x10000, "4bpp", 32, "Sprite tiles (characters)"),
    "pics_0e":    (0x0E4000, 0xC000, "4bpp", 32, "Large pictures (?)"),
    "pics_0f":    (0x0F0000, 0x10000, "4bpp", 32, "Large pictures / portraits (?)"),
    "bg_10":      (0x100000, 0x10000, "4bpp", 32, "Background tilesets"),
    "bg_11":      (0x110000, 0x10000, "4bpp", 32, "Background tilesets"),
    "bg_12":      (0x120000, 0x10000, "4bpp", 32, "Background tilesets, battle backgrounds, bosses/enemies drawn on BG1 in battle"),
    "sprites_13": (0x130000, 0x10000, "4bpp", 32, "Sprite tiles (enemies/objects?)"),
    "sprites_14": (0x140000, 0x10000, "4bpp", 32, "Enemies (?) and battle background pieces"),
}


# ---------------------------------------------------------------------------
# Decoding
# ---------------------------------------------------------------------------

def decode_planar(data: bytes, bpp: int) -> list[list[list[int]]]:
    """SNES planar tiles -> list of 8x8 pixel grids (values 0..2^bpp-1)."""
    size = 8 * bpp
    tiles = []
    for t in range(len(data) // size):
        tb = data[t * size:(t + 1) * size]
        grid = []
        for y in range(8):
            row = []
            for x in range(8):
                bit = 7 - x
                v = 0
                for p in range(bpp):
                    # planes are stored in pairs: (0,1) rows interleaved, then (2,3), ...
                    pair, odd = divmod(p, 2)
                    if bpp == 3 and p == 2:
                        byte = tb[16 + y]                    # 3bpp: plane 2 is 8 plain bytes
                    else:
                        byte = tb[pair * 16 + y * 2 + odd]
                    v |= ((byte >> bit) & 1) << p
                row.append(v)
            grid.append(row)
        tiles.append(grid)
    return tiles


def decode_font8x14(data: bytes) -> list[list[list[int]]]:
    glyphs = []
    for g in range(len(data) // 14):
        gb = data[g * 14:(g + 1) * 14]
        glyphs.append([[0 if (gb[y] >> (7 - x)) & 1 else 1 for x in range(8)] for y in range(14)])
    return glyphs


def decode_font16x14(data: bytes) -> list[list[list[int]]]:
    """Original font: 28 bytes per glyph = 14 rows of 2 bytes (left 8 px,
    right 8 px), inverted (0 = ink)."""
    glyphs = []
    for g in range(len(data) // 28):
        gb = data[g * 28:(g + 1) * 28]
        glyphs.append([[0 if (gb[2 * y + (x >> 3)] >> (7 - (x & 7))) & 1 else 1
                        for x in range(16)] for y in range(14)])
    return glyphs


def decode(data: bytes, fmt: str) -> list[list[list[int]]]:
    if fmt in TILE_BYTES:
        return decode_planar(data, BPP[fmt])
    if fmt == "font8x14":
        return decode_font8x14(data)
    if fmt == "font16x14":
        return decode_font16x14(data)
    raise ValueError(f"unknown format {fmt}")


# ---------------------------------------------------------------------------
# Palettes and PNG output
# ---------------------------------------------------------------------------

def grayscale(bpp: int) -> list[tuple[int, int, int]]:
    n = 1 << bpp
    if bpp == 1:
        return [(255, 255, 255), (0, 0, 0)]          # 1 = ink
    return [(round(255 * i / (n - 1)),) * 3 for i in range(n)]


def cgram_palette(cg: bytes, bpp: int, index: int) -> list[tuple[int, int, int]]:
    """Colours of sub-palette `index` (2^bpp colours each) from a 512-byte CGRAM image."""
    n = 1 << bpp
    start = index * n
    pal = []
    for i in range(start, start + n):
        w = cg[2 * (i % 256)] | (cg[2 * (i % 256) + 1] << 8)
        r, g, b = w & 31, (w >> 5) & 31, (w >> 10) & 31
        pal.append(((r << 3) | (r >> 2), (g << 3) | (g >> 2), (b << 3) | (b >> 2)))
    return pal


def zst_palette(path: str, bpp: int, index: int) -> list[tuple[int, int, int]]:
    return cgram_palette(open(path, "rb").read()[ZST_CGRAM:ZST_CGRAM + 512], bpp, index)


def rom_palette(rom: bytes, palset: int, bpp: int, index: int) -> list[tuple[int, int, int]]:
    if not 0 <= palset < PALSET_COUNT:
        raise ValueError(f"palette set must be 0-{PALSET_COUNT - 1}")
    at = PALSET_BASE + palset * 0x200
    return cgram_palette(rom[at:at + 0x200], bpp, index)


def write_png_rgb(path: str, pixels: list[list[tuple[int, int, int]]]) -> None:
    """Truecolour PNG (for sheets where every tile has its own palette)."""
    h, w = len(pixels), len(pixels[0])
    raw = b"".join(b"\x00" + bytes(c for px in row for c in px) for row in pixels)

    def chunk(kind: bytes, body: bytes) -> bytes:
        return (struct.pack(">I", len(body)) + kind + body
                + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF))

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n"
                + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9))
                + chunk(b"IEND", b""))


def write_png(path: str, pixels: list[list[int]], palette: list[tuple[int, int, int]]) -> None:
    h, w = len(pixels), len(pixels[0])
    raw = b"".join(b"\x00" + bytes(row) for row in pixels)

    def chunk(kind: bytes, body: bytes) -> bytes:
        return (struct.pack(">I", len(body)) + kind + body
                + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF))

    pal = palette + [(0, 0, 0)] * (256 - len(palette))
    png = (b"\x89PNG\r\n\x1a\n"
           + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 3, 0, 0, 0))
           + chunk(b"PLTE", b"".join(bytes(c) for c in pal[:max(len(palette), 1)]))
           + chunk(b"IDAT", zlib.compress(raw, 9))
           + chunk(b"IEND", b""))
    with open(path, "wb") as f:
        f.write(png)


def sheet(tiles: list[list[list[int]]], cols: int, zoom: int, fmt: str) -> list[list[int]]:
    """Arrange tiles in rows of `cols`.  font8x14 glyphs are arranged in columns
    of 64 (the order of the font art), everything else row by row."""
    th, tw = len(tiles[0]), len(tiles[0][0])
    n = len(tiles)
    if fmt == "font8x14":
        cols = (n + 63) // 64
        order = lambda i: (i % 64, i // 64)                       # (row, col)
        rows = min(n, 64)
    else:
        order = lambda i: divmod(i, cols)
        rows = (n + cols - 1) // cols
    gap = 1 if fmt.startswith("font") else 0
    W, H = cols * (tw + gap), rows * (th + gap)
    bg = 0
    img = [[bg] * W for _ in range(H)]
    for i, t in enumerate(tiles):
        r, c = order(i)
        for y in range(th):
            img[r * (th + gap) + y][c * (tw + gap):c * (tw + gap) + tw] = t[y]
    if zoom > 1:
        img = [[p for p in row for _ in range(zoom)] for row in img for _ in range(zoom)]
    return img


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------

def load_rom(path: str) -> bytes:
    data = open(path, "rb").read()
    if len(data) % 0x8000 == 0x200:
        data = data[0x200:]
    return data


def rip(data: bytes, fmt: str, cols: int, zoom: int, palette, out_path: str) -> int:
    tiles = decode(data, fmt)
    if not tiles:
        raise ValueError("range is shorter than one tile")
    write_png(out_path, sheet(tiles, cols, zoom, fmt), palette)
    return len(tiles)


def rip_known(data: bytes, fmt: str, cols: int, zoom: int, pals: list, out_path: str) -> int:
    """Like rip(), but every tile has its own palette (None = grayscale)."""
    tiles = decode(data, fmt)
    if not tiles:
        raise ValueError("range is shorter than one tile")
    gray = grayscale(BPP[fmt])
    rows = (len(tiles) + cols - 1) // cols
    img = [[(0, 0, 0)] * (cols * 8) for _ in range(rows * 8)]
    for i, t in enumerate(tiles):
        r, c = divmod(i, cols)
        pal = pals[i] or gray
        for y in range(8):
            img[r * 8 + y][c * 8:c * 8 + 8] = [pal[p] for p in t[y]]
    if zoom > 1:
        img = [[p for p in row for _ in range(zoom)] for row in img for _ in range(zoom)]
    write_png_rgb(out_path, img)
    return len(tiles)


def rel(path: str) -> str:
    try:
        return os.path.relpath(path, ROOT)
    except ValueError:
        return path


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1],
                                 formatter_class=argparse.RawDescriptionHelpFormatter,
                                 epilog=__doc__.split("\n", 2)[2])
    ap.add_argument("presets", nargs="*", help="preset names (see --list)")
    ap.add_argument("--rom", default=DEFAULT_ROM)
    ap.add_argument("-o", "--out", default=DEFAULT_OUT)
    ap.add_argument("--list", action="store_true")
    ap.add_argument("--all", action="store_true")
    ap.add_argument("--start", type=lambda s: int(s, 0))
    ap.add_argument("--length", type=lambda s: int(s, 0), default=0x2000)
    ap.add_argument("--format", default="4bpp", choices=sorted(BPP))
    ap.add_argument("--scan", metavar="FORMAT", choices=sorted(TILE_BYTES),
                    help="dump the whole ROM in this format, one PNG per 64 KB bank")
    ap.add_argument("--vram", metavar="ZST", help="dump the 64 KB VRAM of a ZSNES save state")
    ap.add_argument("--cols", type=int, default=16)
    ap.add_argument("--zoom", type=int, default=1)
    ap.add_argument("--zst", help="ZSNES save state to take the palette from")
    ap.add_argument("--palset", type=int, metavar="N",
                    help=f"take the palette from ROM palette set N (0-{PALSET_COUNT - 1}, at $150000 + N*$200)")
    ap.add_argument("--palette", type=int, default=0)
    ap.add_argument("--gray", action="store_true", help="grayscale instead of the known palettes")
    args = ap.parse_args()

    if args.list:
        for name, (s, n, fmt, cols, desc) in PRESETS.items():
            print(f"{name:12} ${s:06X}-${s + n - 1:06X} {fmt:10} {desc}")
        return 0

    os.makedirs(args.out, exist_ok=True)

    explicit = args.gray or args.palset is not None or args.zst
    known = None            # palettes.build() result, made on first use

    def palette_for(fmt: str):
        bpp = BPP[fmt]
        if args.palset is not None and fmt in TILE_BYTES:
            return rom_palette(load_rom(args.rom), args.palset, bpp, args.palette)
        if args.zst and fmt in TILE_BYTES:
            return zst_palette(args.zst, bpp, args.palette)
        if not explicit and fmt.startswith("font"):
            import palettes
            return palettes.text_colours(load_rom(args.rom))
        return grayscale(bpp)

    jobs = []   # (data, fmt, cols, filename, ROM offset or None)
    if args.vram:
        vram = open(args.vram, "rb").read()[ZST_VRAM:ZST_VRAM + 0x10000]
        base = os.path.splitext(os.path.basename(args.vram))[0]
        jobs.append((vram, args.format, args.cols, f"vram_{base}_{args.format}.png", None))
    else:
        rom = load_rom(args.rom)
        names = list(PRESETS) if args.all else args.presets
        for name in names:
            if name not in PRESETS:
                ap.error(f"unknown preset {name!r} (see --list)")
            s, n, fmt, cols, _ = PRESETS[name]
            jobs.append((rom[s:s + n], fmt, cols, f"{name}.png", s))
        if args.start is not None:
            s = args.start
            jobs.append((rom[s:s + args.length], args.format, args.cols,
                         f"rom_{s:06X}_{args.length:X}_{args.format}.png", s))
        if args.scan:
            for bank in range(0, len(rom), 0x10000):
                jobs.append((rom[bank:bank + 0x10000], args.scan, 32,
                             f"scan_{args.scan}_{bank:06X}.png", bank))

    if not jobs:
        ap.print_help()
        return 1

    for data, fmt, cols, fname, start in jobs:
        out_path = os.path.join(args.out, fname)
        if not explicit and start is not None and fmt in TILE_BYTES:
            import palettes
            if known is None:
                print("working out palettes from the maps and save states ...")
                known = palettes.build(load_rom(args.rom))
            bpp = BPP[fmt]
            pals, direct, filled, assumed = palettes.assign(known, start, len(data) // TILE_BYTES[fmt], bpp,
                                                            rom=load_rom(args.rom))
            n = rip_known(data, fmt, cols, args.zoom, pals, out_path)
            print(f"{n:6d} tiles ({fmt}) -> {rel(out_path)}   palettes: {100 * direct / n:.0f}% known, "
                  f"{100 * filled / n:.0f}% gap-filled, {100 * assumed / n:.0f}% assumed")
        else:
            n = rip(data, fmt, cols, args.zoom, palette_for(fmt), out_path)
            print(f"{n:6d} tiles ({fmt}) -> {rel(out_path)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
