// ChemLabSim v3 — amounts formed by electrolysis (Faraday's law)
//
//   n(reaction) = I · t / (z · F)        F = 96 485.332 C/mol (CODATA 2018)
//   z = electrons passed per reaction as written, from the gas at the anode:
//       2 H2O → O2 + 4 H⁺ + 4 e⁻  (4 per O2)        2 Cl⁻ → Cl2 + 2 e⁻  (2 per Cl2)
//   n(product) = coefficient · n(reaction), never more than the reagents allow.
//
// Assumptions, stated on the card: every electron does the reaction (100 % current efficiency)
// and gases are measured at 25 °C and 1 atm as ideal gases (24.465 L/mol). The lab's clock runs
// ClockFactor times faster than the wall clock, because half an ampere needs minutes for a few mL.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Chemistry
{
    public struct ElectrodeProduct
    {
        public string Formula;
        public bool IsGas;
        public bool AtCathode;
        public double Moles;
        public double MilliLitres;   // gases, at 25 °C and 1 atm; NaN otherwise
        public double Grams;         // NaN when the molar mass is unavailable
    }

    public struct ElectrolysisState
    {
        public double Amps, Seconds, Coulombs;
        public double Extent;        // mol of reaction as written
        public bool Finished;        // the reagents are used up
        public List<ElectrodeProduct> Products;
    }

    public static class ElectrolysisModel
    {
        public const double FaradayCPerMol = 96485.332;
        public const double GasLitresPerMol = 24.465;
        public const double ClockFactor = 60.0;
        public const double DefaultAmps = 0.5, MaxAmps = 10.0;

        /// <summary>Electrons per reaction as written; 0 when the anode reaction is not one of the two above.</summary>
        public static double ElectronsPerReaction(ReactionEntry reaction)
        {
            if (!ElectricityCondition.IsElectrolysis(reaction) || reaction.products == null) return 0;
            double z = 0;
            foreach (var p in reaction.products)
            {
                if (p.formula == "O2") z += 4.0 * p.stoich;
                else if (p.formula == "Cl2") z += 2.0 * p.stoich;
            }
            return z;
        }

        /// <summary>A current the power supply can give: 0 to MaxAmps.</summary>
        public static double ClampAmps(double amps)
            => double.IsNaN(amps) ? 0 : Math.Max(0, Math.Min(MaxAmps, amps));

        /// <param name="coulombs">Charge passed so far (current × lab time).</param>
        /// <param name="maxExtent">Mol of reaction the reagents allow; NaN when the amounts are not known.</param>
        public static bool TryState(ReactionEntry reaction, double amps, double seconds, double coulombs, double maxExtent,
                                    out ElectrolysisState state)
        {
            state = default;
            double z = ElectronsPerReaction(reaction);
            if (!(z > 0) || !(coulombs >= 0)) return false;

            double extent = coulombs / (z * FaradayCPerMol);
            bool finished = maxExtent >= 0 && extent >= maxExtent;
            if (finished) extent = maxExtent;

            state = new ElectrolysisState
            {
                Amps = amps, Seconds = seconds, Coulombs = coulombs, Extent = extent, Finished = finished,
                Products = new List<ElectrodeProduct>()
            };
            foreach (var p in reaction.products)
            {
                bool anode = p.formula == "O2" || p.formula == "Cl2";
                bool cathode = p.formula == "H2" || (!anode && IsMetal(p.formula));
                if (!anode && !cathode) continue;   // H2SO4 stays in the solution
                double moles = extent * p.stoich;
                var mm = MolarMass.Of(p.formula);
                state.Products.Add(new ElectrodeProduct
                {
                    Formula = p.formula,
                    IsGas = p.state == "g",
                    AtCathode = cathode,
                    Moles = moles,
                    MilliLitres = p.state == "g" ? moles * GasLitresPerMol * 1000.0 : double.NaN,
                    Grams = mm.Success ? moles * mm.GramsPerMole : double.NaN
                });
            }
            return state.Products.Count > 0;
        }

        /// <summary>Lowest cell voltage from standard potentials at 25 °C (NaN where none applies, e.g. a melt).</summary>
        public static double MinimumVolts(ReactionEntry reaction)
        {
            if (reaction?.reactants == null) return double.NaN;
            foreach (var r in reaction.reactants)
            {
                if (r.formula == "H2O") return 1.23;      // E°(O2/H2O) 1.229 − E°(H⁺/H2) 0
                if (r.formula == "CuSO4") return 0.89;    // E°(O2/H2O) 1.229 − E°(Cu²⁺/Cu) 0.342
            }
            return double.NaN;
        }

        // An element symbol alone (Cu, Na, Ag …) that is not one of the gases above.
        private static bool IsMetal(string formula)
        {
            if (string.IsNullOrEmpty(formula) || formula.Length > 2 || !char.IsUpper(formula[0])) return false;
            return formula.Length == 2 ? char.IsLower(formula[1]) : formula == "K";
        }
    }
}
