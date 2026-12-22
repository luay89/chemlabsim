"""Batch 006 — reactions of the household shelf: citric acid, soap and milk.

Add with:  python3 tools/reactions/reactions_tool.py add batch_006
then:      python3 tools/reactions/enthalpy_005.py --write && python3 tools/reactions/reactions_tool.py pack

Citric acid is written H3Cit = C6H8O7 with all three protons used, as in the usual school equations.
Soap is sodium stearate, C18H35O2Na (the formula rxn_135 already uses for the soap it makes).
Milk is a mixture: "Milk", "Casein" and "Whey" are names, not formulas, so those entries carry
skip_balance and the lab gives no moles or yield for them.
"""
import batch_001 as b

b.REACTIONS = REACTIONS = []   # the helpers of batch_001 append to this list

WHITE = b.WHITE

# ── Citric acid ───────────────────────────────────────────────────────────
b.carb_acid("Citric Acid and Baking Soda",
            "C6H8O7(aq) + 3 NaHCO3(s) -> Na3C6H5O7(aq) + 3 H2O(l) + 3 CO2(g)", "sodium citrate")
b.carb_acid("Citric Acid and Sodium Carbonate",
            "2 C6H8O7(aq) + 3 Na2CO3(s) -> 2 Na3C6H5O7(aq) + 3 H2O(l) + 3 CO2(g)", "sodium citrate")
b.R("Citric Acid and Calcium Carbonate", "Gas Evolution",
    "2 C6H8O7(aq) + 3 CaCO3(s) -> Ca3(C6H5O7)2(s) + 3 H2O(l) + 3 CO2(g)",
    "Steady fizzing: colorless CO₂ bubbles leave the solid, and white, sparingly soluble calcium citrate remains.",
    "The acid protonates the carbonate; carbonic acid breaks down into water and CO₂ gas. Citrate holds the "
    "calcium as calcium citrate, which hardly dissolves. This is how lemon juice dulls marble.",
    dT=2, eff="mild", ppt=WHITE, sound="fizz")
b.neut("Citric Acid and Sodium Hydroxide",
       "C6H8O7(aq) + 3 NaOH(aq) -> Na3C6H5O7(aq) + 3 H2O(l)", "sodium citrate",
       "Citric acid is a weak triprotic acid: it needs three OH⁻ per molecule, and the final solution is slightly basic.")
b.metal_acid("Magnesium and Citric Acid",
             "3 Mg(s) + 2 C6H8O7(aq) -> Mg3(C6H5O7)2(aq) + 3 H2(g)", "Magnesium", "magnesium citrate")

# ── Soap ──────────────────────────────────────────────────────────────────
SCUM = "This is soap scum: in hard water the soap is used up as scum before it can lather or clean."
for salt, eq, metal in (
        ("Calcium Chloride (Hard Water)", "2 C18H35O2Na(aq) + CaCl2(aq) -> Ca(C18H35O2)2(s) + 2 NaCl(aq)", "calcium"),
        ("Magnesium Chloride", "2 C18H35O2Na(aq) + MgCl2(aq) -> Mg(C18H35O2)2(s) + 2 NaCl(aq)", "magnesium"),
        ("Magnesium Sulfate (Epsom Salt)", "2 C18H35O2Na(aq) + MgSO4(aq) -> Mg(C18H35O2)2(s) + Na2SO4(aq)", "magnesium"),
        ("Calcium Hydroxide (Limewater)", "2 C18H35O2Na(aq) + Ca(OH)2(aq) -> Ca(C18H35O2)2(s) + 2 NaOH(aq)", "calcium")):
    b.precip("Soap and " + salt, eq, "%s stearate" % metal, "greyish-white, flaky", "#EDEBE0", extra=SCUM)
for acid, eq, salt in (
        ("Hydrochloric Acid", "C18H35O2Na(aq) + HCl(aq) -> C18H36O2(s) + NaCl(aq)", "sodium chloride"),
        ("Vinegar", "C18H35O2Na(aq) + CH3COOH(aq) -> C18H36O2(s) + CH3COONa(aq)", "sodium acetate")):
    b.R("Soap and " + acid, "Precipitation", eq,
        "The soap solution turns cloudy and white flakes of stearic acid separate.",
        "The acid gives a proton to the stearate ion. The stearic acid that forms has a long hydrocarbon chain "
        "and no charge, so it does not dissolve in water; %s stays in solution. This is why soap stops working in acid." % salt,
        ppt=WHITE, sound="plop")

# ── Milk ──────────────────────────────────────────────────────────────────
for acid, formula in (("Vinegar", "CH3COOH"), ("Lemon Juice (Citric Acid)", "C6H8O7"), ("Hydrochloric Acid", "HCl")):
    b.R("Milk and " + acid, "Precipitation", "Milk(aq) + %s(aq) -> Casein(s) + Whey(aq)" % formula,
        "The milk separates into white lumps (curds) and a thin, pale yellow liquid (whey).",
        "Casein micelles float in milk because their surface is negatively charged and they repel each other. Acid "
        "adds H⁺ and cancels that charge; near pH 4.6, the isoelectric point of casein, the particles stick "
        "together and settle. Milk is a mixture, so this is written in words, not as a balanced equation.",
        ppt="#FFFDF0", color="#F3EFC8", sound="plop",
        cond="Proceeds at room temperature once enough acid is added to bring the milk to about pH 4.6.")
    REACTIONS[-1]["skip_balance"] = True
