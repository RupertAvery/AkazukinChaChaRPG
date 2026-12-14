#!/usr/bin/env python3
"""
check_translation.py - check a translated script file against the original
dump, so that every translation keeps the same labels and game logic.

Usage:
    python tools/check_translation.py translations/script4.txt [more files ...]
    python tools/check_translation.py FILE --original script/extracted/script4.txt

A translation file is a copy of script/extracted/scriptN.txt with the
Japanese text replaced (README section 6.5).  Rules:

  * Keep every string header "@Cxxxxx" (the "refs: ..." after it may go).
    The label is the string's ID; the inserter decides its new address.
  * Keep every [LABEL @Cxxxxx] inside the same string, and keep the ones
    that follow a [PAUSE] at the start of a balloon.
  * Keep the *logic* tags of each string in the same order:
      references    [JUMP @..] [CHOICEn @.. @..] [TEST $byte,bit @..] [TEST B ..]
      flags         [SET $byte,bit] [CLEAR $byte,bit]
      game effects  [GIVE ITEM ..] [SFX ..] raw codes like [0F C8 00 02 00]
      speakers      [SPEAKER ..] [CHACHA] [SHIINE] [RIYA] [SERAVI] [SAVEBIRD]
      [LABEL @..] and [END]
  * Text and *formatting* tags may change freely: [BREAK] [PAUSE]
    [BLURB1-8] [NORMAL] [BOLD] [LAZY] [HEART] [TEARDROP] [NOTE] [PAW].
  * Strings left out of the file are reported as untranslated, not as
    errors (the inserter keeps the original for those).

Exit code 1 if any file has errors.
"""

from __future__ import annotations

import argparse
import glob
import os
import re
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
EXTRACTED = os.path.join(ROOT, "script", "extracted")

HEADER = re.compile(r"^@([0-9A-F]{6})\b")
TAG = re.compile(r"\[([^\[\]]*)\]")
LABEL_REF = re.compile(r"@([0-9A-F]{6})")
FORMATTING = re.compile(r"^(BREAK|PAUSE|BLURB[1-8]|NORMAL|BOLD|LAZY|HEART|TEARDROP|NOTE|PAWS?)$")


class Script:
    """Strings of one dump or translation file."""

    def __init__(self, path: str):
        self.path = path
        self.strings: dict[str, str] = {}      # label -> body
        self.order: list[str] = []
        self.errors: list[str] = []
        current, body = None, []
        for n, line in enumerate(open(path, encoding="utf-8-sig"), 1):
            line = line.rstrip("\r\n")
            m = HEADER.match(line)
            if m:
                if current:
                    self._add(current, body)
                current, body = m.group(1), []
            elif line.startswith(";") and current is None:
                continue                         # file comment before the first string
            elif current is None:
                if line.strip():
                    self.errors.append(f"line {n}: text before the first @label")
            else:
                body.append(line)
        if current:
            self._add(current, body)

    def _add(self, label: str, body: list[str]):
        if label in self.strings:
            self.errors.append(f"@{label}: string appears twice")
        self.strings[label] = "".join(body)
        self.order.append(label)


def logic(body: str) -> list[str]:
    """The string's logic tags, in order (refs dropped from [LABEL])."""
    out = []
    for t in TAG.findall(body):
        t = " ".join(t.split())
        if FORMATTING.match(t):
            continue
        if t.startswith("LABEL"):
            t = " ".join(t.split()[:2])        # "LABEL @C4104E refs: ..." -> "LABEL @C4104E"
        out.append(t)
    return out


def labels_after_pause(body: str) -> set[str]:
    """[LABEL]s that start a balloon (directly after a [PAUSE])."""
    return set(re.findall(r"\[PAUSE\]\s*\[LABEL @([0-9A-F]{6})", body))


def defined_labels(script: Script) -> set[str]:
    out = set(script.strings)
    for body in script.strings.values():
        out |= set(re.findall(r"\[LABEL @([0-9A-F]{6})", body))
    return out


def find_original(path: str, originals: dict[str, Script]) -> Script | None:
    same = originals.get(os.path.basename(path).lower())
    if same:
        return same
    trans = Script(path)
    for orig in originals.values():               # the dump holding most of its labels
        if trans.order and sum(l in orig.strings for l in trans.order) > len(trans.order) // 2:
            return orig
    return None


def check(path: str, orig: Script, all_labels: set[str]) -> tuple[list[str], list[str]]:
    trans = Script(path)
    errors, notes = list(trans.errors), []

    unknown = [l for l in trans.order if l not in orig.strings]
    for l in unknown:
        errors.append(f"@{l}: no string with this label in {os.path.basename(orig.path)}")
    if [l for l in trans.order if l in orig.strings] != [l for l in orig.order if l in trans.strings]:
        notes.append("strings are in a different order than the original (allowed, but harder to compare)")

    for label in trans.order:
        if label not in orig.strings:
            continue
        o, t = orig.strings[label], trans.strings[label]
        moved = [l for l in re.findall(r"\[LABEL @([0-9A-F]{6})", t) if l in orig.strings and l != label]
        if moved:
            # Written against an older dump, when strings ran on past a [CHOICEn].
            errors.append(f"@{label}: " + ", ".join(f"@{l}" for l in moved) + " is now a string of its own "
                          "(strings end at [CHOICEn]); start a new entry there instead of the [LABEL]")
            continue
        lo, lt = logic(o), logic(t)
        if lo != lt:
            # point at the first difference
            i = next((k for k, (a, b) in enumerate(zip(lo, lt)) if a != b), min(len(lo), len(lt)))
            want = lo[i] if i < len(lo) else "(nothing)"
            got = lt[i] if i < len(lt) else "(nothing)"
            errors.append(f"@{label}: logic tag {i + 1} should be [{want}], found [{got}]")
        for l in labels_after_pause(o) - labels_after_pause(t):
            if f"LABEL @{l}" in lt:
                errors.append(f"@{label}: [LABEL @{l}] must stay right after a [PAUSE] "
                              "(an event script starts the dialogue there)")
        for ref in LABEL_REF.findall(" ".join(x for x in lt if not x.startswith("LABEL"))):
            if ref not in all_labels:
                errors.append(f"@{label}: reference to unknown label @{ref}")

    missing = [l for l in orig.order if l not in trans.strings]
    if missing:
        notes.append(f"{len(missing)} of {len(orig.order)} strings not in this file "
                     f"(untranslated; first: @{missing[0]})")
    return errors, notes


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1],
                                 formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__)
    ap.add_argument("files", nargs="+")
    ap.add_argument("--original", help="dump to compare against (default: script/extracted/<same name>, "
                                       "or the dump that holds the file's labels)")
    args = ap.parse_args()

    originals = {os.path.basename(p).lower(): Script(p)
                 for p in sorted(glob.glob(os.path.join(EXTRACTED, "script*.txt")))}
    if not originals:
        print("no dumps in script/extracted - run tools/extract_script.py first", file=sys.stderr)
        return 2
    all_labels = set().union(*(defined_labels(s) for s in originals.values()))

    failed = False
    for path in args.files:
        orig = Script(args.original) if args.original else find_original(path, originals)
        if orig is None:
            print(f"{path}: can't tell which script block this is; use --original")
            failed = True
            continue
        errors, notes = check(path, orig, all_labels)
        status = "OK" if not errors else f"{len(errors)} error(s)"
        print(f"{path} (vs {os.path.basename(orig.path)}): {status}")
        for e in errors:
            print(f"  error: {e}")
        for n in notes:
            print(f"  note:  {n}")
        failed |= bool(errors)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
