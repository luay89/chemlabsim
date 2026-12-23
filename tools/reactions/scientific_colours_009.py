#!/usr/bin/env python3
"""Scientific colours 009 — liquids as the absorption model gives them, solids as they really look.

Run from the repository root:  python3 tools/reactions/scientific_colours_009.py
then:                          python3 tools/reactions/reactions_tool.py pack
Idempotent. Writes reactions.json and materials.json (indent 2, UTF-8).

color_change of a solution is the colour of 0.05 M of each product through a 4.7 cm beaker at 25 °C, computed
by Engine/Chemistry/SolutionColour.cs + Speciation.cs (a test compares the two). The bench itself computes the
colour from the student's amounts; this value is what the texts and the older views show. "#FFFFFF" means that
a coloured liquid ends colourless, "" that nothing coloured was there. Iron(II) and manganese(II) at
these concentrations are all but colourless: the green and pink of the books belong to their crystals.

color_from_indicator keeps an authored colour that dissolved ions do not explain: starch-iodine, phenolphthalein,
methylene blue, the carbon of dehydrated sugar, soap.

Solid colours are typical descriptions from the CRC Handbook's "Physical Constants of Inorganic Compounds"
(as commonly quoted, e.g. on each compound's Wikipedia page), turned into a screen colour by eye.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import reactions_tool as tool  # noqa: E402

INDICATOR = {"rxn_068", "rxn_113", "rxn_115", "rxn_128", "rxn_135"}

SOLUTION = {
    "rxn_010": "#FFFFFF",  # K2SO4 + MnSO4
    "rxn_011": "#70000F",  # Fe(SCN)SO4 + K2SO4
    "rxn_013": "",  # Ca(OH)2
    "rxn_014": "#FFFFFF",  # Na2SO4
    "rxn_018": "#FFFFFF",  # FeSO4
    "rxn_022": "",  # Ca(OH)2
    "rxn_024": "#91F5FF",  # CuSO4
    "rxn_030": "#FFFFFF",  # ZnSO4
    "rxn_039": "#FFFFFF",  # NaCl
    "rxn_042": "#003B3D",  # Cr2(SO4)3 + K2SO4 + CH3COOH
    "rxn_044": "",  # NaCl
    "rxn_055": "#FFFFFF",  # Na2SO4
    "rxn_056": "#FFFFFF",  # NaCl
    "rxn_057": "#91F5FF",  # Cu(NO3)2
    "rxn_058": "#FFFFFF",  # FeCl2
    "rxn_060": "#FFFFFF",  # MgSO4
    "rxn_062": "",  # FeCl2
    "rxn_069": "#91F5FF",  # Cu(NO3)2
    "rxn_070": "#A1FFD8",  # NiCl2
    "rxn_073": "#EC5D00",  # KCl + FeCl2 + I2
    "rxn_075": "#8DF6FF",  # CuCl2
    "rxn_082": "#003D22",  # CrCl3
    "rxn_083": "#FFFFFF",  # MgCl2
    "rxn_086": "#3000A9",  # Cu(NH3)4SO4
    "rxn_087": "#70000F",  # Fe(SCN)Cl2 + KCl
    "rxn_101": "",
    "rxn_103": "#D73100",  # Br2 + KCl
    "rxn_104": "#ED5D00",  # I2 + KBr
    "rxn_106": "#91F5FF",  # Cu(NO3)2
    "rxn_118": "#FFFFFF",
    "rxn_123": "#FFFFFF",  # H2SO4
    "rxn_176": "#FAD000",  # K2CrO4
    "rxn_182": "#91F5FF",  # Cu(NO3)2
    "rxn_183": "#91F5FF",  # Cu(CH3COO)2
    "rxn_184": "#FCFF2A",  # FeCl3
    "rxn_185": "#F4FF77",  # Fe2(SO4)3
    "rxn_188": "#FDFF18",  # FeCl2 + FeCl3
    "rxn_191": "",  # FeSO4
    "rxn_200": "#A1FFD8",  # NiSO4
    "rxn_202": "#54E6FF",  # CrCl2
    "rxn_204": "#91F5FF",  # CuSO4
    "rxn_214": "#8DF6FF",  # CuCl2
    "rxn_215": "#91F5FF",  # CuSO4
    "rxn_218": "#8DF6FF",  # CuCl2
    "rxn_221": "",  # FeCl2
    "rxn_223": "#FFFFFF",
    "rxn_229": "#91F5FF",  # Cu(NO3)2
    "rxn_230": "#F4FF9F",  # Fe(NO3)3
    "rxn_242": "#91F5FF",  # Cu(NO3)2
    "rxn_249": "#FFFFFF",  # K2SO4
    "rxn_250": "#FFFFFF",  # NaCl
    "rxn_251": "#FFFFFF",  # NaNO3
    "rxn_252": "#FFFFFF",
    "rxn_253": "#FFFFFF",  # NaCl
    "rxn_256": "#FFFFFF",  # KCl
    "rxn_257": "#FFFFFF",  # NaNO3
    "rxn_264": "#FFFFFF",  # NaCl
    "rxn_269": "#FFFFFF",  # NaCl
    "rxn_275": "#FFFFFF",  # Na2SO4
    "rxn_276": "#FFFFFF",  # NaCl
    "rxn_281": "#FFFFFF",  # H2SO4
    "rxn_284": "#ED5D00",  # I2 + K2SO4
    "rxn_285": "#70000F",  # Fe(SCN)3 + KNO3
    "rxn_287": "",  # Fe(NO3)2
    "rxn_289": "#FFFFFF",  # AlCl3
    "rxn_290": "#FFFFFF",  # ZnCl2
    "rxn_291": "#FFFFFF",  # MgCl2
    "rxn_292": "#FFFFFF",  # SnSO4
    "rxn_293": "#A1FFD8",  # NiSO4
    "rxn_294": "#FFFFFF",  # Al2(SO4)3
    "rxn_298": "#FFFFFF",  # ZnCl2
    "rxn_299": "",  # Fe(NO3)2
    "rxn_301": "#86F8FD",  # CuCl2 + FeCl2
    "rxn_302": "#FFFFFF",  # FeCl2
    "rxn_303": "#ED5D00",  # KCl + I2
    "rxn_304": "#D73100",  # NaCl + Br2
    "rxn_305": "#FBFFBB",  # HCl + HClO
    "rxn_344": "#FFFFFF",
    "rxn_347": "#FFFFFF",
    "rxn_367": "#FBFFB1",  # KCl + MnCl2
    "rxn_368": "#FBFFBB",  # MnCl2
    "rxn_369": "#003D21",  # KCl + CrCl3
    "rxn_370": "#FEF900",  # K2SO4 + MnSO4 + Fe2(SO4)3
    "rxn_371": "#ED5D00",  # K2SO4 + MnSO4 + I2
    "rxn_372": "#FFFFFF",  # K2SO4 + MnSO4 + H2SO4
    "rxn_375": "#F4FF77",  # Fe2(SO4)3
    "rxn_379": "#FFFFFF",  # HI
    "rxn_380": "#FFFFFF",  # Na2S4O6 + NaI
    "rxn_382": "#FBFFBB",  # NaCl
    "rxn_395": "#FFFFFF",
    "rxn_403": "#FFFFFF",
    "rxn_419": "#91F5FF",  # CuSO4
    "rxn_420": "#8DF6FF",  # CuCl2
    "rxn_421": "#F5FF76",  # FeCl3
    "rxn_422": "#63005F",  # KMnO4
    "rxn_423": "#F65900",  # K2Cr2O7
    "rxn_437": "#FFFFFF",  # NaCl
    "rxn_438": "#FFFFFF",  # NaCl
    "rxn_439": "#FFFFFF",  # Na2SO4
    "rxn_440": "#FFFFFF",  # NaOH
    "rxn_441": "#FFFFFF",  # NaCl
    "rxn_442": "#FFFFFF",  # CH3COONa
}

# Liquids without a model (an organic product) or with a colour that belonged to a flame.
OTHER = {
    "rxn_031": "", "rxn_065": "",      # burning alcohol: the orange was the flame, not the liquid
    "rxn_133": "",                     # alkanes are colourless
    "rxn_129": "#F6EFB4",              # nitrobenzene: pale yellow oil
    "rxn_076": "",                     # milky suspension, not a coloured solution
}

SOLID = {
    "Fe2O3": "#9C3B1B", "Fe3O4": "#1C1B1D", "FeS": "#2A2522", "FeCl3": "#2F2A1E", "Fe": "#6E6E70",
    "CuO": "#1B1A19", "Cu2S": "#23232B", "CuCl2": "#8A6A2B", "Cu": "#B87333",
    "PbO": "#E5C04A", "NiO": "#3F7F4F", "Cr2O3": "#2F6B3A", "Cr": "#B9BDC2", "Mn3O4": "#4A2A1E",
    "MnO2": "#1C1C1C", "SnO2": "#F2F1EC", "ZnO": "#FAFAF7", "ZnS": "#F6F5EA", "ZnCl2": "#F8F8F8",
    "Al2O3": "#FAFAFA", "Al2S3": "#D9D3B8", "AlCl3": "#F6F3DC", "AlI3": "#E9DFC4",
    "MgO": "#FFFFFF", "MgCl2": "#FAFAFA", "MgS": "#EADFD2", "Mg3N2": "#C9CC7A",
    "CaO": "#FBFBF7", "CaCl2": "#FAFAFA", "CaCO3": "#FFFFFF", "CaSO3": "#FFFFFF",
    "Li2O": "#FAFAFA", "Li3N": "#5A1622", "Na2O2": "#F3EEC0", "KO2": "#EFB52E",
    "NaCl": "#FFFFFF", "KCl": "#FFFFFF", "Na2CO3": "#FFFFFF", "NH4Cl": "#FFFFFF", "KNO2": "#F6F1D2",
    "SiO2": "#F4F2EA", "Si": "#5B6068", "S": "#F0E27A", "C": "#17181A", "P2O5": "#FFFFFF",
    "(C2H4)n": "#E8E8E8",
}
# Several solids: the one that sets the look of the mixture.
SOLID_MIX = {
    "rxn_094": "#16211A",      # MnO2 + K2MnO4: black with a green tinge
    "rxn_348": "#8F8F8F",      # white MgO speckled with soot
    "rxn_349": "#8B8278", "rxn_357": "#A9A9AC", "rxn_358": "#B07C52", "rxn_359": "#BE8A64",
}
PRECIPITATE = {"rxn_044": "#F4EDB4"}   # finely divided sulfur: milky, pale yellow

MATERIAL = {
    "CuSO4": "#1BECFF",
    "CuCl2": "#00EEFE",
    "FeCl3": "#FCFF2A",
    "FeSO4": "",
    "KMnO4": "#63005F",
    "MnSO4": "",
    "FeSCN2+": "#70000F",
    "Br2": "#700016",
    "S": "#F0E27A", "I2": "#2B2433", "P": "#FBF6DC", "Fe(NO3)3": "#DCD2E3", "Fe2O3": "#9C3B1B", "Cr2O3": "#2F6B3A",
    "PbI2": "#F5C400", "AlCl3": "#F6F3DC", "Ni": "#B5B2A8", "Mn": "#7C7A78", "Fe": "#6E6E70",
}


def main():
    _, reactions = tool.load()
    changed = 0
    for r in reactions:
        v = r["visual_effects"]
        before = json.dumps(v, sort_keys=True)
        if r["id"] in INDICATOR:
            v["color_from_indicator"] = True
        elif r["id"] in SOLUTION:
            v["color_change"] = SOLUTION[r["id"]]
        elif r["id"] in OTHER:
            v["color_change"] = OTHER[r["id"]]
        if r["id"] in PRECIPITATE:
            v["precipitate_color"] = PRECIPITATE[r["id"]]
        states = [c["state"] for c in r["reactants"]] + [c["state"] for c in r["products"]]
        solids = [p["formula"] for p in r["products"] if p["state"] == "s"]
        dry = "aq" not in states and "l" not in [c["state"] for c in r["reactants"]]
        if dry and solids:
            colour = SOLID_MIX.get(r["id"]) or SOLID.get(solids[0])
            if colour is None:
                raise SystemExit("%s: no colour for %s" % (r["id"], solids[0]))
            if not v.get("precipitate_color") or v["precipitate_color"] == "#F2E14C":
                v["precipitate_color"] = colour
            if v["color_change"]:                      # one colour, not two that disagree
                v["color_change"] = v["precipitate_color"]
        if r["id"] == "rxn_030" and "Iron" in r["name_en"]:      # its reagent is zinc
            r["name_en"] = r["name_en"].replace("Iron", "Zinc")
            changed += 1
        changed += json.dumps(v, sort_keys=True) != before
    if changed:
        tool.save(reactions)
    print("reactions.json: %d reactions changed" % changed)

    path = tool.MATERIALS
    with open(path, encoding="utf-8") as f:
        text = f.read()
    materials = json.loads(text)
    rows = materials if isinstance(materials, list) else next(v for v in materials.values() if isinstance(v, list))
    known = {m["formula"] for m in rows}
    missing = set(MATERIAL) - known
    if missing:
        raise SystemExit("not in materials.json: " + ", ".join(sorted(missing)))
    n = 0
    for m in rows:
        if m["formula"] in MATERIAL and m["color"] != MATERIAL[m["formula"]]:
            m["color"] = MATERIAL[m["formula"]]
            n += 1
    if n:
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(json.dumps(materials, indent=2, ensure_ascii=False) + ("\n" if text.endswith("\n") else ""))
    print("materials.json: %d colours changed" % n)


if __name__ == "__main__":
    main()
