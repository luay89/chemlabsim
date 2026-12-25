#!/usr/bin/env python3
"""Household 007 — the "household" shelf of the material picker.

Run from the repository root:  python3 tools/reactions/household_007.py
Writes Assets/_ProjectV3/Resources/Data/household.json.

Each item is a product the student knows, tied to the reagent the lab reacts (materials.json) and to
the strength of a typical bottle. Concentrations are computed here from the label strength
(g per 100 mL) and the molar mass, never typed in. typicalPh is a literature range for the real
product, shown only where the lab's pH model does not cover it and a source was read; otherwise "".

Sources, read 2026-12-22 (no source could be opened for the pH of lemon juice, soap or bleach, so none is given):
  FDA CPG 525.825: vinegar never below 4 % acid, natural vinegars above 4 g per 100 mL; 5 % is the usual label.
  Penniston et al. 2008, J. Endourol. 22:567 (PMC2637791), Table 1: fresh lemon juice 48.0 g/L citric acid.
  Tetra Pak Dairy Processing Handbook, "The chemistry of milk": milk pH 6.6-6.8; casein precipitates at pH 4.6.
  Stanford EHS: many household bleaches contain 5.25 % sodium hypochlorite.
  Washington State Dept. of Health: bleach + acid gives chlorine gas, bleach + ammonia gives chloramines.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import reactions_tool as tool  # noqa: E402

OUT = os.path.join(tool.ROOT, "Assets/_ProjectV3/Resources/Data/household.json")
WEIGHTS = {"H": 1.008, "C": 12.011, "N": 14.007, "O": 15.999, "Na": 22.990, "Cl": 35.45, "Ca": 40.078}

FDA_VINEGAR = "FDA CPG 525.825 (vinegar: not below 4 % acid); 5 % is the usual label strength"
LEMON = "Penniston et al. 2008, J. Endourol. 22:567, Table 1 (48.0 g/L citric acid)"
MILK = "Tetra Pak Dairy Processing Handbook, The chemistry of milk"
BLEACH = "Stanford EHS (many household bleaches: 5.25 % sodium hypochlorite); mixing: Washington State Dept. of Health"
PURE = "The product is taken as the pure compound"


def molar(formula, grams_per_litre):
    mass = sum(WEIGHTS[el] * n for el, n in tool.atoms(formula).items())
    return float("%.3g" % (grams_per_litre / mass))


def solution(iid, ar, en, formula, g_per_l, label, note, source, ph="", warn="", color=""):
    return dict(id=iid, nameAr=ar, nameEn=en, formula=formula, state="aqueous",
                stockConcentrationM=molar(formula, g_per_l) if g_per_l else 0, stockLabel=label,
                typicalPh=ph, color=color, noteAr=note, warningAr=warn, source=source)


def solid(iid, ar, en, formula, note, source=PURE, warn="", color=""):
    return dict(id=iid, nameAr=ar, nameEn=en, formula=formula, state="solid", stockConcentrationM=0,
                stockLabel="", typicalPh="", color=color, noteAr=note, warningAr=warn, source=source)


ITEMS = [
    solution("vinegar", "خل المائدة", "Table vinegar", "CH3COOH", 50, "table vinegar, 5 % acetic acid",
             "محلول حمض الأسيتيك بنسبة 5% تقريباً. جرّبه مع بيكربونات الصوديوم أو قشر البيض أو الحليب.", FDA_VINEGAR),
    solid("baking_soda", "بيكربونات الصوديوم (صودا الخبز)", "Baking soda", "NaHCO3",
          "تفور مع الأحماض وتطلق غاز CO₂، ولذلك ينتفخ بها العجين."),
    solution("lemon_juice", "عصير ليمون", "Lemon juice", "C6H8O7", 48, "lemon juice, 48 g/L citric acid",
             "حمض الستريك هو الحمض الرئيسي فيه. الحساب يعدّه محلول حمض ستريك فقط.", LEMON, color="#F7F3C0"),
    solution("lemon_salt", "محلول ملح الليمون 10%", "Citric acid solution, 10 %", "C6H8O7", 100,
             "10 % w/v citric acid", "ملح الليمون هو حمض الستريك الصلب، وهنا 10 غرامات منه في كل 100 mL من المحلول.",
             "10 g per 100 mL, prepared solution"),
    solid("sugar", "سكر المائدة", "Table sugar", "C12H22O11", "سكروز يكاد يكون نقياً. يذوب في الماء جزيئات لا أيونات."),
    solution("saline", "محلول ملح طعام 0.9%", "Table salt solution, 0.9 %", "NaCl", 9, "0.9 % w/v salt solution",
             "تركيزه كتركيز المحلول الملحي الطبي. جرّبه مع نترات الفضة ليظهر راسب أبيض.",
             "9 g per litre, the usual isotonic saline strength"),
    solution("milk", "حليب", "Milk", "Milk", 0, "",
             "خليط من ماء ودهن ولاكتوز وبروتينات، وليس مركّباً واحداً، فلا تُحسب له مولات. أضف حمضاً ليتخثر الكازين قرب pH 4.6.",
             MILK, ph="6.6–6.8", color="#FBFAF2"),
    solution("soap", "محلول صابون 1%", "Soap solution, 1 %", "C18H35O2Na", 10, "1 % w/v soap solution",
             "الصابون خليط أملاح أحماض دهنية، ويمثّله هنا ستيارات الصوديوم. جرّبه مع الماء العسر.",
             "10 g per litre, prepared solution; soap taken as sodium stearate", color="#F4F1E4"),
    dict(id="hard_water", nameAr="ماء عسر", nameEn="Hard water", formula="CaCl2", state="aqueous",
         stockConcentrationM=0.003, stockLabel="hard water, 300 mg/L as CaCO3", typicalPh="", color="",
         noteAr="ماء فيه أيونات كالسيوم: 300 mg/L محسوبة بصيغة CaCO₃. يمثّله هنا محلول CaCl₂ مخفف جداً.",
         warningAr="", source="300 mg/L as CaCO3 / 100.09 g/mol = 3.0 mmol/L Ca2+, very hard water on the USGS scale"),
    solution("limewater", "ماء الجير الصافي", "Limewater", "Ca(OH)2", 1.73, "saturated limewater (1.73 g/L, 20 °C)",
             "محلول مشبع من هيدروكسيد الكالسيوم. يتعكر مع غاز CO₂.", "CRC Handbook, solubility 1.73 g/L at 20 °C"),
    solution("peroxide", "ماء الأكسجين 3%", "Hydrogen peroxide, 3 %", "H2O2", 30, "3 % w/v hydrogen peroxide",
             "يتفكك ببطء إلى ماء وأكسجين، ويسرع التفكك كثيراً مع حفّاز.", "3 g per 100 mL, the pharmacy label strength"),
    solution("bleach", "مبيّض الغسيل (الكلوركس)", "Household bleach", "NaClO", 52.5, "household bleach, 5.25 % NaClO",
             "محلول هيبوكلوريت الصوديوم بنسبة 5.25%.", BLEACH, color="#FFF9C4",
             warn="لا تخلطه في البيت أبداً مع الخل أو أي حمض (غاز الكلور السام) ولا مع الأمونيا (الكلورامين السام)."),
    solid("eggshell", "قشر بيض مطحون", "Ground eggshell", "CaCO3",
          "معظمه كربونات كالسيوم (نحو 95%)، ويحسبه المختبر كربونات كالسيوم نقية.",
          "Eggshell is about 95 % calcium carbonate; taken as pure CaCO3", color="#F6EBDD"),
    solid("washing_soda", "صودا الغسيل", "Washing soda", "Na2CO3",
          "كربونات الصوديوم. محسوبة هنا لا مائية، أي بلا ماء التبلور."),
    solid("milk_of_magnesia", "مسحوق مضاد الحموضة", "Antacid powder", "Mg(OH)2",
          "هيدروكسيد المغنيسيوم، المادة الفعالة في حليب المغنيسيا. يعادل حمض المعدة HCl."),
    solid("steel_wool", "سلك المواعين (صوف فولاذي)", "Steel wool", "Fe",
          "معظمه حديد. يستبدل النحاس من محلول كبريتات النحاس."),
    solid("foil", "ورق ألمنيوم", "Aluminium foil", "Al",
          "ألمنيوم تغطيه طبقة أكسيد رقيقة تؤخر تفاعله في البداية."),
]


# The Arabic notes and warnings in English, by item.
NOTES_EN = {
    "vinegar": "A solution of about 5 % acetic acid. Try it with baking soda, eggshell or milk.",
    "baking_soda": "Fizzes with acids and gives off CO₂, which is what makes dough rise.",
    "lemon_juice": "Citric acid is its main acid. It is calculated as a citric acid solution only.",
    "lemon_salt": "Citric acid is a solid; here 10 g of it are dissolved in every 100 mL of solution.",
    "sugar": "Almost pure sucrose. It dissolves in water as molecules, not ions.",
    "saline": "As concentrated as medical saline. Try it with silver nitrate to see a white precipitate.",
    "milk": "A mixture of water, fat, lactose and proteins, not one compound, so no moles are calculated for it. Add an acid to curdle the casein near pH 4.6.",
    "soap": "Soap is a mixture of fatty acid salts, represented here by sodium stearate. Try it with hard water.",
    "hard_water": "Water with calcium ions: 300 mg/L calculated as CaCO₃. Represented here by a very dilute CaCl₂ solution.",
    "limewater": "A saturated solution of calcium hydroxide. It turns cloudy with CO₂.",
    "peroxide": "Decomposes slowly into water and oxygen, and much faster with a catalyst.",
    "bleach": "A 5.25 % solution of sodium hypochlorite.",
    "eggshell": "Mostly calcium carbonate (about 95 %); the lab treats it as pure calcium carbonate.",
    "washing_soda": "Sodium carbonate, calculated here as anhydrous (without water of crystallisation).",
    "milk_of_magnesia": "Magnesium hydroxide, the active ingredient of milk of magnesia. It neutralises stomach acid, HCl.",
    "steel_wool": "Mostly iron. It displaces copper from copper sulfate solution.",
    "foil": "Aluminium covered by a thin oxide layer that delays its reaction at first.",
}
WARNINGS_EN = {
    "bleach": "Never mix it at home with vinegar or any other acid (toxic chlorine gas) or with ammonia (toxic chloramines).",
}
for entry in ITEMS:
    entry["noteEn"] = NOTES_EN[entry["id"]]
    entry["warningEn"] = WARNINGS_EN.get(entry["id"], "")
    if bool(entry["warningEn"]) != bool(entry["warningAr"]):
        raise SystemExit("%s: the warning is missing in one language" % entry["id"])


def main():
    materials = {m["formula"]: m for m in json.load(open(tool.MATERIALS, encoding="utf-8"))}
    for item in ITEMS:
        if item["formula"] not in materials:
            raise SystemExit("%s: %s is not in materials.json" % (item["id"], item["formula"]))
    with open(OUT, "w", encoding="utf-8") as f:
        f.write(json.dumps({"items": ITEMS}, indent=2, ensure_ascii=False) + "\n")
    print("household.json: %d items" % len(ITEMS))
    for item in ITEMS:
        if item["stockConcentrationM"]:
            print("  %-12s %-10s %s M" % (item["id"], item["formula"], item["stockConcentrationM"]))


if __name__ == "__main__":
    main()
