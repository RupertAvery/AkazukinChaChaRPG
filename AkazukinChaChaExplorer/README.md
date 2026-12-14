# Akazukin Chacha Explorer

A WPF tool (.NET 8, no NuGet packages) for browsing the original ROM and translating the
script. The tree on the left holds the ROM, scripts, graphics and maps. The page on the right
changes with the selection.

```
dotnet run --project AkazukinChaChaExplorer
```

At start-up the explorer opens the last ROM used, or looks for `Akazukin Chacha (Japan).sfc`
next to the program and in its parent folders. When run from this repository it finds the
repository's ROM, table and fonts. Open a ROM with **File > Open ROM**. Headerless and
copier-headed ROMs both work.

## Pages

| Tree node | Page |
|---|---|
| ROM | ROM details and the **translation layout**: the layout strategy (2 MB expansion or in place), where every block ends up, region usage, how many pointers change, and per-string errors. |
| Scripts > scriptN | The strings of a script bank, with a filter. Selecting a string shows the original dump (the same text as `tools/extract_script.py` writes), its references, a box to type the translation, and a balloon preview. |
| Scripts > Pointer tables > table | A table of text pointers the game code reads (from `pointerTables` in `Config/explorer.json`): what it is for, the code that reads it, and for each entry where it points, what kind of place that is (string start, inside a string, empty string) and the text there. Click a target to go to the text. |
| Scripts > Pointers by type > type | Every pointer to text found outside the script, grouped by what holds it (NPC records, event commands `0006` and `0007`, the map dialogue table, bank `$C1`, code, and so on), with the bytes around each one. |
| Graphics > group > sheet | A tile sheet from `Config/graphics.json`, with palette-set, sub-palette, tiles-per-row and zoom controls. Hover a tile to see its offset. |
| Graphics > Speech balloons | Every `BLURB` type at full English capacity, next to the first original string that uses it. |
| Maps > Area n > Map m | The field map (BG2), its 1,024 VRAM tiles in their own palettes, its 512 metatiles, and its loading list. |

## Translating

* Use **Copy original** to start from the original text. It keeps every tag and `[LABEL]` in place.
* A string ends at `[END]`, `[JUMP]` or `[CHOICEn]`, so the text after a choice is a string of its
  own (the chapter 3 opening is `@C5A8FB`). Translations saved when strings ran on past a choice
  are split when they are opened: the text after such a `[LABEL]` moves to that string, and a
  message lists what moved. Save to keep it.
* Line breaks in the box are only for reading. Use `[BREAK]` for a new line and `[PAUSE]` for a new balloon.
* The rules are those of README §6.5: logic tags (`JUMP`, `CHOICEn`, `TEST/SET/CLEAR FLAG`, `GIVE ITEM`,
  `SFX`, raw codes such as `[0F C8 00 02 00]`, speakers, `LABEL`, `END`) must stay in order. Text and
  formatting can change.
* Below the box:
  * the encoded size, compared with the original;
  * characters the English font doesn't have;
  * missing labels;
  * logic-tag differences.
* **The preview** draws each balloon with its frame from the UI tiles and the text in the English font:
  * variable width (VFW) by default;
  * the fixed 8×14 font with **Fixed-width font**;
  * **Japanese preview** adds the original balloons;
  * **Auto-wrap** breaks lines at spaces, like the patch's `WRAP_CODE`.

  Balloons that need more lines or columns than their `BLURB` holds are drawn bigger, with a
  warning. Japanese characters left in a translation are drawn with the Japanese font.

## Finding your way around the script

* **References**, under the original, list the labels the string's `JUMP`, `CHOICEn` and
  `TEST FLAG` tags go to (→), and the strings elsewhere whose tags come to this string or one of its
  inner labels (←). Click a label to go there; double-click or Enter works too. A jump to an inner
  label selects its `[LABEL …]` line; following an incoming reference selects the tag that comes here.
* The references also list the pointers from **outside the script** that start the string or one
  of its labels (⇐), such as the event command at `$020C16` that opens chapter 3. Click one to see
  it in its pointer table or with the other pointers of its type.
* **Ctrl+click** a label in the original or the translation, or put the caret on it and press **F12**.
* **Ctrl+G** (Search > Go to label) takes a label or an address: `@C62099`, `C62099` (CPU) or
  `062099` / `0x62099` (file offset). Labels that match are listed as you type; an address inside a
  string goes to that string. It starts with the label under the caret.
* **Alt+Left / Alt+Right** (or the mouse's back and forward buttons) step back and forward through
  the places these jumps came from.
* **Ctrl+F** opens Find. It stays open: **Enter / F3** find the next match, **Shift+Enter /
  Shift+F3** the previous one, also with the dialog closed. Matches can be in the original, the
  translation or the labels, in the current bank or all of them, and the search wraps around.
  * **Romaji** searches the original for the kana: `arimasen` finds ありません and アリマセン. Hepburn
    or Kunrei spellings (`shi`/`si`, `tsu`/`tu`, `ja`/`zya`), `nn` or `n'` for ん, double consonants
    for っ and `-` for ー. ず/づ and じ/ぢ match each other. Kana typed with the option on match
    either script.
  * **Match across [tags] and line breaks** finds ありません in `あり[BREAK]ません`. It is off by
    itself when the query has `[` or `]`, so `[JUMP @C62` finds tags.
  * If a filter hides the string that matches, the filter is cleared.

**File > Save translation** writes a JSON file:

```jsonc
{
  "format": "AkazukinChaChaTranslation", "version": 2, "language": "en",
  "rom": { "md5": "0d3e54c3…", "title": "SFC CHA CHA" },
  "settings": { "useDictionary": true, "layout": "expand2mb" },
  "layout": {
    "strategy": "expand2mb", "title": "Expand ROM to 2 MB", "romSize": "200000", "overflow": false,
    "regions": [ { "name": "expansion", "start": "180000", "end": "1FFFFF", "capacity": 524288,
                   "used": 154064, "padding": 151, "free": 370073 } ],
    "freed": [ { "name": "script1", "start": "03E27A", "end": "03FFC9", "capacity": 7504, … }, … ]
  },
  "blocks": [ { "name": "script4", "start": "060000", "end": "063FB5",
                "placedStart": "1A1AAB", "placedEnd": "1A5A66", "used": 16316, … } ],
  "strings": [
    { "label": "@C60040", "block": "script4",
      "originalOffset": "060040", "originalLength": 82,
      "newOffset": "1A1AEB", "newLength": 100,
      "status": "translated",
      "original": "[BLURB1][BOLD]リーヤ…",
      "text": "[BLURB1][BOLD]Riiya[NORMAL], good morning!…",
      "data": "20149AB2…",
      "labels": [ { "label": "@C6006A", "newOffset": "1A1B28" } ] },
    { "label": "@C60092", "status": "original", "newOffset": "1A1B4F", "data": "FF2D…", … }
  ],
  "pointers": [
    { "location": "020834", "label": "@C60040", "type": "event_0006",
      "oldTarget": "C60040", "newTarget": "DA1AEB", "changed": true }, …
  ]
}
```

**How the layout works:**
* Each translated string is encoded with the translated encoding (README §5.3). That includes the
  `$31`–`$3A` dictionary, which the ROM page can turn off.
* Untranslated strings keep their original bytes and length. Their `JUMP`/`CHOICE`/`TEST FLAG`
  targets are rewritten when the strings they point at move.
* The **strategy** (picked on the ROM page, saved in the file, listed in `explorer.json` `layout`)
  says where strings go:
  * **Expand ROM to 2 MB** (default): the ROM grows to `$200000` bytes, which is the 16 Mbit the
    header already declares. Every string, translated or not, is packed in the original order into
    `$180000`–`$1FFFFF` (CPU `$D8:0000`–`$DF:FFFF`). The original script ranges are freed, which
    also ends the old patch's clash with script3 at `$05C600` (`DICT_TBL`).
  * **In place (1.5 MB)**: each block is packed into its own range, from the block's `insertStart`
    (default: its start). A block that grows past its end is reported as overflowing.
* No string crosses a bank boundary: a string that would is moved to the start of the next bank
  (the gap is reported as bank padding).

**What the file records:**
* the new offset of every string and inner label;
* the layout strategy, the patched ROM size, how full each region is, and which ranges were freed;
* `data`: the bytes to write at `newOffset` for every string that changed (translated, moved, or
  with a moved target), with the `JUMP`/`CHOICE`/`TEST FLAG` pointers already resolved. Strings
  without `data` stay as they are in the ROM;
* every pointer outside the script blocks, with its old and new target: the 3-byte pointers found
  by search, plus the two split pointers in code (`bankLocation`).

`uncertain` marks a byte-search match in bank `$C0` outside the known pointer tables, which needs
checking by hand (there are none at present). Matches that turned out not to be pointers are listed
in `ignorePointers` and never appear in the file.

**Building the ROM:** `python tools/insert_translation.py translation-en.json -o patched.sfc`
writes the strings and pointers from the file into the ROM, grows it to `layout.romSize` and fixes
the checksum (main README §10).

**Reopening:** **File > Open translation** reads the file back. Only `label` and `text` (and
`note`) are used; everything else is recomputed.

## Configuration (`Config/`)

Nothing about the game is hard-coded. Offsets can be numbers or `"0x…"`/`"$…"` strings. Relative
paths are looked up next to the config file, then in each parent folder.

| File | Contents |
|---|---|
| `explorer.json` | ROM size, title and palette base. The character table and its fixes. Script blocks, pointer search range, split pointers, pointer tables (`pointerTables`: offset of the first pointer, entry count and size, entry name, description, the code that reads it, and optionally a pointer `type` for its pointers) and what each pointer type is (`pointerTypes`), search matches that are not pointers (`ignorePointers`: never listed or rewritten), entry points inside strings that follow no `[PAUSE]` (`extraEntryPoints`; these two lists are repeated in `tools/akatext.py`, keep them in step), control codes (tag and argument kind; `terminator` ends a string), speakers and the formatting tags. Both fonts. The English glyph order, half-width (VFW) glyphs and dictionary. Speech balloons. Layout strategies (`romSize` and the `regions` strings are placed in). |
| `graphics.json` | Tile sheets in nested groups: offset, length, format (`1bpp`…`8bpp`, `font16x14`, `font8x14`), tiles per row, palette set, sub-palette, notes, optional `paletteRanges`, or a `file` to read instead of the ROM. |
| `maps.json` | Map, tileset and area table addresses, plus names for areas and maps. |

**Balloon templates** (`dialog.templates`) were copied from the BG3 tilemaps of the save states
in `saves/`:
* Each cell is a BG3 tile number in hex, with an optional `h`/`v` flip; `T` marks the text area.
* `stretchColumns` and `stretchRows` say which columns and rows to drop, or repeat, to fit another
  size.
* BLURB3, BLURB7 and BLURB8 had no capture and reuse the round art. Their `note` says so.
* Add a capture to a template as soon as a save state shows one of them.

User settings (last ROM, last translation, view options) go to
`%APPDATA%\AkazukinChaChaExplorer\settings.json`.

## Code

| Folder | Contents |
|---|---|
| `Core/` | ROM, table, decoder and `ScriptDatabase` (a port of `tools/akatext.py` and `extract_script.py`; the dump is identical for all 1,794 strings). Tag parser, translated-encoding encoder, logic check, and `TranslationProject` (layout and JSON). `Romaji` (romaji to kana) and `TextSearch` (Find). |
| `Graphics/` | SNES tile and palette decoding. Map renderer (a port of `tools/render_map.py`). Both fonts. Dialog layout and balloon drawing. |
| `ViewModels/`, `Views/` | App state, tree nodes, the pages (including the pointer pages), and the Find and Go To dialogs. |
