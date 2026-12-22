#!/usr/bin/env python3
"""Material names 006 — Arabic display names, and the reagents of the household shelf.

Run from the repository root:  python3 tools/reactions/material_names_006.py
Idempotent. Writes materials.json in its existing format (indent 2, UTF-8).

* displayNameAr / name_ar of every material (names as used in Arabic school chemistry books).
* Three reagents for the household shelf (their products and reactions: batch_006.py):
    C6H8O7       citric acid solution (lemon juice, "lemon salt")
    C18H35O2Na   sodium stearate solution, standing for soap (real soap is a mix of fatty-acid salts)
    Milk         a mixture, not a compound: no formula, no molar mass, so no amounts in moles
* hazardLevel of FeCl2 and ZnSO4 was the number 2 / 1; every other material uses low / medium / high.

Bottle strengths of the household products are in Resources/Data/household.json, not here.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import reactions_tool as tool  # noqa: E402

NAMES = {
    "Ag": "فضة", "AgCl": "كلوريد الفضة", "AgNO3": "نترات الفضة", "Al": "ألمنيوم",
    "Al(OH)3": "هيدروكسيد الألمنيوم", "Al2O3": "أكسيد الألمنيوم", "AlCl3": "كلوريد الألمنيوم",
    "Ar": "أرغون", "Ba(OH)2": "هيدروكسيد الباريوم", "BaCl2": "كلوريد الباريوم", "BaO": "أكسيد الباريوم",
    "BaSO4": "كبريتات الباريوم", "Br2": "بروم", "C": "كربون", "C12H22O11": "سكروز (سكر المائدة)",
    "C2H2": "أسيتيلين", "C2H5OH": "إيثانول", "C6H12O6": "غلوكوز", "C6H6": "بنزين عطري",
    "CH3COCH3": "أسيتون", "CH3COOH": "حمض الأسيتيك (حمض الخل)", "CH3COONa": "أسيتات الصوديوم",
    "O3": "أوزون", "C2H4": "إيثيلين", "CuCO3": "كربونات النحاس الثنائي", "CaF2": "فلوريد الكالسيوم",
    "CH3COOC2H5": "أسيتات الإيثيل", "C10H22": "ديكان", "C3H5(C18H35O2)3": "ثلاثي الستيارين (دهن)",
    "CH3OH": "ميثانول", "CH4": "ميثان", "CO2": "ثنائي أكسيد الكربون", "Ca": "كالسيوم",
    "Ca(OH)2": "هيدروكسيد الكالسيوم (ماء الجير)", "CaCO3": "كربونات الكالسيوم", "CaCl2": "كلوريد الكالسيوم",
    "CaO": "أكسيد الكالسيوم (الجير الحي)", "CaSO4": "كبريتات الكالسيوم", "Cl2": "كلور", "Cr": "كروم",
    "Cr2O3": "أكسيد الكروم الثلاثي", "Cu": "نحاس", "Cu(NO3)2": "نترات النحاس الثنائي",
    "CuCl2": "كلوريد النحاس الثنائي", "CuO": "أكسيد النحاس الثنائي", "CuSO4": "كبريتات النحاس الثنائي",
    "Fe": "حديد", "Fe(NO3)3": "نترات الحديد الثلاثي", "Fe2O3": "أكسيد الحديد الثلاثي (الصدأ)",
    "Fe3O4": "أكسيد الحديد المغناطيسي", "FeCl2": "كلوريد الحديد الثنائي", "FeCl3": "كلوريد الحديد الثلاثي",
    "FeSCN2+": "أيون ثيوسيانات الحديد الثلاثي", "FeSO4": "كبريتات الحديد الثنائي", "H2": "هيدروجين",
    "H2CO3": "حمض الكربونيك", "H2O": "ماء", "H2O2": "بيروكسيد الهيدروجين (ماء الأكسجين)",
    "H2S": "كبريتيد الهيدروجين", "H2SO4": "حمض الكبريتيك", "H3PO4": "حمض الفوسفوريك",
    "HBr": "حمض الهيدروبروميك", "HCHO": "فورمالدهيد", "HCl": "حمض الهيدروكلوريك",
    "HClO": "حمض الهيبوكلوروز", "HF": "حمض الهيدروفلوريك", "HI": "حمض الهيدرويوديك",
    "HNO3": "حمض النتريك", "He": "هيليوم", "I2": "يود", "K": "بوتاسيوم", "K2Cr2O7": "ثنائي كرومات البوتاسيوم",
    "K2SO4": "كبريتات البوتاسيوم", "KBr": "بروميد البوتاسيوم", "KCl": "كلوريد البوتاسيوم",
    "KI": "يوديد البوتاسيوم", "KMnO4": "برمنغنات البوتاسيوم", "KNO3": "نترات البوتاسيوم",
    "KOH": "هيدروكسيد البوتاسيوم", "KSCN": "ثيوسيانات البوتاسيوم", "Li": "ليثيوم",
    "LiOH": "هيدروكسيد الليثيوم", "Mg": "مغنيسيوم", "Mg(OH)2": "هيدروكسيد المغنيسيوم",
    "MgCl2": "كلوريد المغنيسيوم", "MgO": "أكسيد المغنيسيوم", "MgSO4": "كبريتات المغنيسيوم", "Mn": "منغنيز",
    "MnO2": "ثنائي أكسيد المنغنيز", "MnSO4": "كبريتات المنغنيز الثنائي", "N2": "نيتروجين", "NH3": "أمونيا",
    "NH4Cl": "كلوريد الأمونيوم", "NH4NO3": "نترات الأمونيوم", "NO2": "ثنائي أكسيد النيتروجين",
    "Na": "صوديوم", "Na2CO3": "كربونات الصوديوم", "Na2O": "أكسيد الصوديوم",
    "Na2S2O3": "ثيوكبريتات الصوديوم", "Na2SO4": "كبريتات الصوديوم", "Na3PO4": "فوسفات الصوديوم",
    "NaAlO2": "ألومينات الصوديوم", "NaBr": "بروميد الصوديوم", "NaCl": "كلوريد الصوديوم (ملح الطعام)",
    "NaClO": "هيبوكلوريت الصوديوم (المبيّض)", "NaHCO3": "بيكربونات الصوديوم", "NaNO3": "نترات الصوديوم",
    "NaOH": "هيدروكسيد الصوديوم", "Ne": "نيون", "Ni": "نيكل", "NiCl2": "كلوريد النيكل الثنائي",
    "O2": "أكسجين", "P": "فوسفور", "P2O5": "خامس أكسيد الفوسفور", "Pb": "رصاص",
    "Pb(NO3)2": "نترات الرصاص الثنائي", "PbCl2": "كلوريد الرصاص الثنائي", "PbI2": "يوديد الرصاص الثنائي",
    "Pt": "بلاتين", "S": "كبريت", "SO2": "ثنائي أكسيد الكبريت", "SO3": "ثلاثي أكسيد الكبريت",
    "Si": "سيليكون", "SiO2": "ثنائي أكسيد السيليكون (الرمل)", "Sn": "قصدير", "TiO2": "ثنائي أكسيد التيتانيوم",
    "V2O5": "خامس أكسيد الفاناديوم", "Zn": "خارصين (زنك)", "ZnCl2": "كلوريد الخارصين",
    "ZnO": "أكسيد الخارصين", "ZnSO4": "كبريتات الخارصين",
    "C6H8O7": "حمض الستريك (حمض الليمون)", "C18H35O2Na": "ستيارات الصوديوم (صابون)", "Milk": "حليب",
}

HAZARD = {1: "low", 2: "medium"}


def material(mid, formula, name_en, color, category, hazard, tags, **extra):
    m = {
        "id": mid, "displayNameAr": NAMES[formula], "displayNameEn": name_en, "formula": formula,
        "color": color, "state": "aqueous", "category": category, "hazardLevel": hazard,
        "reactionTags": tags, "requiresHeating": False, "supportsCatalyst": True,
        "name_ar": NAMES[formula], "name_en": name_en, "default_state": "aqueous",
        "roles": ["reactant"], "used_in_reactions": [],
    }
    m.update(extra)
    return m


NEW = [
    material("mat_citric_acid", "C6H8O7", "Citric Acid", "", "Acid", "low", ["neutralization", "gas_evolution"],
             stockConcentrationM=1.0, stockLabel="1.0 M bench stock"),
    # 1 % w/v = 10 g/L / 306.47 g/mol = 0.0326 M.
    material("mat_sodium_stearate", "C18H35O2Na", "Sodium Stearate (Soap)", "#F4F1E4", "Organic", "low",
             ["precipitation"], stockConcentrationM=0.0326, stockLabel="1 % w/v soap solution"),
    material("mat_milk", "Milk", "Milk", "#FBFAF2", "Organic", "low", ["precipitation"]),
    # Reactants of shipped reactions that had no record, so they had no name and took no amount.
    # The liquids have no density: none was checked against a source, and the lab then says so.
    material("mat_o3", "O3", "Ozone", "", "Gas", "high", ["decomposition"], state="gas", default_state="gas"),
    material("mat_c2h4", "C2H4", "Ethylene", "", "Gas", "high", ["addition", "organic"], state="gas", default_state="gas"),
    material("mat_cuco3", "CuCO3", "Copper(II) Carbonate", "#6FB98F", "Salt", "medium", ["decomposition"],
             state="solid", default_state="solid"),
    material("mat_caf2", "CaF2", "Calcium Fluoride", "#F5F5F5", "Salt", "low", ["precipitation"],
             state="solid", default_state="solid"),
    material("mat_ethyl_acetate", "CH3COOC2H5", "Ethyl Acetate", "", "Organic", "medium", ["organic"],
             state="liquid", default_state="liquid"),
    material("mat_decane", "C10H22", "Decane", "", "Organic", "medium", ["combustion", "organic"],
             state="liquid", default_state="liquid"),
    material("mat_tristearin", "C3H5(C18H35O2)3", "Tristearin (Fat)", "#F7EFC9", "Organic", "low", ["organic"],
             state="liquid", default_state="liquid"),
]


def main():
    path = tool.MATERIALS
    with open(path, encoding="utf-8") as f:
        raw = f.read()
    materials = json.loads(raw)
    known = {m["formula"] for m in materials}
    materials += [m for m in NEW if m["formula"] not in known]
    unnamed = []
    for m in materials:
        name = NAMES.get(m["formula"])
        if name is None:
            unnamed.append(m["formula"])
        else:
            m["displayNameAr"] = m["name_ar"] = name
        m["hazardLevel"] = HAZARD.get(m["hazardLevel"], m["hazardLevel"])
    if unnamed:
        raise SystemExit("no Arabic name for: " + ", ".join(unnamed))
    out = json.dumps(materials, indent=2, ensure_ascii=False)
    if out == raw:
        print("nothing to change")
        return
    with open(path, "w", encoding="utf-8") as f:
        f.write(out)
    print("materials.json: %d materials, all with Arabic names" % len(materials))


if __name__ == "__main__":
    main()
