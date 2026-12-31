"""Batch 010 — the pairs of the reagent shelf that react in reality but had no entry.

Add with:  python3 tools/reactions/reactions_tool.py add batch_010
then:      python3 tools/reactions/enthalpy_005.py --write && python3 tools/reactions/reactions_tool.py pack

How a pair got in. Every reagent was crossed with every other one and kept when a source says something
happens at the strength of the bottles on the shelf (0.1 M salts, 1.0 M acids and bases, equal volumes):
  • solids        the ion product of the mixture is above Ksp. Ksp at 25 °C: University of Wisconsin table (as in
                  PrecipitateModel.cs) and, where that has no value, CRC Handbook 84th ed. as reprinted by
                  https://opentextbc.ca/introductorychemistry/back-matter/appendix-solubility-constants-for-compounds-at-25c/
                  `ion_product_check` below refuses a precipitate that would stay dissolved.
  • hydroxides, amphoterism, ammonia complexes, colours of precipitates
                  RSC "Testing for positive ions" (edu.rsc.org, 757), LibreTexts "Characteristic Reactions of Select
                  Metal Ions", chemguide.co.uk/inorganic/complexions
  • carbonates    2+ ions give the "carbonate", Al3+ and Fe3+ the hydroxide and CO2: chemguide …/aquaco3.html
  • metals        standard electrode potentials (CRC values, https://en.wikipedia.org/wiki/Standard_electrode_potential_(data_page)):
                  Mg −2.37, Al −1.66, Mn −1.19, Zn −0.76, Cr −0.74, Fe −0.45, Ni −0.26, Sn −0.14, Pb −0.13, H 0, Cu +0.34, Ag +0.80 V
  • lead in HCl or H2SO4, aluminium in HNO3: a coating stops the reaction at once; they are not in this batch,
                  the lab explains them (Engine/Chemistry/NoReaction.cs)
  • dilute HNO3   gives NO, not NO2, with copper: https://en.wikipedia.org/wiki/Oxidizing_acid
  • Fe3+ + S2O3^2−  violet, then colourless: edu.rsc.org/experiments/the-chemistry-of-thiosulfate-ions/522.article
Pairs without a source, or that stay near the limit, were left out: the lab then says that it has no data.

"in_beaker" entries start from a substance that only forms in the beaker (Zn(OH)2, AgCl …). It is never offered as a reagent.
"""
import itertools
import math

import batch_001 as b

b.REACTIONS = REACTIONS = []   # the helpers of batch_001 append to this list
R = b.R
WHITE = "#F4F4F2"

NAME = {
    "HCl": "Hydrochloric Acid", "HBr": "Hydrobromic Acid", "HI": "Hydroiodic Acid", "HNO3": "Nitric Acid", "H2SO4": "Sulfuric Acid",
    "H3PO4": "Phosphoric Acid", "CH3COOH": "Acetic Acid", "HF": "Hydrofluoric Acid", "C6H8O7": "Citric Acid",
    "NaOH": "Sodium Hydroxide", "KOH": "Potassium Hydroxide", "LiOH": "Lithium Hydroxide", "Ca(OH)2": "Calcium Hydroxide",
    "Ba(OH)2": "Barium Hydroxide", "Mg(OH)2": "Magnesium Hydroxide", "Al(OH)3": "Aluminum Hydroxide", "NH3": "Ammonia",
    "Na2CO3": "Sodium Carbonate", "NaHCO3": "Sodium Bicarbonate", "CaCO3": "Calcium Carbonate", "CuCO3": "Copper(II) Carbonate",
    "MgO": "Magnesium Oxide", "CaO": "Calcium Oxide", "BaO": "Barium Oxide", "Na2O": "Sodium Oxide", "CuO": "Copper(II) Oxide",
    "ZnO": "Zinc Oxide", "Fe2O3": "Iron(III) Oxide", "Al2O3": "Aluminum Oxide", "SiO2": "Silicon Dioxide",
    "AgNO3": "Silver Nitrate", "Pb(NO3)2": "Lead(II) Nitrate", "BaCl2": "Barium Chloride", "CaCl2": "Calcium Chloride",
    "MgCl2": "Magnesium Chloride", "MgSO4": "Magnesium Sulfate", "CuSO4": "Copper(II) Sulfate", "CuCl2": "Copper(II) Chloride",
    "Cu(NO3)2": "Copper(II) Nitrate", "FeSO4": "Iron(II) Sulfate", "FeCl2": "Iron(II) Chloride", "FeCl3": "Iron(III) Chloride",
    "Fe(NO3)3": "Iron(III) Nitrate", "AlCl3": "Aluminum Chloride", "ZnCl2": "Zinc Chloride", "ZnSO4": "Zinc Sulfate",
    "MnSO4": "Manganese(II) Sulfate", "NiCl2": "Nickel(II) Chloride", "NH4Cl": "Ammonium Chloride", "NH4NO3": "Ammonium Nitrate",
    "Na2SO4": "Sodium Sulfate", "K2SO4": "Potassium Sulfate", "Na3PO4": "Sodium Phosphate", "KI": "Potassium Iodide",
    "Mg": "Magnesium", "Al": "Aluminum", "Mn": "Manganese", "Zn": "Zinc", "Fe": "Iron", "Ni": "Nickel", "Sn": "Tin", "Pb": "Lead", "Cu": "Copper",
}

# ion -> (charge, written in brackets when repeated)
ION = {"Na": 1, "K": 1, "Li": 1, "NH4": 1, "Ag": 1, "Ca": 2, "Ba": 2, "Mg": 2, "Pb": 2, "Cu": 2, "Fe2": 2, "Fe3": 3, "Al": 3,
       "Zn": 2, "Mn": 2, "Ni": 2, "Sn": 2}
ANION = {"Cl": 1, "Br": 1, "I": 1, "NO3": 1, "SO4": 2, "OH": 1, "CO3": 2, "PO4": 3, "F": 1, "CH3COO": 1, "C6H5O7": 3}


def salt(cation, anion):
    """Formula of the salt and how many of each ion it holds."""
    a, c = ION[cation], ANION[anion]
    g = math.gcd(a, c)
    nc, na = c // g, a // g
    el = {"Fe2": "Fe", "Fe3": "Fe"}.get(cation, cation)

    def part(ion, n):
        if n == 1:
            return ion
        many = sum(ch.isupper() for ch in ion) > 1
        return "(%s)%d" % (ion, n) if many else "%s%d" % (ion, n)
    if anion == "CH3COO":
        return ("%s%s" % ("(CH3COO)%d" % na if False else "", "") or
                ("CH3COO" + el if na == 1 else "%s(CH3COO)%d" % (el, na))), nc, na
    return part(el, nc) + part(anion, na), nc, na


# Ksp at 25 °C of what the pairs below precipitate: (cation, anion) -> value
KSP = {
    ("Ba", "SO4"): 1.1e-10, ("Ca", "SO4"): 2.4e-5, ("Pb", "SO4"): 1.8e-8, ("Ag", "SO4"): 1.2e-5,
    ("Ag", "Cl"): 1.8e-10, ("Pb", "Cl"): 1.7e-5, ("Pb", "Br"): 6.3e-6, ("Pb", "I"): 8.7e-9,
    ("Ca", "OH"): 7.9e-6, ("Mg", "OH"): 5.61e-12, ("Pb", "OH"): 2.8e-16, ("Cu", "OH"): 1.6e-19, ("Fe2", "OH"): 7.9e-15,
    ("Fe3", "OH"): 6.3e-38, ("Al", "OH"): 1.9e-33, ("Mn", "OH"): 4.6e-14, ("Ni", "OH"): 2.8e-16, ("Zn", "OH"): 4.5e-17,
    ("Ca", "CO3"): 3.8e-9, ("Ba", "CO3"): 8.1e-9, ("Pb", "CO3"): 1.5e-13, ("Cu", "CO3"): 2.5e-10, ("Ni", "CO3"): 6.6e-9,
    ("Zn", "CO3"): 1.5e-11, ("Fe2", "CO3"): 3.13e-11, ("Mn", "CO3"): 2.24e-11, ("Ag", "CO3"): 8.1e-12, ("Li", "CO3"): 8.15e-4,
    ("Ca", "PO4"): 1.0e-25, ("Ba", "PO4"): 1.3e-29, ("Mg", "PO4"): 1.04e-24, ("Zn", "PO4"): 9.1e-33, ("Cu", "PO4"): 1.4e-37,
    ("Ni", "PO4"): 4.74e-32, ("Al", "PO4"): 9.84e-21, ("Fe3", "PO4"): 9.91e-16, ("Li", "PO4"): 2.37e-11,
    ("Ca", "F"): 3.9e-11, ("Ba", "F"): 1.84e-7, ("Pb", "F"): 3.3e-8, ("Mg", "F"): 5.16e-11, ("Li", "F"): 1.84e-3,
}
# Known to be insoluble (LibreTexts, characteristic reactions) but without a Ksp in either table.
INSOLUBLE = {("Fe2", "PO4"), ("Mn", "PO4"), ("Ca", "C6H5O7"), ("Ba", "C6H5O7")}


def ion_product_check(cation, anion, c_cation, c_anion):
    """True when equal volumes of these two strengths (mol/L of ion) leave a solid."""
    if (cation, anion) in INSOLUBLE:
        return True
    k = KSP.get((cation, anion))
    if k is None:
        return False
    _, nc, na = salt(cation, anion)
    return (c_cation / 2) ** nc * (c_anion / 2) ** na > k


LOOK = {   # colour of the solid: words, hex
    ("Cu", "OH"): ("pale blue, gelatinous", "#4FA3D9"), ("Fe2", "OH"): ("dirty green, gelatinous", "#6E8B4E"),
    ("Fe3", "OH"): ("rust-brown, gelatinous", "#8B4A1C"), ("Ni", "OH"): ("apple-green, gelatinous", "#8FBC5A"),
    ("Mn", "OH"): ("off-white", "#F5F0E1"), ("Cu", "CO3"): ("blue-green", "#3F9C8A"), ("Ni", "CO3"): ("pale green", "#A8D5A2"),
    ("Fe2", "CO3"): ("greenish-white", "#D6DCC8"), ("Mn", "CO3"): ("very pale pink", "#F3E6E2"), ("Ag", "CO3"): ("pale yellow", "#F3EDC8"),
    ("Cu", "PO4"): ("pale blue-green", "#7FC8B5"), ("Ni", "PO4"): ("pale green", "#B4DDA6"), ("Fe3", "PO4"): ("yellowish-white", "#F3E9C6"),
    ("Fe2", "PO4"): ("bluish-white", "#DDE5E2"), ("Mn", "PO4"): ("very pale pink", "#F3E6E2"), ("Pb", "I"): ("bright yellow", "#F6C915"),
}
SOLID = {"OH": "hydroxide", "CO3": "carbonate", "PO4": "phosphate", "SO4": "sulfate", "Cl": "chloride", "Br": "bromide", "I": "iodide",
         "F": "fluoride", "C6H5O7": "citrate", "NO3": "nitrate", "CH3COO": "acetate"}
METAL = {"Fe2": "iron(II)", "Fe3": "iron(III)", "Cu": "copper(II)", "Pb": "lead(II)", "Mn": "manganese(II)", "Ni": "nickel(II)", "Ag": "silver",
         "Ca": "calcium", "Ba": "barium", "Mg": "magnesium", "Al": "aluminum", "Zn": "zinc", "Li": "lithium", "Na": "sodium", "K": "potassium",
         "NH4": "ammonium", "Sn": "tin(II)"}


def look(cation, anion):
    return LOOK.get((cation, anion), ("white, gelatinous" if anion == "OH" and cation in ("Al", "Zn", "Mg") else "white", WHITE))


def named(cation, anion):
    return "%s %s" % (METAL[cation], SOLID[anion])


def have(formula, state="aq"):
    return "%s(%s)" % (formula, state)


def side(parts):
    """[(n, formula, state)] -> '2 NaOH(aq) + …'; equal substances are added up."""
    total = {}
    for n, f, s in parts:
        total[(f, s)] = total.get((f, s), 0) + n
    return " + ".join(("%d %s(%s)" % (n, f, s) if n > 1 else "%s(%s)" % (f, s)) for (f, s), n in total.items() if n > 0)


def equation(left, right):
    from functools import reduce
    ns = [n for n, _, _ in left + right]
    g = reduce(math.gcd, ns)
    return side([(n // g, f, s) for n, f, s in left]) + " -> " + side([(n // g, f, s) for n, f, s in right])


def water(n):
    """n H2O of the solution take part in the last reaction."""
    if n:
        REACTIONS[-1]["solvent_water"] = n


FADES = {"Cu": "The blue color of the solution fades.", "Fe3": "The yellow-brown color of the solution fades.",
         "Ni": "The green color of the solution fades."}

# formula -> (cation, anion, mol/L of the formula)
SALTS = {
    "AgNO3": ("Ag", "NO3", .1), "Pb(NO3)2": ("Pb", "NO3", .1), "BaCl2": ("Ba", "Cl", .1), "CaCl2": ("Ca", "Cl", .1), "MgCl2": ("Mg", "Cl", .1),
    "MgSO4": ("Mg", "SO4", .1), "CuSO4": ("Cu", "SO4", .1), "CuCl2": ("Cu", "Cl", .1), "Cu(NO3)2": ("Cu", "NO3", .1), "FeSO4": ("Fe2", "SO4", .1),
    "FeCl2": ("Fe2", "Cl", .1), "FeCl3": ("Fe3", "Cl", .1), "Fe(NO3)3": ("Fe3", "NO3", .1), "AlCl3": ("Al", "Cl", .1), "ZnCl2": ("Zn", "Cl", .1),
    "ZnSO4": ("Zn", "SO4", .1), "MnSO4": ("Mn", "SO4", .1), "NiCl2": ("Ni", "Cl", .1), "NH4Cl": ("NH4", "Cl", .1), "Na2SO4": ("Na", "SO4", .1),
    "K2SO4": ("K", "SO4", .1), "Na3PO4": ("Na", "PO4", .1), "Na2CO3": ("Na", "CO3", .1),
    "NaOH": ("Na", "OH", 1.), "KOH": ("K", "OH", 1.), "LiOH": ("Li", "OH", 1.), "Ca(OH)2": ("Ca", "OH", .0233), "Ba(OH)2": ("Ba", "OH", .1),
    "HCl": ("H", "Cl", 1.), "HBr": ("H", "Br", 1.), "HI": ("H", "I", 1.), "H2SO4": ("H", "SO4", 1.), "KI": ("K", "I", .1),
}


def ions_in(formula):
    c, a, m = SALTS[formula]
    if c == "H":
        return 2 if a == "SO4" else 1, 1
    _, nc, na = salt(c, a)
    return nc, na


# ── Two salts (or a salt and a base) that leave a solid ───────────────────

def double(p, q):
    """p + q swap partners; an entry is made when at least one new pair is a solid at bench strength."""
    (cp, ap, mp), (cq, aq, mq) = SALTS[p], SALTS[q]
    if cp == cq or ap == aq:
        return
    if {cp, cq} == {"Ag", "Fe2"} or (("Fe3" in (cp, cq) or "Cu" in (cp, cq)) and "I" in (ap, aq)):
        return                                    # electron transfer comes first: written out below
    (npc, npa), (nqc, nqa) = ions_in(p), ions_in(q)
    solid = [(c, a) for c, a, x, y in ((cp, aq, mp * npc, mq * nqa), (cq, ap, mq * nqc, mp * npa))
             if c != "H" and ion_product_check(c, a, x, y)]
    if not solid:
        return
    if ("Ag", "OH") in solid:
        return                                    # Ag2O, below
    if any(a == "CO3" and c in ("Al", "Fe3") for c, a in solid) or ("Al", "CO3") in ((cp, aq), (cq, ap)) or ("Fe3", "CO3") in ((cp, aq), (cq, ap)):
        return                                    # hydroxide and CO2, below
    # x p + y q so that both new pairs come out whole
    def new(c, a):
        if c == "H":
            return ("H2SO4", 2, 1) if a == "SO4" else ("H" + a, 1, 1)
        return salt(c, a)
    f1, c1, a1 = new(cp, aq)
    f2, c2, a2 = new(cq, ap)
    for x, y in sorted(itertools.product(range(1, 7), repeat=2), key=sum):
        n1, n2 = x * npc / c1, y * nqc / c2
        if n1 == int(n1) and n2 == int(n2) and n1 * a1 == y * nqa and n2 * a2 == x * npa:
            break
    else:
        raise ValueError(p + q)
    state = lambda c, a: "s" if (c, a) in solid else "aq"
    eq = equation([(x, p, "aq"), (y, q, "aq")], [(int(n1), f1, state(cp, aq)), (int(n2), f2, state(cq, ap))])
    main = max(solid, key=lambda s: s in LOOK)     # the coloured one decides what is seen
    words, hexcolor = look(*main)
    extra, color = [], ""
    for c in (cp, cq):
        if c in FADES and any(s[0] == c for s in solid):
            extra.append(FADES[c])
            color = "#FFFFFF"
    if len(solid) == 2:
        other = [s for s in solid if s != main][0]
        extra.append("White %s comes down with it." % named(*other) if look(*other)[1] == WHITE else "%s comes down with it." % named(*other).capitalize())
    if main == ("Mn", "OH"):
        extra.append("It turns brown in air as oxygen oxidizes it.")
    if main == ("Fe2", "OH"):
        extra.append("It turns brown at the surface as air oxidizes it to iron(III).")
    if main in (("Pb", "Cl"), ("Ag", "SO4"), ("Ca", "SO4")):
        extra.append("This salt is slightly soluble, so part of it stays dissolved and a very dilute mixture stays clear.")
    b.precip("%s and %s" % (NAME[p], NAME[q]), eq, named(*main), words, hexcolor, extra=" ".join(extra), color=color)


METALS = ["AgNO3", "Pb(NO3)2", "BaCl2", "CaCl2", "MgCl2", "MgSO4", "CuSO4", "CuCl2", "Cu(NO3)2", "FeSO4", "FeCl2", "FeCl3", "Fe(NO3)3",
          "AlCl3", "ZnCl2", "ZnSO4", "MnSO4", "NiCl2"]
for m in METALS:
    for q in ["NaOH", "KOH", "LiOH", "Ca(OH)2", "Ba(OH)2", "Na2CO3", "Na3PO4", "Na2SO4", "K2SO4", "HBr", "HI", "H2SO4", "KI", "NH4Cl"]:
        double(m, q)
for m, q in itertools.combinations(METALS, 2):
    double(m, q)
for p, q in (("Ca(OH)2", "Na3PO4"), ("Ba(OH)2", "Na3PO4"), ("Ba(OH)2", "Na2CO3"), ("Ba(OH)2", "K2SO4"), ("LiOH", "Na2CO3"), ("LiOH", "Na3PO4")):
    double(p, q)

# Silver with a hydroxide: the hydroxide loses water at once.
for base, eq in (("KOH", "2 AgNO3(aq) + 2 KOH(aq) -> Ag2O(s) + 2 KNO3(aq) + H2O(l)"),
                 ("LiOH", "2 AgNO3(aq) + 2 LiOH(aq) -> Ag2O(s) + 2 LiNO3(aq) + H2O(l)"),
                 ("Ca(OH)2", "2 AgNO3(aq) + Ca(OH)2(aq) -> Ag2O(s) + Ca(NO3)2(aq) + H2O(l)"),
                 ("Ba(OH)2", "2 AgNO3(aq) + Ba(OH)2(aq) -> Ag2O(s) + Ba(NO3)2(aq) + H2O(l)")):
    b.precip("Silver Nitrate and " + NAME[base], eq, "silver oxide", "dark brown", "#4E342E",
             extra="Silver hydroxide is not stable: it loses water at once and leaves the oxide.")

# Al3+ and Fe3+ with a carbonate: the hydroxide and carbon dioxide.
for m, metal, an, words, hexcolor, fades in (("AlCl3", "Al", "Cl", "white, gelatinous", WHITE, ""), ("FeCl3", "Fe", "Cl", "rust-brown, gelatinous", "#8B4A1C", "#FFFFFF"),
                                             ("Fe(NO3)3", "Fe", "NO3", "rust-brown, gelatinous", "#8B4A1C", "#FFFFFF")):
    s = "NaCl" if an == "Cl" else "NaNO3"
    for c, eq in (("Na2CO3", "2 %s(aq) + 3 Na2CO3(aq) -> 2 %s(OH)3(s) + 6 %s(aq) + 3 CO2(g)" % (m, metal, s)),
                  ("NaHCO3", "%s(aq) + 3 NaHCO3(s) -> %s(OH)3(s) + 3 %s(aq) + 3 CO2(g)" % (m, metal, s))):
        R("%s and %s" % (NAME[m], NAME[c]), "Precipitation", eq,
          "The mixture foams with colorless CO₂ and a %s precipitate of %s hydroxide forms." % (words, METAL["Al" if metal == "Al" else "Fe3"]),
          "The small, triply charged metal ion is so acidic in water that it gives protons to the carbonate. That makes CO₂ and "
          "leaves the hydroxide; no metal carbonate forms.", ppt=hexcolor, color=fades, eff="vigorous" if c == "NaHCO3" else "mild", sound="fizz")
        if c == "Na2CO3":
            water(3)

# 2+ ions with bicarbonate: the carbonate, and half of the bicarbonate leaves as CO2.
for m in ("CaCl2", "BaCl2", "Pb(NO3)2", "CuSO4", "CuCl2", "Cu(NO3)2", "FeSO4", "FeCl2", "ZnCl2", "ZnSO4", "MnSO4", "NiCl2"):
    c, a, _ = SALTS[m]
    s, ns, _ = salt("Na", a)
    words, hexcolor = look(c, "CO3")
    n = 2 // ns
    R("%s and Sodium Bicarbonate" % NAME[m], "Precipitation",
      side([(1, m, "aq"), (2, "NaHCO3", "s")]) + " -> " + side([(1, salt(c, "CO3")[0], "s"), (n, s, "aq"), (1, "CO2", "g"), (1, "H2O", "l")]),
      "A %s precipitate of %s forms and bubbles of colorless CO₂ rise slowly. %s" % (words, named(c, "CO3"), FADES.get(c, "")),
      "The metal ion takes carbonate out of the solution as a solid. Bicarbonate replaces it (2 HCO₃⁻ → CO₃²⁻ + CO₂ + H₂O), so gas is given off as well.",
      ppt=hexcolor, color="#FFFFFF" if c in FADES else "", eff="mild", sound="fizz")
R("Silver Nitrate and Sodium Bicarbonate", "Precipitation", "2 AgNO3(aq) + 2 NaHCO3(s) -> Ag2CO3(s) + 2 NaNO3(aq) + CO2(g) + H2O(l)",
  "A pale yellow precipitate of silver carbonate forms with a few bubbles of CO₂.",
  "Silver ions take carbonate out of the solution as a solid; the bicarbonate that replaces it gives off CO₂.", ppt="#F3EDC8", eff="mild", sound="fizz")
for base, metal in (("Ca(OH)2", "Ca"), ("Ba(OH)2", "Ba")):
    b.precip("%s and Sodium Bicarbonate" % NAME[base], "%s(aq) + NaHCO3(s) -> %sCO3(s) + NaOH(aq) + H2O(l)" % (base, metal), named(metal, "CO3"), "white", WHITE,
             extra="No gas is given off: the hydroxide turns bicarbonate into carbonate.")
b.neut("Potassium Hydroxide and Sodium Bicarbonate", "2 KOH(aq) + 2 NaHCO3(aq) -> K2CO3(aq) + Na2CO3(aq) + 2 H2O(l)", "carbonate",
       "Here bicarbonate acts as the acid.")

# ── Acid + base, acid + oxide, acid + carbonate ───────────────────────────

ACID = {"HCl": ("Cl", 1), "HBr": ("Br", 1), "HI": ("I", 1), "HNO3": ("NO3", 1), "H2SO4": ("SO4", 2), "H3PO4": ("PO4", 3), "CH3COOH": ("CH3COO", 1),
        "HF": ("F", 1), "C6H8O7": ("C6H5O7", 3)}
WEAK = {"H3PO4": "Phosphoric acid", "CH3COOH": "Acetic acid", "HF": "Hydrofluoric acid", "C6H8O7": "Citric acid"}
SOLID_SALT = {("Ca", "SO4"), ("Ba", "SO4"), ("Ca", "PO4"), ("Ba", "PO4"), ("Mg", "PO4"), ("Al", "PO4"), ("Li", "PO4"), ("Ca", "F"), ("Ba", "F"),
              ("Mg", "F"), ("Li", "F"), ("Ca", "C6H5O7"), ("Ba", "C6H5O7")}


def acid_with(acid, reagent, cation, n_metal, per_acid_h, state, kind, water_per, co2=0, temp=20, note="", color=""):
    """reagent holds n_metal cations and takes up per_acid_h protons."""
    an, nh = ACID[acid]
    f, nc, na = salt(cation, an)
    for x, y in sorted(itertools.product(range(1, 7), repeat=2), key=sum):   # x acid, y reagent
        if x * nh == y * per_acid_h and (y * n_metal) % nc == 0 and (y * n_metal) // nc * na == x:
            break
    else:
        raise ValueError((acid, reagent))
    solid = (cation, an) in SOLID_SALT
    right = [(y * n_metal // nc, f, "s" if solid else "aq"), (y * water_per, "H2O", "l")] + ([(y * co2, "CO2", "g")] if co2 else [])
    eq = side([(x, acid, "aq"), (y, reagent, state)]) + " -> " + side(right)
    name = "%s and %s" % (NAME[acid], NAME[reagent])
    s = named(cation, an)
    weak = "%s is a weak acid, so less heat is given off than with a strong one." % WEAK[acid] if acid in WEAK and acid != "HF" else ""
    if solid:
        obs = "A white precipitate of %s forms%s." % (s, " while CO₂ bubbles out" if co2 else " and the mixture warms up")
        if co2 and state == "s":
            obs += " The solid salt coats the grains, so the fizzing slows down."
        R(name, "Gas Evolution" if co2 else "Neutralization", eq, obs,
          "The acid gives its protons to the %s and water forms%s. The salt %s hardly dissolves, so it leaves the solution as a solid."
          % ("carbonate" if co2 else "base", ", with CO₂ gas" if co2 else "", s), ppt=WHITE, dT=3 if co2 else 10, eff="mild" if co2 else "none",
          sound="fizz" if co2 else "mix", temp=temp)
    elif kind == "carbonate":
        b.carb_acid(name, eq, s, eff="mild" if acid in WEAK else "vigorous", color=color)
    elif kind == "oxide":
        b.oxide_acid(name, eq, s, ("a blue solution of %s" if cation == "Cu" else "a yellow-brown solution of %s" if cation == "Fe3" else "a colorless solution of %s") % s,
                     color=color, temp=temp)
    elif state == "s":
        R(name, "Neutralization", eq, "The white solid dissolves and leaves a colorless solution of %s." % s,
          "H⁺ from the acid combines with the OH⁻ of the solid base to form water; the metal ion goes into solution.%s" % ((" " + weak) if weak else ""),
          dT=8, flags=("dissolution",), sound="mix")
    else:
        b.neut(name, eq, s, weak)


BASES = {"NaOH": ("Na", 1, "aq"), "KOH": ("K", 1, "aq"), "LiOH": ("Li", 1, "aq"), "Ca(OH)2": ("Ca", 2, "aq"), "Ba(OH)2": ("Ba", 2, "aq"),
         "Mg(OH)2": ("Mg", 2, "s"), "Al(OH)3": ("Al", 3, "s")}
for acid in ACID:
    for base, (c, n, st) in BASES.items():
        if base == "Al(OH)3" and acid in ("CH3COOH", "HF", "C6H8O7", "H3PO4"):
            continue                              # slow or complex: no simple equation
        acid_with(acid, base, c, 1, n, st, "base", n)
for acid, eq, s in (("HBr", "HBr(aq) + NH3(aq) -> NH4Br(aq)", "bromide"), ("HI", "HI(aq) + NH3(aq) -> NH4I(aq)", "iodide"),
                    ("HF", "HF(aq) + NH3(aq) -> NH4F(aq)", "fluoride"), ("H3PO4", "H3PO4(aq) + 2 NH3(aq) -> (NH4)2HPO4(aq)", "hydrogen phosphate"),
                    ("C6H8O7", "C6H8O7(aq) + 3 NH3(aq) -> (NH4)3C6H5O7(aq)", "citrate")):
    R("%s and Ammonia" % NAME[acid], "Neutralization", eq,
      "No visible change: a colorless solution of ammonium %s forms. The sharp smell of ammonia fades and the mixture warms up." % s,
      "Ammonia has a lone pair of electrons that takes a proton from the acid, giving the ammonium ion NH₄⁺. No water forms.", dT=10, sound="mix")

OXIDES = {"MgO": ("Mg", 1, 2, 1, 25, ""), "CaO": ("Ca", 1, 2, 1, 20, ""), "BaO": ("Ba", 1, 2, 1, 20, ""), "Na2O": ("Na", 2, 2, 1, 20, ""),
          "CuO": ("Cu", 1, 2, 1, 40, "#91F5FF"), "ZnO": ("Zn", 1, 2, 1, 25, ""), "Fe2O3": ("Fe3", 2, 6, 3, 50, "#F4FF77")}
for acid in ("HCl", "HBr", "HNO3", "H2SO4", "CH3COOH", "C6H8O7"):
    for ox, (c, n, h, w, temp, color) in OXIDES.items():
        if ox == "Fe2O3" and acid in ("CH3COOH", "C6H8O7") or ox in ("CuO", "ZnO") and acid == "C6H8O7":
            continue
        acid_with(acid, ox, c, n, h, "s", "oxide", w, temp=temp, color=color)
CARBONATES = {"Na2CO3": ("Na", 2, 2), "NaHCO3": ("Na", 1, 1), "CaCO3": ("Ca", 1, 2), "CuCO3": ("Cu", 1, 2)}
for acid in ACID:
    for carb, (c, n, h) in CARBONATES.items():
        if carb == "CuCO3" and acid in ("HI", "H3PO4", "HF", "C6H8O7"):
            continue                              # iodide is oxidised by Cu2+; the others end as mixtures
        acid_with(acid, carb, c, n, h, "s", "carbonate", 1, co2=1, color="#91F5FF" if c == "Cu" else "")
for acid, eq in (("HCl", "3 HCl(aq) + Na3PO4(aq) -> H3PO4(aq) + 3 NaCl(aq)"), ("HNO3", "3 HNO3(aq) + Na3PO4(aq) -> H3PO4(aq) + 3 NaNO3(aq)"),
                 ("H2SO4", "3 H2SO4(aq) + 2 Na3PO4(aq) -> 2 H3PO4(aq) + 3 Na2SO4(aq)"), ("HBr", "3 HBr(aq) + Na3PO4(aq) -> H3PO4(aq) + 3 NaBr(aq)")):
    R("%s and Sodium Phosphate" % NAME[acid], "Neutralization", eq, "No visible change: both solutions and the mixture are colorless.",
      "Phosphate ions take up protons one after the other and end as phosphoric acid, a weak acid that keeps most of its protons.", dT=4, sound="mix")
for acid, eq in (("HNO3", "CH3COONa(aq) + HNO3(aq) -> CH3COOH(aq) + NaNO3(aq)"), ("HBr", "CH3COONa(aq) + HBr(aq) -> CH3COOH(aq) + NaBr(aq)"),
                 ("HI", "CH3COONa(aq) + HI(aq) -> CH3COOH(aq) + NaI(aq)"), ("H2SO4", "2 CH3COONa(aq) + H2SO4(aq) -> 2 CH3COOH(aq) + Na2SO4(aq)")):
    R("Sodium Acetate and " + NAME[acid], "Neutralization", eq, "No visible change, but the mixture smells of vinegar.",
      "Acetate ions take the protons of the strong acid and form acetic acid, a weak acid that stays mostly whole.", sound="mix")

# ── Ammonia and ammonium ──────────────────────────────────────────────────

for m in ("MgCl2", "MgSO4", "AlCl3", "FeSO4", "FeCl2", "FeCl3", "Fe(NO3)3", "Pb(NO3)2", "MnSO4"):
    c, a, _ = SALTS[m]
    n = ION[c]
    _, _, na = salt(c, a)
    s, ns, nsa = salt("NH4", a)
    words, hexcolor = look(c, "OH")
    more = {"Al": " It does not dissolve in more ammonia, unlike in sodium hydroxide.", "Mn": " It turns brown in air.",
            "Fe2": " It turns brown at the surface as air oxidizes it."}.get(c, "")
    R("%s and Ammonia" % NAME[m], "Precipitation",
      side([(1, m, "aq"), (n, "NH3", "aq")]) + " -> " + side([(1, salt(c, "OH")[0], "s"), (n // ns, s, "aq")]),
      "A %s precipitate of %s forms.%s %s" % (words, named(c, "OH"), more, FADES.get(c, "")),
      "Ammonia takes protons from water and leaves OH⁻ ions. They are few, but enough for %s, which hardly dissolves." % named(c, "OH"),
      ppt=hexcolor, color="#FFFFFF" if c in FADES else "", sound="plop")
    water(n)
for m, eq, first, obs, color in (
        ("CuCl2", "CuCl2(aq) + 4 NH3(aq) -> Cu(NH3)4Cl2(aq)", "pale blue copper(II) hydroxide", "a deep blue-violet solution", "#3000A9"),
        ("Cu(NO3)2", "Cu(NO3)2(aq) + 4 NH3(aq) -> Cu(NH3)4(NO3)2(aq)", "pale blue copper(II) hydroxide", "a deep blue-violet solution", "#3000A9"),
        ("NiCl2", "NiCl2(aq) + 6 NH3(aq) -> Ni(NH3)6Cl2(aq)", "green nickel(II) hydroxide", "a blue to violet solution", "#6A7FDB"),
        ("ZnCl2", "ZnCl2(aq) + 4 NH3(aq) -> Zn(NH3)4Cl2(aq)", "white zinc hydroxide", "a colorless solution", ""),
        ("ZnSO4", "ZnSO4(aq) + 4 NH3(aq) -> Zn(NH3)4SO4(aq)", "white zinc hydroxide", "a colorless solution", ""),
        ("AgNO3", "AgNO3(aq) + 2 NH3(aq) -> Ag(NH3)2NO3(aq)", "brown silver oxide", "a colorless solution (Tollens' reagent)", "")):
    R("%s and Ammonia" % NAME[m], "Complexation", eq,
      "The first drops give a cloud of %s; with more ammonia it dissolves again and leaves %s." % (first, obs),
      "Ammonia molecules bind to the metal ion with their lone pairs and form a stable complex ion that dissolves in water.",
      color=color, sound="mix", warn=["Never store ammoniacal silver solutions: they can form explosive solids."] if m == "AgNO3" else None)
for s, base, eq in (("NH4Cl", "LiOH", "NH4Cl(aq) + LiOH(aq) -> LiCl(aq) + NH3(g) + H2O(l)"), ("NH4NO3", "KOH", "NH4NO3(aq) + KOH(aq) -> KNO3(aq) + NH3(g) + H2O(l)"),
                    ("NH4NO3", "LiOH", "NH4NO3(aq) + LiOH(aq) -> LiNO3(aq) + NH3(g) + H2O(l)"),
                    ("NH4NO3", "Ca(OH)2", "2 NH4NO3(aq) + Ca(OH)2(aq) -> Ca(NO3)2(aq) + 2 NH3(g) + 2 H2O(l)")):
    R("%s and %s" % (NAME[s], NAME[base]), "Gas Evolution", eq,
      "A sharp smell of ammonia rises from the warm mixture; damp red litmus held above it turns blue. Bubbles are hardly seen, because ammonia dissolves well.",
      "OH⁻ takes a proton from the ammonium ion NH₄⁺, which leaves ammonia gas and water.", temp=40, eff="mild", sound="fizz")
R("Magnesium and Ammonium Chloride", "Gas Evolution", "Mg(s) + 2 NH4Cl(aq) -> MgCl2(aq) + 2 NH3(g) + H2(g)",
  "The metal slowly dissolves with bubbles of hydrogen, and there is a smell of ammonia.",
  "The ammonium ion is a weak acid. It gives protons to the metal, which hydrogen gas leaves, and ammonia is what remains of it.", eff="mild", dT=8, sound="fizz")

# ── Metals ────────────────────────────────────────────────────────────────

ACID_SALT = {"HCl": "chloride", "HBr": "bromide", "HI": "iodide", "H2SO4": "sulfate", "CH3COOH": "acetate", "H3PO4": "phosphate", "C6H8O7": "citrate"}
for name, eq, metal, s, eff, kw in (
        ("Magnesium and Hydroiodic Acid", "Mg(s) + 2 HI(aq) -> MgI2(aq) + H2(g)", "Magnesium", "magnesium iodide", "vigorous", {}),
        ("Zinc and Hydroiodic Acid", "Zn(s) + 2 HI(aq) -> ZnI2(aq) + H2(g)", "Zinc", "zinc iodide", "mild", {}),
        ("Iron and Hydrobromic Acid", "Fe(s) + 2 HBr(aq) -> FeBr2(aq) + H2(g)", "Iron", "iron(II) bromide", "mild", {}),
        ("Iron and Acetic Acid", "Fe(s) + 2 CH3COOH(aq) -> Fe(CH3COO)2(aq) + H2(g)", "Iron", "iron(II) acetate", "mild", dict(note="It is slow in the cold.")),
        ("Aluminum and Hydrobromic Acid", "2 Al(s) + 6 HBr(aq) -> 2 AlBr3(aq) + 3 H2(g)", "Aluminum", "aluminum bromide", "mild",
         dict(temp=30, note="It starts slowly, because the oxide layer has to dissolve first.")),
        ("Manganese and Sulfuric Acid", "Mn(s) + H2SO4(aq) -> MnSO4(aq) + H2(g)", "Manganese", "manganese(II) sulfate", "vigorous", {}),
        ("Manganese and Acetic Acid", "Mn(s) + 2 CH3COOH(aq) -> Mn(CH3COO)2(aq) + H2(g)", "Manganese", "manganese(II) acetate", "mild", {}),
        ("Calcium and Acetic Acid", "Ca(s) + 2 CH3COOH(aq) -> Ca(CH3COO)2(aq) + H2(g)", "Calcium", "calcium acetate", "vigorous", {}),
        ("Zinc and Citric Acid", "3 Zn(s) + 2 C6H8O7(aq) -> Zn3(C6H5O7)2(aq) + 3 H2(g)", "Zinc", "zinc citrate", "mild", {}),
        ("Magnesium and Very Dilute Nitric Acid", "Mg(s) + 2 HNO3(aq) -> Mg(NO3)2(aq) + H2(g)", "Magnesium", "magnesium nitrate", "vigorous",
         dict(note="Only magnesium gives mostly hydrogen, and only in dilute nitric acid; some nitrogen oxides form too."))):
    b.metal_acid(name, eq, metal, s, eff=eff, **kw)

NO_WHY = ("In nitric acid the nitrate ion, not H⁺, takes the electrons of the metal, so no hydrogen forms. In dilute acid it ends mainly as "
          "nitrogen monoxide, NO; in concentrated acid as brown NO₂.")
NO_SEEN = " The gas is colorless in the liquid and turns brown where it meets air (2 NO + O₂ → 2 NO₂)."
for name, eq, obs, kw in (
        ("Lead and Dilute Nitric Acid", "3 Pb(s) + 8 HNO3(aq) -> 3 Pb(NO3)2(aq) + 2 NO(g) + 4 H2O(l)", "The lead slowly dissolves to a colorless solution with small bubbles.", {}),
        ("Iron and Dilute Nitric Acid", "Fe(s) + 4 HNO3(aq) -> Fe(NO3)3(aq) + NO(g) + 2 H2O(l)", "The iron dissolves with bubbles and the solution turns yellow-brown.", dict(color="#F4FF9F")),
        ("Nickel and Dilute Nitric Acid", "3 Ni(s) + 8 HNO3(aq) -> 3 Ni(NO3)2(aq) + 2 NO(g) + 4 H2O(l)", "The nickel slowly dissolves and the solution turns green.", dict(color="#A1FFD8", temp=30)),
        ("Zinc and Dilute Nitric Acid", "4 Zn(s) + 10 HNO3(aq) -> 4 Zn(NO3)2(aq) + N2O(g) + 5 H2O(l)", "The zinc dissolves with colorless bubbles and the solution warms up.", {})):
    zinc = name.startswith("Zinc")
    R(name, "Redox", eq, obs + ("" if zinc else NO_SEEN),
      NO_WHY if not zinc else "The nitrate ion takes the electrons of the metal, so hardly any hydrogen forms. Zinc is a strong reducing agent and takes "
      "dilute nitric acid further than NO, mainly to dinitrogen monoxide, N₂O; with very dilute acid even to ammonium.",
      eff="mild", dT=8, sound="fizz", **kw)

E0 = [("Mg", 2), ("Al", 3), ("Mn", 2), ("Zn", 2), ("Fe", 2), ("Ni", 2), ("Sn", 2), ("Pb", 2), ("Cu", 2)]
ORDER = {m: i for i, (m, _) in enumerate(E0)}
DEPOSIT = {"Cu": ("A red-brown layer of copper", "#B87333"), "Ag": ("Grey, needle-like crystals of silver", "#A8A8A8"), "Pb": ("Grey, leafy crystals of lead", "#707070"),
           "Ni": ("A dark grey layer of nickel", "#6E6E6E"), "Fe": ("A dark grey, magnetic layer of iron", "#555555"), "Zn": ("A grey layer of zinc", "#9A9A9A"),
           "Mn": ("A grey layer of manganese", "#7C7A78")}
TARGETS = {"CuSO4": "Cu", "CuCl2": "Cu", "Cu(NO3)2": "Cu", "AgNO3": "Ag", "Pb(NO3)2": "Pb", "NiCl2": "Ni", "FeSO4": "Fe", "FeCl2": "Fe", "ZnCl2": "Zn", "ZnSO4": "Zn", "MnSO4": "Mn"}
for metal, v in E0:
    for s, less in TARGETS.items():
        c, a, _ = SALTS[s]
        if less != "Ag" and ORDER[metal] >= ORDER[less]:
            continue
        if metal == "Al" and a != "Cl" and less != "Cu":
            continue                              # the oxide layer holds without chloride
        if metal == "Mn" and less in ("Zn",) or metal in ("Sn",) and less == "Pb" or metal == "Pb" and a in ("Cl", "SO4") or metal == "Ni" and less == "Pb" or metal == "Mn" and less == "Fe":
            continue                              # too close, or a coating of PbCl2 / PbSO4 stops it
        ion = "Fe2" if metal == "Fe" else metal
        f, nc, na = salt(ion, a)
        _, sc, sa = salt(c, a)
        for x, y in sorted(itertools.product(range(1, 7), repeat=2), key=sum):   # x metal, y salt
            if x * v == y * sc * ION[c] and x % nc == 0 and x // nc * na == y * sa:
                break
        else:
            raise ValueError((metal, s))
        dep, hexcolor = DEPOSIT[less]
        fades = {"Cu": "the blue color of the solution fades.", "Ni": "the green color of the solution fades."}.get(less, "the solution stays colorless.")
        color = "#FFFFFF" if less in ("Cu", "Ni") else ""
        if metal == "Ni":
            fades, color = "the solution turns green.", "#A1FFD8"
        if metal == "Cu":
            fades, color = "the solution turns blue.", "#91F5FF"
        if metal == "Al":
            fades += " It starts slowly, until the oxide layer is broken."
        b.displace("%s and %s" % (NAME[metal], NAME[s]), side([(x, metal, "s"), (y, s, "aq")]) + " -> " + side([(x // nc, f, "aq"), (y * sc, less, "s")]),
                   NAME[metal], {"Ag": "Silver"}.get(less, NAME.get(less)), dep, fades, color=color, hexppt=hexcolor)
for s, eq, metal in (("FeCl3", "Zn(s) + 2 FeCl3(aq) -> ZnCl2(aq) + 2 FeCl2(aq)", "Zinc"), ("Fe(NO3)3", "Fe(s) + 2 Fe(NO3)3(aq) -> 3 Fe(NO3)2(aq)", "Iron"),
                     ("Fe(NO3)3", "Cu(s) + 2 Fe(NO3)3(aq) -> Cu(NO3)2(aq) + 2 Fe(NO3)2(aq)", "Copper"), ("Fe(NO3)3", "Zn(s) + 2 Fe(NO3)3(aq) -> Zn(NO3)2(aq) + 2 Fe(NO3)2(aq)", "Zinc"),
                     ("FeCl3", "Ni(s) + 2 FeCl3(aq) -> NiCl2(aq) + 2 FeCl2(aq)", "Nickel"), ("FeCl3", "Sn(s) + 2 FeCl3(aq) -> SnCl2(aq) + 2 FeCl2(aq)", "Tin")):
    R("%s and %s" % (metal, NAME[s]), "Redox", eq,
      "The metal slowly dissolves and the yellow-brown solution %s." % ("turns blue-green" if metal == "Copper" else "turns green" if metal == "Nickel" else "fades to very pale green"),
      "Iron(III) ions pull electrons more strongly than the metal holds them (E° of Fe³⁺/Fe²⁺ is +0.77 V). They become iron(II) ions, and the metal goes into solution.",
      color="#86F8FD" if metal == "Copper" else "#A1FFD8" if metal == "Nickel" else "#FFFFFF", dT=6, sound="mix")

for base, eq, metal in (("KOH", "2 Al(s) + 2 KOH(aq) + 2 H2O(l) -> 2 KAlO2(aq) + 3 H2(g)", "Al"), ("LiOH", "2 Al(s) + 2 LiOH(aq) + 2 H2O(l) -> 2 LiAlO2(aq) + 3 H2(g)", "Al"),
                        ("Ba(OH)2", "2 Al(s) + Ba(OH)2(aq) + 2 H2O(l) -> Ba(AlO2)2(aq) + 3 H2(g)", "Al"), ("KOH", "Zn(s) + 2 KOH(aq) -> K2ZnO2(aq) + H2(g)", "Zn")):
    left, right = eq.split(" -> ")
    left, w = left.replace(" + 2 H2O(l)", ""), 2 if "H2O" in left else 0
    R("%s and %s" % (NAME[metal], NAME[base]), "Gas Evolution", left + " -> " + right,
      "%s dissolves with bubbles of colorless hydrogen; the mixture warms up." % NAME[metal],
      "The base dissolves the protective oxide layer, and the metal then reduces water to hydrogen. The metal stays in solution as %s ions." % ("aluminate" if metal == "Al" else "zincate"),
      temp=50 if metal == "Al" else 80, eff="mild", dT=12, sound="fizz")
    water(w)
R("Silicon and Sodium Hydroxide", "Gas Evolution", "Si(s) + 2 NaOH(aq) -> Na2SiO3(aq) + 2 H2(g)", "The grey solid slowly dissolves in the hot base with bubbles of hydrogen.",
  "Hydroxide ions attack silicon and form silicate ions; the hydrogen of the water leaves as gas.", temp=70, eff="mild", dT=10, sound="fizz")
water(1)
for ox, eq, temp in (("Al2O3", "Al2O3(s) + 2 KOH(aq) -> 2 KAlO2(aq) + H2O(l)", 90), ("ZnO", "ZnO(s) + 2 KOH(aq) -> K2ZnO2(aq) + H2O(l)", 30)):
    R("%s and Potassium Hydroxide" % NAME[ox], "Neutralization", eq, "The white oxide slowly dissolves in the strong base.",
      "This oxide is amphoteric: it dissolves in acids and also in strong bases, where it forms %s ions." % ("aluminate" if ox == "Al2O3" else "zincate"),
      temp=temp, flags=("dissolution",), sound="mix")

# ── Substances that form in the beaker and react on ───────────────────────


def beaker(name, rtype, eq, obs, expl, w=0, **kw):
    R(name, rtype, eq, obs, expl, **kw)
    REACTIONS[-1]["in_beaker"] = True
    water(w)


AMPHOTERIC = "The hydroxide is amphoteric: besides acids it also dissolves in an excess of strong base, as a %s ion."
for solid, eq, ion in (("Aluminum Hydroxide", "Al(OH)3(s) + KOH(aq) -> KAlO2(aq) + 2 H2O(l)", "aluminate"), ("Aluminum Hydroxide", "Al(OH)3(s) + LiOH(aq) -> LiAlO2(aq) + 2 H2O(l)", "aluminate"),
                       ("Zinc Hydroxide", "Zn(OH)2(s) + 2 NaOH(aq) -> Na2ZnO2(aq) + 2 H2O(l)", "zincate"), ("Zinc Hydroxide", "Zn(OH)2(s) + 2 KOH(aq) -> K2ZnO2(aq) + 2 H2O(l)", "zincate"),
                       ("Zinc Hydroxide", "Zn(OH)2(s) + 2 LiOH(aq) -> Li2ZnO2(aq) + 2 H2O(l)", "zincate"),
                       ("Lead(II) Hydroxide", "Pb(OH)2(s) + 2 NaOH(aq) -> Na2PbO2(aq) + 2 H2O(l)", "plumbite"), ("Lead(II) Hydroxide", "Pb(OH)2(s) + 2 KOH(aq) -> K2PbO2(aq) + 2 H2O(l)", "plumbite")):
    beaker("%s in Excess %s" % (solid, {"N": "Sodium", "K": "Potassium", "L": "Lithium"}[eq.split(" + ")[1].replace("2 ", "")[0]] + " Hydroxide"), "Neutralization", eq,
           "The white precipitate dissolves again in the excess of base.", AMPHOTERIC % ion, flags=("dissolution",), sound="mix")
    if solid.startswith("Alum"):
        del REACTIONS[-1]["in_beaker"]             # Al(OH)3 is on the shelf as well
for solid, eq, obs, color, w in (
        ("Silver Chloride", "AgCl(s) + 2 NH3(aq) -> Ag(NH3)2Cl(aq)", "The white precipitate dissolves again to a colorless solution.", "", 0),
        ("Silver Oxide", "Ag2O(s) + 4 NH3(aq) -> 2 Ag(NH3)2OH(aq)", "The brown precipitate dissolves again to a colorless solution.", "", 1),
        ("Copper(II) Hydroxide", "Cu(OH)2(s) + 4 NH3(aq) -> Cu(NH3)4(OH)2(aq)", "The pale blue precipitate dissolves to a deep blue-violet solution.", "#3000A9", 0),
        ("Zinc Hydroxide", "Zn(OH)2(s) + 4 NH3(aq) -> Zn(NH3)4(OH)2(aq)", "The white precipitate dissolves again to a colorless solution.", "", 0),
        ("Nickel(II) Hydroxide", "Ni(OH)2(s) + 6 NH3(aq) -> Ni(NH3)6(OH)2(aq)", "The green precipitate dissolves to a blue to violet solution.", "#6A7FDB", 0)):
    beaker("%s in Ammonia" % solid, "Complexation", eq, obs, "Ammonia binds the few free metal ions in a stable complex, so the solid keeps dissolving to replace them.",
           w, color=color, flags=("dissolution",), sound="mix")

# ── Sulfides ──────────────────────────────────────────────────────────────

for m, eq, extra, color in (("CuCl2", "H2S(g) + CuCl2(aq) -> CuS(s) + 2 HCl(aq)", FADES["Cu"], "#FFFFFF"), ("Cu(NO3)2", "H2S(g) + Cu(NO3)2(aq) -> CuS(s) + 2 HNO3(aq)", FADES["Cu"], "#FFFFFF")):
    b.precip("Hydrogen Sulfide and " + NAME[m], eq, "copper(II) sulfide", "black", "#1A1A1A", extra=extra, color=color)
for base, eq, s in (("KOH", "H2S(g) + 2 KOH(aq) -> K2S(aq) + 2 H2O(l)", "potassium sulfide"), ("LiOH", "H2S(g) + 2 LiOH(aq) -> Li2S(aq) + 2 H2O(l)", "lithium sulfide")):
    R("Hydrogen Sulfide and " + NAME[base], "Neutralization", eq, "The gas is absorbed and the solution stays colorless; the rotten-egg smell fades.",
      "Hydrogen sulfide is a weak acid. The base takes its protons and %s stays in solution." % s, dT=6, sound="mix")
for m, eq, s in (("FeCl3", "H2S(g) + 2 FeCl3(aq) -> S(s) + 2 FeCl2(aq) + 2 HCl(aq)", "chloride"), ("Fe(NO3)3", "H2S(g) + 2 Fe(NO3)3(aq) -> S(s) + 2 Fe(NO3)2(aq) + 2 HNO3(aq)", "nitrate")):
    R("Hydrogen Sulfide and " + NAME[m], "Redox", eq, "The yellow-brown solution fades to very pale green and a milky, pale yellow cloud of sulfur forms.",
      "Iron(III) ions take electrons from hydrogen sulfide. Sulfur is left as a fine solid and the iron ends as iron(II).", ppt="#F0E27A", color="#FFFFFF", sound="plop")
for x, eq, obs, color in (("Br2", "H2S(g) + Br2(aq) -> S(s) + 2 HBr(aq)", "The orange-brown color of bromine disappears and a pale yellow cloud of sulfur forms.", "#FFFFFF"),
                          ("H2O2", "H2S(g) + H2O2(aq) -> S(s) + 2 H2O(l)", "The clear liquid turns milky with pale yellow sulfur.", "")):
    R("Hydrogen Sulfide and " + {"Br2": "Bromine", "H2O2": "Hydrogen Peroxide"}[x], "Redox", eq, obs, "The oxidizer takes electrons from the sulfide, which is left as solid sulfur.",
      ppt="#F0E27A", color=color, sound="plop")

# ── Thiosulfate, permanganate, dichromate, peroxide, halogens, bleach ─────

R("Sodium Thiosulfate and Hydrobromic Acid", "Redox", "Na2S2O3(aq) + 2 HBr(aq) -> 2 NaBr(aq) + S(s) + SO2(g) + H2O(l)",
  "After some seconds the clear mixture turns cloudy and then milky yellow; there is a choking smell of sulfur dioxide.",
  "Thiosulfate is not stable in acid: it falls apart into sulfur, which clouds the liquid, and sulfur dioxide.", ppt="#F4EDB4", eff="none", sound="plop")
for m, eq in (("FeCl3", "2 Na2S2O3(aq) + 2 FeCl3(aq) -> Na2S4O6(aq) + 2 FeCl2(aq) + 2 NaCl(aq)"),
              ("Fe(NO3)3", "2 Na2S2O3(aq) + 2 Fe(NO3)3(aq) -> Na2S4O6(aq) + 2 Fe(NO3)2(aq) + 2 NaNO3(aq)")):
    R("Sodium Thiosulfate and " + NAME[m], "Redox", eq, "A dark violet color flashes up and fades within a minute or so to an almost colorless solution.",
      "Iron(III) first forms a violet complex with thiosulfate. Inside it an electron moves to the iron: iron(II) and tetrathionate are left, which are almost colorless.",
      color="#FFFFFF", sound="mix")
b.precip("Lead(II) Nitrate and Potassium Dichromate", "2 Pb(NO3)2(aq) + K2Cr2O7(aq) -> 2 PbCrO4(s) + 2 KNO3(aq) + 2 HNO3(aq)", "lead(II) chromate", "bright yellow", "#F5B800",
         extra="The orange color of the solution fades.", color="#FFFFFF")
water(1)
b.precip("Barium Chloride and Potassium Dichromate", "2 BaCl2(aq) + K2Cr2O7(aq) -> 2 BaCrO4(s) + 2 KCl(aq) + 2 HCl(aq)", "barium chromate", "yellow", "#F2E35A",
         extra="The acid that forms keeps part of the barium in solution.", color="#FFFFFF")
water(1)
b.precip("Barium Hydroxide and Potassium Dichromate", "Ba(OH)2(aq) + K2Cr2O7(aq) -> BaCrO4(s) + K2CrO4(aq) + H2O(l)", "barium chromate", "yellow", "#F2E35A",
         extra="The orange solution turns yellow.", color="#FAD000")
R("Sodium Hydroxide and Potassium Dichromate", "Redox", "K2Cr2O7(aq) + 2 NaOH(aq) -> K2CrO4(aq) + Na2CrO4(aq) + H2O(l)", "The orange solution turns yellow.",
  "The base takes up H⁺, and orange dichromate changes into yellow chromate (Cr₂O₇²⁻ + 2 OH⁻ → 2 CrO₄²⁻ + H₂O). Acid turns it back. The chromium keeps its oxidation number.",
  color="#FAD000", sound="mix")
REACTIONS[-1]["reactionType"] = "Neutralization"
R("Dichromate, Iron(II) and Sulfuric Acid", "Redox", "K2Cr2O7(aq) + 6 FeSO4(aq) + 7 H2SO4(aq) -> Cr2(SO4)3(aq) + 3 Fe2(SO4)3(aq) + K2SO4(aq) + 7 H2O(l)",
  "The orange color turns green.", "Dichromate takes electrons from iron(II). Orange Cr(VI) becomes green Cr(III), and iron(II) becomes iron(III).", color="#5E8C4A", dT=8, sound="mix")
R("Dichromate, Iodide and Sulfuric Acid", "Redox", "K2Cr2O7(aq) + 6 KI(aq) + 7 H2SO4(aq) -> Cr2(SO4)3(aq) + 3 I2(aq) + 4 K2SO4(aq) + 7 H2O(l)",
  "The mixture turns dark brown with iodine.", "In acid, dichromate takes electrons from iodide. The iodine that forms colors the liquid brown and hides the green of Cr(III).", color="#8A2B00", dT=6, sound="mix")
R("Permanganate and Hydrogen Peroxide (No Acid)", "Redox", "2 KMnO4(aq) + 3 H2O2(aq) -> 2 MnO2(s) + 3 O2(g) + 2 KOH(aq) + 2 H2O(l)",
  "The purple color disappears, the liquid fizzes with oxygen and brown manganese dioxide is left.",
  "Without acid, permanganate stops at brown MnO₂ instead of colorless Mn²⁺. The peroxide gives it electrons and leaves as oxygen.", ppt="#3B2A20", color="#FFFFFF", eff="vigorous", dT=8, sound="fizz")
R("Permanganate and Iodide (No Acid)", "Redox", "2 KMnO4(aq) + 6 KI(aq) -> 2 MnO2(s) + 3 I2(aq) + 8 KOH(aq)", "The purple color gives way to a brown mixture with a dark brown solid.",
  "Permanganate takes electrons from iodide. Iodine colors the liquid brown, and without acid the manganese stops at solid MnO₂.", ppt="#3B2A20", color="#ED5D00", sound="mix")
water(4)
R("Permanganate and Manganese(II)", "Redox", "2 KMnO4(aq) + 3 MnSO4(aq) -> 5 MnO2(s) + K2SO4(aq) + 2 H2SO4(aq)", "The purple color fades and a brown solid of manganese dioxide forms.",
  "Mn(VII) and Mn(II) meet in the middle: both end as Mn(IV) in brown, insoluble MnO₂.", ppt="#3B2A20", color="#FFFFFF", sound="plop")
water(2)
R("Iron(II) Sulfate and Hydrogen Peroxide (No Acid)", "Redox", "6 FeSO4(aq) + 3 H2O2(aq) -> 2 Fe2(SO4)3(aq) + 2 Fe(OH)3(s)",
  "The pale green solution turns yellow-brown at once and a rust-brown cloud forms.",
  "Peroxide takes electrons from iron(II). Without acid part of the iron(III) comes down as the hydroxide.", ppt="#8B4A1C", color="#F4FF77", dT=6, sound="mix")
R("Hydroiodic Acid and Hydrogen Peroxide", "Redox", "2 HI(aq) + H2O2(aq) -> I2(aq) + 2 H2O(l)", "The colorless mixture turns brown with iodine.",
  "In acid, peroxide takes electrons from iodide and leaves iodine.", color="#ED5D00", dT=6, sound="mix")
for x, eq, fades in (("Iron(III) Nitrate and Potassium Iodide", "2 Fe(NO3)3(aq) + 2 KI(aq) -> 2 Fe(NO3)2(aq) + I2(aq) + 2 KNO3(aq)", ""),
                     ("Iron(III) Chloride and Hydroiodic Acid", "2 FeCl3(aq) + 2 HI(aq) -> 2 FeCl2(aq) + I2(aq) + 2 HCl(aq)", "")):
    R(x, "Redox", eq, "The yellow solution turns dark brown with iodine.", "Iron(III) ions take electrons from iodide: iron(II) and iodine are left.", color="#EC5D00", sound="mix")
for m, eq in (("CuCl2", "2 CuCl2(aq) + 4 KI(aq) -> 2 CuI(s) + I2(aq) + 4 KCl(aq)"), ("Cu(NO3)2", "2 Cu(NO3)2(aq) + 4 KI(aq) -> 2 CuI(s) + I2(aq) + 4 KNO3(aq)")):
    R(NAME[m] + " and Potassium Iodide", "Redox", eq, "The blue color disappears and a brown mixture forms: an off-white solid in a brown solution of iodine.",
      "Copper(II) takes electrons from iodide. Copper(I) iodide is insoluble, and iodine colors the liquid brown.", ppt="#E8DCC8", color="#ED5D00", sound="plop")
for a, obs, eq, color, ppt in (
        ("Chlorine and Hydrobromic Acid", "The colorless acid turns orange with bromine.", "Cl2(g) + 2 HBr(aq) -> Br2(aq) + 2 HCl(aq)", "#D73100", ""),
        ("Chlorine and Hydroiodic Acid", "The colorless acid turns brown with iodine.", "Cl2(g) + 2 HI(aq) -> I2(aq) + 2 HCl(aq)", "#ED5D00", ""),
        ("Bromine and Hydroiodic Acid", "The mixture turns dark brown with iodine.", "Br2(aq) + 2 HI(aq) -> I2(aq) + 2 HBr(aq)", "#ED5D00", "")):
    R(a, "Redox", eq, obs, "The halogen higher in the group attracts electrons more strongly, so it takes them from the halide below it.", color=color, sound="mix")
R("Chlorine and Iron(II) Chloride", "Redox", "Cl2(g) + 2 FeCl2(aq) -> 2 FeCl3(aq)", "The very pale green solution turns yellow-brown.", "Chlorine takes an electron from each iron(II) ion and leaves iron(III).",
  color="#FCFF2A", sound="mix")
R("Chlorine and Calcium Hydroxide", "Redox", "2 Cl2(g) + 2 Ca(OH)2(aq) -> CaCl2(aq) + Ca(ClO)2(aq) + 2 H2O(l)", "The green-yellow gas is absorbed and the solution smells of bleach.",
  "Chlorine reacts with itself in a base: one atom becomes chloride, the other hypochlorite, the bleaching agent.", dT=6, sound="mix")
R("Chlorine and Lithium Hydroxide", "Redox", "Cl2(g) + 2 LiOH(aq) -> LiCl(aq) + LiClO(aq) + H2O(l)", "The green-yellow gas is absorbed and the solution smells of bleach.",
  "Chlorine reacts with itself in a base: one atom becomes chloride, the other hypochlorite, the bleaching agent.", dT=6, sound="mix")
for base, eq in (("Sodium Hydroxide", "Br2(aq) + 2 NaOH(aq) -> NaBr(aq) + NaBrO(aq) + H2O(l)"), ("Potassium Hydroxide", "Br2(aq) + 2 KOH(aq) -> KBr(aq) + KBrO(aq) + H2O(l)")):
    R("Bromine and " + base, "Redox", eq, "The orange-brown color of bromine disappears.", "Bromine reacts with itself in a base: one atom becomes bromide, the other hypobromite. Both are almost colorless.",
      color="#FFFFFF", dT=6, sound="mix")
for x, eq, col in (("Bromine", "SO2(g) + Br2(aq) + 2 H2O(l) -> H2SO4(aq) + 2 HBr(aq)", "orange-brown"), ("Iodine", "SO2(g) + I2(s) + 2 H2O(l) -> H2SO4(aq) + 2 HI(aq)", "brown")):
    R("Sulfur Dioxide, %s and Water" % x, "Redox", eq, "The %s color disappears." % col, "Sulfur dioxide gives electrons to the halogen; colorless halide and sulfate ions are left.", color="#FFFFFF", dT=8, sound="mix")
for base, metal in (("Ca(OH)2", "Ca"), ("Ba(OH)2", "Ba")):
    b.precip("Sulfur Dioxide and " + NAME[base], "SO2(g) + %s(aq) -> %sSO3(s) + H2O(l)" % (base, metal), METAL[metal] + " sulfite", "white", WHITE)
R("Sulfur Dioxide and Potassium Hydroxide", "Neutralization", "SO2(g) + 2 KOH(aq) -> K2SO3(aq) + H2O(l)", "The gas is absorbed and the solution stays colorless.",
  "Sulfur dioxide is an acidic oxide: it takes up hydroxide and forms sulfite ions.", dT=8, sound="mix")
R("Nitrogen Dioxide and Potassium Hydroxide", "Redox", "2 NO2(g) + 2 KOH(aq) -> KNO2(aq) + KNO3(aq) + H2O(l)", "The brown gas is absorbed and fades; the solution stays colorless.",
  "Nitrogen dioxide reacts with itself in a base: one half becomes nitrite, the other nitrate.", dT=8, sound="mix")
R("Carbon Dioxide and Sodium Carbonate", "Neutralization", "CO2(g) + Na2CO3(aq) + H2O(l) -> 2 NaHCO3(aq)", "No visible change: the gas is absorbed.",
  "Carbon dioxide gives carbonic acid in water, which hands a proton to the carbonate: sodium bicarbonate forms.", sound="mix")
for x, eq, obs, expl, kw in (
        ("Sulfuric Acid", "2 NaClO(aq) + H2SO4(aq) -> Na2SO4(aq) + 2 HClO(aq)", "The pale liquid turns greenish-yellow and gives off choking, green-yellow chlorine.",
         "The strong acid turns hypochlorite into hypochlorous acid. Household bleach also contains chloride, and with it the acid gives off toxic chlorine gas.", {}),
        ("Acetic Acid", "NaClO(aq) + CH3COOH(aq) -> CH3COONa(aq) + HClO(aq)", "Little is seen at first, but choking chlorine is given off slowly.",
         "Vinegar turns hypochlorite into hypochlorous acid. With the chloride in household bleach it gives off toxic chlorine gas.", {})):
    R("Bleach and " + x, "Neutralization", eq, obs, expl, color="#FBFFBB", sound="mix", warn=["Never mix bleach with an acid: toxic chlorine gas forms."], **kw)
R("Bleach and Potassium Iodide", "Redox", "NaClO(aq) + 2 KI(aq) -> I2(aq) + NaCl(aq) + 2 KOH(aq)", "The colorless iodide turns brown with iodine.", "Hypochlorite takes electrons from iodide and leaves iodine.",
  color="#ED5D00", sound="mix")
water(1)
for m, eq in (("FeCl3", "FeCl3(aq) + 3 CH3COONa(aq) -> Fe(CH3COO)3(aq) + 3 NaCl(aq)"), ("Fe(NO3)3", "Fe(NO3)3(aq) + 3 CH3COONa(aq) -> Fe(CH3COO)3(aq) + 3 NaNO3(aq)")):
    R(NAME[m] + " and Sodium Acetate", "Complexation", eq, "The yellow solution turns deep red-brown. On boiling a brown solid separates.",
      "Acetate ions bind to iron(III) and form a dark red complex. It is a test for acetate.", color="#9C2A10", sound="mix")

# ── Soap and milk ─────────────────────────────────────────────────────────

for acid, eq in (("HNO3", "C18H35O2Na(aq) + HNO3(aq) -> C18H36O2(s) + NaNO3(aq)"), ("H2SO4", "2 C18H35O2Na(aq) + H2SO4(aq) -> 2 C18H36O2(s) + Na2SO4(aq)"),
                 ("HBr", "C18H35O2Na(aq) + HBr(aq) -> C18H36O2(s) + NaBr(aq)"), ("C6H8O7", "3 C18H35O2Na(aq) + C6H8O7(aq) -> 3 C18H36O2(s) + Na3C6H5O7(aq)")):
    R("Soap and " + NAME[acid], "Precipitation", eq, "The soap solution turns cloudy and white flakes of stearic acid separate.",
      "The acid gives a proton to the stearate ion. The stearic acid that forms has a long hydrocarbon chain and no charge, so it does not dissolve in water.", ppt=WHITE, sound="plop")
for s, eq, metal, hexcolor, words in (("BaCl2", "2 C18H35O2Na(aq) + BaCl2(aq) -> Ba(C18H35O2)2(s) + 2 NaCl(aq)", "barium", "#EDEBE0", "greyish-white, flaky"),
                                      ("CuSO4", "2 C18H35O2Na(aq) + CuSO4(aq) -> Cu(C18H35O2)2(s) + Na2SO4(aq)", "copper(II)", "#7FC8C0", "blue-green, flaky"),
                                      ("ZnCl2", "2 C18H35O2Na(aq) + ZnCl2(aq) -> Zn(C18H35O2)2(s) + 2 NaCl(aq)", "zinc", "#EDEBE0", "white, flaky")):
    b.precip("Soap and " + NAME[s], eq, metal + " stearate", words, hexcolor, extra="Metal soaps like this one do not dissolve, so the soap no longer lathers.")
for acid in ("HNO3", "H2SO4", "HBr", "H3PO4"):
    R("Milk and " + NAME[acid], "Precipitation", "Milk(aq) + %s(aq) -> Casein(s) + Whey(aq)" % acid,
      "The milk separates into white lumps (curds) and a thin, pale yellow liquid (whey).",
      "Casein micelles float in milk because their negative surfaces repel each other. Acid cancels that charge; near pH 4.6 the particles stick together and settle.",
      ppt="#FFFDF0", color="#F3EFC8", sound="plop", cond="Proceeds at room temperature once enough acid is added to bring the milk to about pH 4.6.")
    REACTIONS[-1]["skip_balance"] = True

# ── Limewater with more carbon dioxide; solids of the shelf that simply dissolve ──

R("Calcium Carbonate, Carbon Dioxide and Water", "Neutralization", "CaCO3(s) + CO2(g) + H2O(l) -> Ca(HCO3)2(aq)",
  "The white solid slowly dissolves and the milky liquid clears.",
  "Carbon dioxide in water is a weak acid. It turns the carbonate into bicarbonate, and calcium bicarbonate dissolves. "
  "Hard water and limestone caves form this way; boiling reverses it.", flags=("dissolution",), sound="mix")
REACTIONS[-1]["isReversible"] = True               # about 0.009 mol/L dissolve under 1 atm of CO2 at 25 °C
for f, obs, expl, dT, color in (
        ("AlCl3", "The white solid dissolves with a hiss and the water becomes hot; the solution is colorless.",
         "Water binds very strongly to the small Al³⁺ ion, which gives out much heat.", 20, ""),
        ("NiCl2", "The solid dissolves to a green solution.", "The green color is that of the nickel ion surrounded by six water molecules.", 4, "#A1FFD8"),
        ("Cu(NO3)2", "The blue solid dissolves to a blue solution.", "The blue color is that of the copper(II) ion surrounded by water molecules.", 2, "#91F5FF"),
        ("Fe(NO3)3", "The solid dissolves to a yellow-brown solution.", "The iron(III) ion makes the water around it acidic; its hydroxide complexes are yellow-brown.", 3, "#F4FF9F")):
    b.dissolve(NAME[f] + " in Water", "%s(s) + H2O(l) -> %s(aq) + H2O(l)" % (f, f), obs, expl, dT, color=color)
b.dissolve("Glucose in Water", "C6H12O6(s) + H2O(l) -> C6H12O6(aq) + H2O(l)", "The white crystals dissolve and the solution stays colorless and cools very slightly.",
           "Water molecules form hydrogen bonds with the many OH groups of the sugar and pull its molecules apart.", -1)

# ── Found missing while the mixtures were tried out ───────────────────────

# Copper with an acid and hydrogen peroxide: the copper etchant (https://en.wikipedia.org/wiki/Copper(II)_chloride#Preparation).
for eq, acid, color in (("Cu(s) + 2 HCl(aq) + H2O2(aq) -> CuCl2(aq) + 2 H2O(l)", "Hydrochloric Acid", "#8CF0E6"),
                        ("Cu(s) + H2SO4(aq) + H2O2(aq) -> CuSO4(aq) + 2 H2O(l)", "Sulfuric Acid", "#91F5FF")):
    R("Copper, %s and Hydrogen Peroxide" % acid, "Redox", eq, "The copper slowly dissolves and the colorless solution turns blue to blue-green.",
      "Acid alone cannot dissolve copper. Hydrogen peroxide takes the electrons of the copper, and the H⁺ ions of the acid turn it into water.",
      color=color, dT=8, flags=("dissolution",), sound="mix")
R("Iodine and Potassium Iodide", "Complexation", "I2(s) + KI(aq) -> KI3(aq)", "The iodine crystals dissolve to a yellow-brown solution (Lugol's iodine).",
  "Iodine hardly dissolves in water, but iodide ions bind it as triiodide, I₃⁻, which does.", color="#B5651D", flags=("dissolution",), sound="mix")
R("Silver and Dilute Nitric Acid", "Redox", "3 Ag(s) + 4 HNO3(aq) -> 3 AgNO3(aq) + NO(g) + 2 H2O(l)", "The silver slowly dissolves in the warm acid; a few bubbles rise and the solution stays colorless.",
  "Silver stands below hydrogen, so H⁺ cannot dissolve it. The nitrate ion of the acid takes its electrons and ends as NO.", temp=50, eff="mild", sound="fizz",
  warn=["NO turns into toxic brown NO₂ in air."], cond="Dilute acid: warm it. Fume hood needed.")
beaker("Iron(II) Hydroxide and Hydrogen Peroxide", "Redox", "2 Fe(OH)2(s) + H2O2(aq) -> 2 Fe(OH)3(s)", "The green precipitate turns rust brown at once.",
       "Hydrogen peroxide oxidizes iron(II) to iron(III), whose hydroxide is brown.", ppt="#9C4A1A", dT=3, sound="mix")
b.precip("Hydrofluoric Acid and Calcium Chloride", "2 HF(aq) + CaCl2(aq) -> CaF2(s) + 2 HCl(aq)", "calcium fluoride", "white", "#FFFFFF")
AL = "Acid gives the aluminate ion back its protons: aluminum hydroxide, a white gel, comes down. More acid dissolves it again as Al³⁺."
for acid, eq in (("HCl", "NaAlO2(aq) + HCl(aq) -> Al(OH)3(s) + NaCl(aq)"), ("HNO3", "NaAlO2(aq) + HNO3(aq) -> Al(OH)3(s) + NaNO3(aq)"),
                 ("HBr", "NaAlO2(aq) + HBr(aq) -> Al(OH)3(s) + NaBr(aq)"), ("H2SO4", "2 NaAlO2(aq) + H2SO4(aq) -> 2 Al(OH)3(s) + Na2SO4(aq)")):
    R("Sodium Aluminate and " + NAME[acid], "Precipitation", eq, "A white, gel-like precipitate forms; it dissolves again when there is acid in excess.", AL, ppt="#FFFFFF", dT=2, sound="precipitate")
    water(2 if acid == "H2SO4" else 1)
R("Sodium Aluminate and Carbon Dioxide", "Precipitation", "2 NaAlO2(aq) + CO2(g) -> 2 Al(OH)3(s) + Na2CO3(aq)", "The clear solution clouds up and a white gel settles.",
  "Carbon dioxide is weakly acidic in water. It takes OH⁻ away and aluminum hydroxide comes down.", ppt="#FFFFFF", sound="precipitate")
water(3)
R("Hypochlorous Acid and Hydrochloric Acid", "Redox", "HClO(aq) + HCl(aq) -> Cl2(g) + H2O(l)", "Yellow-green chlorine gas bubbles out.",
  "In acid, chlorine(+1) and chloride react to the element, Cl₂. This is why bleach must never meet acid.", eff="vigorous", color="#F4FFB0", sound="fizz",
  warn=["Never mix: toxic chlorine gas forms."])
b.precip("Lead(II) Chloride and Potassium Iodide", "PbCl2(s) + 2 KI(aq) -> PbI2(s) + 2 KCl(aq)", "lead(II) iodide", "yellow", "#FFD700")
for f, solid, color in (("KI", "AgI", "#F5F0A0"), ("KBr", "AgBr", "#F7F3DC"), ("NaBr", "AgBr", "#F7F3DC")):
    b.precip("Silver Chloride and " + {"KI": "Potassium Iodide", "KBr": "Potassium Bromide", "NaBr": "Sodium Bromide"}[f], "AgCl(s) + %s(aq) -> %s(s) + %sCl(aq)" % (f, solid, f[0] if f[0] == "K" else "Na"),
             "silver " + ("iodide" if solid == "AgI" else "bromide"), "yellow" if solid == "AgI" else "cream", color)
for s in ("AgCl", "AgBr"):
    x = s[2:]
    beaker("Silver %s in Sodium Thiosulfate" % ("Chloride" if x == "Cl" else "Bromide"), "Complexation", "%s(s) + 2 Na2S2O3(aq) -> Na3Ag(S2O3)2(aq) + Na%s(aq)" % (s, x),
           "The precipitate dissolves to a clear, colorless solution.", "Thiosulfate binds the few free silver ions in a stable complex, so the solid keeps dissolving. Photographic fixer works this way.",
           flags=("dissolution",), sound="mix")
del REACTIONS[-2]["in_beaker"]                     # AgCl is on the shelf
R("Thermal Decomposition of Limestone", "Thermal Decomposition", "CaCO3(s) -> CaO(s) + CO2(g)", "The white solid keeps its shape and crumbles; it glows in the heat while an invisible gas leaves.",
  "Above about 840°C calcium carbonate breaks up into quicklime and carbon dioxide. Lime kilns work this way.", temp=840, heat=True, ppt="", color="", eff="none", sound="burn")
R("Chlorine and Sodium Thiosulfate", "Redox", "Na2S2O3(aq) + 4 Cl2(g) -> Na2SO4(aq) + H2SO4(aq) + 8 HCl(aq)", "The yellow-green color and the smell of the chlorine disappear; the solution stays colorless and becomes acidic.",
  "Chlorine takes electrons from thiosulfate, which ends as sulfate. Tap water for an aquarium is freed of chlorine this way.", dT=12, sound="mix")
water(5)
