// ChemLabSim v3 — how the reagents are grouped and coloured in the material picker
// One shelf per material, named in Arabic, with a fixed colour. The shelf follows what the substance
// is chemically, which corrects a few categories of materials.json for this purpose (water is not a
// salt, sodium acetate is one, H2O2 is a peroxide). Card colours carry a meaning:
//   acids   orange = weak (partly ionised in water), red = strong (fully ionised)
//   bases   purple
//   others  the substance's own colour when it has one, otherwise neutral grey
// Acid strength: the six strong acids of general chemistry that the lab stocks (HClO4 is not
// stocked); every other acid here is weak. H3PO4 (pKa1 2.2) and HF (pKa 3.2) are weak acids.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Materials
{
    public enum MaterialShelf
    {
        Water, Acids, Bases, Salts, Household, Elements, Oxides, Gases, Organic, Indicators
    }

    public enum AcidStrength { NotAnAcid, Weak, Strong }

    public static class MaterialCatalog
    {
        public static readonly MaterialShelf[] Shelves = (MaterialShelf[])Enum.GetValues(typeof(MaterialShelf));

        public const string WeakAcidColour = "#E8842C";
        public const string StrongAcidColour = "#D93636";
        public const string BaseColour = "#7E57C2";
        public const string PlainColour = "#8A94A3";

        private static readonly HashSet<string> StrongAcids = new HashSet<string> { "HCl", "HBr", "HI", "HNO3", "H2SO4" };

        private static readonly Dictionary<string, MaterialShelf> Corrections = new Dictionary<string, MaterialShelf>
        {
            { "H2O", MaterialShelf.Water },
            { "CH3COOH", MaterialShelf.Acids },
            { "CH3COONa", MaterialShelf.Salts },
            { "C18H35O2Na", MaterialShelf.Salts },     // soap: a sodium salt of a fatty acid
            { "H2O2", MaterialShelf.Oxides },          // a peroxide, far too weak to act as an acid here
            { "Milk", MaterialShelf.Household },
        };

        public static MaterialShelf ShelfOf(ChemicalMaterial m)
        {
            if (m == null) return MaterialShelf.Salts;
            if (Corrections.TryGetValue(m.formula, out var shelf)) return shelf;
            switch (m.category)
            {
                case "Acid":     return MaterialShelf.Acids;
                case "Base":     return MaterialShelf.Bases;
                case "Element":  return MaterialShelf.Elements;
                case "Oxide":
                case "Catalyst": return m.formula == "Pt" ? MaterialShelf.Elements : MaterialShelf.Oxides;   // MnO2, V2O5
                case "Gas":      return MaterialShelf.Gases;
                case "Organic":  return MaterialShelf.Organic;
                default:         return MaterialShelf.Salts;
            }
        }

        public static string NameAr(MaterialShelf shelf)
        {
            switch (shelf)
            {
                case MaterialShelf.Water:      return "ماء";
                case MaterialShelf.Acids:      return "أحماض";
                case MaterialShelf.Bases:      return "قواعد";
                case MaterialShelf.Salts:      return "أملاح";
                case MaterialShelf.Household:  return "مواد منزلية";
                case MaterialShelf.Elements:   return "عناصر";
                case MaterialShelf.Oxides:     return "أكاسيد";
                case MaterialShelf.Gases:      return "غازات";
                case MaterialShelf.Organic:    return "عضوية";
                default:                       return "كواشف";
            }
        }

        public static string NameEn(MaterialShelf shelf)
        {
            switch (shelf)
            {
                case MaterialShelf.Water:      return "Water";
                case MaterialShelf.Acids:      return "Acids";
                case MaterialShelf.Bases:      return "Bases";
                case MaterialShelf.Salts:      return "Salts";
                case MaterialShelf.Household:  return "Household";
                case MaterialShelf.Elements:   return "Elements";
                case MaterialShelf.Oxides:     return "Oxides";
                case MaterialShelf.Gases:      return "Gases";
                case MaterialShelf.Organic:    return "Organic";
                default:                       return "Indicators";
            }
        }

        public static string ColourOf(MaterialShelf shelf)
        {
            switch (shelf)
            {
                case MaterialShelf.Water:      return "#2F86D6";
                case MaterialShelf.Acids:      return "#D04A35";
                case MaterialShelf.Bases:      return BaseColour;
                case MaterialShelf.Salts:      return "#6B7788";
                case MaterialShelf.Household:  return "#C98A1B";
                case MaterialShelf.Elements:   return "#2E8B74";
                case MaterialShelf.Oxides:     return "#A0573B";
                case MaterialShelf.Gases:      return "#4C8FA8";
                case MaterialShelf.Organic:    return "#5E8C31";
                default:                       return "#C2508F";
            }
        }

        public static AcidStrength StrengthOf(ChemicalMaterial m)
        {
            if (ShelfOf(m) != MaterialShelf.Acids) return AcidStrength.NotAnAcid;
            return StrongAcids.Contains(m.formula) ? AcidStrength.Strong : AcidStrength.Weak;
        }

        /// <summary>Colour of a material's card (see the top of the file for its meaning).</summary>
        public static string CardColour(ChemicalMaterial m)
        {
            switch (StrengthOf(m))
            {
                case AcidStrength.Strong: return StrongAcidColour;
                case AcidStrength.Weak:   return WeakAcidColour;
            }
            if (ShelfOf(m) == MaterialShelf.Bases) return BaseColour;
            return string.IsNullOrEmpty(m?.color) ? PlainColour : m.color;
        }

        public static string StateAr(string state)
        {
            switch ((state ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "s": case "solid":    return "صلب";
                case "l": case "liquid":   return "سائل";
                case "g": case "gas":      return "غاز";
                case "aq": case "aqueous": return "محلول";
                default:                   return string.Empty;
            }
        }

        public static string StateEn(string state)
        {
            switch ((state ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "s": case "solid":    return "solid";
                case "l": case "liquid":   return "liquid";
                case "g": case "gas":      return "gas";
                case "aq": case "aqueous": return "solution";
                default:                   return string.Empty;
            }
        }

        public static string HazardEn(string level)
        {
            switch (level)
            {
                case "low":    return "low hazard";
                case "medium": return "medium hazard";
                case "high":   return "high hazard";
                default:       return string.Empty;
            }
        }

        public static string HazardAr(string level)
        {
            switch (level)
            {
                case "low":    return "خطورة منخفضة";
                case "medium": return "خطورة متوسطة";
                case "high":   return "خطورة عالية";
                default:       return string.Empty;
            }
        }
    }
}
