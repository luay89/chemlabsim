#!/usr/bin/env python3
"""Curate 011 — copper and nitric acid at the strength of the bottle.

Run from the repository root:  python3 tools/reactions/curate_011.py   (then enthalpy_005.py --write and reactions_tool.py pack)

The nitric acid bottle is 1.0 M, dilute acid. With copper it gives colourless NO, which turns into brown NO2 only
where it meets air: 3 Cu + 8 HNO3 → 3 Cu(NO3)2 + 2 NO + 4 H2O (https://en.wikipedia.org/wiki/Oxidizing_acid).
rxn_069 stored the equation of concentrated acid (NO2); that one stays as rxn_106 (HNO3(l)).
"""
import reactions_tool as tool

_, reactions = tool.load()
by_id = {r["id"]: r for r in reactions}

r = by_id["rxn_069"]
r["name_en"] = "Copper and Dilute Nitric Acid"
r["reactants"], r["products"] = tool.parse_equation("8 HNO3(aq) + 3 Cu(s) -> 3 Cu(NO3)2(aq) + 2 NO(g) + 4 H2O(l)")
r["visual_effects"]["smoke"] = False
r["safety"]["warnings_en"] = ["NO turns into toxic brown NO₂ in air.", "Work under a fume hood only.", "Nitric acid is corrosive and oxidizing."]
r["observation_en"] = ("Copper slowly dissolves and the solution turns blue. Small bubbles of colorless nitrogen monoxide rise; "
                       "above the liquid, where they meet air, a faint brown color of NO₂ appears.")
r["explanation_en"] = ("Copper stands below hydrogen, so H⁺ cannot dissolve it. In nitric acid the nitrate ion takes its electrons instead. "
                       "In dilute acid nitrate ends as nitrogen monoxide, NO; concentrated acid is faster and gives brown NO₂ directly.")
r["condition_notes"] = "Dilute acid: slow at room temperature, faster when warmed. Fume hood needed: NO turns into toxic NO₂ in air."

# In acid, permanganate and Mn2+ stand side by side for a long time (the end point of a permanganate titration stays pink).
for x in reactions:
    if x["name_en"] == "Permanganate and Manganese(II)":
        x["requiredMedium"] = "Neutral"

# These need concentrated sulfuric or nitric acid. They stay available as the demonstration their name announces, but the
# 1 M bottle does not start them when more substances are in the beaker (Engine/Chemistry/MixSequence.cs).
for i in ("rxn_068", "rxn_106", "rxn_204", "rxn_205", "rxn_206", "rxn_385", "rxn_386", "rxn_387"):
    by_id[i]["concentrated"] = True

# Manganese dioxide powder makes 3 % peroxide foam at room temperature, and it is itself the catalyst: no switch to press
# (https://edu.rsc.org/experiments/hydrogen-peroxide-decomposition-using-different-catalysts/831.article).
r = by_id["rxn_007"]
r["activationTempC"], r["requiresCatalyst"], r["requiresHeating"] = 20, False, False
r["condition_notes"] = "Runs at room temperature: the manganese dioxide is the catalyst."

# About 0.009 mol/L of CaCO3 dissolve under 1 atm of CO2 at 25 °C: it stops at an equilibrium.
for x in reactions:
    if x["name_en"] == "Calcium Carbonate, Carbon Dioxide and Water":
        x["isReversible"] = True

# The stored liquid colour is the one the absorption model gives (Engine/Chemistry/SolutionColour.cs).
COLOURS = {
    "Copper and Dilute Nitric Acid": "#00E0F7", "Silver Nitrate and Copper(II) Sulfate": "#91F5FF", "Silver Nitrate and Nickel(II) Chloride": "#A1FFD8",
    "Lead(II) Nitrate and Copper(II) Chloride": "#91F5FF", "Lead(II) Nitrate and Iron(III) Chloride": "#F4FF77",
    "Lead(II) Nitrate and Nickel(II) Chloride": "#A1FFD8", "Calcium Chloride and Copper(II) Sulfate": "#8DF6FF",
    "Nickel and Dilute Nitric Acid": "#00FCBA", "Copper and Iron(III) Nitrate": "#91F5FF", "Barium Hydroxide and Potassium Dichromate": "#FCDD00",
    "Dichromate, Iron(II) and Sulfuric Acid": "#003C37", "Dichromate, Iodide and Sulfuric Acid": "#1E3B22",
    "Iron(II) Sulfate and Hydrogen Peroxide (No Acid)": "#F9FF46", "Bleach and Sulfuric Acid": "#FBFFB1",
    "Copper, Hydrochloric Acid and Hydrogen Peroxide": "#8DF6FF", "Iodine and Potassium Iodide": "#D41E00",
}
for x in reactions:
    if x["name_en"] in COLOURS:
        x["visual_effects"]["color_change"] = COLOURS[x["name_en"]]
    if x["name_en"] == "Thermal Decomposition of Limestone":
        x["visual_effects"]["precipitate_color"] = "#FBFBF7"

tool.save(reactions)
print("rxn_069 rewritten for dilute acid; concentrated-acid demonstrations marked")
