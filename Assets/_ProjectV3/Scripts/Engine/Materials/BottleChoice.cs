// ChemLabSim v3 — a particular bottle of a reagent
// The lab reacts formulas; a bottle adds how that formula is supplied: which product it is (household
// shelf) and how strong its solution is. AsMaterial() returns a copy of the material record with
// the bottle's data, so amounts, pH, volume and titration use it without knowing about bottles.
// Dilution only goes down from the stock strength, so a bottle never exceeds what can dissolve.

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChemLabSimV3.Engine.Materials
{
    [Serializable]
    public class HouseholdItem
    {
        public string id = string.Empty;
        public string nameAr = string.Empty;
        public string nameEn = string.Empty;
        public string formula = string.Empty;
        public string state = string.Empty;
        public float stockConcentrationM;             // 0 = a solid, or a mixture without one
        public string stockLabel = string.Empty;
        public string typicalPh = string.Empty;       // literature range of the real product, "" = none
        public string color = string.Empty;
        public string noteAr = string.Empty, noteEn = string.Empty;
        public string warningAr = string.Empty, warningEn = string.Empty;
        public string source = string.Empty;
    }

    /// <summary>The household shelf (Resources/Data/household.json, written by tools/reactions/household_007.py).</summary>
    [Serializable]
    public class HouseholdCatalog
    {
        public const string ResourcePath = "Data/household";

        public List<HouseholdItem> items = new List<HouseholdItem>();

        public static HouseholdCatalog Parse(string json)
            => string.IsNullOrEmpty(json) ? new HouseholdCatalog() : JsonUtility.FromJson<HouseholdCatalog>(json) ?? new HouseholdCatalog();

        public static HouseholdCatalog Load()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null) Debug.LogWarning($"[HouseholdCatalog] Resources/{ResourcePath} not found.");
            return Parse(asset != null ? asset.text : null);
        }
    }

    public class BottleChoice
    {
        /// <summary>Dilutions offered for a solution, as "1 volume in N".</summary>
        public static readonly int[] Dilutions = { 1, 2, 10, 100 };

        public string Formula = string.Empty;
        public HouseholdItem Product;   // null = the lab's own bottle
        public int Dilution = 1;

        public ChemicalMaterial AsMaterial(ChemicalMaterial lab)
        {
            if (lab == null) return null;
            if (Product == null && Dilution <= 1) return lab;

            var m = JsonUtility.FromJson<ChemicalMaterial>(JsonUtility.ToJson(lab));
            if (Product != null)
            {
                m.displayNameAr = m.name_ar = Product.nameAr;
                m.displayNameEn = m.name_en = Product.nameEn;
                m.state = m.default_state = Product.state;
                m.stockConcentrationM = Product.stockConcentrationM;
                m.stockLabel = Product.stockLabel;
                if (!string.IsNullOrEmpty(Product.color)) m.color = Product.color;
                if (Product.state != "liquid") m.densityGPerMl = 0f;
            }
            if (Dilution > 1 && m.stockConcentrationM > 0f)
            {
                m.stockConcentrationM /= Dilution;
                m.stockLabel = $"{Molar(m.stockConcentrationM)} ({m.stockLabel}, diluted 1:{Dilution})";
            }
            return m;
        }

        public static string Molar(double c)
            => c.ToString(c >= 0.1 ? "0.###" : c >= 0.001 ? "0.####" : "0.##e-0", CultureInfo.InvariantCulture) + " M";
    }
}
