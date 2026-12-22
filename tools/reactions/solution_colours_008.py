#!/usr/bin/env python3
"""Solution colours 008 — four reactions whose products are all colourless in water.

Run from the repository root:  python3 tools/reactions/solution_colours_008.py
then:                          python3 tools/reactions/reactions_tool.py pack
Idempotent. color_change is the colour of the liquid after the reaction; Na+, K+, Ba2+, Cl-, OH-
and aluminate absorb no visible light, so the field is cleared. (The lilac of potassium in water
is the colour of its flame, not of the KOH solution.)
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import reactions_tool as tool  # noqa: E402

COLOURLESS = {
    "rxn_001": "NaCl",      # HCl + NaOH
    "rxn_012": "NaAlO2",    # Al + NaOH + H2O
    "rxn_019": "KOH",       # K + H2O
    "rxn_105": "BaCl2",     # Ba(OH)2 + NH4Cl
}


def main():
    _, reactions = tool.load()
    changed = []
    for r in reactions:
        if r["id"] in COLOURLESS:
            if not any(p["formula"] == COLOURLESS[r["id"]] for p in r["products"]):
                raise SystemExit("%s no longer gives %s" % (r["id"], COLOURLESS[r["id"]]))
            if r["visual_effects"]["color_change"]:
                r["visual_effects"]["color_change"] = ""
                changed.append(r["id"])
    if changed:
        tool.save(reactions)
    print("cleared: " + (", ".join(changed) or "nothing to change"))


if __name__ == "__main__":
    main()
