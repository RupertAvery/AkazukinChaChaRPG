# Akazukin Chacha RPG: English Translation Patch

A fan translation of the Super Famicom game **Akazukin Chacha** (赤ずきんチャチャ, Tomy, 1995).
The original hack dates from 2006 and was built with x816. The ASM has
since been ported to **ca65/ld65** (commit `44cb840`), part of
[cc65](https://github.com/oliverschmidt/cc65); see §10 for where to get it.

This document collects what is known about the ROM so far: its layout, RAM usage, the text
encoding and script format, and where the script and its pointers are. It was put together from
`src/`, `tables/`, `docs/`, `translations/`, the 2006 tools, and checks against the ROM.
Anything marked *(?)* is a guess or comes from a note that was never confirmed.

---

## 1. Repository layout

| Path | Contents |
|---|---|
| `src/` | ca65 patch source. `TRANS.ASM` is the main file; it includes `DICT.ASM`, `AUTOWRAP.ASM`, `VFW.ASM`, `IPS_HI.INC`. `IPS_LO.INC` and `SMC.INC` are left over from the x816 version. |
| `src/rsrc/` | Prebuilt font binaries: `FONTVFW.BIN` (variable-width, used by default), `FONT8X14.BIN`, `FONT.BIN`, `FONTDATA.BIN`. |
| `tables/` | TBL files for the original Japanese encoding and for the hacked English encoding (see §5). |
| `res/` | Font artwork (`MAINFONT.BMP/PSD`, `FONTVFW*.BMP/PSD`, `mainfont 8x16.bmp`) used to build the font binaries. |
| `tools/` | Python tools: script extractor and translation checker (§6.4–6.5), inserter (§10), font converter (§4), tile, palette and map tools (§3.4–3.7). |
| `script/` | Japanese script dumps. `SCRIPT1-4.TXT` and `script*_unicode.txt` are UTF-16LE; `*.acc` are working copies. |
| `translations/` | Early English (and one Tagalog) drafts in the 2006 insertion format (see §6.3). |
| `docs/` | Research notes (`ROM.TXT`, `RAM.TXT`, `CODE.txt`, `KEWL.CSV`, `dictionary.txt`, `Kanjifying.txt`, trace logs), plus general SNES reference docs. |
| `rom/` | Working ROMs, save states, SRAM, emulator usage logs, and older copies of `ROM.TXT` and `RAM.TXT`. |
| `saves/` | Snes9x save states of the clean ROM, named after what they show (`*.state`, see below). Used by `tools/palettes.py` (§3.7). |
| `AkazukinChaChaExplorer/` | WPF explorer and translation editor (.NET 8): script banks with balloon previews in the English or Japanese font, tile sheets, maps. Saves translations as JSON with the new offsets and pointer changes. Everything it knows about the game is in its `Config/*.json`. See its `README.md`. |
| `gfx/` | Output of the Python tools: `gfx/extracted/` (tile sheets), `gfx/maps/` (rendered maps). |
| `bin/` | 2006-era Windows toolchain: x816, IPS.EXE, Snes9x, ZSNES, bsnes, SNESEDIT, TLP, BGMAPPER, Lunar Address. |
| `trans.cfg`, `COMPILE.BAT` | ld65 linker config and build script (§10). The build writes `obj/`, `patch.ips` (code patch), `code.sfc` (clean ROM + code patch) and `patched.sfc` (with the translation). |

### ROM files

| File | MD5 | Notes |
|---|---|---|
| `Akazukin Chacha (Japan).sfc`, `Akazukin Cha Cha (J).smc` | `0d3e54c3867bdf7af482bb0a991583d7` | Clean original. Headerless, 1,572,864 bytes. |
| `AKA.SMC`, `rom/AKA.SMC` | `77fda471…` | The 2006 working ROM with the old patch, font, partial script and graphics edits applied. |
| `AKABAK.SMC` | `c631023e…` | A backup of a working ROM. |

### Save states (`saves/`)

Snes9x states (format in §3.5), renamed from Snes9x's `.000`–`.009` after what they show:

| File | Map | Shows |
|---|---|---|
| `title-screen.state` | — | Title screen |
| `chapter1-title-card.state` | 1 | 第1話 balloon on the stage, party in the spotlight |
| `chapter1-subtitle-balloon.state` | 1 | Chapter subtitle balloon (カーニバルは大さわぎ!!) |
| `map01-house-round-balloon.state` | 1 | House interior, rounded balloon (リーヤが来たぞっ!), wolf-form Riiya |
| `map01-house-spiky-balloon.state` | 1 | House interior, spiky balloon (犬じゃねえぞっ) |
| `map47-field-party.state` | 47 | Field: party in a room by a ladder |
| `item-menu.state` | 2 | Item menu (どうぐ) |
| `magic-menu-chacha.state` | 46 | Magic menu, Chacha: spell list and stats |
| `magic-menu-shiine.state` | 46 | Magic menu, Shiine |
| `magic-menu-riiya.state` | 46 | Magic menu, Riiya (リーヤは まほうを つかいません) |
| `map03-village-tent-queue.state` | 3 | Field: village, NPCs queueing at a tent |
| `map04-curtain-corridor.state` | 4 | Field: corridor between curtains |
| `battle-boss-balloon.state` | (3) | Battle against a boss, spiky balloon (手かげんなんか しないんだ もーん) |
| `battle-command-ring.state` | (3) | Same battle, command ring (M/F/G/i) open |
| `battle-command-ring-wolf.state` | (3) | Same battle, command ring, Riiya in wolf form |
| `battle-ice-spell.state` | (3) | Same battle, ice spell hitting the boss |
| `battle-fire-pillar.state` | (3) | Same battle, pillar of fire on the boss |
| `battle-light-pillar.state` | (3) | Same battle, purple and white light effect over the screen |
| `battle-spell-glow.state` | (3) | Same battle, party member glowing, green ring (spell being cast) |
| `game-over.state` | (3) | GAME OVER screen: block letters with the party |
| `map03-carnival-tent.state` | 3 | Field: village, the Carnival tent and townsfolk |
| `map05-palace-welcome-balloon.state` | 5 | Field: palace room, rounded balloon (お帰りなさいませ) |
| `map05-palace-hall.state` | 5 | Field: palace hall with three thrones |
| `map30-cave-ladder.state` | 30 | Field: cave with a ladder |
| `map03-village-square.state` | 3 | Field: village square below the Carnival tent, party walking |
| `carnival-accessible.state` | 3 | Same square, after the Carnival opens (the ending of the §5.6 conversations) |
| `map04-curtain-corridor-party.state` | 4 | Field: curtain corridor, party in single file |
| `map04-crate-room.state` | 4 | Field: crate room inside the Carnival tent |
| `map04-crate-room-crowd.state` | 4 | Same room, dancers crowding the party |
| `map04-crate-room-balloon.state` | 4 | Same room, spiky balloon (ちがうぞ) |
| `inside-tent.state` | 4 | Same room, wider view with the performers |
| `bottom-tower-chars.state` | 5 | Palace throne room, rounded balloon (なんですかな？ このガキ…いや お子さん達は) |
| `map06-village-houses.state` | 6 | Field: pink village houses by a pond |
| `map08-fairy-cave-wish-choice.state` | 8 | Fairy's crystal cave, choice (あなたの願いは？ ▶２人を人間に／美人になりたい) |
| `map08-fairy-cave-quiz-choice.state` | 8 | Same cave, quiz choice (せいかいは？ ▶ぶー／ぶー／ぴんぽ～ん) |
| `snow-area.state` | 13 | Field: snowfield with signposts and a penguin |
| `climb-tower.state` | 34 | Climbing a stacked totem/gargoyle pillar |
| `palace-top.state` | 35 | Top-floor throne room, party in front of the throne |
| `map35-throne-room-balloon.state` | 35 | Same room, rounded balloon (なんで オレ達を よんだんだ？ おばちゃん) |
| `return-from-mirror.state` | 1 | Back from the mirror, rounded balloon (とにかく ぶじに もどって来られて よかったですね) |
| `map09-field-path.state` | 9 | Field: dirt path, signpost, an armoured man in the party's way |
| `map28-forest.state` | 28 | Field: party on a path through a forest |
| `inside-frog-house.state` | 21 | Frog village: inside a house, signpost |
| `save-bird-before-frog-boss.state` | 21 | Frog village: frog-face blocks, save bird, party by the river |
| `frog-boss.state` | (21) | Battle against the frog boss |
| `chacha-p-medallion-effect.state` | (21) | Same battle, screen darkened for Chacha's medallion; Riiya in wolf form |
| `fairy-effect.state` | (21) | Same battle, Chacha transformed, small fairy sprites above the field |
| `bow-attack-effect.state` | (21) | Same battle, bow attack: large orange summoned beast |
| `bow-explosion-effect.state` | (21) | Same battle, bow attack exploding on the frog |
| `enemy-cloud-attack.state` | (21) | Same battle, the frog's cloud attack reaching the party |
| `enemy-cloud-bolt.state` | (21) | Same battle, lightning bolts from the clouds |
| `enemy-cloud-explosion.state` | (21) | Same battle, explosions on the party |
| `frog-boss-after.state` | 21 | Frog village after the boss, spiky balloon (鏡の かけら) |

`Akazukin Chacha (Japan).srm` in the same folder is battery SRAM (the in-game save files), not a state; the tools ignore it.

In battle `$0326` still holds the field map. `$0322` (the area) changes in some battles but not others: it is 8 in the map 3 battle (1 on the field) and stays 6 in the frog battle on map 21.

---

## 2. Cartridge header

From the internal header at `$00FFB0` (HiROM):

| Field | Value |
|---|---|
| Title | `SFC CHA CHA` |
| Maker / Game code | `DA` / `ACJJ` |
| Map mode | `$31`: HiROM, FastROM |
| Cart type | `$02`: ROM + SRAM + battery |
| ROM size | 12 Mbit (`$180000` bytes; header byte `$0B`) |
| SRAM size | `$03`: 8 KB |
| Region | `$00`: Japan |
| Checksum / complement | `$3DAF` / `$C250` |

**Address conversion:** HiROM, banks `$C0`–`$D7`. `CPU address = file offset + $C00000`; for
example, file `$060000` is `$C6:0000`. Every 24-bit pointer in the script and event data uses
this `$Cx` form, stored little-endian (`00 00 C6` points to `$C6:0000`).

---

## 3. ROM map

### 3.1 Original game

| File offset | CPU | Contents |
|---|---|---|
| `$000000`–`$00FFFF` | `$C0:0000` | Main program bank. The text engine is around `$C0:3FC7`–`$C0:4520`; the event-script interpreter is around `$C0:9F22`–`$C0:A9B3`. |
| `$009F65` | `$C0:9F65` | Event-script command jump table: 16-bit pointers, 69 entries (commands `$00`–`$44`). |
| `$00BC03`–`$00FEFF` | `$C0:BC03` | **Unused (`$FF`).** The new patch code goes here. |
| `$020000`–`$03xxxx` | `$C2:`, `$C3:` | Event scripts: cutscenes, NPC logic. Text pointers sit inside these scripts (§7). |
| `$030000` | `$C3:0000` | Room/map table *(?)*: indexed by `$0320`, with `$17`-byte records (see `docs/ARRGH.TXT`). |
| `$03E27A`–`$03FFC9` | `$C3:E27A` | **Script block 1:** title screen, save bird, misc. 7,503 bytes. |
| `$040000`–`$04FFBE` | `$C4:0000` | **Script block 2.** 65,470 bytes. |
| `$050000`–`$05FD04` | `$C5:0000` | **Script block 3.** 64,772 bytes. |
| `$060000`–`$063FB5` | `$C6:0000` | **Script block 4:** opening village; the first text in the game. 16,309 bytes. |
| `$064000` | `$C6:4000` | Sprite (metasprite) definitions. See `docs/64000.TXT` and §3.3. |
| `$074014` | `$C7:4014` | A BG tilemap that uses the 2bpp tiles at `$0E0000`. |
| `$0C0000`–`$14FFFF` | `$CC:`–`$D4:` | Uncompressed graphics (§3.4). |
| `$0E0000` | `$CE:0000` | 2bpp menu/UI graphics: small font, icons, name plates (§3.4). The tilemap at `$074014` uses these. |
| `$158000`–`$15EFFF` | `$D5:8000` | **Main dialogue font**: 1,024 glyphs of 16×14 (§4). The blitter reads it as `$D5:0000,X`. `$15F000`–`$15FFFF` is `$FF`. |
| `$160000` | `$D6:0000` | A `JMP` jump table of unknown purpose *(?)*. |

The four script blocks are separated by `$FF` padding. Together they total 154,939 bytes.

### 3.2 Space the translation adds or reuses

| Range | Size | Use |
|---|---|---|
| `$C0:BC03`–`$C0:FEFF` | ~17 KB | New code and data: `DICT_CODE` `$BC10`, `WRAP_CODE` `$BE00`, `VFW_CODE` `$C000`, `FontWidth` `$C100`, `DICT_TBL` `$C180`, title-screen strings `$C200`. About 15.6 KB from `$C251` on is still free. |
| `$15C600`–`$15FFFF` | 14,847 bytes | The tail of the original font, where the kanji glyphs are. It becomes free once the English font replaces them. |
| `$03E27A`–`$063FB5` | 154,939 bytes | The original script blocks, rewritten in place (explorer layout "In place"). |
| `$180000`–`$1FFFFF` | 524,288 bytes | 2 MB expansion (`$D8:0000`–`$DF:FFFF`). The header already declares 16 Mbit. The explorer's default layout moves the whole script here and frees the original blocks. |

`docs/ROM.TXT` estimates **169,786 bytes** in total for the translated script. Notes in
`Kanjifying.txt` suggest expanding the ROM if that turns out to be too small.

### 3.3 Sprite definitions (`$064000`)

From `docs/64000.TXT`. Each record:

```
+00  word   number of tiles (e.g. 4)
then per tile (11 bytes):
+00  word   ?? ($0010)
+02  word   X offset (signed)
+04  word   Y offset (signed)
+06  word   attributes: hi byte bit7 = V-flip, bit6 = H-flip, bit5 = visible?, bits3-1 = palette
+08  long   source tile data offset (3 bytes)
```

### 3.4 Graphics

Found by scanning the ROM with `tools/extract_tiles.py`, and by searching the ROM for tiles from
the save states' VRAM. Most graphics are **stored uncompressed**: 863 of 899 tiles in the
title-screen save state appear in the ROM unchanged, and so do 1,363 of 1,547 in `rom/AKA.ZST`.
Contents marked *(?)* are guesses from a quick look.

| Range | Format | Contents |
|---|---|---|
| `$0C0000`–`$0DFFFF` | 4bpp | Sprite tiles (characters) |
| `$0E0000`–`$0E3FFF` | 2bpp | Menu/UI graphics: the small 8×8 font (`tables/SMALL.TBL`), icons, and name plates (チャチャ, リーヤ, しいね, じゅもん…). **Contains Japanese text in graphics form.** |
| `$0E4000`–`$0FFFFF` | 4bpp | Large pictures, portraits *(?)* |
| `$100000`–`$12FFFF` | 4bpp | Background tilesets. Bank `$12` also holds battle backgrounds and the bosses/enemies drawn on BG1 in battle. |
| `$130000`–`$14FFFF` | 4bpp | Sprite tiles (effects, objects); bank `$14` also has battle background pieces and enemies *(?)* |
| `$158000`–`$15EFFF` | 16×14 1bpp | Dialogue font (§4) |
| `$090000`–`$0BFFFF` | — | Structured data rather than tiles: probably tilemaps or arrangement tables *(?)* |
| `$150000`–`$157FFF` | — | **Palettes:** 64 sets of 256 colours (§3.5) |
| `$070000`–`$08FFFF`, `$170000`– | — | Not tiles in 2bpp or 4bpp: other data, or compressed *(?)*. `$070000` begins with the map table (§3.5). |
| `$160000`–`$16FFFF` | — | High entropy, starting with a `JMP` table: probably the sound driver and samples *(?)* |

The title logo and copyright tiles in the title-screen save state come from bank `$0E`.

**Tool:** `python tools/extract_tiles.py --all` writes one PNG per region above to
`gfx/extracted/`. The script needs no third-party modules.
* `--list` shows the presets.
* `--start`/`--length`/`--format` rips any range. Formats: 1/2/3/4/8bpp planar, `font16x14`
  (original font) and `font8x14` (translated font).
* `--scan 4bpp` writes one PNG per 64 KB bank.
* `--vram FILE.zst` dumps the VRAM of a ZSNES save state.
* By default, ROM sheets use the **known palettes** (§3.7): each tile is drawn in the colours the
  game uses for it, and tiles with no known palette stay grayscale. The fonts are drawn in the
  dialogue text colours.
* `--palset N --palette P` or `--zst FILE.zst --palette P` colours every tile with one sub-palette
  instead, and `--gray` gives grayscale.

ZSNES v0.6 save state offsets: CGRAM at `0x618` (512 bytes), VRAM at `0x20C13` (64 KB).

### 3.5 Palettes and the per-map loading table

**Palettes are in the ROM, uncompressed.** `$150000`–`$157FFF` holds 64 *palette sets* of
`$200` bytes each. One set is a full CGRAM image: 256 colours in 15-bit BGR, made of 8
background sub-palettes and 8 sprite sub-palettes of 16 colours each. Every word is below
`$8000`, and every sub-palette from both save states was found here: the title screen uses set 1,
and `rom/AKA.ZST` uses sets 3 and 4. (§3.4 originally listed this range as "not tiles"; this is
what it is.)

**How the game loads a palette** (`$C0:8F00`):
1. It takes the map number from RAM `$0326`, subtracts 1, multiplies by 9, and reads that record
   from the **map table** at `$C7:0000`.
2. Bytes 6–8 of the record point at a palette set (`$D5:xxxx`).
3. `$C0:909E` copies that set to the palette buffer `$7E:B3A0`.
4. The game fades between `$B3A0` and `$7E:B5A0` (pointers at `$08EB`/`$08EE`, set up at
   `$C0:8E84`).
5. `$C0:5D48` copies `$B5A0` to CGRAM by DMA.

**Map table** `$C7:0000`: 60 records of 9 bytes, for maps `$01`–`$3C`.

| Offset | Size | Meaning |
|---|---|---|
| `+0` | word | Offset of the map's data block in bank `$C7` (blocks are `$A2` bytes) |
| `+2` | word | **Area** (1–8), copied to `$0322`: which area map to use (§3.6) |
| `+4` | word | **Tileset** (1–8), copied to `$0324`: which metatile table to use (§3.6). Usually the same as `+2`. |
| `+6` | long | Palette set. For most maps the set number is the map number + 3 (map 1 → set 4). Maps 10 and 36 reuse sets 4 and 19. |

Sets 0–3, 13 and 39 aren't used by any map; they're probably for the title screen, menus and
cutscenes (set 1 is the title screen).

**Map data block** (`$C7:021C` + `$A2` × n): 18 graphics-loading records of 9 bytes each.

| Offset | Size | Meaning |
|---|---|---|
| `+0` | word | Size in bytes |
| `+2` | long | ROM source, for example `$CF:F800`, `$CE:0000`, or `$D3:A000` (sprites) |
| `+5` | word | VRAM destination (word address) |
| `+7` | word | Unknown *(?)* |

For example, map 1 loads:
* background tiles from `$CF`/`$D0` to VRAM `$0000`–`$27FF`
* the UI graphics (`$3000` bytes from `$CE:0000`) to `$2800`
* sprite tiles from `$D2`/`$D3` to `$4400` onwards

**What this gives us:** for any map, the exact VRAM contents (from its loading records) and the
exact palette set (from the map table). Each background tile's sub-palette, 0–7, comes from its
tilemap word (§3.6). Sprite sub-palettes come from OAM. The OAM values below come from Snes9x save
states, not from tracing the game code.

**Sprite palettes (from the map 1 Snes9x states in `saves/`):**

In every state, CGRAM equals the map's whole palette set, so the sprite half (sub-palettes 8–15)
is loaded with the map too. Sub-palettes 8–12 and 15 are the same in most sets. Sub-palettes 13
and 14 change from map to map, probably for map-specific NPCs.

| Sprite | Graphics in ROM | OAM palette | CGRAM sub-palette |
|---|---|---|---|
| Chacha (object ID 1) | `$0C0000` sheet | 0 | 8 |
| Shiine (ID 2) | `$0C6000` (also `$0C8000`) | 1 | 9 |
| Riiya (ID 3) | `$0CC000` | 2 | 10 |
| Riiya, wolf form | `$0D0000` | 7 | 15 |
| NPC on map 1 (16 × 16, drawn as a half plus its mirror) | `$12C0A0` | 2 | 10 |
| Small effects | `$13A8C0`–`$13B5C0` | 7 | 15 |

In battle the party uses different sprite palettes: Chacha 5, Shiine 6 and Riiya 7 (CGRAM sub-palettes
13–15), and sprites are 8 × 8 and 32 × 32 instead of 8 × 8 and 16 × 16.

The party frames are streamed into VRAM `$8000`–`$87FF` as they animate, so they aren't in the
map's loading list. Sprite tile numbers count from VRAM byte `$8000`.

**Snes9x state format (`.000`–`.009`; renamed `*.state` in `saves/`):** a gzip file that starts with `#!s9xsnp:0011`, followed
by blocks of a 3-letter name, `:`, a 6-digit decimal length, `:`, then the data.
* `VRA`: 64 KB VRAM
* `RAM`: 128 KB WRAM
* `PPU`, 2652 bytes:
  * CGRAM at offset 64, as 256 **big-endian** words
  * offset 14: BG1–BG4 registers, 11 bytes each = tilemap word address (BE), H scroll, V scroll,
    tile size (byte), tile base word address (BE), screen size (BE: bit 0 = 64 wide, bit 1 = 64 tall)
  * offset 58: BG mode
  * from offset 576, Snes9x's decoded sprite table: 128 entries of 11 bytes = X (signed BE word),
    Y (BE word), H flip, V flip, tile (BE word), priority, palette, size
  * offset 1991: OBSEL sprite size select (0 = 8 × 8 and 16 × 16 in the field, 1 = 8 × 8 and
    32 × 32 in battle). The bytes `80 00` at 1987 match a sprite tile base of VRAM `$8000` in every
    state *(field layout inferred)*.
  * after it, the raw 544-byte OAM (at 2003 in these states); its last 32 bytes hold each sprite's
    size bit (large when set; the party sprites are large)
* `SHO`: a screenshot: width and height (BE words), one byte, then RGB with 5 bits per channel

**Tool:** `extract_tiles.py --palset N --palette P` colours a sheet with sub-palette `P` of ROM
palette set `N`. Example: `--start 0xE4000 --length 0x4000 --format 4bpp --palset 1` shows the
title logo in its real colours.

### 3.6 Field maps: areas, tilesets and metatiles

The field background (BG2) is built from three pieces, all uncompressed in the ROM, plus the VRAM
and palette from §3.5. Every link below was checked against `rom/AKA.ZST` (map 1):
* the VRAM rebuilt from the loading list matches 100%
* the unpacked area map matches all 32768 words of `$7F:0000`
* the BG2 tilemap on screen matches the area map at metatile (64, 16)

**Area map** (from map record `+2` → `$0322`). The area table at `$C0:4CF1` has 4-byte entries,
indexed by area − 1. Each points to that area's map: `$C7:7AB4`, `$C8:0AB4`, `$C8:9AB4`,
`$C9:2AB4`, … in steps of `$9000`. The pointer is kept at dp `$4B`/`$4D`.
* An area map is 256 × 128 metatile numbers.
* Each number is **9 bits**, packed most-significant-bit first (`$9000` bytes in all).
* `$C0:90B8` unpacks it into words at `$7F:0000`.

An area is a whole sheet of rooms or screens. Area 4, for example, holds every house interior.
Several maps share one area and differ only in palette or graphics. Area 7 is used with
tilesets 7, 1, 6, 2 and 3 (maps 28, 43, 56 and 57).

**Tileset** (from map record `+4` → `$0324`). The tileset table at `$C0:4D11` has 8-byte entries,
indexed by tileset − 1:

| Offset | Meaning |
|---|---|
| `+0` | Long pointer to the metatile table: `$D7:7600` + `$1000` × (n − 1). The code stores four corner pointers (A, A+2, A+4, A+6) at dp `$53`/`$57`/`$5B`/`$5F`. |
| `+4` | Long pointer `$D7:5600` + `$400` × (n − 1), kept at dp `$4F`/`$51`. Probably one 2-byte attribute per metatile (collision?) *(?)* |

**Metatile**: 16 × 16 pixels, 8 bytes = four BG tilemap words in the order top-left, top-right,
bottom-left, bottom-right. There are 512 per tileset, matching the 9-bit numbers. A tilemap word
breaks down as:
* bits 0–9: tile number, 4bpp, counted from VRAM `$0000`
* bits 10–12: sub-palette
* bit 13: priority
* bit 14: H flip
* bit 15: V flip

**On screen** (BG mode 1, read from the Snes9x states' PPU registers):

| Layer | Tilemap (VRAM byte) | Tiles | Contents |
|---|---|---|---|
| BG1 | `$C000`, 64 × 32 | 4bpp from `$0000` | Objects drawn over the field (mirror, pots, doorways) *(source not traced)* |
| BG2 | `$D000`, 64 × 32 | 4bpp from `$0000` | The field: the area map |
| BG3 | `$E000`, 32 × 32 | 2bpp from `$4000` | UI: balloons, menus. `$CE:0000` is loaded at `$5000`, i.e. BG3 tile `$100`. |
| Sprites | | 4bpp from `$8000` | |

Battle uses another layout: BG1 at `$E000` (4bpp from `$0000`) draws the boss or enemy, BG2 at
`$C000` (64 × 64, 4bpp from `$A000`) is the battle background, and BG3 at `$F000` (32 × 64, 2bpp
from `$4000`) is the UI. `palettes.py` reads the layout from each Snes9x state, so it handles both.

The game copies the visible part of the area map into a WRAM tilemap buffer at `$7E:3980`.
`$C0:5E3B` then DMAs it to VRAM word `$6800` (byte `$D000`), the BG2 map. `render_map.py` draws
BG2 only.

Related tables, not decoded yet:
* `$C3:A325`: door/warp records of `$12` bytes, with the pointer at dp `$47`
* `$C3:0000`: NPC records, indexed by `$0320`

**Tool:** `tools/render_map.py` draws maps to `gfx/maps/*.png`:
* `python tools/render_map.py 1` renders map 1, cropped to the used part of its area
* `--full` renders the whole 256 × 128 area
* `--all` renders every map. All 60 come out distinct, because their palettes or loading lists differ.
* `--list` prints the map table

It builds the map's VRAM from its loading list, decodes the area map, expands the metatiles, and
colours each tile with its own sub-palette from the map's palette set. Animated tiles and
event-driven tile changes are not applied.

### 3.7 Known palettes for ROM tiles

`tools/palettes.py` works out which colours each graphics tile in the ROM is drawn with.
`extract_tiles.py` uses this to colour its sheets. Each tile gets one vote for every palette it is
seen with, and the most common one wins. The sources:

1. **Save states** (weight 4): every tile on a BG layer or in OAM is looked up in the graphics
   area of the ROM (`$0C0000`–`$157FFF`) and paired with the colours CGRAM gave it.
   * The Snes9x states in `saves/` supply their own BG registers and OAM.
   * The ZSNES states in `rom/` use the layer list in `ZST_LAYERS`. `AKA.ZST` has the item menu on
     BG3; `Akazukin Cha Cha (J).zst` has a "CHA CHA" background on BG1.
   * Plain tiles, or tiles found at more than 8 places, are skipped.
2. **Field maps** (weight 1): for every map, each metatile its area uses gives the ROM tile (through
   the loading list) and its sub-palette in the map's palette set.
3. **Confirmed sprite sheets** (weight 2), from §3.5: the party sheets at `$0C0000`–`$0D3FFF`.

**UI tiles (2bpp) are an exception to the vote.** The game draws the same glyph and frame tiles
under several BG3 sub-palettes: 0 for menus and rounded balloons, 1 (yellow) for spiky balloons,
2–5 for battle names, HP and highlighted lines. A plain vote follows whichever scene has the most
save states (seven of one battle), so neighbouring glyphs came out in different colours. Instead:
* a 2bpp tile that was ever seen with palette 0 gets palette 0;
* a tile seen only in another palette, but with palette-0 tiles directly before and after it, is
  a font glyph that was shown highlighted, and also gets palette 0;
* colour 0 (transparent) is always drawn in palette 0's backdrop colour, so tiles don't sit on
  squares of different greys.

Then, per sheet:
* **Gap filling:** an unknown tile takes its neighbours' palette when the nearest known tiles
  before and after it (each within 16 tiles) agree.
* **Assumed:** unseen tiles of the UI (`$0E0000`–`$0E3FFF`) get BG3 palette 0 (CGRAM 0–3, the
  window colours of the menus and rounded balloons).

UI palettes, as seen in the states (2bpp, so CGRAM colour = palette × 4 + colour; CGRAM 0–31 is
the same in every map's palette set):

| BG3 palette | Used for |
|---|---|
| 0 | Menu backgrounds and the item menu frame; the rounded balloon frame (lavender and white) |
| 1 | Spiky (shouting) balloon frame (yellow); numbers (item counts, stats) |
| 2 | Dialogue text, drawn into a VRAM buffer: colour 1 = ink, colour 3 = paper. Also Chacha's magic menu frame, and some item and spell names. |
| 3 | Shiine's magic menu frame |
| 4 | Riiya's magic menu frame; the scroll arrows at the bottom of the menus |
| 5 | Menu text: names, labels, title rows |
| 6, 7 | Spell icons in the magic menu |

Why some item names use 2 and others 5 isn't known (usable vs. not?).

Coverage (`python tools/palettes.py`):

| Sheet | Known | Gap-filled | Assumed |
|---|---|---|---|
| `ui_2bpp` | 52% | 9% | 39% |
| `sprites_0c` | 100% | — | — |
| `sprites_0d` | 33% | 15% | — |
| `pics_0e` (title screen, stage) | 69% | 15% | — |
| `pics_0f` | 85% | 7% | — |
| `bg_10` / `bg_11` | 85% / 89% | 6% / 5% | — |
| `bg_12` (incl. battle) | 50% | 11% | — |
| `sprites_13` / `sprites_14` | 27% / 19% | 32% / 7% | — |

Other enemies and bosses, objects (`$13`/`$14`), and the alternate party poses at `$0D4000`+
need save states that show them. Each battle state colours one enemy and one background. Put more Snes9x states in `saves/` (any `*.state`, or Snes9x's own `*.000`–`*.009` names) and rerun. The sprite
definitions (§3.3) carry only palette numbers relative to the object (all 0 in the first records),
so they don't give absolute palettes.

---

## 4. Font

### Original

* 16×14 pixel glyphs, 1bpp, stored inverted (`0` = ink, `1` = background), **28 bytes per glyph**:
  14 rows of 2 bytes each (left 8 pixels, then right 8 pixels). The multiplier is `LDA #$1C` at
  `$C0:44B0` and `$C0:44CB`.
* 1,024 glyphs at `$158000`–`$15EFFF`, in the same order as the character table: normal set
  `$000`–`$0FF`, bold `$100`–`$1FF`, lazy `$200`–`$27F`, kanji from `$280`. Glyphs `$3E`/`$3F` are
  "アキ" placeholders for empty slots.
* Each row is drawn into two 8×8 tiles: rows 0–7 go to the top tile (`[$06],Y`) and rows 8–13
  to the bottom tile (`[$0C],Y`).
* There are three font sets, chosen by the offset in `$0944`:
  * Normal: `$0000`
  * Bold: `$0100` (`LDA #$0100` at `$C0:4392`)
  * "Lazy": a scribbly font for tired or dismayed lines. `$0200` (`LDA #$0200` at `$C0:439B`)
* Kanji start at glyph index 640 (`$280`): `glyph = $280 + (code − $FD80)`.

### Translated

* 8 pixels wide × 14 rows, **14 bytes per glyph**. The patch sets the multipliers at
  `$44B0`/`$44CB` to `$0E`.
* Three sets of 128 glyphs: Normal `$0000`, Bold `$0080`, Small/Italic `$0100`.
* The font is written at file `$158000`. Its source is `src/rsrc/FONTVFW.BIN`, or
  `FONT8X14.BIN` when VFW is turned off.
* With **VFW** (variable-width font) on, half-width glyphs (`i l j f t r 1 . , ; : ! ( ) [ ] { }`,
  space, and a few others) take 4 pixels instead of 8. `FontWidth` (`$C0:C100`) holds 1 byte per
  glyph: `1` = 4 px, `0` = 8 px. The blitter shifts each glyph by a nibble when it starts
  mid-column.
* `tools/bmp2font.py` converts a BMP laid out as 6 columns of 64 characters into this format,
  byte for byte the same as the 2006 converter that made the existing binaries:

  ```
  python tools/bmp2font.py                                   # check the known BMP -> BIN pairs
  python tools/bmp2font.py res/FONTVFW2.BMP -o src/rsrc/FONTVFW.BIN [--pad 4096]
  ```

  * **Image layout:** 8-pixel columns with 64 glyphs × 14 px each. Column 0 is glyphs
    `$00`–`$3F`, column 1 is `$40`–`$7F`, columns 2–3 are the bold set and columns 4–5 the small
    set. Black (`RGB(0,0,0)`) is ink.
  * **Binary layout:** 14 bytes per glyph, one byte per row, most significant bit = leftmost
    pixel, bits inverted. Glyphs run down each column.
  * **The 2006 converter's off-by-one is kept:** it wrote each glyph's rows at index `j−1`.
    So every glyph in the binary is **one row higher** than in the image, and its 14th byte is
    row 0 of the next glyph. The converter copies this so its output matches the existing files.
* **Which art produced which binary:**

  | Binary | Source |
  |---|---|
  | `src/rsrc/FONTVFW.BIN` (used by default) | `res/FONTVFW2.BMP`. The converter's output is identical. `FONTVFW2.PSD` gives the same result. |
  | `FONT8X14.BIN`, `FONT.BIN`, `FONTDATA.BIN` | None of the current art. They were made from an older fixed-width version (for example, a wide `I`, and different punctuation in column 1). |

  `res/FONTVFW.BMP`, `MAINFONT.BMP` and `mainfont 8x16.bmp` are other revisions of the art; none
  of them reproduces a binary.
* The `.BIN` files are zero-padded to a multiple of 4,096 bytes. `.incbin` copies the padding too:
  `FONTVFW.BIN` holds `$1500` bytes of glyphs, so 2,816 zero bytes also get written at
  `$159500`–`$159FFF`.

---

## 5. Text encoding

### 5.1 Original Japanese encoding

Mostly single bytes, with `FD`/`FE` as the lead byte of a kanji code and `FF` as the lead byte
of a control code. The full mapping is in `tables/AKAZUKIN CHA CHA (J) (Unicode).tbl` (UTF-16)
and `tables/Akazukin Cha Cha (J) (JIS).tbl`.

| Range | Contents |
|---|---|
| `00`–`2D` | Hiragana あ…ん |
| `2E`–`37` | Small hiragana ぁぃぅぇぉっゃゅょゎ |
| `3D` | 。 |
| `40`–`5D` | Hiragana with dakuten/handakuten (が…ぽ) |
| `60`–`7D` | Katakana with dakuten/handakuten (ガ…ポ, ヴ) |
| `80`–`AD` | Katakana ア…ン |
| `AE`–`BA` | Small katakana |
| `C0` | Full-width space |
| `C1`–`CA` | 0–9 |
| `CB`–`E4` | A–Z |
| `E5`–`FC` | Symbols: teardrop, …, heart, （）「」／＝？！？！！ー～・, note, paw, ●, arrows, ． |
| `FD80`–`FEF1` | Kanji (2 bytes). About 370 characters. |
| `FF xx` | Control codes (§5.2) |

**Table errors** (fixed in `TABLE_FIXES` in `tools/akatext.py`, not yet in the `.tbl` files):

| Code | Table says | Should be | Evidence |
|---|---|---|---|
| `50` | ち (a duplicate of `10`) | ぢ | Font glyph |
| `FEB2` | 間 (a duplicate of `FDA1`) | 問 | The glyph has 口 inside 門 (`FDA1` has 日). All 44 uses are 第1問, 問題, 質問, 全問. |

### 5.2 Original control codes (`FF xx`)

In the table, "ptr24" means a 3-byte `$Cx` pointer and
"flag16" means a word equal to `flag_byte * 8 + bit`.

| Code | Args | Meaning |
|---|---|---|
| `FF 00` | | `[END]`: end of the text |
| `FF 01` | | `[BREAK]`: new line |
| `FF 03` | ptr24 | `[JUMP]`: continue reading text at the pointer |
| `FF 04` | flag16, ptr24 | `[TEST $byte,bit @label]`: jump to the pointer if the flag is **set**; otherwise continue (§5.6) |
| `FF 05` | flag16 | `[SET $byte,bit]`: set the flag (§5.6) |
| `FF 06` | flag16 | `[CLEAR $byte,bit]`: clear the flag (§5.6) |
| `FF 09` | | `[PAUSE]`: wait for a button press, then start a new blurb |
| `FF 0C` | item16 | **Give item** (handler `$C0:419E`). `$C0:4B9B` adds 1 to the item's count at `$7E:0514 + item`, stopping at 99, then plays sound effect `$0E`. Item `$15` (ハート, a heart) works differently: it raises the maximum hearts at `$0328` by 1, up to 20 (`$14`), and calls `$C0:4902`. Examples: `$0B` わいわいピザ, `$0C` わいわいわいわいピザ, `$0D` ホゲイン, `$11` マジカルドリンクル. The extractor writes it as `[GIVE ITEM 0B]`. |
| `FF 17` | sfx16 | **Play sound effect** (handler `$C0:41FF` → `$C0:4A56` → `JSL $D6:0006`). Value 0 plays nothing. The extractor writes it as `[SFX 13]`. |
| `FF 0F` | effect16, char16 | **Run a text effect on a character** (handler `$C0:427B`, see below). Writes the effect to `$0348` and the character to `$034A`, then runs the game loop until the effect has finished. Example: `[0F 04 00 14 00]` shows hearts over Yakko (`$14`). |
| `FF 0A` | effect16 | Run a text effect with no character override (handler `$C0:424E`; same as `FF 0F` with `$034A` = 0) |
| `FF 0E` | battle16 | **Start boss battle n** (handler `$C0:4240`: writes n to `$0350` and sets `$FA7C` = 1). Values `00`–`0B` are each used once: after a boss says something like かかっておいで！, and the next string is the boss's オラの まけ. |
| `FF 1D` | jingle16, secs16 | **Play a jingle, then go back to the area music after `secs` seconds** (handler `$C0:41CE`). `$C0:4A6C` → `$C0:4525` → `JSL $D6:0003` (the music entry of the sound driver; `FF 17` uses `$D6:0006`). Then `secs × 60` (hardware multiply at `$C0:3B93`) goes to the timer `$FA8A`. The heart item does the same with jingle 4 and `$0120` frames. Uses: `03` (spell, 11 times, e.g. クイーズ's spells), `10` (12), `14` (3), `15`, `16` (failed quiz, ざんねんでした), `17`, `18`. |
| `FF 0B 0D 10 11 12 16 1E 1F` | | Unknown, no arguments (`0B` appears in block 2; `12` and `16` in blocks 1 and 4) |
| `FF 13` | | `[NORMAL]` font |
| `FF 14` | | `[BOLD]` font |
| `FF 15` | | `[ITALIC]`/`[SMALL]`: the "lazy" font |
| `FF 18`–`FF 1B` | n × ptr24 | `[CHOICE2]`–`[CHOICE5]`: menu with n options; one pointer per option |
| `FF 1C` | flag16, ptr24 | `[TEST B $byte,bit @label]`: like `FF 04`, but tests the B flags. Not used anywhere in the script (§5.6) |
| `FF 20`–`FF 27` | | `[BLURB1]`–`[BLURB8]`: speech-balloon style (§5.4) |
| `FF 28` | word | Speaker portrait: `0001` `[CHACHA]`, `0002` `[SHIINE]`, `0003` `[RIYA]`, `000A` `[SERAVI]`, `015F` `[SAVEBIRD]` |

Most strings begin with `FF 2x` (the blurb), and many with `FF 28 xxxx` (the speaker) before
that. The second column of `docs/KEWL.CSV` records this first control byte.

**How the game dispatches control codes.** The text loop (`$C0:3FD9`) sends `FF` to `$C0:4010`.
That routine reads the next byte `n` and looks up entry `n × 4` in the table at `$C0:402C`.
Each entry is 4 bytes: a 16-bit handler address, then a 16-bit count of argument bytes, which is
stored in `$0932`. The routine then jumps to the handler. Handlers that return through `$C0:3FFC`
skip the argument bytes and carry on with the text.

The table covers `FF 00`–`FF 2F`. `FF 02`, `07`, `08` and `0B` go to a routine that does nothing
(`$4120`). `FF 02`, `07` and `08` still take 2 argument bytes, and `FF 29`–`FF 2F` also go to
`$4120`. This table is the authority on argument sizes.

**Text effects (`FF 0F` / `FF 0A`).** These let a line of dialogue make a character do something:
show an emote, jump, turn or walk. The text engine sets `$0346` (busy) and calls back through
`$091A` (`$C0:85FF`). That keeps the game loop running, and `$C0:9E33` starts the effect:
1. The effect number indexes the word table at **`$C2:3F6C`** (entry `(n − 1) × 2`). Each entry
   points to a list of 4-byte records in bank `$C2`: a character number and an event-script
   pointer, ending with a zero word.
2. `$C0:9EB6` gives each character in the list (or the character from `$034A`, if one is given)
   that event script, by writing `$2030,X` of the character's object.
3. The text waits until `$0346` is cleared, so the dialogue continues only after the effect.

The event scripts use the commands of §7.1. Effects `01`–`06` all have the same shape, `001C <data>
0002 0008 001B 00Dx 0000`, so they look like a set of emote icons shown over the character:

| Effect | Script | Used | Probably |
|---|---|---|---|
| `01` | `$C2:05A2` | 55 times, many characters, after shouts and shocks | **Surprise**: a yellow spiky burst around the character (confirmed from a screenshot, Marin in `$C62589`) |
| `02` | `$C2:05B4` | 13 times, after insults and threats | ? (not anger, which is `03`) |
| `03` | `$C2:05C2` | 13 times | **Anger mark** (confirmed from a screenshot: on character `$5A` after Riiya calls her おばちゃん, string `$C5D420`) |
| `04` | `$C2:05D0` | 24 times, only Yakko (`$14`), Marin (`$15`) and `$84`, after lovestruck lines | **Hearts** (confirmed from a screenshot) |
| `05` | `$C2:05DE` | 3 times, Riiya when food is mentioned | Happy or drooling *(?)* |
| `06` | `$C2:05EC` | not used by text | ? |

| Effect | Script | Does |
|---|---|---|
| `0B`–`11` | `$C2:065A`–`$C2:068A`: `0013 nn`, then `0010 0610` (jump to a 12-unit wait, then end) | **Set Riiya's face.** Event command `0013` (`$C0:A1CB`) checks that the character is Riiya (`$2002,X` = 3) and picks expression `nn − $40`. `0B` = `41`, `0C` = `43`, `0D` = `44`, `0E` = `42`, `0F` = `45`, `10` = `46`, `11` = `50`. Effect `11` is his annoyed, pouting face. Confirmed from a screenshot: `[0F 11 00 03 00]` before なんだいなんだい しいねちゃんの いい子ぶりっこ！ in `script3.txt`. |
| `12` | `$C2:0692`: `003E`, `0011 0172`, `0004 0001`, end | **Riiya turns into a wolf** (animation `0172`). Confirmed from a screenshot: after う～しまった… マリンに見つかっちゃった in `$C62589`, as `[0F 12 00 03 00]`. |
| `13` | `$C2:069E`: `003E`, `0011 014A`, then the end of `12`'s script | Riiya turns back into a boy (animation `014A`, §7.1) |

Effects can also be whole scenes involving several characters, each with its own script. Example:
ドドリーマー turning Shiine and Riiya to stone (石になっちゃえ！, string `$C5DBCF`) is
`[0A 6E 00][0A DF 00]`:

| Effect | Characters and scripts | Does |
|---|---|---|
| `6E` | Riiya `$C2:25F6` (animations `01B6`, `01CA`), Shiine `$C2:2602` (`01CA`, `0194`), ドドリーマー (`63`) `$C2:2614` (`0194`, `0474`, `0337`) | **Turns Shiine and Riiya to stone.** Confirmed from a screenshot: both boys become round grey stones. `01CA` is the shared petrify animation. |
| `DF` | `5A`–`5D` (`$C2:3BA2`/`$C2:3BAC`: animations `00AE`, `0444`) | The onlookers react |
| `72` | Shiine `$C2:2662` (animation `015E`), Riiya `$C2:2674` (animation `014A`) | **Turns Shiine and Riiya back from stone.** クイーズ's spell レナクーカ ラーワヤー after the quiz (`$C5EDDB`), together with `[1D 03 00 02 00]`. |
| `8D` | クイーズ (`6F`) `$C2:2656` (animation `0270`, then `002D`) | クイーズ leaves, at the end of each talk with her |

Effects `C8`, `C9` and `CA` come before most speaker changes (`[0F C8 00 02 00][SHIINE]`). Their
scripts (`$C2:37BA`, `…37C0`, `…37C6`) use commands `0037`, `0038` and `003A`, probably to turn the
characters toward each other or set up the camera *(?)*. Other numbers (`0B`, `11`–`13`, `17`–`1C`,
`50`, `56`, …) run longer scripts: walks (`0005`), animations (`0011`), turns (`000C`).
Translators must copy every `FF 0F`/`FF 0A` unchanged, in the same place between lines.

### 5.3 Translated ("hacked") encoding

The patch removes the `FF` prefix: any byte below `$31` is a control code. Bytes `$31`–`$7F`
are dictionary entries and bytes `$80` and up are glyphs. The tables are
`tables/AKAZUKIN CHA CHA (J) HACKED.TB2` (the newer one) and `HACKED.TBL`.

| Byte | Meaning |
|---|---|
| `00` | `[END]` |
| `01` | `[BREAK]` |
| `03` + ptr24 | `[JUMP]` |
| `04` / `05` / `06` + args | `[TEST]`/`[SET]`/`[CLEAR]`/`[TEST B]`, as in the original |
| `09` | `[PAUSE]` |
| `13` / `14` / `15` | `[NORMAL]` / `[BOLD]` / `[SMALL]` |
| `18`–`1B` + ptrs | `[CHOICE2]`–`[CHOICE5]` |
| `20`–`27` | `[BLURB1]`–`[BLURB8]` |
| `28` + word | Speaker portrait (same values as the original) |
| `31`–`3A` | Dictionary entries (§5.5) |
| `80`–`99` | `A`–`Z` |
| `9A`–`B3` | `a`–`z` |
| `B4`–`BD` | `0`–`9` |
| `BE` | space (the word-wrap code checks for this byte) |
| `BF`… | Punctuation, in this order: `BF`=space2, `C0` `.`, `C1` `,`, `C2` `;`, `C3` `:`, `C4` `!`, `C5` (unused), `C6` `?`, `C7` (unused), `C8` `"`, `C9` `'`, `CA` `~`, `CB` `@`, `CC` `#`, `CD` `%`, `CE` `^`, `CF` `&`, `D0` `*`, `D1` `-`, `D2` `=`, `D3` `_`, `D4` `+`, `D5` `…`, `D6` `(`, `D7` `)`, `D8` `<`, `D9` `>`, `DA` `[`, `DB` `]`, `DC` `{`, `DD` `}` |
| `FC`–`FF` | `[PAW]`, `[TEARDROP]`, `[NOTE]`, `[HEART]` |

### 5.4 Blurb (speech balloon) types

From the `TBLBlurbWidth` table in `AUTOWRAP.ASM`. Widths are in
8-pixel English characters; "EX" marks the spiky balloon used for shouting or surprise.

| Code | Name | Width × lines |
|---|---|---|
| `20` | BLURB1 | 16 × 3 |
| `21` | BLURB2 | 10 × 3 |
| `22` | BLURB3 | 8 × 2 |
| `23` | BLURB4 | 8 × 2 EX |
| `24` | BLURB5 | 8 × 1 EX |
| `25` | BLURB6 | 16 × 3 EX |
| `26` | BLURB7 | 16 × 4 |
| `27` | BLURB8 | 16 × 3 |

### 5.5 Dictionary (name compression)

Codes `$31`–`$3A` expand to strings from `TBLDCT` (`DICT.ASM`). The expansion routine computes
`index = code − $31`, looks up a 4-byte far pointer, and draws the string, which ends with `$00`.

| Code | Text |
|---|---|
| `31` | Chacha |
| `32` | Shiine |
| `33` | Riiya |
| `34` | Seravi |
| `35` | `[TAB]` (4 spaces) |
| `36` | Great Mother |
| `37` | Poponta |
| `38` | Nipopo |
| `39` | Holy (written "Holly" in the 2006 drafts) |
| `3A` | Roly (written "Lolly" in the 2006 drafts) |

### 5.6 Story flags (`SET`/`CLEAR`/`TEST`)

These were checked by reading the game's code. The flags are one bit array in WRAM, **shared
between dialogue and event scripts**.

**Argument:** `flag16` is a little-endian word `W`, where `byte = W >> 3` and `bit = W & 7`. Bit 0
is the least-significant bit: the mask table at `$C0:0942` is `01 02 04 08 10 20 40 80`, and the
inverted masks follow at `$C0:094A`. The dump writes a flag as `$byte,bit`, the byte in hex and the bit 0–7. So
`[SET $25,1]` is the bytes `FF 05 29 01` and sets bit 1 (mask `$02`) of `$7E:0559`.

| Code | Handler | Routine | Effect |
|---|---|---|---|
| `FF 05` | `$C0:418E` | `$C0:4AC1` | `$7E:0534[byte] \|= mask[bit]` |
| `FF 06` | `$C0:4196` | `$C0:4B50` | `$7E:0534[byte] &= ~mask[bit]` |
| `FF 04` | `$C0:4146` | `$C0:4A8C` | If `$7E:0534[byte] & mask[bit]` is non-zero, read text at the ptr24; otherwise skip the 5 argument bytes |
| `FF 1C` | `$C0:416A` | `$C0:4AEE` | Same test on the **B** array at `$7E:0634` |

`$7E:09B8` is used as temporary storage for the mask.

**Flag A (`$7E:0534`)** holds the story flags:
* The script uses flag bytes `$00`–`$64` (`$7E:0534`–`$0598`): 88 bytes are set, 71 cleared, 81
  tested.
* Event scripts use the same routines:
  * Event command **`0018`** (`$C0:A018`): `18 00 WW WW TT TT`. If flag `W` is set, the event
    jumps to `TTTT`; otherwise it continues.
  * Event command **`0040`** (`$C0:A774`): `40 00 WW WW`. Set the flag.
  * Event command **`0041`** (`$C0:A77F`): `41 00 WW WW`. Clear the flag.
* Program code also tests flags (`$C0:6C71`, `$7D64`, `$7DD7`, `$7DFE`, `$93C2`, `$9430`). Inside
  event command `003F`, the code sets flag `$9A` (byte `$13`, bit 2) directly at `$C0:A800`.

**Flag B (`$7E:0634`)** is read by `FF 1C`, `$C0:6E9A` and `$C0:7C21`. A routine to set it exists
(`$C0:4B21`), but nothing calls it with `JSR`, so B is probably written somewhere else *(?)*.

**Example: chapter 1, "let's go to the carnival".** Chapter 1's flag-setup string (`$C3E37E`) sets
five flags, one for each of five villagers. Each of those conversations ends with
`[CLEAR x][JUMP @C62099]`. The string at `$C62099` first tests `$44,2` and all five flags;
if any is still set, it jumps to the empty string `$C3E25E`, so nothing happens. Once all five are
clear, Riiya says なあ もう カーニバル行こうよ, Shiine says the tent might be open now, and
`$44,2` is set so the scene plays only once. It also clears `$2,0` and sets `$0,5`, `$1,2`,
`$33,2` and `$34,3`, probably to open the carnival.

| Flag | Villager (string) |
|---|---|
| `$20,4` | The man who says the tent is like こどもホイホイ (`$C61F73`, before his ウマの耳にねんえき joke) |
| `$20,5` | The man curious about the hole (`$C62230`) |
| `$20,6` | The man whose wife made the place green (`$C6203D`) |
| `$20,7` | The foreigner (ガイコクジン, THIS IS A PEN) (`$C61AAE`) |
| `$21,0` | ケロケロ the frog (`$C62161`) |

All five conversations count only while `$1E,1` is clear. Once it is set, each villager says
something else or skips the flag clear (`$1E,1` presumably marks a later point in chapter 1).

**For translators:** flag codes are game logic. Copy them unchanged, in the same order and at the
same points relative to the text's branches. The flag-setup strings in block 1 (§7.3) consist of
nothing else.

### 5.7 Items and sound effects

**Items** (`[GIVE ITEM n]` = `FF 0C`; count in `$7E:0514 + n`). Each name comes from the text around
the item's `[GIVE ITEM]` in the script, and from the item menu (spelled as in the menu where that
differs). The item counts in the save states agree. For example, `item-menu.state` holds only `$0B`,
and the menu shows わいわいピザ 01.

| n | Item | Notes |
|---|---|---|
| `00` | ぴこぴこハンマー | Lent at the start (ハンマーを特別に かしてあげましょう) |
| `01` | ひえひえハンマー | |
| `02` | あつあつハンマー | |
| `03` | びりびりハンマー | |
| `04` | ? | Never given by text |
| `05` | まほうクッキー (魔法クッキー) | Chacha's snack |
| `06` | まほうポテチ (魔法ポテチ) | Shiine's snack |
| `07` | げんきおせんべ | |
| `08` | ピクニックランチ | |
| `09` | おべんとう | |
| `0A` | おおもりごはん (大もりごはん) | Riiya's |
| `0B` | わいわいピザ | |
| `0C` | わいわいわいわいピザ | |
| `0D` | ホゲイン | |
| `0E`–`10` | ? | Never given by text |
| `11` | マジカルドリンクル | |
| `12` | マジカルミラクルドリンクル (menu: マジ・ミラドリンクル) | |
| `13` | プリンセスメダリオン | Key item, shown in the item menu's title box. Lets the party use ホーリーアップ in battle. |
| `14` | ? | |
| `15` | ハート | Not kept as an item: raises the maximum hearts at `$0328` (§5.2) |
| `16`–`1C` | ? | |
| `1D` | マリンのかみの毛 | Key item: Marin's hair, for the gatekeeper who wants it |
| `1E` | ? | |
| `1F` | アリンコリン | Key item: clears the thorns (とげとげイバラ) |

The count array is 32 bytes (`$0514`–`$0533`), so item numbers run up to `$1F`. Other key items
found in the story, such as くさりのカギ and 魔物ずかん, are not given with `FF 0C`. They are
probably tracked with story flags.

**The menus are prebuilt tilemaps** at `$075014`–`$077013` (`$C7:5014`): four 32 × 32 BG3 screens
of `$800` bytes each. They are the item menu, Chacha's magic menu, Shiine's magic menu, and Riiya's
(リーヤは まほうを つかいません). Item and spell names are written into them as tile numbers. A tile
number is the small-font code + `$150`, using the codes in `tables/SMALL.TBL`; for example こ =
`$44` → tile `$194`. **Translating the menus means editing these tilemaps** (and the small font in
`$0E0000`), not script text. The game fills in the counts and stats (`00`) at run time.

The item menu lists 15 items in three columns, top to bottom: `00`–`03`, `05`, `06`–`0A`, then
`0B`–`0D`, `11`, `12`. The hammers have no count.

**Sound effects** (`[SFX n]` = `FF 17`, played through `JSL $D6:0006`). The ROM has no names for
them; these are guesses from where the script uses them.

| n | Uses | Where | Probably |
|---|---|---|---|
| `05` | 10 | Scene changes, after characters leave | Transition or exit *(?)* |
| `07` | 3 | にぽぽ's light, arriving somewhere | Magic effect *(?)* |
| `0B` | 3 | くさりのカギ見つけた, a treasure box opening (あいた！) | Box or lock opening |
| `0E` | 1 | After わいわいピザ もらっちゃった | Item jingle; `FF 0C` plays it automatically |
| `0F` | 5 | Saving (ぴィぴ ぴぴぴ (セーブしたよ)), 魔物ずかん found | Save or "got it" chime |
| `12` | 3 | After こくっ / にこっ (nod, smile) | Small reaction sound |
| `13` | 37 | After each quiz answer, before the next question (第2問！…) | Correct answer |
| `14` | 5 | Before ざんねんでした！ | Wrong answer |
| `16` | 1 | Riiya being grabbed (は…はなしやがれ！) | Struggle or hit *(?)* |
| `24` | 4 | ドドリーマー attacking (きゃああ, たすけて) | Attack or magic hit |
| `26` | 2 | Ends of scenes (よくがんばりました！, いってらっしゃい) | Jingle *(?)* |
| `28` | 1 | Before a gift from グレートマザー is mentioned | Fanfare *(?)* |

Playing the effects in an emulator would confirm them (for example by patching an `FF 17 nn` into a
line of text).

---

## 6. Script files and tools

### 6.1 Script blocks

| Block | File offsets |
|---|---|
| Script1 | `$3E27A`–`$3FFC9` |
| Script2 | `$40000`–`$4FFBE` |
| Script3 | `$50000`–`$5FD04` |
| Script4 | `$60000`–`$63FB5` |

### 6.2 Old dump format (`docs/accscript.txt`, `script/*.TXT`)

These 2006 dumps hold the Japanese text in ISO-2022-JP (with the `ESC $ B` and `ESC ( J` escape
sequences). `docs/Notes.txt` says the encoding is EUC, but that is wrong. The `script/` copies
were later converted to UTF-16LE. The dump looks like this:

```
; ---- Script1 starts here ----
&h30BE8                                   <- pointer location(s) that reference the next string
&h31936,[DLABEL]$C3E2B1[SAVEBIRD][BLURB1]ぴィーーぴ…[PAUSE][CHACHA][BLURB1]…[CHOICE2][RLABEL]$C3E2FD[RLABEL]$C3E342
[DLABEL]$C3E2FD[0D][17][0F][00][SAVEBIRD][BLURB1]…[END]
```

* `&hXXXXX,` gives the file offsets of the 3-byte pointers to the string, found by searching
  for the `$Cx` address in the range `$4D39`–`$32000`.
* `[DLABEL]$Cxxxxx` defines a label at a CPU address. `[RLABEL]$Cxxxxx` references one, from
  `[JUMP]`, `[CHOICEn]`, or `[TEST FLAG]`.
* `[xx]` is a raw byte.

### 6.3 Old insertion format (`translations/*.txt`)

```
&h60000            <- line 1: file offset to start writing the text at
Yes                <- line 2: use dictionary compression (Yes/No)
&H2088A,[BLURB1]Riya's here!!! woof! woof![NOTE][END]
&H20834,[BLURB7]Good morning Riya![BREAK]...[CHOICE2][RLABEL]Label1[RLABEL]Label2[DLABEL]Label1...
&H209D7,[DITTO]    <- point this location at the previous string
//...              <- commented out
STOP               <- stop processing
```

For each line, the 2006 inserter encoded the text with the hacked encoding and writes it at the current
offset, then wrote `offset + $C00000` to the pointer location given at the start of the line.
After all lines were written it resolved `RLABEL`/`DLABEL` across the file. A line with no
pointer was written without updating any pointer.

Tags in these files: `TAB NORMAL /B /I BOLD B SMALL ITALIC I BLURB1-8 JUMP CHACHA SHIINE
RIIYA/RIYA SERAVI BREAK END CHOICE2-5/CHOOSE2-5 PAUSE PAW(S) TEARDROP NOTE HEART RLABEL DLABEL`,
`TEST FLAG A x,y`, `SET FLAG A x,y`, `CLEAR FLAG A x,y`, and `[hex]` for a raw byte.

Translation status of the files:

* `TRANS1.TXT`: block 1 (title screen and save bird), written at `$3E300`.
* `TRANS4.TXT`, `trans4main.txt`: the start of block 4 (the opening village scene).
* `trans4tagalog.txt`: a Tagalog test of block 4.
* `translatedscript4.txt`: rough draft notes.

### 6.4 Python extractor

`tools/extract_script.py` dumps the four blocks from the clean ROM to `script/extracted/`. For
each block it writes `scriptN.txt` (readable, UTF-8) and `scriptN.tsv` (one row per string). The
decoding logic, ROM layout and control-code definitions are in `tools/akatext.py`, which other
tools can import.

```
python tools/extract_script.py ["Akazukin Chacha (Japan).sfc"] [-o script/extracted] [--blocks 1,4] [--no-pointers]
```

Each string starts with a `@Cxxxxx refs: …` header: the string's label (§6.5), then the pointer
locations found for it. Places inside a string that something points at appear as
`[LABEL @Cxxxxx]`. Strings end where the text cannot run on: at `[END]`, `[JUMP]` or
`[CHOICEn]` (a choice always jumps to one of its targets; every one of the 140 choices is followed
by a label). So the text after a choice is a string of its own, such as the chapter 3 opening
`@C5A8FB`. A `[LABEL]` inside a string is always one the text before it runs into, after a `[PAUSE]`.

The extractor also writes `pointers.tsv`, with one row for every known pointer to text. These
are the locations an inserter has to rewrite when it moves strings.

| Column | Meaning |
|---|---|
| `ptr_offset`, `ptr_cpu` | Where the 3-byte pointer is stored (for `code_split`, where the low word is) |
| `target_offset`, `target_cpu`, `target_block` | What it points to in the original ROM |
| `target_label` | The target's label (`@C62099`), or `$C3E25E` for a fixed address outside the script. The inserter writes the label's new address here. |
| `target_kind` | One of the following:<br>• `start`: start of a string<br>• `after_pause`: mid-string entry point right after a `[PAUSE]` (or one listed in `akatext.EXTRA_ENTRY_POINTS`)<br>• `mid`: anywhere else inside a string<br>• `empty`: a bare `FF 00` |
| `type` | One of the following:<br>• `c3_record`: NPC/event record in bank `$C3`<br>• `event_0006`: event command "start dialogue"<br>• `event_0007`: event command `0007` (a word, then the text address)<br>• `c3_dialogue_table`: the map dialogue table at `$C3:DECB`<br>• `c1_table`: the pointer list at `$C1:0B79`<br>• `code_c0?`: a match in the code bank (the chapter tables)<br>• `other?`: unclassified; none are left<br>• `text_jump`, `text_choiceN`, `text_test`/`text_test_b`: pointers inside the script<br>• `code_split`: a pointer the code builds from two immediate operands |
| `context` | 4 bytes before the pointer, the pointer itself in brackets, and 2 bytes after |
| `note` | For `code_split`: where the bank byte is |

Pointers found by byte search are candidates. Every match in this ROM has been checked against
the bytes around it (see 7, "Matches that are not pointers"); the 14 that are not pointers are in
`akatext.IGNORE_POINTERS` and are left out.

### 6.5 Labels and translation files

Translated strings change length, so every string moves. Pointers to text therefore can't be
written as addresses in a translation. They are written as **labels**, placeholders that the
inserter resolves:

| Written as | Meaning |
|---|---|
| `@C62099` (string header) | The string whose address in the **original** ROM is `$C62099`. The name is an ID: it's the same in every translation, and doesn't say where the string will end up. |
| `[LABEL @C4104E]` | A named place inside a string, which something jumps to or an event starts at |
| `[JUMP @C62099]`, `[CHOICE2 @C60EAB @C60EAD]`, `[TEST $20,4 @C61F73]` | References to labels |
| `$C3E25E` | A fixed address outside the script blocks, written unchanged. It's the only one used: the empty "end conversation" string, in 56 places. |

The labels come from the original ROM, so every translation (English, Tagalog, …) uses the same
names, and the pointers in `pointers.tsv` stay valid for all of them.

**How the inserter resolves labels** (not written yet):
1. Encode every string, placing each one and recording the new address of every `@label` and
   `[LABEL @…]`.
2. Write each reference inside the text (`JUMP`, `CHOICEn`, `TEST`) with the new address of
   its label.
3. For every row of `pointers.tsv`, write the new address of `target_label` at `ptr_offset`. For
   `code_split` rows, write the low word there and the bank byte at the address in `note`.
4. Strings left out of a translation keep their original text, and are placed and relocated like
   the others.

Constraints the inserter must keep: a string must not cross a bank boundary (the reader uses
`INC $00`), and block 1's flag-setup strings are reached through the `$C0` tables (§7.3).

**Translation files** are copies of `script/extracted/scriptN.txt` with the Japanese replaced, for
example `translations/en/script4.txt`. Keep every `@label` header, every `[LABEL @…]` in its string,
and the logic tags in the same order. Change the text and formatting freely.

| Keep exactly, in order | Free to change |
|---|---|
| `[JUMP]`, `[CHOICEn]`, `[TEST]`, `[TEST B]`, `[SET]`, `[CLEAR]`, `[GIVE ITEM]`, `[SFX]`, raw codes such as `[0F C8 00 02 00]`, speakers (`[SPEAKER]`, `[CHACHA]`, `[SHIINE]`, `[RIYA]`, `[SERAVI]`, `[SAVEBIRD]`), `[LABEL]`, `[END]` | Text, `[BREAK]`, `[PAUSE]`, `[BLURB1-8]`, `[NORMAL]`, `[BOLD]`, `[LAZY]`, `[HEART]`, `[TEARDROP]`, `[NOTE]`, `[PAW]` |

**Quizzes:** each question is a `[CHOICE3]` whose wrong options all jump to the "wrong" label
(`@C5ED61` ざんねんでした in クイーズ's quiz) and whose right option jumps to the next question.
Which option is right is fixed by the order of the targets, so **a translation must keep the right
answer on the same line**. In クイーズ's 第1問, for example, the third line (北きょくせい) is
right. Don't reorder the answers. The last question (せいかいは？ ぶー / ぶー / ぴんぽ～ん) is a joke:
the answer is the option that says "ding-dong".

**Fake choices:** 10 of the 140 `[CHOICEn]` jump to the same label for every option. For example,
Chacha's ひどぉーい！！ / 元にもどして！！ / おじさんのバカ (`$C5DBCF`) is a `[CHOICE2]` whose two
options are the last two lines; the player picks one and nothing changes. Keep them as choices: the
lines before the `[CHOICEn]` are the options, one per line.

A `[LABEL]` that follows a `[PAUSE]` has to stay at the start of a balloon, because an event
script starts the dialogue there. A file may hold only some strings; the rest count as
untranslated.

**Checking:** `python tools/check_translation.py translations/en/script4.txt` compares a file with
its original dump. It reports:
* unknown or duplicate labels
* references to labels that don't exist
* logic tags that are missing, added or reordered, with the first difference for each string
* labels moved away from the start of a balloon
* how many strings are still untranslated

For example, dropping the `[JUMP @C62099]` from one of the chapter 1 villagers (§5.6), which would
stop the carnival scene from ever playing, is reported as `@C61F73: logic tag 3 should be [JUMP
@C62099], found [END]`.

The old insertion format (§6.3) writes absolute pointer locations and `RLABEL`/`DLABEL` pairs per
file, which is why it doesn't carry over between translations.

---

## 7. Event scripts and text pointers

### 7.1 The interpreter (`$C0:9F22`)

The disassembly is in `CODE.txt`. For each active object `X`:

1. If `$2030,X` (the object's script pointer) is 0, skip the object.
2. Store the script pointer at `$18`, with bank `$C2` at `$1A`.
3. Read a word from `[$18]`. If it is `$45` or higher, return.
4. Otherwise jump through the table at `$C0:9F65`, using entry `(cmd & $7F) * 2`.

Event commands are 16-bit words, followed by their arguments. From `docs/ROM.TXT`:

| Cmd | Meaning |
|---|---|
| `0004` | Wait XXYY units |
| `0005` | Walk the character: speed XXYY, distance ZZAA, direction BBCC |
| `0006` | **Start dialogue**: a 3-byte pointer to the text follows |
| `000C` | Turn the current character to direction XXYY |
| `0011` | Play animation sequence XXYY |
| `0018` | If story flag WWWW is set, jump to TTTT (§5.6) |
| `0040` | Set story flag WWWW (§5.6) |
| `0041` | Clear story flag WWWW (§5.6) |

Animation IDs used with `0011`: `0002` walk, `0004` slide down?, `00D4` surprise, `012E` jump,
`0144` toggle show/hide, `014A` Riya turns into a boy, `0172` Riya turns into a wolf (used by text effect `12`, §5.2), `018C` Riya turns into a wolf *(from `docs/ROM.TXT`; may be another variant)*, `0194`
twirl, `025E` drop down, `042C` stand still?

Example from `$C2:0888`: `06 00 | 00 00 C6` shows the dialogue at `$C6:0000`. The pointer itself
sits at file `$2088A`.

Command `0006` calls `$C0:A992`, which stores the pointer in `$090A`/`$090C` and finds the
speaker's object through `$C0:6EE2`. That routine scans 30 object slots of `$40` bytes each,
starting at `$7E:2000`.

### 7.2 Pointer table (`docs/KEWL.CSV`)

The file has 93 rows, one per string in block 4:

```
text_offset, first_control_byte, pointer_location_1, pointer_location_2, ...
&h60000,&h20,&h2088A,&h20895,&h29CAE,&h32233,&h33C44,&h3E005
```

* The pointer locations are in the event scripts (`$2xxxx` is bank `$C2`, `$3xxxx` is bank
  `$C3`). Several scenes can share one string.
* The first control byte is usually the blurb code (`$20`–`$28`). `$04` means the string starts
  with a flag test and `$0A`, `$0F`, `$14` are other control codes.
* `docs/POINTERS.XLS` and `KEWL.XLS` are the spreadsheet versions.
* Checked against the ROM, 91 of the 93 rows are correct. There are three errors:
  * `$20895` is listed under `$60000` but actually points to `$60022`.
  * `$60003` is in the middle of the first string, not a string start.
  * `$62882` is a mid-string entry point after a `[PAUSE]`, not a string start (§7.3).

`script/extracted/pointers.tsv` (§6.4) replaces this file. It covers all four blocks.

### 7.3 Pointer survey

This section summarizes `tools/extract_script.py` run on the clean ROM. Every piece of dialogue
is reached through a 24-bit `$Cx` pointer, so translated text **can be moved and resized**,
provided every pointer to it is rewritten. That is how the 2006 inserter worked: it wrote each
string at a new offset and then updated the pointer location given on that line.

**How strings are reached** (1,794 strings):

| | Count |
|---|---|
| Referenced by at least one pointer outside the text | 1,069 |
| Reached only from other text (`JUMP`, `CHOICE`, `TEST`) | 697 |
| No pointer found | 28 |
| Referenced by **more than one** pointer (all must be updated) | 281 |

**Where the pointers are** (3,330 in total; the `type` column of `pointers.tsv`):

| Type | Count | Where | Notes |
|---|---|---|---|
| `c3_record` | 1,646 | Bank `$C3`, `$30000`–`$3E279` | Records describing NPCs or events. The pointer follows a word of `0004`, `0000` or `0002`; for example `$30C44`: `04 00 [2C 1C C6]`. Probably the `$17`-byte records per map read at `$C0:6BBE` (`docs/ARRGH.TXT`). Most NPC dialogue comes from here. |
| `text_*` | 1,157 | Inside the script | Arguments of `JUMP`, `CHOICEn` and `TEST`. Relocated through labels. |
| `c1_table` | 229 | Bank `$C1` | One table of packed 3-byte pointers at `$C1:0B79`–`$C1:0E27`, all into block 2 (`$C4xxxx`), read at `$C1:CC03` with a random index: short shouts, possibly said in battle *(?)*. |
| `event_0006` | 181 | Banks `$C2`/`$C3` | Event command `0006` "start dialogue": `06 00 [LL HH Cx]`. |
| `c3_dialogue_table` | 81 | `$3DED3`–`$3E259` | The map dialogue table at `$C3:DECB`: 83 entries of 11 bytes, ended by `FFFF`. Words 0 and 2 are matched against `$0330`/`$0332`, word 4 is a flag that must be set (0 = none), word 6 is the kind, then 3 bytes. Kind 0: a text pointer (read at `$C0:9402` into `$090A`). Kind 1 (entries 2 and 3): a number for `$0348` (read at `$C0:9391`), not text. |
| `code_c0?` | 24 | Bank `$C0` | The chapter tables below. |
| `event_0007` | 10 | Bank `$C2` | Event command `0007`: `07 00`, a word (`01`, `02`, `03`, `0A`, `62`, `8C`), then `[LL HH Cx]`. It usually follows an `0006`, as at `$20F2D`/`$20F34`. What the word does is not known. |
| `code_split` | 2 | `$C0:B397`, `$C0:B529` | Title-screen messages. The code loads the address as two separate operands (`LDA #lo` … `LDX #bank`), so a byte search cannot find them. They are listed by hand in `akatext.KNOWN_SPLIT_POINTERS`. |

**Pointer tables in bank `$C0`.** Each entry is 4 bytes: a 3-byte pointer followed by `$00`.

| Table | Entries | Targets |
|---|---|---|
| `$C0:4D51`–`$4D7D` | 12 | Strings in block 1 that only set flags (`$C3E37E`, `$C3E427`, …), plus empty strings at `$C3E260`–`$C3E272`. `TRANS1.TXT` rewrote two of them. Possibly one entry per chapter *(?)*. |
| `$C0:AA6E`–`$AAC9` | 24 (2 × 12) | The first 12 point at chapter title strings (`第1話` …) in block 1. The second 12 point at the text **after the `[PAUSE]`** in those same strings. |
| `$C3:DECB`–`$E25B` | 83 × 11 bytes | The map dialogue table (`c3_dialogue_table` above). |

In both tables only entries 1–7 and 10 point at real strings. Entries 8, 9, 11 and 12 point at
the empty strings at `$C3E260`–`$C3E276`, so the game appears to have 8 chapters. Entry 10
is the eighth chapter (its title card says `第8話！`), so the chapter number in `$0320` jumps from
7 to 10. Both tables are read with index (`$0320` − 1) × 4: `$4D51` at `$C0:94B6`, `$AA6E` at
`$C0:B503`.

All of these strings are in block 1, so the extractor already dumps them. Each chapter title card
is one string in three parts:
* `[RIYA]` announces the chapter (`第1話！`) and `[PAUSE]`s.
* `[CHACHA]` says the title. The second half of the `$AA6E` table points here.
* `[SHIINE]` finishes with `…の巻`. This part is reached through a label from other text.

The flag-setup strings contain only `[SET]`/`[CLEAR]` codes and need no
translation.

**What an inserter has to handle:**

1. **Pointers that don't point at the start of a string.** The `target_kind` column shows them:
   * Some point just after a `[PAUSE]` (for example `$30E6C` → `$C62882`, and the second half of
     `$C0:AA6E`).
   * One NPC record points elsewhere inside a string (`$315FA` → `$C5D26E`, see above).
   * 28 point at other places inside a string that are not labels. For example, the
     title-screen pointer `$C3E27C` skips the string's leading `FF 20` blurb code.

   For all of these, the inserter has to work out where that point falls in the new text.
2. **Empty strings.** 322 pointers target a bare `FF 00`. Most of these are the run of
   `FF 00 FF 00 …` at `$C3E25E`–`$C3E279` just before block 1. `$C3E25E` is the usual "end the
   conversation" target of `TEST`. Keep those addresses valid, or point the pointers at
   another `FF 00`.
3. **Split pointers in code.** Only the two title-screen ones are known. Others would have to be
   found by tracing the code.
4. **The 28 strings with no pointer found.** These are:
   * `$03E296`: reached through a split pointer
   * empty `FF 00` strings, such as `$61BEE`
   * pieces that start with a control code, such as `$41E94` and `$42FF5`
   * possibly dead text, or text reached through an address the code computes

   Check them in an emulator before assuming they are unused.
5. **A string must not cross a 64 KB bank boundary.** The text reader steps through its pointer
   with `INC $00`, which never carries into the bank byte `$02`. The original blocks end just
   before `$xxFFFF`. Pointers are 24-bit, so text can go in any bank, including free space or an
   expanded ROM, as long as each string stays within one bank.
6. **Strings end at `[JUMP]` as well as `[END]`.** The bytes after a `[JUMP]` begin a new string
   with its own pointers. The 2006 dumps split only at `[END]`.

**Matches that are not pointers.** A raw byte search also finds data that merely looks like a
pointer. `00 00 C6` is common, so `@C60000` had 10 matches and only `$2088A`
(an `0006` command) is real. These 14 were checked by hand and are left out
(`akatext.IGNORE_POINTERS`, `ignorePointers` in `explorer.json`). Writing a new address over
them would break code or data:

| Location | Points at | What the bytes are |
|---|---|---|
| `$04D38` | `@C60000` | word table just before the chapter table at `$C0:4D51` |
| `$059E7` | `@C60000` | repeating data |
| `$0602F`, `$07A05` | `@C60000`, `@C3E27A` | operands of `JSR $9562 / JML $C60000` and `JML $C3E27A`: jumps into the start of the text, probably deliberate crashes in copy-protection checks (`$7A05` follows checks of the ROM header) |
| `$0B83F` | `@C4202E` | code: `JSR $2EEB / JSR $B8C4` |
| `$1125C`, `$11262` | `@C40000`, `@C60000` | a list of bank numbers `C0`, `C1` … `D4` |
| `$13610` | `@C60000` | palette colours |
| `$16574` | `@C48D18` | code: `LDA [$18],Y / STA $53C4` |
| `$29CAE`, `$2B0F9` | `@C60000`, `@C45CC5` | tile data |
| `$32233`, `$33C44` | `@C60000` | shifted 1 and 2 bytes onto the real record pointers at `$32234` and `$33C46` |
| `$3E005` | `@C60000` | misaligned in the map dialogue table, overlapping the real pointer at `$3E007` |

To check a new match: real pointers sit in a structure, at the same place in records a fixed
distance apart (`$17` bytes for NPC records, 11 for the map dialogue table), after `06 00` or
`07 00 xx 00` in event scripts, or in a table the code reads. The inserter also stops if two
pointers share a byte.

**Entry points that follow no `[PAUSE]`.** The search only looks for pointers to string starts,
jump targets and the token after each `[PAUSE]`. One NPC record starts a dialogue elsewhere:
`$315FA` → `$C5D26E`, inside `@C5D1ED` after `[0F 1C 00 02 00]`. It is listed in
`akatext.EXTRA_ENTRY_POINTS` (`extraEntryPoints` in `explorer.json`), so it becomes the label
`[LABEL @C5D26E]` and is relocated. A scan of every NPC record, event command and table entry
found no others.

Other pointers that are hard-coded in the program code:

| Location | Original value | Use |
|---|---|---|
| `$C0:B397` | `LDA #$E27C / LDX #$C3` | Title screen: "which one do you want to play" message (skips the `FF 20` at `$C3E27A`) |
| `$C0:B529` | `LDA #$E296 … LDA #$C3` | Title screen: "press START" message |
| `$C0:4D51`–`$4D7D` | 12 × (ptr24 + `00`) | Flag-setup scripts (see the table above) |
| `$C0:AA6E`–`$AAC9` | 24 × (ptr24 + `00`) | Chapter titles and the text after their `[PAUSE]` |

---

## 8. RAM map (`$7E`)

| Address | Size | Meaning |
|---|---|---|
| `$00`–`$02` | long | Text read pointer `[$00]` (direct page) |
| `$06`, `$0C` | long | Destination pointers for the top and bottom glyph tiles in the blit buffer |
| `$12` | word | Row counter in the glyph blitter |
| `$18`–`$1A` | long | Event-script pointer (bank `$C2`) |
| `$30` | word | Indirect jump vector for event commands ("script offset holder") |
| `$0320` | word | Region index used with the NPC records at `$C3:0000` *(?)* |
| `$0328` | word | Maximum hearts (raised by the ハート item, up to 20; see `FF 0C`) |
| `$0514`–`$0533` | bytes | **Item counts**, one byte per item number, capped at 99 (`FF 0C`) |
| `$0322` | word | Current area (1–8), from the map table (§3.6) |
| `$0324` | word | Current tileset (1–8), from the map table (§3.6) |
| `$0326` | word | **Current map number** (1–60), the index into `$C7:0000` (§3.5) |
| `$3980` | | BG2 (field) tilemap buffer, copied by DMA to VRAM word `$6800` by `$C0:5E3B` |
| `$7F:0000` | `$10000` | Unpacked area map: 256 × 128 metatile words (§3.6) |
| `$087F` | byte | Copy of `$213E` (PPU status) |
| `$08BB` | word | Joypad 1 state |
| `$090A`/`$090C` | long | **Dialogue text pointer** |
| `$0934` | word | Current blurb type (0–7) |
| `$0938` | word | Text output position in the tile buffer (`+$80` per line) |
| `$0942` | word | Current glyph index being drawn |
| `$0944` | word | Font-set offset (normal, bold, or lazy/small) |
| `$0946` | word | Current column in the blurb |
| `$0948` | word | Current line in the blurb |
| `$094A` | byte | Blit mode flag (checked in the blit loop) |
| `$094E` | word | Speaker object index (set by `$C0:A992`) |
| `$0534`–`$0633` | 256 bytes? | **Story flags A**, a bit array (§5.6). The script uses `$0534`–`$0598`. |
| `$0634`– | ? | **Flags B**, a bit array (§5.6) |
| `$0932` | word | Argument byte count of the current text control code |
| `$09B8` | byte | Temporary storage for the flag routines' mask |
| `$0961` | byte | Pending DMA flags (bits 0–2: channels; bits 6 and 7 trigger the routines at `$5CA8`/`$5CD2`) |
| `$0A00` | word | `MID_COL` (new, VFW): the column is half-filled |
| `$0A02` | word | `MID_CHAR` (new, VFW): the glyph straddles two columns |
| `$0A04` | word | `CTR_COL` (new, auto-wrap): length of the next word |
| `$0A06` | word | `BLURB_W` (new, auto-wrap): width of the current blurb |
| `$2000`+`$40·n` | 30 slots | Object/actor table (below) |
| `$D63A`–`$D63E` | | Scratch space for collision/tile lookups (`$C0:73FB`) |
| `$FA58`, `$FA72` | word | Scratch space for the dialogue speaker lookup |
| `$FAF0` | word | VRAM destination address for DMA |
| `$FB1E` | word | Current object index in the event interpreter |

Object record at `$7E:2000 + $40·n`:

| Offset | Meaning |
|---|---|
| `+00` | Active flag or type (`& $0F` is tested by the interpreter) |
| `+02` | Sprite/character ID: 1 Chacha, 2 Shiine, 3 Riya |
| `+06` | Animation frame |
| `+08` | Counter |
| `+10`, `+12` | X, Y position |
| `+20` | Pointer to a work area (`$F954`, `$F994`, …) |
| `+2A` | ? |
| `+30` | Event-script pointer (offset into bank `$C2`) |
| `+3A` | Event-script program counter or animation counter |
| `+780` (`$2780,X`) | Cached collision result |

---

## 9. Text engine hooks (the patch)

The text engine is in bank `$C0`. The original routines are:

| Address | Routine |
|---|---|
| `$C0:3FC7` / `$3FCD` | Start of the text loop / loop entry for the next character |
| `$C0:3FD9` | Byte dispatcher (originally `CMP #$FC`, `#$FD`, …, the 2-byte lead checks) |
| `$C0:3FFC` | Continue after a line break |
| `$C0:4019` | Control-code handler |
| `$C0:40EC` | Draw a normal glyph |
| `$C0:4439` | Draw the glyph in `$0942` at the current column |
| `$C0:44F3` | `[BREAK]`: pad the rest of the line with blanks |

`src/TRANS.ASM` changes the following:

| Patch at | Change |
|---|---|
| `$3FC7` | Calls `PRE_CLR` and clears the font-set offset (VFW only) |
| `$3FD9` | New dispatcher: `<$31` goes to control codes; `$BE` (space) runs the auto-wrap check; `$31`–`$7F` go to `DICT_CODE`; `≥$80` draws glyph `byte−$80` |
| `$42AD`, `$451F` | Call `FILL_LINE` (VFW-aware line padding) |
| `$4392` / `$439B` | Bold offset `$0100`→`$0080`; Lazy offset `$0200`→`$0100` |
| `$4451` | `NOP` (shortens the blit buffer offset) |
| `$4461` | New 8-row glyph blit loop that calls `VFW_CODE`, then `TEST_COL` |
| `$44B0` / `$44CB` | Glyph size `$1C` (28) → `$0E` (14) |
| `$44F6` / `$44FB` | `[BREAK]` pads to 16 columns, using glyph `$3E` |
| `$B397` / `$B529` | Title screen string pointers, moved to `$C0:C200` / `$C0:C21D` |
| `$BC10` | `DICT_CODE` and `TBLDCT` |
| `$BE00` | `WRAP_CODE`: looks ahead to the next space or control code and breaks the line if `column + word length ≥ blurb width` |
| `$C000` | `VFW_CODE` (nibble-shifting blitter) and `TEST_COL` |
| `$C100` | `FontWidth` table |
| `$C180` | Dictionary strings (`DICT_TBL`) |
| `$C200` | English title screen strings |
| `$158000` | Font |

---

## 10. Build

**Requirements:**
* **cc65**, for its `ca65` assembler and `ld65` linker. The project page is
  <https://github.com/oliverschmidt/cc65>. For Windows, download the snapshot build
  <https://sourceforge.net/projects/cc65/files/cc65-snapshot-win64.zip> and unzip it.
  `COMPILE.BAT` looks in `%CC65_HOME%\bin` (default `C:\Tools\compilers\cc65`) and then on
  `PATH`.
* **Python 3**, for `tools/insert_translation.py`.
* The clean ROM, `Akazukin Chacha (Japan).sfc`, in the repository root.

**Building:**

```bat
COMPILE.BAT                       :: code patch only  -> patch.ips, code.sfc
COMPILE.BAT translation-en.json   :: also the script  -> patched.sfc
```

`COMPILE.BAT` runs these steps:

```bat
ca65 --cpu 65816 -I src -l obj\trans.lst -o obj\trans.o src\TRANS.ASM
ld65 -C trans.cfg -m obj\trans.map -o patch.ips obj\trans.o
python tools\insert_translation.py --ips patch.ips -o code.sfc
python tools\insert_translation.py translation-en.json --ips patch.ips -o patched.sfc
```

**How the patch is built:**
* The source writes an IPS file directly. Each `Patch addr` … `Eop 0` block in the ASM becomes one
  IPS record.
* `Patch` writes the file offset and a length, then `.org addr` so labels get their SNES
  addresses. The length is the distance between two labels that `Patch` and `Eop` define. ca65
  resolves it at the end of assembly.
* `Eop` refuses empty records and records over `$FFFF` bytes.
* `trans.cfg` only copies the bytes out in order, with no padding.

`patch.ips` is a normal IPS file, so any IPS tool can apply it. Every code change and string is in
the free `$FF` space of bank `$C0` (§3.2), so it never touches the script blocks. The inserter
also refuses to write a string over bytes the IPS wrote.

**Build switches in `TRANS.ASM`:**
* `IPS_SMCHDR`: set to YES to add `$200` to every offset when patching a headered `.smc`.
* `VFW_ENABLED`: `1` for the variable-width font (the default), `0` for the fixed 8×14 font.

The `.charmap` in `TRANS.ASM` turns ASCII in `.byte "..."` strings into the translated encoding
(§5.3): letters, digits, space, and all the punctuation the font has. Characters without a mapping
pass through unchanged, which in this encoding makes them control codes, so add a mapping before
using a new one. The source characters are written as numbers (`.charmap $41 + i, …`), because
ca65 also runs character constants such as `'A'` through the charmap.

### Inserting the translation

`tools/insert_translation.py` builds the patched ROM from the code patch and a translation JSON
saved by `AkazukinChaChaExplorer` (File > Save translation). The JSON already holds the encoded
bytes and the new address of every string that changes, and every pointer's new target, so the
tool only writes bytes:

```bat
python tools/insert_translation.py translation-en.json --ips patch.ips -o patched.sfc
python tools/insert_translation.py --ips patch.ips -o code.sfc               :: code patch only
python tools/insert_translation.py translation-en.json --base other.sfc -o out.sfc
```

**Steps:**
1. Apply each `--ips` patch to the base ROM. The default base is the clean ROM.
2. Grow the ROM to the layout's size: 2 MB for the default layout.
3. Write the strings and pointers.
4. Fix the header checksum.

**It stops without writing anything if:**
* a string has errors;
* the layout overflows;
* a string falls outside its region or crosses a bank;
* strings overlap each other, or overlap bytes the IPS wrote;
* two pointers share a byte (one of them is a search match that is not a pointer: add it to
  `ignorePointers`).

`--force` builds anyway.

**Skipped pointers:** a pointer whose bytes in the base are neither the old nor the new target is
skipped and listed. With `patch.ips` applied, this always happens to the two title-screen
pointers (`$C0:B397`, `$C0:B529`), because the ASM points them at its own English strings.

**Other options:**
* `--skip-uncertain`: leave out bank `$C0` search matches outside the known tables (none at
  present: the ones that were not pointers are in `ignorePointers`).
* `--clear-freed`: fill the freed original script ranges with `$FF`.
* `--patch FILE.ips`: write an IPS of the result against the clean ROM, with RLE records for the
  expansion fill. A `.bps` needs `flips.exe` in the repository root or on `PATH`.

### Fixed in the ca65 port

These were wrong in the first ca65 port (commit `44cb840`) and are fixed now:

1. **No valid patch was produced.** IPS lengths were written as `$0000`, and ld65 padded the
   output to 1.5 MB with zeros. Records now carry real lengths, and `trans.cfg` has no fill.
2. **The dispatcher overwrote `$C0:3FFC`.** The port ended the `$3FD9` hook with `JMP $3FFC`, which
   made it 3 bytes longer than the original. Its last byte replaced the `REP #$30` at `$3FFC`, the
   point every control-code handler returns to, so the first `[BREAK]` would have crashed. It now
   branches straight to `$3FFC` like the 2006 code, and an `.assert` keeps the hook below `$3FFC`.
3. **The charmap only mapped `A`, `a` and `0`.** `.charmap 'A' + i` ran `'A'` through the charmap
   being built, so every later letter mapped the wrong character. The title-screen and dictionary
   strings came out as raw ASCII, which this encoding reads as control and dictionary codes. The
   IPS header came out as `P\x80TCH`.
4. **Punctuation was off by one, and `'` wasn't mapped.** `.`, `,` and `!` were `$C1`, `$C2` and
   `$C5`; the font has them at `$C0`, `$C1` and `$C4` (§5.3). "Don't" put a raw `$27`
   (`[BLURB8]`) into the save prompt.
5. **The dictionary and title strings overwrote script text.** `DICT_TBL` was at `$5C600`, inside
   script block 3, and the title strings were at `$3E27C`, inside block 1. Both now live in bank
   `$C0` (`$C180` and `$C200`).

Apart from these fixes, the assembled code matches the 2006 build in `AKA.SMC`:
* **Dispatcher and hooks:** identical byte for byte.
* **`DICT_CODE`, `WRAP_CODE`, `VFW_CODE`:** the only differences are bank bytes `$00` where x816
  wrote `$C0` (the same ROM in HiROM), and two `BCC @Out` that branch straight to `@Out` instead of
  to a `BRA @Out`.
* **The font** differs, because `FONTVFW.BIN` was redrawn after 2006.

### Known issues

1. `TEST_COL` is marked "buggy, causes crashes" in the original source. This has not been checked.
2. `AUTOWRAP` adds with `ADC $0946` without clearing carry first, so the carry left over from the
   previous `CMP` can add 1 to the sum.
3. **The patched ROM has not been run in an emulator yet.** The checks so far compare bytes with
   the 2006 build and decode the strings.
