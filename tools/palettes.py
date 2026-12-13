#!/usr/bin/env python3
"""
palettes.py - work out which colours each graphics tile in the ROM is drawn
with, so extract_tiles.py can rip sheets in their real colours.

Run on its own it prints how many tiles it found palettes for:
    python tools/palettes.py

Sources (README section 3.7), strongest first:
  1. Save states: every tile on a BG layer or in OAM is looked up in the
     ROM, and paired with the colours CGRAM gave it.
       saves/*.state       Snes9x states (BG registers and OAM are read from
                           the state); *.000-*.009 also accepted
       rom/*.zst           ZSNES states (layer layout given in ZST_LAYERS)
  2. Field maps: for each of the 60 maps, every metatile its area uses gives
     tile -> sub-palette, with the map's palette set and loading list
     (render_map.py).
  3. CONFIRMED_SPRITES: sprite sheets identified from save states (the party).

Each ROM tile gets a vote for each palette it was seen with; the most common
one wins.  A palette is stored as a tuple of RGB colours (4 for 2bpp, 16 for
4bpp), so it does not matter which palette set it came from.
"""

from __future__ import annotations

import glob
import gzip
import os
import sys
from collections import Counter, defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import extract_tiles as et  # noqa: E402

# Snes9x states: saves/*.state (renamed after what they show), plus any
# still under Snes9x's own names (*.000-*.009).
SAVES_GLOBS = [os.path.join(et.ROOT, "saves", "*.state"),
               os.path.join(et.ROOT, "saves", "*.[0-9][0-9][0-9]")]

# Graphics live in $0C0000-$157FFF (README 3.4).  Searching only there keeps
# chance matches out (small 2bpp tiles also occur inside code and text).
GFX_START, GFX_END = 0x0C0000, 0x158000

# ZSNES states don't keep the BG registers where we can read them reliably,
# so the layers are listed by hand: (tilemap, character base, bpp, map width
# in tiles).  Checked by rendering each layer.
ZST_LAYERS = {
    "AKA.ZST": [                       # map 1, item menu open
        (0xC000, 0x0000, 4, 64),       # BG1: objects drawn over the field
        (0xD000, 0x0000, 4, 64),       # BG2: the field (area map)
        (0xE000, 0x4000, 2, 32),       # BG3: item menu
    ],
    "Akazukin Cha Cha (J).zst": [      # file select (?)
        (0xC000, 0x0000, 4, 32),       # BG1: "CHA CHA" background
    ],
}
SPRITE_BASE = 0x8000                    # OAM tile 0 is at VRAM byte $8000

# Sprite sheets whose palette was confirmed from the Snes9x states
# (README 3.5): (start, end, CGRAM sub-palette).
CONFIRMED_SPRITES = [
    (0x0C0000, 0x0C6000, 8),     # Chacha
    (0x0C6000, 0x0CC000, 9),     # Shiine
    (0x0CC000, 0x0D0000, 10),    # Riiya
    (0x0D0000, 0x0D4000, 15),    # Riiya, wolf form
]

# Palettes assumed (not seen) for ranges where the save states only showed
# some tiles: (start, end, bpp, first CGRAM colour).  BG3 2bpp palette 0
# (CGRAM 0-3) is the window palette of the menus and rounded balloons.
ASSUMED = [
    (0x0E0000, 0x0E4000, 2, 0),  # UI: small font, icons, name plates, balloon frames
]
# Palette set used for CONFIRMED_SPRITES and for the dialogue text colours.
# Sub-palettes 0, 8, 9 and 10 are the same in nearly every map's set.
COMMON_PALSET = 4
TEXT_INK, TEXT_PAPER = 9, 11     # CGRAM colours of dialogue text (BG3 palette 2: 1 = ink, 3 = paper)

Palette = tuple  # tuple of (r, g, b)


def colours(cg: bytes, first: int, count: int) -> Palette:
    out = []
    for i in range(first, first + count):
        w = cg[2 * (i % 256)] | (cg[2 * (i % 256) + 1] << 8)
        r, g, b = w & 31, (w >> 5) & 31, (w >> 10) & 31
        out.append(((r << 3) | (r >> 2), (g << 3) | (g >> 2), (b << 3) | (b >> 2)))
    return tuple(out)


def palset(rom: bytes, n: int) -> bytes:
    at = et.PALSET_BASE + n * 0x200
    return rom[at:at + 0x200]


def text_colours(rom: bytes) -> list:
    """[ink, paper] for 1-bit font sheets (0 = ink in the font formats)."""
    cg = palset(rom, COMMON_PALSET)
    return [colours(cg, TEXT_INK, 1)[0], colours(cg, TEXT_PAPER, 1)[0]]


# ---------------------------------------------------------------------------
# Save states
# ---------------------------------------------------------------------------

class State:
    """VRAM, CGRAM, BG layers and sprites of one save state."""

    def __init__(self, name, vram, cgram, layers, sprites):
        self.name, self.vram, self.cgram = name, vram, cgram
        self.layers = layers        # [(tilemap, char base, bpp, tilemap entries, palette base)]
        self.sprites = sprites      # [(tile, palette 0-7, size in tiles: 1, 2, 4 or 8)]


def load_snes9x(path: str) -> State:
    data = gzip.open(path).read()
    if not data.startswith(b"#!s9xsnp:"):
        raise ValueError(f"{path}: not a Snes9x state")
    blocks, i = {}, data.index(b"\n") + 1
    while i < len(data):
        name, size = data[i:i + 3].decode(), int(data[i + 4:i + 10])
        blocks[name] = data[i + 11:i + 11 + size]
        i += 11 + size
    ppu, vram = blocks["PPU"], blocks["VRA"]
    be = lambda o: (ppu[o] << 8) | ppu[o + 1]                           # noqa: E731
    cgram = bytes(b for k in range(64, 64 + 512, 2) for b in (ppu[k + 1], ppu[k]))
    mode = ppu[58]
    bpps = {0: (2, 2, 2, 2), 1: (4, 4, 2), 2: (4, 4), 3: (8, 4), 4: (8, 2), 5: (4, 2), 6: (4,)}.get(mode, ())
    layers = []
    for n, bpp in enumerate(bpps):
        o = 14 + 11 * n                     # BG[n]: SCBase, HOfs, VOfs, BGSize, NameBase, SCSize
        scbase, namebase, scsize = be(o) * 2, be(o + 7) * 2, be(o + 9)
        entries = 1024 * (2 if scsize & 1 else 1) * (2 if scsize & 2 else 1)
        palbase = n * 32 if mode == 0 else 0
        layers.append((scbase, namebase, bpp, entries, palbase))
    # Raw OAM follows the decoded sprite table; find it by sprite 0's X/Y/tile.
    sprites = []
    # OBSEL size select (byte 1991: 0 in the field, 1 in battle) -> (small, large) in tiles.
    sizes = {0: (1, 2), 1: (1, 4), 2: (1, 8), 3: (2, 4), 4: (2, 8), 5: (4, 8)}.get(ppu[1991], (1, 2))
    obj = [ppu[576 + 11 * k:587 + 11 * k] for k in range(128)]
    raw = next((o for o in range(576 + 11 * 128, len(ppu) - 544)
                if ppu[o:o + 3] == bytes([obj[0][1], obj[0][3], obj[0][7]])
                and ppu[o + 3] & 0x0E == (obj[0][9] << 1)), None)
    for k, e in enumerate(obj):
        y, tile, pal = e[3], (e[6] << 8) | e[7], e[9]
        if y >= 0xE0 or (y == 0 and tile == 0):
            continue
        large = bool(raw is not None and (ppu[raw + 512 + k // 4] >> (2 * (k % 4) + 1)) & 1)
        sprites.append((tile, pal, sizes[large]))
    return State(os.path.basename(path), vram, cgram, layers, sprites)


def load_zst(path: str) -> State | None:
    layers = ZST_LAYERS.get(os.path.basename(path))
    if layers is None:
        return None
    data = open(path, "rb").read()
    return State(os.path.basename(path), data[et.ZST_VRAM:et.ZST_VRAM + 0x10000],
                 data[et.ZST_CGRAM:et.ZST_CGRAM + 512],
                 [(m, c, b, w * 32, 0) for m, c, b, w in layers], [])


def load_states() -> list[State]:
    states = []
    for p in sorted({f for g in SAVES_GLOBS for f in glob.glob(g)}):
        try:
            states.append(load_snes9x(p))
        except (OSError, ValueError, KeyError) as e:
            print(f"palettes: skipping {p}: {e}", file=sys.stderr)
    for p in sorted(glob.glob(os.path.join(et.ROOT, "rom", "*.zst")) + glob.glob(os.path.join(et.ROOT, "rom", "*.ZST"))):
        s = load_zst(p)
        if s and all(s.name != t.name for t in states):
            states.append(s)
    return states


# ---------------------------------------------------------------------------
# Building the table
# ---------------------------------------------------------------------------

class Finder:
    """Find where a VRAM tile came from in the ROM's graphics area."""

    def __init__(self, rom: bytes):
        self.gfx = rom[GFX_START:GFX_END]
        self.cache: dict[bytes, list[int]] = {}

    def __call__(self, tile: bytes) -> list[int]:
        if tile in self.cache:
            return self.cache[tile]
        hits = []
        # Plain tiles (solid colour, almost empty) are everywhere and say nothing.
        if len(set(tile)) > 2:
            align, at = len(tile), 0
            while len(hits) <= 8:
                at = self.gfx.find(tile, at)
                if at < 0:
                    break
                if at % align == 0:
                    hits.append(GFX_START + at)
                at += 1
        if len(hits) > 8:
            hits = []
        self.cache[tile] = hits
        return hits


def build(rom: bytes, states: list[State] | None = None, use_maps: bool = True) -> dict:
    """{(rom address, bpp): Palette} for every tile whose colours are known."""
    votes: dict[tuple, Counter] = defaultdict(Counter)
    find = Finder(rom)

    # 1. Save states.  Weight 4: what was actually on screen.
    for st in (load_states() if states is None else states):
        seen = set()
        for tmap, cbase, bpp, entries, palbase in st.layers:
            size = 8 * bpp
            for k in range(entries):
                w = st.vram[(tmap + 2 * k) & 0xFFFF] | (st.vram[(tmap + 2 * k + 1) & 0xFFFF] << 8)
                va = (cbase + (w & 0x3FF) * size) & 0xFFFF
                pal = colours(st.cgram, palbase + ((w >> 10) & 7) * (1 << bpp), 1 << bpp)
                seen.add((st.vram[va:va + size], bpp, pal))
        for tile, p, n in st.sprites:
            pal = colours(st.cgram, 128 + 16 * p, 16)
            for d in (r * 16 + c for r in range(n) for c in range(n)):
                va = (SPRITE_BASE + ((tile + d) & 0x1FF) * 32) & 0xFFFF
                seen.add((st.vram[va:va + 32], 4, pal))
        for data, bpp, pal in seen:
            for addr in find(data):
                votes[(addr, bpp)][pal] += 4

    # 2. Field maps.
    if use_maps:
        import render_map as rm
        for n in range(1, rm.MAP_COUNT + 1):
            info = rm.map_info(rom, n)
            cg = rom[info["palette"]:info["palette"] + 0x200]
            src = {}
            for k in range(rm.LOAD_RECORDS):
                r = info["loadlist"] + 9 * k
                size, s, d = rm.word_at(rom, r), rm.file_off(rm.long_at(rom, r + 2)), rm.word_at(rom, r + 5) * 2
                for i in range(0, size, 32):
                    src[(d + i) & 0xFFFF] = s + i
            mts = rm.metatiles(rom, info["tileset"])
            words = {w for m in set(rm.area_map(rom, info["area"])) for w in mts[m]}
            for w in words:
                addr = src.get((w & 0x3FF) * 32)
                if addr is not None:
                    votes[(addr, 4)][colours(cg, ((w >> 10) & 7) * 16, 16)] += 1

    # 3. Confirmed sprite sheets.  Weight 2.
    cg = palset(rom, COMMON_PALSET)
    for start, end, sub in CONFIRMED_SPRITES:
        pal = colours(cg, sub * 16, 16)
        for addr in range(start, end, 32):
            votes[(addr, 4)][pal] += 2

    # The UI (BG3, 2bpp) reuses the same glyph and frame tiles under several
    # sub-palettes: 0 for menus and rounded balloons, 1 (yellow) for spiky
    # balloons, 2-5 for battle names and HP, and so on.  A plain vote then
    # depends on which scenes happen to have the most save states (seven of
    # one battle), and neighbouring glyphs come out in different colours.  So
    # a 2bpp tile that was ever seen with the window palette gets that one.
    # Colour 0 is transparent; draw it as the window's backdrop in every
    # 2bpp palette so tiles don't sit on squares of different greys.
    # A tile seen only highlighted (pink) or in a spiky balloon (yellow), but
    # with window-palette tiles right before and after it, is a glyph of the
    # font and gets the window palette too.
    window = colours(cg, 0, 4)
    out = {}
    for key, c in votes.items():
        if key[1] != 2:
            out[key] = c.most_common(1)[0][0]
        elif window in c:
            out[key] = window
        else:
            out[key] = (window[0],) + tuple(c.most_common(1)[0][0][1:])
    for (addr, bpp), pal in list(out.items()):
        if bpp == 2 and pal != window and \
                out.get((addr - 16, 2)) == window and out.get((addr + 16, 2)) == window:
            out[(addr, bpp)] = window
    return out


def assign(table: dict, start: int, count: int, bpp: int, fill: int = 16, rom: bytes | None = None):
    """Palettes for `count` consecutive tiles from `start`: a list with a
    Palette or None per tile, and the number found directly, by gap filling,
    and by ASSUMED (only when `rom` is given).

    Gap filling: an unknown tile takes the palette of its neighbours if the
    nearest known tile before it and the nearest after it (each within `fill`
    tiles) agree, as happens inside one sprite or one tileset."""
    size = 8 * bpp
    pals = [table.get((start + i * size, bpp)) for i in range(count)]
    direct = sum(p is not None for p in pals)
    out = list(pals)
    last = None                      # (index, palette) of the last known tile
    nxt = [None] * count
    following = None
    for i in range(count - 1, -1, -1):
        nxt[i] = following
        if pals[i] is not None:
            following = (i, pals[i])
    for i in range(count):
        if pals[i] is not None:
            last = (i, pals[i])
        elif last and nxt[i] and last[1] == nxt[i][1] and i - last[0] <= fill and nxt[i][0] - i <= fill:
            out[i] = last[1]
    filled = sum(p is not None for p in out) - direct
    assumed = 0
    if rom is not None:
        cg = palset(rom, COMMON_PALSET)
        for a_start, a_end, a_bpp, first in ASSUMED:
            if a_bpp != bpp:
                continue
            pal = colours(cg, first, 1 << bpp)
            for i in range(count):
                if out[i] is None and a_start <= start + i * size < a_end:
                    out[i] = pal
                    assumed += 1
    return out, direct, filled, assumed


def main() -> int:
    rom = et.load_rom(et.DEFAULT_ROM)
    states = load_states()
    for s in states:
        print(f"state {s.name}: {len(s.layers)} BG layers, {len(s.sprites)} sprites")
    table = build(rom, states)
    by_bpp = Counter(b for _, b in table)
    print(f"palettes known for {len(table)} tiles: " + ", ".join(f"{n} at {b}bpp" for b, n in sorted(by_bpp.items())))
    for name, (s, n, fmt, cols, _) in et.PRESETS.items():
        if fmt in et.TILE_BYTES:
            bpp = et.BPP[fmt]
            _, d, f, a = assign(table, s, n // (8 * bpp), bpp, rom=rom)
            t = n // (8 * bpp)
            print(f"  {name:12} {100 * d / t:5.1f}% known, {100 * f / t:5.1f}% gap-filled, {100 * a / t:5.1f}% assumed")
    return 0


if __name__ == "__main__":
    sys.exit(main())
