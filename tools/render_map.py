#!/usr/bin/env python3
"""
render_map.py - render Akazukin Chacha field maps to PNG, with the game's
own graphics and palettes, straight from the ROM.

Usage:
    python tools/render_map.py 1                 # map 1
    python tools/render_map.py 1 5 12 -o DIR     # several maps
    python tools/render_map.py --all             # every map (one PNG per distinct area/graphics combination)
    python tools/render_map.py --list            # show the map table
    python tools/render_map.py 1 --full          # whole 256x128 area, not cropped

How a map is put together (README section 3.6)
-----------------------------------------------
    map table $C7:0000 (9 bytes per map, index = map number - 1):
        +0 word  offset in bank $C7 of the map's graphics-loading list
        +2 word  area   (1-8): which area map to use       -> RAM $0322
        +4 word  tileset (1-8): which metatile table to use -> RAM $0324
        +6 long  palette set ($D5:xxxx, 512 bytes)
    graphics-loading list: 18 x 9 bytes = size, ROM source (long),
        VRAM word address, unknown word.  Applied in order it gives the
        map's VRAM (BG tiles from VRAM $0000, 4bpp).
    tileset table $C0:4D11 (8 bytes per tileset): metatile table pointer,
        then a second pointer ($D7:5600 + $400 * n; per-metatile data?).
        A metatile is 4 tilemap words: top-left, top-right, bottom-left,
        bottom-right (tile number 10 bits, palette bits 10-12, H flip
        bit 14, V flip bit 15).
    area table $C0:4CF1 (4 bytes per area): pointer to the area map:
        256 x 128 metatile numbers, 9 bits each, packed most significant
        bit first ($9000 bytes).  Unpacked by $C0:90B8 into $7F:0000.
"""

from __future__ import annotations

import argparse
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import extract_tiles as et  # noqa: E402  (PNG writer, tile decoder, palettes)

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
DEFAULT_OUT = os.path.join(ROOT, "gfx", "maps")

MAP_TABLE = 0x070000
MAP_COUNT = 60
TILESET_TABLE = 0x004D11
AREA_TABLE = 0x004CF1
AREA_W, AREA_H = 256, 128
LOAD_RECORDS = 18


def long_at(rom: bytes, at: int) -> int:
    return rom[at] | (rom[at + 1] << 8) | (rom[at + 2] << 16)


def word_at(rom: bytes, at: int) -> int:
    return rom[at] | (rom[at + 1] << 8)


def file_off(cpu: int) -> int:
    return cpu & 0x3FFFFF


def map_info(rom: bytes, n: int) -> dict:
    rec = MAP_TABLE + (n - 1) * 9
    return {
        "map": n,
        "loadlist": MAP_TABLE + word_at(rom, rec),
        "area": word_at(rom, rec + 2),
        "tileset": word_at(rom, rec + 4),
        "palette": file_off(long_at(rom, rec + 6)),
    }


def build_vram(rom: bytes, loadlist: int) -> bytes:
    vram = bytearray(0x10000)
    for k in range(LOAD_RECORDS):
        r = loadlist + 9 * k
        size = word_at(rom, r)
        src = file_off(long_at(rom, r + 2))
        dst = word_at(rom, r + 5) * 2
        if size and dst + size <= 0x10000:
            vram[dst:dst + size] = rom[src:src + size]
    return bytes(vram)


def metatiles(rom: bytes, tileset: int) -> list[tuple[int, int, int, int]]:
    base = file_off(long_at(rom, TILESET_TABLE + (tileset - 1) * 8))
    return [tuple(word_at(rom, base + 8 * i + 2 * k) for k in range(4)) for i in range(512)]


def area_map(rom: bytes, area: int) -> list[int]:
    src = file_off(long_at(rom, AREA_TABLE + (area - 1) * 4))
    data = rom[src:src + AREA_W * AREA_H * 9 // 8]
    bits = int.from_bytes(data, "big")
    nbits = len(data) * 8
    return [(bits >> (nbits - 9 * (k + 1))) & 0x1FF for k in range(AREA_W * AREA_H)]


def render(rom: bytes, info: dict, full: bool) -> tuple[list[bytearray], list, tuple]:
    vram = build_vram(rom, info["loadlist"])
    tiles = et.decode_planar(vram[:0x8000], 4)               # 1024 BG tiles at VRAM $0000
    mts = metatiles(rom, info["tileset"])
    amap = area_map(rom, info["area"])

    # 16x16 pixel block per metatile, as rows of palette indices (pal*16 + colour)
    cache: dict[int, list[bytes]] = {}

    def tile_rows(w: int) -> list[list[int]]:
        t = tiles[w & 0x3FF]
        pal = ((w >> 10) & 7) * 16
        rows = [[pal + p if p else 0 for p in row] for row in t]
        if w & 0x4000:
            rows = [row[::-1] for row in rows]
        if w & 0x8000:
            rows = rows[::-1]
        return rows

    def block(m: int) -> list[bytes]:
        if m not in cache:
            tl, tr, bl, br = (tile_rows(w) for w in mts[m])
            cache[m] = [bytes(a + b) for a, b in zip(tl + bl, tr + br)]
        return cache[m]

    if full:
        x0, y0, x1, y1 = 0, 0, AREA_W - 1, AREA_H - 1
    else:
        used = [i for i, m in enumerate(amap) if m]
        if not used:
            x0 = y0 = 0; x1 = AREA_W - 1; y1 = AREA_H - 1
        else:
            xs = [i % AREA_W for i in used]
            x0, x1 = min(xs), max(xs)
            y0, y1 = used[0] // AREA_W, used[-1] // AREA_W

    img = []
    for my in range(y0, y1 + 1):
        blocks = [block(amap[my * AREA_W + mx]) for mx in range(x0, x1 + 1)]
        for py in range(16):
            img.append(bytearray(b"".join(b[py] for b in blocks)))

    cg = rom[info["palette"]:info["palette"] + 0x200]
    palette = et.cgram_palette(cg, 7, 0)[:128]               # 8 BG sub-palettes x 16 colours
    return img, palette, (x0, y0, x1, y1)


def write_png(path: str, img: list[bytearray], palette: list, zoom: int) -> None:
    if zoom > 1:
        img = [bytearray(p for p in row for _ in range(zoom)) for row in img for _ in range(zoom)]
    et.write_png(path, img, palette)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1],
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("maps", nargs="*", type=int, help="map numbers 1-60")
    ap.add_argument("--rom", default=et.DEFAULT_ROM)
    ap.add_argument("-o", "--out", default=DEFAULT_OUT)
    ap.add_argument("--all", action="store_true", help="render every distinct map")
    ap.add_argument("--list", action="store_true", help="print the map table")
    ap.add_argument("--full", action="store_true", help="whole area, not cropped to the used part")
    ap.add_argument("--zoom", type=int, default=1)
    args = ap.parse_args()

    rom = et.load_rom(args.rom)
    infos = [map_info(rom, n) for n in range(1, MAP_COUNT + 1)]

    if args.list:
        for i in infos:
            print(f"map {i['map']:2d}: area {i['area']}  tileset {i['tileset']}  "
                  f"palette ${i['palette'] + 0xC00000:06X} (set {(i['palette'] - et.PALSET_BASE) // 0x200:2d})  "
                  f"load list $C7:{i['loadlist'] & 0xFFFF:04X}")
        return 0

    todo = args.maps
    if args.all:
        # Maps that share area, tileset, palette and graphics render identically.
        seen = {}
        for i in infos:
            key = (i["area"], i["tileset"], i["palette"],
                   rom[i["loadlist"]:i["loadlist"] + 9 * LOAD_RECORDS])
            seen.setdefault(key, []).append(i["map"])
        todo = [maps[0] for maps in seen.values()]
        same = {maps[0]: maps for maps in seen.values()}
    else:
        same = {}
    if not todo:
        ap.print_help()
        return 1

    os.makedirs(args.out, exist_ok=True)
    for n in todo:
        if not 1 <= n <= MAP_COUNT:
            ap.error(f"map number must be 1-{MAP_COUNT}")
        info = infos[n - 1]
        img, palette, (x0, y0, x1, y1) = render(rom, info, args.full)
        name = f"map{n:02d}_area{info['area']}_ts{info['tileset']}.png"
        path = os.path.join(args.out, name)
        write_png(path, img, palette, args.zoom)
        extra = f"  (also maps {', '.join(map(str, same[n][1:]))})" if len(same.get(n, [])) > 1 else ""
        print(f"map {n:2d}: metatiles x {x0}-{x1}, y {y0}-{y1} -> {et.rel(path)}{extra}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
