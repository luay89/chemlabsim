// ChemLabSim v3 — pH where it can be calculated, and an explicit "unsupported" elsewhere
//
// Supported (25 °C, ideal solution — activities are not modelled, so concentrated
// solutions are flagged as approximate):
//   • water                                      pH 7.00
//   • a strong acid / strong base solution       [H+] or [OH−] from the bottle concentration
//       strong acids: HCl, HBr, HI, HNO3          (1 H+)
//       strong bases: NaOH, KOH, LiOH (1 OH−), Ba(OH)2, Ca(OH)2 (2 OH−)
//   • H2SO4: first proton strong, second Ka2 = 1.0 × 10⁻² (pKa2 1.99)
//   • acetic acid: Ka = 1.75 × 10⁻⁵ (pKa 4.756), solved exactly (quadratic)
//   • after a strong acid + strong base neutralisation with known amounts: the excess
//     H+ or OH− in the total volume (volumes taken as additive; solids add no volume)
//   • after acetic acid + a strong base with known amounts: the same charge balance as the
//     titration (buffer, acetate hydrolysis at equivalence, or excess base)
// Sources: Kw = 1.0 × 10⁻¹⁴ at 25 °C; Ka values from CRC Handbook of Chemistry and Physics,
// 97th ed., "Dissociation Constants of Inorganic Acids and Bases" / "… of Organic Acids".
// Anything else (other salt hydrolysis, buffers and weak acids, weak bases, redox, non-aqueous mixtures)
// returns Unsupported with the reason — never a guessed number.

using System;
using System.Collections.Generic;
using System.Linq;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum PhStatus { Calculated, Unsupported }

    public struct PhResult
    {
        public PhStatus Status;
        public double Ph;          // NaN when unsupported
        public string Basis;       // how it was obtained, or why it is not available
        public bool Approximate;   // concentrated solution: activities ignored

        public bool IsCalculated => Status == PhStatus.Calculated;

        public static PhResult Calculated(double ph, string basis, bool approximate = false)
            => new PhResult { Status = PhStatus.Calculated, Ph = ph, Basis = basis, Approximate = approximate };

        public static PhResult Unsupported(string why)
            => new PhResult { Status = PhStatus.Unsupported, Ph = double.NaN, Basis = why };
    }

    public static class PhModel
    {
        public const double Kw = 1.0e-14;                 // 25 °C
        public const double KaAceticAcid = 1.75e-5;      // CRC, 25 °C
        public const double Ka2SulfuricAcid = 1.0e-2;    // CRC, 25 °C (pKa2 1.99)
        private const double DiluteLimitM = 0.1;          // above this, ideal-solution pH is approximate

        private static readonly Dictionary<string, int> StrongAcids = new Dictionary<string, int>
        { { "HCl", 1 }, { "HBr", 1 }, { "HI", 1 }, { "HNO3", 1 } };

        private static readonly Dictionary<string, int> StrongBases = new Dictionary<string, int>
        { { "NaOH", 1 }, { "KOH", 1 }, { "LiOH", 1 }, { "Ba(OH)2", 2 }, { "Ca(OH)2", 2 } };

        // Salts of a strong acid with a strong base: they do not change the pH.
        private static readonly HashSet<string> NeutralSalts = new HashSet<string>
        {
            "NaCl", "KCl", "LiCl", "NaBr", "KBr", "NaI", "KI", "NaNO3", "KNO3", "LiNO3",
            "BaCl2", "CaCl2", "Ba(NO3)2", "Ca(NO3)2", "LiBr", "LiI"
        };

        /// <summary>pH of one solution from its concentration (mol/L).</summary>
        public static PhResult ForSolution(string formula, double concentrationM)
        {
            if (formula == "H2O")
                return PhResult.Calculated(7.0, "pure water at 25 °C: [H+] = [OH−] = 1.0 × 10⁻⁷ M");
            if (double.IsNaN(concentrationM) || concentrationM <= 0)
                return PhResult.Unsupported($"the concentration of {formula} is not known");

            bool approx = concentrationM > DiluteLimitM;
            if (StrongAcids.TryGetValue(formula, out int h))
                return FromH(h * concentrationM, $"strong acid, fully dissociated: [H+] = {h} × {concentrationM:0.###} M", approx);
            if (StrongBases.TryGetValue(formula, out int oh))
                return FromOH(oh * concentrationM, $"strong base, fully dissociated: [OH−] = {oh} × {concentrationM:0.####} M", approx);
            if (formula == "H2SO4")
                return FromH(SulfuricAcidH(concentrationM, 0.0), $"H2SO4: first H+ complete, second Ka2 = 1.0 × 10⁻²", approx);
            if (formula == "CH3COOH")
                return FromH(WeakAcidH(concentrationM, KaAceticAcid), "weak acid, Ka = 1.75 × 10⁻⁵ (solved exactly)", approx);

            return PhResult.Unsupported($"no acid–base model for {formula} (e.g. salt hydrolysis is not modelled)");
        }

        /// <summary>
        /// pH after a strong acid, or acetic acid, reacted with a strong base, from the student's amounts.
        /// Needs the volume of every solution (mL), so the total volume is known.
        /// </summary>
        public static PhResult AfterReaction(ReactionEntry reaction, AmountEvaluation amounts)
        {
            if (reaction == null || amounts == null || !amounts.Success)
                return PhResult.Unsupported("the amounts of the reagents are not complete");

            double totalMl = 0, h = 0, oh = 0, weak = 0, ka = double.NaN;
            foreach (var line in amounts.Lines)
            {
                string f = line.Input.Formula;
                string state = (line.Input.State ?? string.Empty).ToLowerInvariant();
                bool solution = state == "aqueous" || state == "aq" || state == "liquid" || state == "l";
                if (solution)
                {
                    if (line.Input.Unit != "mL")
                        return PhResult.Unsupported("a solution was measured without a volume, so the final volume is unknown");
                    totalMl += line.Input.Value;
                }
                if (StrongAcids.TryGetValue(f, out int nh)) h += nh * line.Moles.Moles;
                else if (StrongBases.TryGetValue(f, out int noh)) oh += noh * line.Moles.Moles;
                else if (f == "H2SO4") h += 2 * line.Moles.Moles;
                else if (!double.IsNaN(WeakAcidKa(f))) { weak += line.Moles.Moles; ka = WeakAcidKa(f); }
                else if (f != "H2O")
                    return PhResult.Unsupported($"{f} is not a strong acid or base, so the pH after the reaction is not modelled");
            }

            if (weak > 0) return AfterWeakAcid(weak, ka, h, oh, totalMl);
            if (h <= 0 || oh <= 0)
                return PhResult.Unsupported("this is not an acid + base neutralisation");
            if (totalMl <= 0)
                return PhResult.Unsupported("the final volume is unknown");
            bool sulfuric = amounts.Lines.Any(l => l.Input.Formula == "H2SO4");
            foreach (var p in reaction.products ?? new List<ReactionChemical>())
                if (p.formula != "H2O" && !NeutralSalts.Contains(p.formula) && p.formula != "Na2SO4" && p.formula != "K2SO4")
                    return PhResult.Unsupported($"the product {p.formula} may change the pH (hydrolysis is not modelled)");

            double litres = totalMl / 1000.0;
            const string Basis = "excess strong acid/base in the combined volume (volumes taken as additive)";
            if (Math.Abs(h - oh) <= 1e-9 * Math.Max(h, oh))
                return PhResult.Calculated(7.0, "exact neutralisation of a strong acid by a strong base");
            if (h > oh)
            {
                if (sulfuric)
                    return PhResult.Unsupported("excess H2SO4 leaves HSO4− in solution; that mixture is not modelled");
                double c = (h - oh) / litres;
                return FromH(c, Basis, c > DiluteLimitM);
            }
            double cOH = (oh - h) / litres;
            return FromOH(cOH, Basis, cOH > DiluteLimitM);
        }

        // Ions that take no H+ and give none; the second row gives a little (hydrolysis), which a strong acid drowns.
        private static readonly HashSet<string> NeutralIons = new HashSet<string>
            { "Na+", "K+", "Li+", "Ca+2", "Ba+2", "Mg+2", "Cl-", "Br-", "I-", "NO3-", "S4O6-2" };
        private static readonly HashSet<string> HardlyAcidIons = new HashSet<string>
            { "Ag+", "Pb+2", "Zn+2", "Cu+2", "Ni+2", "Mn+2", "Fe+2", "NH4+", "SCN-", "MnO4-" };
        private static readonly HashSet<string> NeutralMolecules = new HashSet<string>
            { "C2H5OH", "CH3OH", "CH3COCH3", "C12H22O11", "C6H12O6", "H2O2",
              "O2", "H2", "N2", "He", "Ne", "Ar", "CH4", "C2H4", "C2H2" };

        /// <summary>
        /// pH of a mixture of up to four reagents after everything in it has reacted: the strong acid or base left over, or
        /// acetic acid and acetate, in the whole volume. Anything else that takes or gives H+ makes it unsupported.
        /// </summary>
        public static PhResult OfMixture(MixOutcome mixture)
        {
            if (mixture == null || !mixture.AmountsKnown || !mixture.Wet || !(mixture.Litres > 0))
                return PhResult.Unsupported("the amounts of the reagents are not complete");
            double h = mixture.Molar("H+"), oh = mixture.Molar("OH-"), acetic = mixture.Molar("CH3COOH|aq"), acetate = mixture.Molar("CH3COO-");
            bool acid = h > 1e-3, basic = oh > 1e-3;
            foreach (var p in mixture.Pool)
            {
                string k = p.Key;
                if (p.Value / mixture.Litres < 1e-9 || k == "H+" || k == "OH-" || k == "CH3COOH|aq" || k == "CH3COO-" || NeutralIons.Contains(k)) continue;
                if (k == "SO4-2" && h <= 1e-9) continue;
                if (k == "SO4-2") return PhResult.Unsupported("excess H2SO4 leaves HSO4− in solution; that mixture is not modelled");
                int bar = k.IndexOf('|');
                if (bar > 0 && (k[bar + 1] == 's' || NeutralMolecules.Contains(k.Substring(0, bar)))) continue;
                if (bar > 0 && k[bar + 1] == 'l') return PhResult.Unsupported($"{k.Substring(0, bar)} is a layer of its own; the water with it is not modelled");
                if (acid && HardlyAcidIons.Contains(k)) continue;
                return PhResult.Unsupported($"{(bar > 0 ? k.Substring(0, bar) : Body(k))} in the mixture also takes or gives H+; its share is not modelled");
            }
            foreach (string gas in mixture.GasesFormed.Keys)
                if (gas != "H2" && gas != "O2" && gas != "N2" && gas != "NO" && !(acid && gas == "CO2"))
                    return PhResult.Unsupported($"some of the {gas} stays dissolved and changes the pH; that is not modelled");
            const string Basis = "strong acid or base left over in the combined volume (volumes taken as additive)";
            if (acetic + acetate > 1e-9)
            {
                // All acetate counts as acid that was neutralised by strong base: cB = [CH3COO−] + [OH−] − [H+].
                double cB = acetate + oh - h;
                if (cB < 0) return PhResult.Unsupported("a mixture of a weak and a strong acid is not modelled");
                return PhResult.Calculated(PhWeakAcidWithStrongBase(acetic + acetate, KaAceticAcid, cB), "acetic acid and acetate in the combined volume, Ka = 1.75 × 10⁻⁵",
                                           acetic + acetate > DiluteLimitM || basic && oh > DiluteLimitM);
            }
            if (h > oh) return FromH(h - oh, Basis, h > DiluteLimitM);
            if (oh > h) return FromOH(oh - h, Basis, oh > DiluteLimitM);
            return PhResult.Calculated(7.0, "only ions that neither take nor give H+ are left");
        }

        private static string Body(string ion) => NetIonicEquation.Body(ion);

        /// <summary>Acetic acid (mol) and a strong base (mol OH−) in the combined volume.</summary>
        private static PhResult AfterWeakAcid(double acid, double ka, double strongH, double oh, double totalMl)
        {
            if (strongH > 0) return PhResult.Unsupported("a mixture of a weak and a strong acid is not modelled");
            if (oh <= 0) return PhResult.Unsupported("this is not an acid + base neutralisation");
            if (totalMl <= 0) return PhResult.Unsupported("the final volume is unknown");
            double litres = totalMl / 1000.0, cA = acid / litres, cB = oh / litres;
            string basis = Math.Abs(acid - oh) <= 1e-9 * Math.Max(acid, oh)
                    ? "exact neutralisation of a weak acid: its anion makes the solution basic"
                : acid > oh ? "buffer: the weak acid left over and its salt, Ka = 1.75 × 10⁻⁵"
                : "excess strong base in the combined volume (volumes taken as additive)";
            return PhResult.Calculated(PhWeakAcidWithStrongBase(cA, ka, cB), basis, Math.Max(cA, cB) > DiluteLimitM);
        }

        /// <summary>H+ per formula unit of a strong acid (0 when it is not one of the modelled strong acids).</summary>
        public static int StrongAcidProtons(string formula)
            => formula != null && StrongAcids.TryGetValue(formula, out int n) ? n : 0;

        /// <summary>OH− per formula unit of a strong base (0 when it is not one of the modelled strong bases).</summary>
        public static int StrongBaseHydroxides(string formula)
            => formula != null && StrongBases.TryGetValue(formula, out int n) ? n : 0;

        /// <summary>
        /// pH of a solution holding only fully dissociated H+/OH− and spectator ions, from the net
        /// strong acid concentration (mol/L; negative = net strong base). Water's ions included, so
        /// the result is continuous through neutrality: [H+] = (d + √(d² + 4Kw)) / 2.
        /// For a net base the same is solved for [OH−], which avoids cancellation in d + √(…).
        /// </summary>
        public static double PhFromNetStrongAcid(double netMolar)
            => netMolar >= 0 ? -Math.Log10(WithWater(netMolar)) : 14.0 + Math.Log10(WithWater(-netMolar));

        /// <summary>Ka of a modelled weak monoprotic acid (NaN when it is not one).</summary>
        public static double WeakAcidKa(string formula)
            => formula == "CH3COOH" ? KaAceticAcid : double.NaN;

        /// <summary>
        /// pH of a weak monoprotic acid HA (total cA mol/L, acid and its anion together) with a
        /// fully dissociated strong base (cB mol/L of OH− added; its cation is a spectator),
        /// solved exactly from the charge balance
        ///   [H+] + cB = Kw/[H+] + cA·Ka/(Ka + [H+]).
        /// One equation covers the whole curve: the weak acid alone, the buffer, the equivalence
        /// point (A− hydrolysis) and excess base. The left side minus the right side rises
        /// monotonically with [H+], so bisection on log[H+] always converges.
        /// </summary>
        public static double PhWeakAcidWithStrongBase(double cA, double ka, double cB)
        {
            if (!(cA >= 0) || !(cB >= 0) || !(ka > 0) || double.IsInfinity(cA) || double.IsInfinity(cB)) return double.NaN;
            double lo = -16.0, hi = 2.0;   // log10 [H+]
            for (int i = 0; i < 200; i++)
            {
                double mid = 0.5 * (lo + hi);
                double h = Math.Pow(10.0, mid);
                double f = h + cB - Kw / h - cA * ka / (ka + h);
                if (f > 0) hi = mid; else lo = mid;
            }
            return -0.5 * (lo + hi);
        }

        // ── Equilibria ─────────────────────────────────────────────────

        /// <summary>[H+] of a weak acid HA, exact: x² / (C − x) = Ka.</summary>
        public static double WeakAcidH(double c, double ka)
            => (-ka + Math.Sqrt(ka * ka + 4 * ka * c)) / 2.0;

        /// <summary>[H+] of H2SO4 (C) plus extra strong H+ (h0): first proton complete, second with Ka2.</summary>
        public static double SulfuricAcidH(double c, double h0)
        {
            // (c + h0 + x) x / (c − x) = Ka2  →  x² + (c + h0 + Ka2) x − Ka2 c = 0
            double b = c + h0 + Ka2SulfuricAcid;
            double x = (-b + Math.Sqrt(b * b + 4 * Ka2SulfuricAcid * c)) / 2.0;
            return c + h0 + x;
        }

        // Water's own ions are included, so a very dilute acid never comes out basic:
        // [H+] = (c + √(c² + 4Kw)) / 2 for c mol/L of added H+ (and the same for OH−).
        private static PhResult FromH(double c, string basis, bool approx)
            => PhResult.Calculated(-Math.Log10(WithWater(c)), basis, approx);

        private static PhResult FromOH(double c, string basis, bool approx)
            => PhResult.Calculated(14.0 + Math.Log10(WithWater(c)), basis, approx);

        private static double WithWater(double c) => (c + Math.Sqrt(c * c + 4 * Kw)) / 2.0;
    }
}
