// ChemLabSim v3 — when the liquid in the beaker boils, and how much vapour it gives off
//
// Boiling point at 101.325 kPa, by solvent:
//   solutions (aq)       water: the solute's boiling-point elevation (about 1 K in 1 M NaCl) is not modelled
//   pure liquids         the material's sourced thermal data, otherwise the table below
//   several liquids      a mixture boils over a range that is not modelled; the highest component
//                        boiling point is used and the basis says so
//   no data              unknown: the bench then shows no boiling instead of assuming 100 °C
//
// Vapour pressure below the boiling point: Clausius–Clapeyron with Trouton's rule
// (ΔS_vap ≈ 88 J/(mol·K)):   p/p° = exp(−(88/R)·(T_b/T − 1)).   Water at 80 °C: 0.55 (measured 0.47).
//
// Boiling away on the hot plate: P = U·(T_plate − T_b), mass lost = P·t/ΔH_vap. U is illustrative
// and time runs TimeLapse × faster, as in the heating lab.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Chemistry
{
    public struct BoilingPoint
    {
        public bool Known;
        public double Celsius;               // valid when Known
        public string Solvent;               // formula of the liquid that boils
        public string Basis;                 // where the value comes from, or why there is none
        public double VaporizationJPerG;     // 0 = no data
        public double DensityGPerMl;         // 0 = no data

        public static BoilingPoint Unknown(string why) => new BoilingPoint { Solvent = string.Empty, Basis = why };
    }

    /// <summary>What boiling looks like at one temperature (all 0..1).</summary>
    public struct BoilingLook
    {
        public double Simmer;     // small bubbles on the glass before the boiling point
        public double Boil;       // large vapour bubbles through the whole liquid
        public double Vapour;     // vapour pressure as a fraction of atmospheric pressure
    }

    public static class BoilingModel
    {
        public const double TimeLapse = 20.0;               // the heating lab's acceleration
        public const double PlateTransferWPerK = 1.0;       // illustrative
        private const double TroutonOverR = 88.0 / 8.314;
        private const double SimmerSpanK = 40.0;
        private const double VigorousExcessK = 60.0;

        // Normal boiling points (°C). NIST Chemistry WebBook, SRD 69, Tboil, retrieved 2026-12-22:
        // methanol 337.8 K (average of 154 values), benzene 353.2 K, acetone 329.3 K (both the centre
        // of the listed values). Bromine 331.95 K: PubChem periodic table (tools/elements).
        private static readonly Dictionary<string, double> Table = new Dictionary<string, double>
        {
            { "CH3OH", 64.7 }, { "C6H6", 80.1 }, { "CH3COCH3", 56.1 }, { "Br2", 58.8 },
        };

        // Sold and used only dissolved in water, although the material list calls them liquids.
        private static readonly HashSet<string> WaterBased = new HashSet<string> { "HClO", "NaClO" };

        /// <summary>Boiling point of one reagent's liquid; <paramref name="water"/> supplies water's data.</summary>
        public static BoilingPoint Of(string formula, MatterState state, ChemicalMaterial material, ChemicalMaterial water)
        {
            string f = (formula ?? string.Empty).Trim();
            bool solution = state == MatterState.Aqueous || (state == MatterState.Liquid && WaterBased.Contains(f));
            if (!solution && state != MatterState.Liquid) return BoilingPoint.Unknown($"{f} is not a liquid");

            var source = solution ? water : material;
            string solvent = solution ? "H2O" : f;
            var d = source?.thermal;
            if (d != null && d.available)
                return new BoilingPoint
                {
                    Known = true, Celsius = d.boilingPointC, Solvent = solvent,
                    Basis = solution ? "water-based solution (boiling-point elevation not modelled)" : "pure liquid",
                    VaporizationJPerG = d.enthalpyVaporizationJPerG, DensityGPerMl = source.densityGPerMl
                };
            if (!solution && Table.TryGetValue(f, out double celsius))
                return new BoilingPoint { Known = true, Celsius = celsius, Solvent = f, Basis = "pure liquid",
                                          DensityGPerMl = material != null ? material.densityGPerMl : 0 };
            return BoilingPoint.Unknown($"no boiling point for {solvent} in this lab");
        }

        /// <summary>Boiling point of everything liquid in the beaker.</summary>
        public static BoilingPoint OfMixture(IEnumerable<BoilingPoint> liquids)
        {
            var result = BoilingPoint.Unknown("no liquid");
            if (liquids == null) return result;
            bool mixture = false;
            foreach (var l in liquids)
            {
                if (!l.Known) { if (!result.Known) result = l; continue; }
                if (!result.Known) { result = l; continue; }
                if (l.Solvent == result.Solvent) continue;
                mixture = true;
                if (l.Celsius > result.Celsius) result = l;
            }
            if (mixture)
            {
                result.Basis = "mixture: its boiling range is not modelled, the highest boiling point is used";
                result.VaporizationJPerG = 0;   // which liquid leaves first is not modelled either
            }
            return result;
        }

        /// <summary>Vapour pressure / atmospheric pressure, 0..1 (1 at and above the boiling point).</summary>
        public static double VapourFraction(double celsius, double boilingPointC)
        {
            if (double.IsNaN(celsius) || double.IsNaN(boilingPointC) || celsius <= -273.15) return 0.0;
            if (celsius >= boilingPointC) return 1.0;
            return Math.Exp(-TroutonOverR * ((boilingPointC + 273.15) / (celsius + 273.15) - 1.0));
        }

        public static BoilingLook Look(BoilingPoint bp, double celsius)
        {
            var look = new BoilingLook();
            if (!bp.Known || double.IsNaN(celsius)) return look;
            look.Vapour = VapourFraction(celsius, bp.Celsius);
            // The set point has no decimals, so 100 °C on the slider and 99.97 °C in the data agree.
            if (celsius >= bp.Celsius - 0.05)
            {
                look.Boil = 0.5 + 0.5 * Clamp01((celsius - bp.Celsius) / VigorousExcessK);
                return look;
            }
            look.Simmer = Clamp01(1.0 - (bp.Celsius - celsius) / SimmerSpanK);
            return look;
        }

        /// <summary>Millilitres boiled away in <paramref name="dtS"/> seconds on screen; 0 without latent-heat data.</summary>
        public static double BoiledOffMl(BoilingPoint bp, double plateC, double dtS)
        {
            if (!bp.Known || !(bp.VaporizationJPerG > 0) || !(bp.DensityGPerMl > 0)) return 0.0;
            if (!(dtS > 0) || double.IsInfinity(dtS) || !(plateC > bp.Celsius)) return 0.0;
            double joules = PlateTransferWPerK * (plateC - bp.Celsius) * dtS * TimeLapse;
            return joules / bp.VaporizationJPerG / bp.DensityGPerMl;
        }

        private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;
    }
}
