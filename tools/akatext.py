"""
akatext.py - Akazukin Chacha (SFC) original Japanese text decoding library.

Knows the ROM layout, the character table and the FF-prefixed control codes
of the *original* (unpatched) game.  See README.md sections 3, 5 and 7.

Used by extract_script.py; importable for future tools (inserter, etc).
"""

from __future__ import annotations

import os
from dataclasses import dataclass, field

# ---------------------------------------------------------------------------
# ROM layout
# ---------------------------------------------------------------------------

ROM_SIZE = 0x180000          # 12 Mbit HiROM, headerless
HIROM_BASE = 0xC00000        # CPU address = file offset + $C00000

# (name, start, end inclusive) - from DeScripter (tools/frmScript.frm)
SCRIPT_BLOCKS = [
    ("script1", 0x03E27A, 0x03FFC9),
    ("script2", 0x040000, 0x04FFBE),
    ("script3", 0x050000, 0x05FD04),
    ("script4", 0x060000, 0x063FB5),
]

# Where 3-byte text pointers may live (event scripts / program code).
# DeScripter searched $4D39-$32000; KEWL.CSV also has pointers up to $3E005.
POINTER_SEARCH_RANGE = (0x000000, 0x03E27A)


def to_cpu(offset: int) -> int:
    return offset + HIROM_BASE


def to_file(cpu: int) -> int:
    return (cpu & 0x3FFFFF)


def load_rom(path: str) -> bytes:
    data = open(path, "rb").read()
    if len(data) % 0x8000 == 0x200:   # strip copier header
        data = data[0x200:]
    if len(data) != ROM_SIZE:
        raise ValueError(f"{path}: unexpected ROM size {len(data):#x} (want {ROM_SIZE:#x})")
    if data[0xFFC0:0xFFCB] != b"SFC CHA CHA":
        raise ValueError(f"{path}: internal title is not 'SFC CHA CHA'")
    return data


# ---------------------------------------------------------------------------
# Character table
# ---------------------------------------------------------------------------

DEFAULT_TABLE = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                             "..", "tables", "AKAZUKIN CHA CHA (J) (Unicode).tbl")

# Corrections to known mistakes / placeholders in the Unicode table.
TABLE_FIXES = {
    0x50: "ぢ",      # table has ち (duplicate of $10)
    0xFEB2: "問",    # table has 間 (duplicate of $FDA1); the glyph has 口 inside 門, used in 第1問, 問題, 質問
}


def load_table(path: str = DEFAULT_TABLE) -> dict[int, str]:
    """Load a TBL (UTF-16 or UTF-8) into {code: text}.  Codes are 1 byte
    (00-FC) or 2 bytes (FDxx/FExx), stored as int (e.g. 0xFD80)."""
    raw = open(path, "rb").read()
    if raw[:2] in (b"\xff\xfe", b"\xfe\xff") or raw[1:2] == b"\x00":
        text = raw.decode("utf-16", errors="replace")
    else:
        text = raw.decode("utf-8-sig", errors="replace")
    table: dict[int, str] = {}
    for line in text.replace("\x00", "").splitlines():
        line = line.strip("\r\n﻿")
        if "=" not in line:
            continue
        code, _, value = line.partition("=")
        try:
            table[int(code.strip(), 16)] = value
        except ValueError:
            continue
    table.update(TABLE_FIXES)
    return table


# ---------------------------------------------------------------------------
# Control codes (FF xx)
# ---------------------------------------------------------------------------

SPEAKERS = {
    0x0001: "CHACHA",
    0x0002: "SHIINE",
    0x0003: "RIYA",
    0x000A: "SERAVI",
    0x015F: "SAVEBIRD",
}

# code -> (tag, kind)
#   kind: "none"   - no arguments
#         "raw2"   - 2 unknown bytes
#         "raw4"   - 4 unknown bytes
#         "flag"   - flag16
#         "flagp"  - flag16 + ptr24
#         "ptr"    - ptr24
#         "choice" - (code - $16) x ptr24
#         "speak"  - word speaker id
#         "word"   - one 16-bit argument, shown in hex (item, sound effect)
CONTROL_CODES = {
    0x00: ("END", "none"),
    0x01: ("BREAK", "none"),
    0x03: ("JUMP", "ptr"),
    0x04: ("TEST FLAG A", "flagp"),
    0x05: ("SET FLAG A", "flag"),
    0x06: ("CLEAR FLAG A", "flag"),
    0x09: ("PAUSE", "none"),
    0x0A: ("0A", "raw2"),
    0x0B: ("0B", "none"),
    0x0C: ("GIVE ITEM", "word"),     # add 1 to item count $7E:0514+n (README 5.2)
    0x0D: ("0D", "none"),
    0x0E: ("0E", "raw2"),
    0x0F: ("0F", "raw4"),
    0x10: ("10", "none"),
    0x11: ("11", "none"),
    0x12: ("12", "none"),
    0x13: ("NORMAL", "none"),
    0x14: ("BOLD", "none"),
    0x15: ("LAZY", "none"),
    0x16: ("16", "none"),
    0x17: ("SFX", "word"),           # play sound effect n
    0x18: ("CHOICE2", "choice"),
    0x19: ("CHOICE3", "choice"),
    0x1A: ("CHOICE4", "choice"),
    0x1B: ("CHOICE5", "choice"),
    0x1C: ("TEST FLAG B", "flagp"),
    0x1D: ("1D", "raw4"),
    0x1E: ("1E", "none"),
    0x1F: ("1F", "none"),
    **{0x20 + i: (f"BLURB{i + 1}", "none") for i in range(8)},
    0x28: ("SPEAKER", "speak"),
}


# Codes after which the reader never falls through to the next byte.
STRING_TERMINATORS = (0x00, 0x03)      # [END], [JUMP]

# ---------------------------------------------------------------------------
# Decoder
# ---------------------------------------------------------------------------

@dataclass
class Token:
    offset: int              # file offset of the token
    kind: str                # "text", "ctrl", "raw"
    text: str = ""           # decoded text for "text"
    code: int = 0            # control code (FF xx) for "ctrl", byte for "raw"
    tag: str = ""
    args: list = field(default_factory=list)
    targets: list = field(default_factory=list)   # file offsets this token points to
    target_locs: list = field(default_factory=list)  # file offsets of those 3-byte pointers
    length: int = 1


@dataclass
class String:
    offset: int
    end: int                 # offset just past the terminating FF 00
    tokens: list


class Decoder:
    def __init__(self, rom: bytes, table: dict[int, str]):
        self.rom = rom
        self.table = table
        self.warnings: list[str] = []

    def _ptr(self, at: int) -> int:
        r = self.rom
        return r[at] | (r[at + 1] << 8) | (r[at + 2] << 16)

    def _word(self, at: int) -> int:
        return self.rom[at] | (self.rom[at + 1] << 8)

    def decode_token(self, pos: int) -> Token:
        r = self.rom
        b = r[pos]

        if b == 0xFF:
            code = r[pos + 1]
            if code not in CONTROL_CODES:
                self.warnings.append(f"unknown control FF {code:02X} at ${pos:06X}")
                return Token(pos, "ctrl", code=code, tag=f"FF{code:02X}", length=2)
            tag, kind = CONTROL_CODES[code]
            a = pos + 2
            tok = Token(pos, "ctrl", code=code, tag=tag)
            if kind == "none":
                n = 0
            elif kind == "raw2":
                tok.args = list(r[a:a + 2]); n = 2
            elif kind == "raw4":
                tok.args = list(r[a:a + 4]); n = 4
            elif kind == "flag":
                w = self._word(a)
                tok.args = [w >> 3, w & 7]; n = 2
            elif kind == "flagp":
                w = self._word(a)
                p = self._ptr(a + 2)
                tok.args = [w >> 3, w & 7]
                tok.targets = [to_file(p)]
                tok.target_locs = [a + 2]; n = 5
            elif kind == "ptr":
                tok.targets = [to_file(self._ptr(a))]
                tok.target_locs = [a]; n = 3
            elif kind == "choice":
                cnt = code - 0x16
                tok.targets = [to_file(self._ptr(a + 3 * i)) for i in range(cnt)]
                tok.target_locs = [a + 3 * i for i in range(cnt)]
                n = 3 * cnt
            elif kind in ("speak", "word"):
                tok.args = [self._word(a)]; n = 2
            tok.length = 2 + n
            return tok

        if b in (0xFD, 0xFE):
            code = (b << 8) | r[pos + 1]
            ch = self.table.get(code)
            if ch is None:
                self.warnings.append(f"unknown kanji {code:04X} at ${pos:06X}")
                return Token(pos, "raw", code=code, length=2)
            return Token(pos, "text", text=ch, code=code, length=2)

        ch = self.table.get(b)
        if ch is None:
            self.warnings.append(f"unknown byte {b:02X} at ${pos:06X}")
            return Token(pos, "raw", code=b, length=1)
        return Token(pos, "text", text=ch, code=b, length=1)

    def decode_block(self, start: int, end: int) -> list[String]:
        """Split a block into strings, each terminated by FF 00 [END] or
        FF 03 [JUMP].
        Trailing $FF padding (FF FF ...) ends the block."""
        strings = []
        pos = start
        while pos <= end:
            if self.rom[pos] == 0xFF and self.rom[pos + 1] == 0xFF:
                break                                    # padding
            s_start = pos
            tokens = []
            while pos <= end:
                tok = self.decode_token(pos)
                tokens.append(tok)
                pos += tok.length
                if tok.kind == "ctrl" and tok.code in STRING_TERMINATORS:
                    break
            strings.append(String(s_start, pos, tokens))
        return strings


# Pointers that program code builds from two immediate operands, so a byte
# search cannot find them.  (lo_word_offset, bank_byte_offset, description)
KNOWN_SPLIT_POINTERS = [
    (0x00B398, 0x00B39B, "title screen 'which one' msg: LDA #lo / LDX #bank at $C0:B397"),
    (0x00B52A, 0x00B530, "title screen 'press START' msg: LDA #lo ... LDA #bank at $C0:B529"),
]


def read_split_pointer(rom: bytes, lo_at: int, bank_at: int) -> int:
    return to_file(rom[lo_at] | (rom[lo_at + 1] << 8) | (rom[bank_at] << 16))


def classify_pointer(rom: bytes, loc: int) -> str:
    """Guess what kind of data a 3-byte text pointer found at `loc` sits in.
    Based on observed patterns only (README section 7)."""
    prev = rom[loc - 2] | (rom[loc - 1] << 8) if loc >= 2 else -1
    bank = loc >> 16
    if bank == 0x00:
        return "code_c0?"            # often an accidental byte match: check by hand
    if bank == 0x01:
        return "c1_table"            # packed 3-byte pointer list into block 2
    if prev == 0x0006:
        return "event_0006"          # event command 0006 'start dialogue'
    if bank == 0x03 and prev in (0x0000, 0x0002, 0x0004):
        return "c3_record"           # NPC/event record field ($17-byte records?)
    return "other?"


def find_pointers(rom: bytes, targets: set[int],
                  search: tuple[int, int] = POINTER_SEARCH_RANGE) -> dict[int, list[int]]:
    """Find little-endian 24-bit $Cx pointers to each target file offset.
    Returns {target: [pointer locations]}.  Raw byte search, so expect the
    odd false positive (especially for short-looking addresses in code)."""
    want = {}
    for t in targets:
        cpu = to_cpu(t)
        want[bytes((cpu & 0xFF, (cpu >> 8) & 0xFF, cpu >> 16))] = t
    found: dict[int, list[int]] = {t: [] for t in targets}
    lo, hi = search
    for i in range(lo, hi - 2):
        key = rom[i:i + 3]
        t = want.get(key)
        if t is not None:
            found[t].append(i)
    return found


# ---------------------------------------------------------------------------
# Formatting
# ---------------------------------------------------------------------------

def in_script(offset: int) -> bool:
    return any(s <= offset <= e for _, s, e in SCRIPT_BLOCKS)


def label_name(offset: int) -> str:
    """How a pointer to text is written in the dump.

    Inside the script blocks: a *label*, "@C62099", named after the target's
    CPU address in the original ROM.  It is an ID, the same in every
    translation; the inserter replaces it with wherever that string ends up.
    Outside the blocks (e.g. the empty string $C3E25E): a fixed address,
    "$C3E25E", which the inserter writes unchanged."""
    return f"@{to_cpu(offset):06X}" if in_script(offset) else f"${to_cpu(offset):06X}"


def format_token(tok: Token) -> str:
    if tok.kind == "text":
        return tok.text
    if tok.kind == "raw":
        return f"[{tok.code:04X}]" if tok.code > 0xFF else f"[{tok.code:02X}]"

    tag = tok.tag
    if tok.code == 0x28:
        sid = tok.args[0]
        return f"[{SPEAKERS[sid]}]" if sid in SPEAKERS else f"[SPEAKER {sid:04X}]"
    if CONTROL_CODES.get(tok.code, ("", ""))[1] == "word":
        v = tok.args[0]
        return f"[{tag} {v:02X}]" if v <= 0xFF else f"[{tag} {v:04X}]"
    if tok.code in (0x05, 0x06):
        return f"[{tag} &H{tok.args[0]:X},{tok.args[1]}]"
    if tok.code in (0x04, 0x1C):
        return f"[{tag} &H{tok.args[0]:X},{tok.args[1]} {label_name(tok.targets[0])}]"
    if tok.targets:
        return f"[{tag} " + " ".join(label_name(t) for t in tok.targets) + "]"
    if tok.args:
        return f"[{tag} " + " ".join(f"{a:02X}" for a in tok.args) + "]"
    return f"[{tag}]"
