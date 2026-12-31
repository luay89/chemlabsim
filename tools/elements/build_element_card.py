#!/usr/bin/env python3
"""Build Assets/_ProjectV3/Resources/Data/element_card.json — the data of the element card in both languages.

Run from the repository root:  python3 tools/elements/build_element_card.py
Deterministic and idempotent. Inputs (all in the repository):

* tools/elements/element_card_ar.py       Arabic names, name origins, sample looks (hand-written)
* tools/elements/element_card_en.py       the same origins and looks in English
* tools/elements/nist_strong_lines.json   emission lines (from extract_nist_lines.py): the strong lines
  of the neutral atom and the singly ionised atom, wavelengths in air

Kept: lines of the neutral atom between 380 and 750 nm, at most MAX_LINES per element (the strongest).
Those are the lines of flames and ordinary lamps; the intensities of the ion's lines were often measured
in other light sources and are not on the same scale. Fine-structure components closer than MERGE_NM look
like one line, so only the strongest of them is kept. An element without a listed visible line gets an
empty list; nothing is filled in.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.dont_write_bytecode = True
sys.path.insert(0, HERE)
from element_card_ar import rows  # noqa: E402
from element_card_en import rows as english_rows  # noqa: E402

DATA = os.path.join(ROOT, "Assets", "_ProjectV3", "Resources", "Data")
LINES = os.path.join(HERE, "nist_strong_lines.json")
MIN_NM, MAX_NM, MAX_LINES = 380.0, 750.0, 40
MERGE_NM = 0.1


def visible(symbol, lines):
    kept = []
    for l in sorted(lines, key=lambda l: (-l["intensity"], l["nm"])):
        if l["spectrum"] == symbol + " I" and MIN_NM <= l["nm"] <= MAX_NM \
                and all(abs(l["nm"] - k["nm"]) >= MERGE_NM for k in kept):
            kept.append(l)
    return kept[:MAX_LINES]


def main():
    with open(os.path.join(DATA, "elements.json"), encoding="utf-8") as f:
        table = json.load(f)["elements"]
    with open(LINES, encoding="utf-8") as f:
        snapshot = json.load(f)
    cards = list(rows())
    if [c["symbol"] for c in cards] != [e["symbol"] for e in table]:
        sys.exit("element_card_ar.py must list the 118 elements in order of atomic number")
    english = dict(english_rows())
    if list(english) != [c["symbol"] for c in cards]:
        sys.exit("element_card_en.py must list the same elements in the same order")
    out = []
    for card, element in zip(cards, table):
        lines = visible(card["symbol"], snapshot["lines"].get(card["symbol"], []))
        out.append({"z": element["z"], **card, **english[card["symbol"]], "lines": lines})
    data = {"schemaVersion": 1, "linesSource": snapshot["source"], "linesUrl": snapshot["url"], "elements": out}
    with open(os.path.join(DATA, "element_card.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print(f"{len(out)} elements, {sum(1 for e in out if e['lines'])} with visible lines, "
          f"{sum(len(e['lines']) for e in out)} lines")


if __name__ == "__main__":
    main()
