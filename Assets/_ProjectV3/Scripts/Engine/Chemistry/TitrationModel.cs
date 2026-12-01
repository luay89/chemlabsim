// ChemLabSim v3 — acid–base titration curve (Stage 6)
//
// Supported scope (stated in the UI):
//   • a strong acid titrated with a strong base, or a strong base titrated with a strong acid —
//     the strong acids and bases that PhModel models (HCl, HBr, HI, HNO3 / NaOH, KOH, LiOH,
//     Ba(OH)2, Ca(OH)2). Their salts do not hydrolyse.
//   • a weak acid (CH3COOH, Ka 1.75 × 10⁻⁵) with one of those strong bases, in either order.
//
// Model (25 °C, ideal solution, volumes additive, complete reaction):
//   n(H+) and n(OH−) from the volumes and concentrations,
//   d = (n(H+) − n(OH−)) / V_total,   [H+] = (d + √(d² + 4Kw)) / 2,   pH = −log[H+]
//   equivalence volume  V_eq = ν_analyte · C_analyte · V_analyte / (ν_titrant · C_titrant)
// The exact water term keeps the curve continuous through the equivalence point (pH 7.00).
// Each point also carries the temperature rise from the heat of neutralisation (Calorimetry).
// Points where |d| > 0.1 M are flagged approximate (activities are not modelled).
//
// Weak acid HA + strong base (same volumes and amounts), exact charge balance
//   [H+] + c(base) = Kw/[H+] + c(HA total)·Ka/(Ka + [H+])      (PhModel.PhWeakAcidWithStrongBase)
// so the buffer region, the half-equivalence point (pH = pKa when the acid is in the beaker) and
// the basic equivalence point (A− hydrolysis) all come from one equation, not from separate
// textbook approximations. Points where either concentration is above 0.1 M are flagged approximate.
// Heat: ΔH° of CH3COOH + OH− (Calorimetry.AceticAcidNeutralisationJPerMol).
//
// Indicator choice: an indicator suits the titration when the middle of its colour-change range
// lies on the steep part of the curve, taken as the pH from 0.5 % before to 0.5 % after the
// equivalence volume (about one drop in a 25 mL titration).
//
// Not supported, with the reason: weak bases (e.g. NH3, no stock solution in the lab), a weak acid
// with a strong acid, polyprotic H2SO4 (second Ka), acid + acid, base + base, unknown concentrations.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum TitrationRegion { Start, BeforeEquivalence, Equivalence, AfterEquivalence, HalfEquivalence }

    public enum IndicatorFit { Suitable, ChangesTooEarly, ChangesTooLate }

    public struct TitrationPoint
    {
        public double AddedMl;
        public double Ph;
        public bool Approximate;
        public TitrationRegion Region;
        public double TemperatureRiseK;   // from the heat of neutralisation (Calorimetry), no heat loss
    }

    public class TitrationSetup
    {
        public string Analyte;            // in the beaker
        public double AnalyteMolar;       // mol/L
        public double AnalyteMl;          // mL in the beaker
        public string Titrant;            // in the burette
        public double TitrantMolar;       // mol/L
    }

    public class TitrationModel
    {
        private const double DiluteLimitM = 0.1;
        private const double EquivalenceToleranceMl = 1e-6;
        private const double EndPointWindowFraction = 0.005;   // ±0.5 % of the equivalence volume

        public bool Supported { get; private set; }
        public string Reason { get; private set; } = string.Empty;   // why not supported
        public TitrationSetup Setup { get; private set; }
        public bool AcidInBeaker { get; private set; }
        public double EquivalenceMl { get; private set; } = double.NaN;

        /// <summary>The weak acid in the titration (null for strong acid / strong base).</summary>
        public string WeakAcid { get; private set; }
        public double Ka { get; private set; } = double.NaN;
        public double PKa => -Math.Log10(Ka);
        public bool IsWeakAcid => WeakAcid != null;

        /// <summary>Volume where half the weak acid in the beaker is neutralised (pH = pKa); NaN otherwise.</summary>
        public double HalfEquivalenceMl { get; private set; } = double.NaN;

        private double analyteEquivalents;   // mol of H+ (acid) or OH− (base) in the beaker
        private int titrantPerFormula;

        public static TitrationModel Create(TitrationSetup s)
        {
            var m = new TitrationModel { Setup = s };
            if (s == null) return m.Refuse("no titration was set up");
            if (string.IsNullOrWhiteSpace(s.Analyte) || string.IsNullOrWhiteSpace(s.Titrant))
                return m.Refuse("choose the solution in the beaker (reagent A) and the titrant (reagent B)");
            if (!Positive(s.AnalyteMolar)) return m.Refuse($"the concentration of {s.Analyte} is not known");
            if (!Positive(s.TitrantMolar)) return m.Refuse($"the concentration of {s.Titrant} is not known");
            if (!Positive(s.AnalyteMl)) return m.Refuse("the volume in the beaker must be a positive number of mL");

            int acidA = PhModel.StrongAcidProtons(s.Analyte), baseA = PhModel.StrongBaseHydroxides(s.Analyte);
            int acidT = PhModel.StrongAcidProtons(s.Titrant), baseT = PhModel.StrongBaseHydroxides(s.Titrant);
            double kaA = PhModel.WeakAcidKa(s.Analyte), kaT = PhModel.WeakAcidKa(s.Titrant);
            bool weakA = !double.IsNaN(kaA), weakT = !double.IsNaN(kaT);
            if (weakA || weakT)
            {
                if (weakA && weakT) return m.Refuse("both solutions are acids; titrate an acid with a base");
                if (weakA ? acidT > 0 : acidA > 0) return m.Refuse("both solutions are acids; titrate an acid with a base");
                if (weakA ? baseT == 0 : baseA == 0) return m.Refuse(NotModelled(weakA ? s.Titrant : s.Analyte));
                m.WeakAcid = weakA ? s.Analyte : s.Titrant;
                m.Ka = weakA ? kaA : kaT;
                m.AcidInBeaker = weakA;
                m.analyteEquivalents = (weakA ? 1 : baseA) * s.AnalyteMolar * s.AnalyteMl / 1000.0;
                m.titrantPerFormula = weakA ? baseT : 1;
                m.EquivalenceMl = m.analyteEquivalents / (m.titrantPerFormula * s.TitrantMolar) * 1000.0;
                if (weakA) m.HalfEquivalenceMl = m.EquivalenceMl / 2.0;
                m.Supported = true;
                return m;
            }
            if (acidA == 0 && baseA == 0) return m.Refuse(NotModelled(s.Analyte));
            if (acidT == 0 && baseT == 0) return m.Refuse(NotModelled(s.Titrant));
            if ((acidA > 0) == (acidT > 0))
                return m.Refuse(acidA > 0 ? "both solutions are acids; titrate an acid with a base"
                                          : "both solutions are bases; titrate a base with an acid");

            m.AcidInBeaker = acidA > 0;
            m.analyteEquivalents = (m.AcidInBeaker ? acidA : baseA) * s.AnalyteMolar * s.AnalyteMl / 1000.0;
            m.titrantPerFormula = m.AcidInBeaker ? baseT : acidT;
            m.EquivalenceMl = m.analyteEquivalents / (m.titrantPerFormula * s.TitrantMolar) * 1000.0;
            m.Supported = true;
            return m;
        }

        /// <summary>The point after adding a volume of titrant (mL). Unsupported setups give no point.</summary>
        public bool TryPointAt(double addedMl, out TitrationPoint point, out string error)
        {
            point = default;
            error = string.Empty;
            if (!Supported) { error = Reason; return false; }
            if (double.IsNaN(addedMl) || double.IsInfinity(addedMl) || addedMl < 0)
            {
                error = "the added volume must be zero or a positive number of mL";
                return false;
            }

            double titrantEquivalents = titrantPerFormula * Setup.TitrantMolar * addedMl / 1000.0;
            double litres = (Setup.AnalyteMl + addedMl) / 1000.0;
            if (IsWeakAcid)
            {
                double acidMol = AcidInBeaker ? analyteEquivalents : titrantEquivalents;
                double baseMol = AcidInBeaker ? titrantEquivalents : analyteEquivalents;
                double cA = acidMol / litres, cB = baseMol / litres;
                point = new TitrationPoint
                {
                    TemperatureRiseK = Calorimetry.NeutralisationRiseK(Math.Min(acidMol, baseMol), Setup.AnalyteMl + addedMl,
                                                                       Calorimetry.AceticAcidNeutralisationJPerMol),
                    AddedMl = addedMl,
                    Ph = PhModel.PhWeakAcidWithStrongBase(cA, Ka, cB),
                    Approximate = Math.Max(cA, cB) > DiluteLimitM,
                    Region = RegionAt(addedMl)
                };
                return true;
            }
            double netAcid = (AcidInBeaker ? analyteEquivalents - titrantEquivalents
                                           : titrantEquivalents - analyteEquivalents) / litres;
            point = new TitrationPoint
            {
                TemperatureRiseK = Calorimetry.NeutralisationRiseK(Math.Min(titrantEquivalents, analyteEquivalents),
                                                                   Setup.AnalyteMl + addedMl),
                AddedMl = addedMl,
                Ph = PhModel.PhFromNetStrongAcid(netAcid),
                Approximate = Math.Abs(netAcid) > DiluteLimitM,
                Region = RegionAt(addedMl)
            };
            return true;
        }

        public TitrationRegion RegionAt(double addedMl)
        {
            if (addedMl <= 0) return TitrationRegion.Start;
            if (Math.Abs(addedMl - EquivalenceMl) <= EquivalenceToleranceMl) return TitrationRegion.Equivalence;
            if (!double.IsNaN(HalfEquivalenceMl) && Math.Abs(addedMl - HalfEquivalenceMl) <= EquivalenceToleranceMl)
                return TitrationRegion.HalfEquivalence;
            return addedMl < EquivalenceMl ? TitrationRegion.BeforeEquivalence : TitrationRegion.AfterEquivalence;
        }

        /// <summary>
        /// True where the weak acid and its anion are both present in useful amounts, so the
        /// solution resists pH change (a buffer): before the equivalence point when the weak acid
        /// is in the beaker, after it when the weak acid is the titrant.
        /// </summary>
        public bool InBufferRegion(double addedMl)
        {
            if (!Supported || !IsWeakAcid || !(addedMl > 0)) return false;
            if (Math.Abs(addedMl - EquivalenceMl) <= EquivalenceToleranceMl) return false;
            return AcidInBeaker ? addedMl < EquivalenceMl : addedMl > EquivalenceMl;
        }

        /// <summary>pH range of the steep part of the curve: from 0.5 % before to 0.5 % after the equivalence volume.</summary>
        public bool TryEndPointWindow(out double lowPh, out double highPh)
        {
            lowPh = highPh = double.NaN;
            if (!Supported) return false;
            if (!TryPointAt(EquivalenceMl * (1 - EndPointWindowFraction), out var before, out _)) return false;
            if (!TryPointAt(EquivalenceMl * (1 + EndPointWindowFraction), out var after, out _)) return false;
            lowPh = Math.Min(before.Ph, after.Ph);
            highPh = Math.Max(before.Ph, after.Ph);
            return true;
        }

        /// <summary>Whether an indicator changes colour on the steep part of this curve.</summary>
        public IndicatorFit Fit(IndicatorEntry indicator)
        {
            if (!TryEndPointWindow(out double low, out double high)) return IndicatorFit.Suitable;
            double mid = 0.5 * (indicator.LowPh + indicator.HighPh);
            if (mid < low) return AcidInBeaker ? IndicatorFit.ChangesTooEarly : IndicatorFit.ChangesTooLate;
            if (mid > high) return AcidInBeaker ? IndicatorFit.ChangesTooLate : IndicatorFit.ChangesTooEarly;
            return IndicatorFit.Suitable;
        }

        /// <summary>The model curve from 0 to maxMl, sampled every stepMl (plus the equivalence point).</summary>
        public List<TitrationPoint> Curve(double maxMl, double stepMl)
        {
            var points = new List<TitrationPoint>();
            if (!Supported || !(stepMl > 0) || !(maxMl > 0)) return points;
            bool eqAdded = false;
            for (double v = 0; v <= maxMl + 1e-9; v += stepMl)
            {
                if (!eqAdded && v > EquivalenceMl && EquivalenceMl <= maxMl)
                {
                    if (TryPointAt(EquivalenceMl, out var eq, out _)) points.Add(eq);
                    eqAdded = true;
                }
                if (TryPointAt(v, out var p, out _)) points.Add(p);
                if (Math.Abs(v - EquivalenceMl) <= EquivalenceToleranceMl) eqAdded = true;
            }
            return points;
        }

        private TitrationModel Refuse(string why)
        {
            Supported = false;
            Reason = why;
            return this;
        }

        private static bool Positive(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v > 0;

        private static string NotModelled(string formula)
        {
            if (formula == "H2SO4") return "H2SO4 releases its second H+ only partly (Ka2); that titration curve is not modelled";
            if (formula == "NH3") return "NH3 is a weak base and the lab has no ammonia solution of known concentration, so its curve is not modelled";
            return $"{formula} is not a strong acid or strong base, so its titration curve is not modelled";
        }
    }
}
