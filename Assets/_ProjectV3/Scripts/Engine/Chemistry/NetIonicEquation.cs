// ChemLabSim v3 — ionic and net ionic equation of a reaction
// Strong electrolytes marked (aq) are written as their ions; weak acids and bases, solids, liquids
// and gases stay whole. Ions that appear on both sides are spectators and cancel; what is left is
// the net ionic equation, divided by the common factor of its coefficients.
//   AgNO3(aq) + NaCl(aq) → AgCl(s) + NaNO3(aq)   gives   Ag+ + Cl− → AgCl(s), spectators Na+, NO3−
// The ion table is the one the enthalpy tool uses (tools/thermo/aqueous_species.py), plus sodium
// citrate and soap. H2SO4 is written as 2 H+ + SO4(2−), as in that table and in school equations;
// at bench strength its second proton is only partly released.
// A reaction without dissolved strong electrolytes has no net ionic equation: the result says so.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChemLabSimV3.Data;

namespace ChemLabSimV3.Engine.Chemistry
{
    public struct IonicTerm
    {
        public string Species;   // "Ag+", "SO4-2", "AgCl"
        public string State;
        public double Count;
    }

    public class NetIonicEquation
    {
        public bool Available;
        public string WhyNot = string.Empty;
        public List<IonicTerm> Left = new List<IonicTerm>();
        public List<IonicTerm> Right = new List<IonicTerm>();
        public List<string> Spectators = new List<string>();

        /// <summary>True when every ion cancels: the ions only share one solution (e.g. a salt dissolved already).</summary>
        public bool NothingHappens => Available && Left.Count == 0 && Right.Count == 0;

        private static readonly Dictionary<string, (string ion, int n)[]> StrongElectrolytes = new Dictionary<string, (string, int)[]>
        {
            { "HCl", new[] { ("H+", 1), ("Cl-", 1) } },
            { "HBr", new[] { ("H+", 1), ("Br-", 1) } },
            { "HI", new[] { ("H+", 1), ("I-", 1) } },
            { "HNO3", new[] { ("H+", 1), ("NO3-", 1) } },
            { "H2SO4", new[] { ("H+", 2), ("SO4-2", 1) } },
            { "NaHSO4", new[] { ("Na+", 1), ("HSO4-", 1) } },
            { "KHSO4", new[] { ("K+", 1), ("HSO4-", 1) } },
            { "NaOH", new[] { ("Na+", 1), ("OH-", 1) } },
            { "KOH", new[] { ("K+", 1), ("OH-", 1) } },
            { "LiOH", new[] { ("Li+", 1), ("OH-", 1) } },
            { "Ca(OH)2", new[] { ("Ca+2", 1), ("OH-", 2) } },
            { "Ba(OH)2", new[] { ("Ba+2", 1), ("OH-", 2) } },
            { "NaCl", new[] { ("Na+", 1), ("Cl-", 1) } },
            { "KCl", new[] { ("K+", 1), ("Cl-", 1) } },
            { "LiCl", new[] { ("Li+", 1), ("Cl-", 1) } },
            { "NH4Cl", new[] { ("NH4+", 1), ("Cl-", 1) } },
            { "CaCl2", new[] { ("Ca+2", 1), ("Cl-", 2) } },
            { "BaCl2", new[] { ("Ba+2", 1), ("Cl-", 2) } },
            { "MgCl2", new[] { ("Mg+2", 1), ("Cl-", 2) } },
            { "ZnCl2", new[] { ("Zn+2", 1), ("Cl-", 2) } },
            { "CuCl2", new[] { ("Cu+2", 1), ("Cl-", 2) } },
            { "FeCl2", new[] { ("Fe+2", 1), ("Cl-", 2) } },
            { "FeCl3", new[] { ("Fe+3", 1), ("Cl-", 3) } },
            { "AlCl3", new[] { ("Al+3", 1), ("Cl-", 3) } },
            { "MnCl2", new[] { ("Mn+2", 1), ("Cl-", 2) } },
            { "NiCl2", new[] { ("Ni+2", 1), ("Cl-", 2) } },
            { "SnCl2", new[] { ("Sn+2", 1), ("Cl-", 2) } },
            { "CrCl2", new[] { ("Cr+2", 1), ("Cl-", 2) } },
            { "CrCl3", new[] { ("Cr+3", 1), ("Cl-", 3) } },
            { "NaBr", new[] { ("Na+", 1), ("Br-", 1) } },
            { "KBr", new[] { ("K+", 1), ("Br-", 1) } },
            { "MgBr2", new[] { ("Mg+2", 1), ("Br-", 2) } },
            { "ZnBr2", new[] { ("Zn+2", 1), ("Br-", 2) } },
            { "NaI", new[] { ("Na+", 1), ("I-", 1) } },
            { "KI", new[] { ("K+", 1), ("I-", 1) } },
            { "ZnI2", new[] { ("Zn+2", 1), ("I-", 2) } },
            { "NaF", new[] { ("Na+", 1), ("F-", 1) } },
            { "KF", new[] { ("K+", 1), ("F-", 1) } },
            { "AgNO3", new[] { ("Ag+", 1), ("NO3-", 1) } },
            { "NaNO3", new[] { ("Na+", 1), ("NO3-", 1) } },
            { "KNO3", new[] { ("K+", 1), ("NO3-", 1) } },
            { "LiNO3", new[] { ("Li+", 1), ("NO3-", 1) } },
            { "NH4NO3", new[] { ("NH4+", 1), ("NO3-", 1) } },
            { "Pb(NO3)2", new[] { ("Pb+2", 1), ("NO3-", 2) } },
            { "Cu(NO3)2", new[] { ("Cu+2", 1), ("NO3-", 2) } },
            { "Mg(NO3)2", new[] { ("Mg+2", 1), ("NO3-", 2) } },
            { "Zn(NO3)2", new[] { ("Zn+2", 1), ("NO3-", 2) } },
            { "Ba(NO3)2", new[] { ("Ba+2", 1), ("NO3-", 2) } },
            { "Ca(NO3)2", new[] { ("Ca+2", 1), ("NO3-", 2) } },
            { "Fe(NO3)2", new[] { ("Fe+2", 1), ("NO3-", 2) } },
            { "Fe(NO3)3", new[] { ("Fe+3", 1), ("NO3-", 3) } },
            { "NaNO2", new[] { ("Na+", 1), ("NO2-", 1) } },
            { "CuSO4", new[] { ("Cu+2", 1), ("SO4-2", 1) } },
            { "Na2SO4", new[] { ("Na+", 2), ("SO4-2", 1) } },
            { "K2SO4", new[] { ("K+", 2), ("SO4-2", 1) } },
            { "Li2SO4", new[] { ("Li+", 2), ("SO4-2", 1) } },
            { "(NH4)2SO4", new[] { ("NH4+", 2), ("SO4-2", 1) } },
            { "MgSO4", new[] { ("Mg+2", 1), ("SO4-2", 1) } },
            { "ZnSO4", new[] { ("Zn+2", 1), ("SO4-2", 1) } },
            { "FeSO4", new[] { ("Fe+2", 1), ("SO4-2", 1) } },
            { "MnSO4", new[] { ("Mn+2", 1), ("SO4-2", 1) } },
            { "NiSO4", new[] { ("Ni+2", 1), ("SO4-2", 1) } },
            { "SnSO4", new[] { ("Sn+2", 1), ("SO4-2", 1) } },
            { "Al2(SO4)3", new[] { ("Al+3", 2), ("SO4-2", 3) } },
            { "Fe2(SO4)3", new[] { ("Fe+3", 2), ("SO4-2", 3) } },
            { "Cr2(SO4)3", new[] { ("Cr+3", 2), ("SO4-2", 3) } },
            { "Na2CO3", new[] { ("Na+", 2), ("CO3-2", 1) } },
            { "K2CO3", new[] { ("K+", 2), ("CO3-2", 1) } },
            { "Li2CO3", new[] { ("Li+", 2), ("CO3-2", 1) } },
            { "NaHCO3", new[] { ("Na+", 1), ("HCO3-", 1) } },
            { "Na3PO4", new[] { ("Na+", 3), ("PO4-3", 1) } },
            { "K3PO4", new[] { ("K+", 3), ("PO4-3", 1) } },
            { "Na2SO3", new[] { ("Na+", 2), ("SO3-2", 1) } },
            { "Na2S", new[] { ("Na+", 2), ("S-2", 1) } },
            { "Na2S2O3", new[] { ("Na+", 2), ("S2O3-2", 1) } },
            { "Na2S4O6", new[] { ("Na+", 2), ("S4O6-2", 1) } },
            { "CH3COONa", new[] { ("Na+", 1), ("CH3COO-", 1) } },
            { "CH3COOK", new[] { ("K+", 1), ("CH3COO-", 1) } },
            { "CH3COOLi", new[] { ("Li+", 1), ("CH3COO-", 1) } },
            { "CH3COONH4", new[] { ("NH4+", 1), ("CH3COO-", 1) } },
            { "Ca(CH3COO)2", new[] { ("Ca+2", 1), ("CH3COO-", 2) } },
            { "Mg(CH3COO)2", new[] { ("Mg+2", 1), ("CH3COO-", 2) } },
            { "Zn(CH3COO)2", new[] { ("Zn+2", 1), ("CH3COO-", 2) } },
            { "Cu(CH3COO)2", new[] { ("Cu+2", 1), ("CH3COO-", 2) } },
            { "KMnO4", new[] { ("K+", 1), ("MnO4-", 1) } },
            { "K2Cr2O7", new[] { ("K+", 2), ("Cr2O7-2", 1) } },
            { "K2CrO4", new[] { ("K+", 2), ("CrO4-2", 1) } },
            { "NaClO", new[] { ("Na+", 1), ("ClO-", 1) } },
            { "KClO", new[] { ("K+", 1), ("ClO-", 1) } },
            { "KSCN", new[] { ("K+", 1), ("SCN-", 1) } },
            { "NaAlO2", new[] { ("Na+", 1), ("AlO2-", 1) } },
            { "Na2ZnO2", new[] { ("Na+", 2), ("ZnO2-2", 1) } },
            { "Na2SiO3", new[] { ("Na+", 2), ("SiO3-2", 1) } },
            { "K3C6H5O7", new[] { ("K+", 3), ("C6H5O7-3", 1) } },
            { "LiBr", new[] { ("Li+", 1), ("Br-", 1) } },
            { "LiI", new[] { ("Li+", 1), ("I-", 1) } },
            { "Li3C6H5O7", new[] { ("Li+", 3), ("C6H5O7-3", 1) } },
            { "NH4Br", new[] { ("NH4+", 1), ("Br-", 1) } },
            { "NH4I", new[] { ("NH4+", 1), ("I-", 1) } },
            { "(NH4)3C6H5O7", new[] { ("NH4+", 3), ("C6H5O7-3", 1) } },
            { "NH4F", new[] { ("NH4+", 1), ("F-", 1) } },
            { "CaBr2", new[] { ("Ca+2", 1), ("Br-", 2) } },
            { "CaI2", new[] { ("Ca+2", 1), ("I-", 2) } },
            { "BaBr2", new[] { ("Ba+2", 1), ("Br-", 2) } },
            { "BaI2", new[] { ("Ba+2", 1), ("I-", 2) } },
            { "Ba(CH3COO)2", new[] { ("Ba+2", 1), ("CH3COO-", 2) } },
            { "MgI2", new[] { ("Mg+2", 1), ("I-", 2) } },
            { "Mg3(C6H5O7)2", new[] { ("Mg+2", 3), ("C6H5O7-3", 2) } },
            { "FeBr2", new[] { ("Fe+2", 1), ("Br-", 2) } },
            { "Fe(CH3COO)2", new[] { ("Fe+2", 1), ("CH3COO-", 2) } },
            { "FeBr3", new[] { ("Fe+3", 1), ("Br-", 3) } },
            { "AlBr3", new[] { ("Al+3", 1), ("Br-", 3) } },
            { "AlI3", new[] { ("Al+3", 1), ("I-", 3) } },
            { "Al(NO3)3", new[] { ("Al+3", 1), ("NO3-", 3) } },
            { "Zn3(C6H5O7)2", new[] { ("Zn+2", 3), ("C6H5O7-3", 2) } },
            { "Mn(NO3)2", new[] { ("Mn+2", 1), ("NO3-", 2) } },
            { "Mn(CH3COO)2", new[] { ("Mn+2", 1), ("CH3COO-", 2) } },
            { "Ni(NO3)2", new[] { ("Ni+2", 1), ("NO3-", 2) } },
            { "Sn(NO3)2", new[] { ("Sn+2", 1), ("NO3-", 2) } },
            { "CuBr2", new[] { ("Cu+2", 1), ("Br-", 2) } },
            { "KAlO2", new[] { ("K+", 1), ("AlO2-", 1) } },
            { "LiAlO2", new[] { ("Li+", 1), ("AlO2-", 1) } },
            { "Ba(AlO2)2", new[] { ("Ba+2", 1), ("AlO2-", 2) } },
            { "K2ZnO2", new[] { ("K+", 2), ("ZnO2-2", 1) } },
            { "Li2ZnO2", new[] { ("Li+", 2), ("ZnO2-2", 1) } },
            { "K2S", new[] { ("K+", 2), ("S-2", 1) } },
            { "Li2S", new[] { ("Li+", 2), ("S-2", 1) } },
            { "K2SO3", new[] { ("K+", 2), ("SO3-2", 1) } },
            { "KNO2", new[] { ("K+", 1), ("NO2-", 1) } },
            { "Na2CrO4", new[] { ("Na+", 2), ("CrO4-2", 1) } },
            { "LiClO", new[] { ("Li+", 1), ("ClO-", 1) } },
            { "Ca(ClO)2", new[] { ("Ca+2", 1), ("ClO-", 2) } },
            { "Na3C6H5O7", new[] { ("Na+", 3), ("C6H5O7-3", 1) } },
            { "C18H35O2Na", new[] { ("Na+", 1), ("C18H35O2-", 1) } },
        };

        // Species that rxn_137 / rxn_138 store without their charge.
        private static readonly Dictionary<string, string> BareIons = new Dictionary<string, string>
        {
            { "H", "H+" }, { "Ca", "Ca+2" }, { "F", "F-" }, { "CH3COO", "CH3COO-" }
        };

        public static bool IsStrongElectrolyte(string formula) => formula != null && StrongElectrolytes.ContainsKey(formula);

        /// <summary>Ions of a strong electrolyte in water ("CaCl2" → Ca+2 ×1, Cl- ×2); empty for anything else.</summary>
        public static IReadOnlyList<(string ion, int n)> IonsOf(string formula)
            => formula != null && StrongElectrolytes.TryGetValue(formula, out var ions) ? ions : Array.Empty<(string, int)>();

        public static NetIonicEquation Of(ReactionEntry reaction)
        {
            var result = new NetIonicEquation();
            if (reaction?.reactants == null || reaction.products == null || reaction.reactants.Count == 0 || reaction.products.Count == 0)
                return result.Refuse("there is no equation");
            if (!LimitingReactant.IsBalanced(reaction, out _))
                return result.Refuse("this is written in words, not as a balanced equation");
            if (ElectricityCondition.IsElectrolysis(reaction))
                return result.Refuse("electrolysis is written as two half-reactions, one at each electrode");

            bool dissociated = false;
            var left = Expand(reaction.reactants, reaction.solvent_water, ref dissociated);
            var right = Expand(reaction.products, 0, ref dissociated);
            if (!dissociated) return result.Refuse("no dissolved ions take part");

            foreach (var key in left.Keys.ToList())
            {
                if (!right.TryGetValue(key, out double onRight)) continue;
                double common = Math.Min(left[key], onRight);
                left[key] -= common;
                right[key] -= common;
                if (left[key] < 1e-6 && right[key] < 1e-6 && IsIon(key.species)) result.Spectators.Add(key.species);
            }

            double divisor = CommonFactor(left.Values.Concat(right.Values).Where(v => v > 1e-6));
            result.Left = Terms(left, divisor);
            result.Right = Terms(right, divisor);
            result.Available = true;
            return result;
        }

        private NetIonicEquation Refuse(string why)
        {
            WhyNot = why;
            return this;
        }

        private static Dictionary<(string species, string state), double> Expand(List<ReactionChemical> side, int water, ref bool dissociated)
        {
            var terms = new Dictionary<(string, string), double>();
            void Add(string species, string state, double n)
            {
                terms.TryGetValue((species, state), out double had);
                terms[(species, state)] = had + n;
            }
            foreach (var c in side)
            {
                if (c == null || string.IsNullOrEmpty(c.formula)) continue;
                string f = c.formula.Trim(), state = c.state ?? string.Empty;
                if (state == "aq" && StrongElectrolytes.TryGetValue(f, out var ions))
                {
                    dissociated = true;
                    foreach (var (ion, n) in ions) Add(ion, "aq", n * (double)c.stoich);
                }
                else if (state == "aq" && BareIons.TryGetValue(f, out string bare))
                {
                    dissociated = true;
                    Add(bare, "aq", c.stoich);
                }
                else if (f == "NH4OH")   // aqueous ammonia: NH3(aq) + H2O(l)
                {
                    Add("NH3", "aq", c.stoich);
                    Add("H2O", "l", c.stoich);
                }
                else Add(f, state, c.stoich);
            }
            if (water > 0) Add("H2O", "l", water);
            return terms;
        }

        private static List<IonicTerm> Terms(Dictionary<(string species, string state), double> side, double divisor)
            => side.Where(p => p.Value > 1e-6)
                   .Select(p => new IonicTerm { Species = p.Key.species, State = p.Key.state, Count = p.Value / divisor })
                   .ToList();

        private static double CommonFactor(IEnumerable<double> counts)
        {
            int g = 0;
            foreach (double v in counts)
            {
                int n = (int)Math.Round(v);
                if (Math.Abs(v - n) > 1e-6) return 1;
                for (int b = n; b != 0;) { int t = g % b; g = b; b = t; }
            }
            return Math.Max(g, 1);
        }

        // ── Species names ("SO4-2") ────────────────────────────────────

        public static bool IsIon(string species) => Charge(species) != 0;

        public static int Charge(string species)
        {
            int sign = species.LastIndexOfAny(new[] { '+', '-' });
            if (sign <= 0) return 0;
            string digits = species.Substring(sign + 1);
            int size = digits.Length == 0 ? 1 : int.TryParse(digits, out int n) ? n : 0;
            return species[sign] == '+' ? size : -size;
        }

        public static string Body(string species)
        {
            int sign = species.LastIndexOfAny(new[] { '+', '-' });
            return sign > 0 ? species.Substring(0, sign) : species;
        }

        /// <summary>A species in plain Unicode: SO4-2 → SO4²⁻ (the count stays an ordinary digit, as in formulas).</summary>
        public static string Plain(string species)
        {
            int q = Charge(species);
            if (q == 0) return species;
            string size = Math.Abs(q) == 1 ? string.Empty : Math.Abs(q) == 2 ? "²" : Math.Abs(q) == 3 ? "³" : "⁴";
            return Body(species) + size + (q > 0 ? "⁺" : "⁻");
        }

        /// <summary>TMP rich text of a species: SO4-2 → SO₄²⁻ with sub/sup tags.</summary>
        public static string Pretty(string species)
        {
            int q = Charge(species);
            string body = ChemText.Formula(Body(species));
            if (q == 0) return body;
            string size = Math.Abs(q) == 1 ? string.Empty : Math.Abs(q).ToString(CultureInfo.InvariantCulture);
            return $"{body}<sup>{size}{(q > 0 ? "+" : "−")}</sup>";
        }

        /// <summary>The equation as TMP rich text, or empty when there is none.</summary>
        public string Text()
        {
            if (!Available || NothingHappens) return string.Empty;
            return Side(Left) + ChemText.Arrow + Side(Right);
        }

        private static string Side(List<IonicTerm> terms)
        {
            var sb = new StringBuilder();
            foreach (var t in terms)
            {
                if (sb.Length > 0) sb.Append(" + ");
                if (Math.Abs(t.Count - 1) > 1e-6) sb.Append(t.Count.ToString("0.##", CultureInfo.InvariantCulture));
                sb.Append(Pretty(t.Species));
                if (!string.IsNullOrEmpty(t.State)) sb.Append("<size=80%><color=#9FB3C8>(").Append(t.State).Append(")</color></size>");
            }
            return sb.ToString();
        }
    }
}
