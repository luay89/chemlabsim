// ChemLabSim v3 — how much solid precipitates, and how it settles
//
// Amount: the theoretical yield (LimitingReactant) minus what stays dissolved at equilibrium.
// For a salt M_a X_b with x mol dissolved in V litres and an excess of one ion left in solution:
//     K_sp = ((a·x + n_M)/V)^a · ((b·x + n_X)/V)^b
// If everything can dissolve before K_sp is reached, no precipitate forms.
// K_sp at 25 °C: "Solubility Product Constants for Some Inorganic Compounds at 25 °C", Department of
// Chemistry, University of Wisconsin–Madison, retrieved 2026-12-22; the last group is from the CRC Handbook. Ideal solution: activity,
// complex ions, hydrolysis and acid effects are not modelled. Other temperatures: van 't Hoff with the heat of
// dissolving below (kJ/mol, the reverse of the precipitation enthalpy in reactions.json), taken as constant;
// a salt without one keeps its 25 °C value. Hot water dissolves PbI2 (0.76 g/L at 20 °C, 4.1 g/L at 100 °C),
// which crystallises again on cooling: the golden rain. A solid that is not in the table
// (metals, sulfur, sulfides, CuI, Ag2O …) is taken as insoluble, and the result says so.
//
// Settling: crystals and metals sink fast into a thin layer; gelatinous hydroxides sink slowly
// into a deep, loose one. While the solid settles, the liquid clears from the top down; the solid
// still suspended plus the solid settled is always the whole precipitate.
// Fidelity: the order of the four habits is real; settling times (time-lapsed) and the density of
// the settled layers are illustrative.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum PrecipitateHabit { Metal, Crystalline, Curdy, Gelatinous }

    public class PrecipitateResult
    {
        public bool Known;                 // false: no amounts, so the layer is illustrative
        public string Formula = string.Empty;
        public PrecipitateHabit Habit = PrecipitateHabit.Crystalline;
        public double FormedG;             // theoretical yield
        public double SolidG;              // what is really solid
        public double DissolvedG;          // stays in solution
        public bool FromKsp;               // false: taken as insoluble
        public double LayerMl;             // volume of the settled layer

        public string Names;               // all solids of a mixture; null: only Formula
        public bool DissolvedAgain;        // it formed, and an excess took it up again

        public bool NothingForms => Known && SolidG <= 0;
    }

    public struct SettlingState
    {
        public double Formed;       // 0..1 of the precipitate that has formed
        public double Suspended;    // 0..1 of the precipitate still in the liquid
        public double Settled;      // 0..1 of the precipitate in the layer
        public double CloudTop;     // 0..1 of the liquid's height: cloudy below, clear above
    }

    public static class PrecipitateModel
    {
        /// <summary>
        /// General solubility rule: sodium, potassium and ammonium salts and all nitrates dissolve in water.
        /// A yes/no rule, not a solubility limit; false means "not covered", not "insoluble".
        /// </summary>
        public static bool SolubleByRule(string formula)
            => !string.IsNullOrEmpty(formula)
            && (formula.Contains("NO3")
                || System.Text.RegularExpressions.Regex.IsMatch(formula, @"^(Na|K|NH4|\(NH4\))\d*[A-Z(]"));

        public const double FormationS = 0.8;

        private struct Salt
        {
            public string Cation;
            public int Cations, Anions;
            public double Ksp;
        }

        private static Salt S(string cation, int cations, int anions, double ksp)
            => new Salt { Cation = cation, Cations = cations, Anions = anions, Ksp = ksp };

        private static readonly Dictionary<string, Salt> Salts = new Dictionary<string, Salt>
        {
            { "AgCl",       S("Ag", 1, 1, 1.8e-10) }, { "AgBr",       S("Ag", 1, 1, 3.3e-13) },
            { "AgI",        S("Ag", 1, 1, 1.5e-16) }, { "AgSCN",      S("Ag", 1, 1, 1.0e-12) },
            { "Ag2CO3",     S("Ag", 2, 1, 8.1e-12) }, { "Ag3PO4",     S("Ag", 3, 1, 8.9e-17) },
            { "BaSO4",      S("Ba", 1, 1, 1.1e-10) }, { "BaCO3",      S("Ba", 1, 1, 8.1e-9) },
            { "Ba3(PO4)2",  S("Ba", 3, 2, 1.3e-29) },
            { "CaSO4",      S("Ca", 1, 1, 2.4e-5)  }, { "CaCO3",      S("Ca", 1, 1, 3.8e-9) },
            { "Ca(OH)2",    S("Ca", 1, 2, 7.9e-6)  }, { "CaF2",       S("Ca", 1, 2, 3.9e-11) },
            { "Ca3(PO4)2",  S("Ca", 3, 2, 1.0e-25) },
            { "PbCl2",      S("Pb", 1, 2, 1.7e-5)  }, { "PbBr2",      S("Pb", 1, 2, 6.3e-6) },
            { "PbI2",       S("Pb", 1, 2, 8.7e-9)  }, { "PbSO4",      S("Pb", 1, 1, 1.8e-8) },
            { "PbCO3",      S("Pb", 1, 1, 1.5e-13) }, { "Pb(OH)2",    S("Pb", 1, 2, 2.8e-16) },
            { "Pb3(PO4)2",  S("Pb", 3, 2, 3.0e-44) },
            { "Cu(OH)2",    S("Cu", 1, 2, 1.6e-19) }, { "CuCO3",      S("Cu", 1, 1, 2.5e-10) },
            { "Fe(OH)2",    S("Fe", 1, 2, 7.9e-15) }, { "Fe(OH)3",    S("Fe", 1, 3, 6.3e-38) },
            { "Al(OH)3",    S("Al", 1, 3, 1.9e-33) }, { "Mn(OH)2",    S("Mn", 1, 2, 4.6e-14) },
            { "Ni(OH)2",    S("Ni", 1, 2, 2.8e-16) }, { "NiCO3",      S("Ni", 1, 1, 6.6e-9) },
            { "Zn(OH)2",    S("Zn", 1, 2, 4.5e-17) }, { "ZnCO3",      S("Zn", 1, 1, 1.5e-11) },
            { "Zn3(PO4)2",  S("Zn", 3, 2, 9.1e-33) }, { "MgCO3",      S("Mg", 1, 1, 4.0e-5) },
            // CRC Handbook of Chemistry and Physics (84th ed. as reprinted by OpenTextBC, 100th ed. by eCampusOntario)
            { "Ag2SO4",     S("Ag", 2, 1, 1.20e-5) }, { "Mg(OH)2",    S("Mg", 1, 2, 5.61e-12) },
            { "FeCO3",      S("Fe", 1, 1, 3.13e-11) }, { "MnCO3",     S("Mn", 1, 1, 2.24e-11) },
            { "Li2CO3",     S("Li", 2, 1, 8.15e-4) }, { "Li3PO4",     S("Li", 3, 1, 2.37e-11) },
            { "LiF",        S("Li", 1, 1, 1.84e-3) }, { "BaF2",       S("Ba", 1, 2, 1.84e-7) },
            { "MgF2",       S("Mg", 1, 2, 5.16e-11) }, { "Mg3(PO4)2", S("Mg", 3, 2, 1.04e-24) },
            { "Cu3(PO4)2",  S("Cu", 3, 2, 1.40e-37) }, { "Ni3(PO4)2", S("Ni", 3, 2, 4.74e-32) },
            { "AlPO4",      S("Al", 1, 1, 9.84e-21) }, { "FePO4",     S("Fe", 1, 1, 9.91e-16) },
            { "BaCrO4",     S("Ba", 1, 1, 1.17e-10) },
        };

        // Heat of dissolving, kJ/mol. Positive: more soluble when hot.
        private static readonly Dictionary<string, double> DissolvingKJ = new Dictionary<string, double>
        {
            { "PbI2", 62.84 }, { "PbCl2", 26.17 }, { "PbBr2", 36.8 }, { "AgCl", 65.72 }, { "Ca(OH)2", -16.94 }, { "CaSO4", -18.23 }
        };

        /// <summary>Solubility product at this temperature; NaN for a solid without one.</summary>
        public static double KspAt(string formula, double celsius)
        {
            if (formula == null || !Salts.TryGetValue(formula, out var salt)) return double.NaN;
            if (double.IsNaN(celsius) || !DissolvingKJ.TryGetValue(formula, out double heat)) return salt.Ksp;
            return Speciation.VantHoff(salt.Ksp, heat, Math.Max(0, Math.Min(110, celsius)));
        }

        /// <summary>The two ions of a salt with a Ksp, without charge: "Ca3(PO4)2" → Ca ×3, PO4 ×2.</summary>
        public static bool TryIons(string formula, out string cation, out int cations, out string anion, out int anions)
        {
            cation = anion = string.Empty;
            cations = anions = 0;
            if (formula == null || !Salts.TryGetValue(formula, out var salt)) return false;
            cation = salt.Cation;
            cations = salt.Cations;
            anions = salt.Anions;
            anion = formula.Substring(cation.Length + (cations > 1 ? 1 : 0));
            if (anions > 1) anion = anion.StartsWith("(", StringComparison.Ordinal) ? anion.Substring(1, anion.IndexOf(')') - 1) : anion.Substring(0, anion.Length - 1);
            return true;
        }

        /// <summary>
        /// What is solid at the end of a mixture of several reactions. A solid that a later step dissolved again counts
        /// as formed but not as left; what stays dissolved follows from Ksp and the ions still in the liquid.
        /// </summary>
        public static PrecipitateResult OfMixture(MixOutcome mixture, double celsius, out ReactionEntry from)
        {
            var total = new PrecipitateResult { Known = mixture.AmountsKnown };
            from = null;
            double largest = -1;
            foreach (var s in mixture.Solids)
            {
                var mass = MolarMass.Of(s.Formula);
                if (!mass.Success) { from = from ?? s.From; return new PrecipitateResult { Formula = s.Formula, Habit = HabitOf(s.Formula) }; }
                double dissolved = 0;
                double whole = s.LeftMol + s.DissolvedMol;
                bool ksp = TryIons(s.Formula, out string cation, out int a, out string anion, out int b) && s.LeftMol > 0;
                if (ksp)
                {
                    double plus = IonMol(mixture, cation), minus = IonMol(mixture, anion);
                    double own = Math.Min(s.DissolvedMol, Math.Min(plus / a, minus / b));    // of the ions in the liquid, from this solid
                    whole = s.LeftMol + own;
                    dissolved = DissolvedMol(KspAt(s.Formula, celsius), a, b, whole, plus - a * own, minus - b * own, mixture.Litres);
                }
                var habit = HabitOf(s.Formula);
                double solidG = (ksp ? whole - dissolved : s.LeftMol) * mass.GramsPerMole, layer = solidG / LayerGramsPerMl(habit);
                total.FormedG += s.FormedMol * mass.GramsPerMole;
                total.SolidG += solidG;
                total.DissolvedG += dissolved * mass.GramsPerMole;
                total.LayerMl += layer;
                if (layer <= largest) continue;
                largest = layer;
                total.Formula = s.Formula;
                total.Habit = habit;
                total.FromKsp = ksp;
                from = s.From;
            }
            var solids = new List<string>();
            foreach (var s in mixture.Solids) if (s.LeftMol > 0 && !solids.Contains(s.Formula)) solids.Add(s.Formula);
            if (solids.Count > 1) total.Names = string.Join(" + ", solids);
            total.DissolvedAgain = total.Known && total.FormedG > 0 && mixture.Solids.TrueForAll(s => !(s.LeftMol > 0));
            return total;
        }

        private static double IonMol(MixOutcome m, string body)
        {
            double n = 0;
            foreach (var p in m.Pool) if (p.Key.IndexOf('|') < 0 && NetIonicEquation.Body(p.Key) == body) n += p.Value;
            return n;
        }

        public static bool HasKsp(string formula) => formula != null && Salts.ContainsKey(formula);

        /// <summary>
        /// The precipitate of a completed reaction in <paramref name="volumeMl"/> of solution. Several solid
        /// products are added up; the formula and habit are those of the one that fills the most volume.
        /// </summary>
        public static PrecipitateResult Of(ReactionEntry reaction, LimitingReactantResult amounts, double volumeMl, double celsius = 25)
        {
            var total = new PrecipitateResult();
            if (reaction?.products == null) return total;
            foreach (var p in reaction.products)
                if (p != null && p.state == "s") { total.Formula = p.formula.Trim(); total.Habit = HabitOf(total.Formula); break; }
            if (amounts == null || !amounts.Success || !(volumeMl > 0) || double.IsInfinity(volumeMl)) return total;

            double largest = -1;
            foreach (var p in amounts.Products)
            {
                if (p.State != "s") continue;
                if (double.IsNaN(p.TheoreticalGrams) || !(p.TheoreticalMol > 0)) return new PrecipitateResult { Formula = total.Formula, Habit = total.Habit };
                double dissolved = 0;
                bool ksp = Salts.TryGetValue(p.Formula, out var salt);
                if (ksp)
                {
                    ExcessIons(reaction, amounts, p, salt, out double cation, out double anion);
                    dissolved = DissolvedMol(KspAt(p.Formula, celsius), salt.Cations, salt.Anions, p.TheoreticalMol, cation, anion, volumeMl / 1000.0);
                }
                double gramsPerMol = p.TheoreticalGrams / p.TheoreticalMol;
                double solidG = (p.TheoreticalMol - dissolved) * gramsPerMol;
                var habit = HabitOf(p.Formula);
                double layer = solidG / LayerGramsPerMl(habit);
                total.Known = true;
                total.FormedG += p.TheoreticalGrams;
                total.SolidG += solidG;
                total.DissolvedG += dissolved * gramsPerMol;
                total.LayerMl += layer;
                if (layer > largest)
                {
                    largest = layer;
                    total.Formula = p.Formula;
                    total.Habit = habit;
                    total.FromKsp = ksp;
                }
            }
            return total;
        }

        /// <summary>Moles of M_a X_b (at most <paramref name="formedMol"/>) that stay dissolved.</summary>
        public static double DissolvedMol(double ksp, int a, int b, double formedMol, double excessCationMol, double excessAnionMol, double litres)
        {
            double Product(double x) => Math.Pow((a * x + excessCationMol) / litres, a) * Math.Pow((b * x + excessAnionMol) / litres, b);
            if (!(formedMol > 0) || !(litres > 0)) return 0;
            if (Product(formedMol) <= ksp) return formedMol;
            double lo = 0, hi = formedMol;      // the product rises with x, so bisection always converges
            for (int i = 0; i < 200; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (Product(mid) > ksp) hi = mid; else lo = mid;
            }
            return lo;
        }

        // A dissolved reactant left over still supplies its ion. Per mole of reactant that is the ion's
        // count in the precipitate times ν(precipitate)/ν(reactant). Solids and gases are not dissolved.
        private static void ExcessIons(ReactionEntry reaction, LimitingReactantResult amounts, ProductAmount product, Salt salt,
                                       out double cation, out double anion)
        {
            cation = anion = 0;
            for (int i = 0; i < amounts.Reactants.Count && i < reaction.reactants.Count; i++)
            {
                var r = amounts.Reactants[i];
                if (reaction.reactants[i].state != "aq" || !(r.LeftOverMol > 0) || !(r.Coefficient > 0)) continue;
                double perMol = product.Coefficient / r.Coefficient;
                if (ContainsElement(r.Formula, salt.Cation)) cation += r.LeftOverMol * perMol * salt.Cations;
                else anion += r.LeftOverMol * perMol * salt.Anions;
            }
        }

        private static bool ContainsElement(string formula, string symbol)
        {
            for (int i = formula.IndexOf(symbol, StringComparison.Ordinal); i >= 0; i = formula.IndexOf(symbol, i + 1, StringComparison.Ordinal))
            {
                int next = i + symbol.Length;
                if (next >= formula.Length || !char.IsLower(formula[next])) return true;
            }
            return false;
        }

        // ── Habit and settling ─────────────────────────────────────────

        private static readonly HashSet<string> Metals = new HashSet<string> { "Cu", "Ag", "Pb", "Fe", "Zn", "Ni", "Sn" };

        public static PrecipitateHabit HabitOf(string formula)
        {
            string f = formula ?? string.Empty;
            if (Metals.Contains(f)) return PrecipitateHabit.Metal;
            if (f == "AgCl" || f == "AgBr" || f == "AgI" || f == "AgSCN") return PrecipitateHabit.Curdy;
            if (f.EndsWith("(OH)2", StringComparison.Ordinal) || f.EndsWith("(OH)3", StringComparison.Ordinal))
                return f == "Ca(OH)2" ? PrecipitateHabit.Crystalline : PrecipitateHabit.Gelatinous;
            return PrecipitateHabit.Crystalline;
        }

        /// <summary>Seconds on screen until the liquid is clear (illustrative, time-lapsed).</summary>
        public static double SettlingS(PrecipitateHabit habit)
            => habit switch
            {
                PrecipitateHabit.Metal => 3.0,
                PrecipitateHabit.Crystalline => 5.0,
                PrecipitateHabit.Curdy => 6.5,
                _ => 12.0
            };

        /// <summary>Grams of solid in one mL of settled layer (illustrative): loose gels hold mostly water.</summary>
        public static double LayerGramsPerMl(PrecipitateHabit habit)
            => habit switch
            {
                PrecipitateHabit.Metal => 1.5,
                PrecipitateHabit.Crystalline => 0.6,
                PrecipitateHabit.Curdy => 0.25,
                _ => 0.06
            };

        public static SettlingState Settling(PrecipitateHabit habit, double secondsSinceMixing)
        {
            double t = double.IsNaN(secondsSinceMixing) ? 0 : Math.Max(0, secondsSinceMixing);
            double formed = Math.Min(1.0, t / FormationS);
            double cloudTop = 1.0 - Math.Min(1.0, Math.Max(0, t - FormationS) / SettlingS(habit));
            return new SettlingState
            {
                Formed = formed,
                CloudTop = cloudTop,
                Suspended = formed * cloudTop,
                Settled = formed * (1.0 - cloudTop)
            };
        }
    }
}
