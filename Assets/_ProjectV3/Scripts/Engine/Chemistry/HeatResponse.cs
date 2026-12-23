// ChemLabSim v3 — what a solid does when it is heated: melts, sublimes, decomposes, changes colour, glows
//
// Two kinds of change: reversible ones follow the temperature now (melting, thermochromism); decomposition
// follows the highest temperature reached, so cooling does not bring the substance back.
// Temperatures (°C) and what forms: element melting and boiling points as in elements.json; compounds from the
// Wikipedia page of each compound (retrieved 2026-12-23) and the engineeringtoolbox table of inorganic salts;
// sulfur from the RSC experiment "Allotropes of sulfur". Melting is sharp; the ranges of the slow changes
// (decomposition, sublimation) say where they begin and where they are quick, not a rate.
// Marked "about": the change is real but the source gives no exact temperature (hot ZnO, TiO2, SnO2, PbI2, Fe2O3).
// Glow of hot solids: just visible 525 °C, dull red 700, cherry 800–900, clear cherry 1000 (Stirling's table).
// The colours are typical ones chosen by eye from descriptions, not measured. Reaction with air is not
// included: sodium, potassium, phosphorus and sulfur would burn, which the Mix button does as a reaction.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum HeatChange { Colour, Melt, Decompose, Vapour }

    public class HeatStage
    {
        public HeatChange Change;
        public double FromC, FullC;
        public string Hex = string.Empty;       // colour when complete; empty = unchanged
        public string Becomes = string.Empty;   // formulas of what forms (decomposition)
        public string Gas = string.Empty;       // coloured gas given off
        public bool Fumes;                      // white fumes or mist
        public string Note = string.Empty;      // shown on the card
        public bool Reversible => Change == HeatChange.Colour || Change == HeatChange.Melt;
    }

    /// <summary>How a heated solid looks now.</summary>
    public class HeatLook
    {
        public float R, G, B;
        public double Melted;                   // 0..1
        public double Left = 1;                 // 0..1 of the solid still there (it sublimes or boils away)
        public string Gas = string.Empty;       // coloured gas over it
        public double GasStrength;              // 0..1
        public double Fumes;                    // 0..1
        public HeatStage Stage;                 // latest change that has begun; null = none yet
        public string Formula;                  // what is there now
    }

    public static class HeatResponse
    {
        /// <summary>Borosilicate glass softens here; a lab uses a porcelain crucible well before.</summary>
        public const double GlassSoftensC = 821, CrucibleC = 500;

        private static HeatStage Melt(double c, string hex, string note = null) => new HeatStage
            { Change = HeatChange.Melt, FromC = c, FullC = c + 4, Hex = hex, Note = note ?? $"melts at {Num(c)} °C" };
        private static HeatStage Hue(double from, double full, string hex, string note) => new HeatStage
            { Change = HeatChange.Colour, FromC = from, FullC = full, Hex = hex, Note = note };
        private static HeatStage Dec(double from, double full, string hex, string becomes, string note, string gas = "", bool fumes = false) => new HeatStage
            { Change = HeatChange.Decompose, FromC = from, FullC = full, Hex = hex, Becomes = becomes, Note = note, Gas = gas, Fumes = fumes };
        private static HeatStage Gone(double from, double full, string note, string gas = "", bool fumes = true) => new HeatStage
            { Change = HeatChange.Vapour, FromC = from, FullC = full, Note = note, Gas = gas, Fumes = fumes && gas.Length == 0 };

        private static string Num(double c) => c.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        // Stages in the order in which they happen.
        private static readonly Dictionary<string, HeatStage[]> Table = new Dictionary<string, HeatStage[]>
        {
            { "I2",  new[] { Gone(60, 184.4, "sublimes: violet vapour, melts at 113.7 °C, boils at 184.4 °C", "I2"), Melt(113.7, "#1E0F24", "sublimes: violet vapour, melts at 113.7 °C, boils at 184.4 °C") } },
            { "S",   new[] { Melt(115.2, "#E3A100", "melts at 115.2 °C to a runny amber liquid"),
                             Hue(160, 200, "#5E1B08", "dark and viscous near 200 °C: the S8 rings open into long chains"),
                             Gone(400, 444.6, "boils at 444.6 °C", fumes: true) } },
            { "P",   new[] { Melt(44.2, "#F7F0C8", "melts at 44.2 °C; kept under water, it catches fire in air") } },
            { "Na",  new[] { Melt(97.8, "#D8DADC"), Gone(800, 882.9, "boils at 882.9 °C") } },
            { "K",   new[] { Melt(63.4, "#D8DADC"), Gone(690, 758.9, "boils at 758.9 °C") } },
            { "Li",  new[] { Melt(180.5, "#D8DADC") } },
            { "Sn",  new[] { Melt(231.9, "#DDE0E2") } },
            { "Pb",  new[] { Melt(327.5, "#A9ADB2") } },
            { "Zn",  new[] { Melt(419.5, "#D2D6DA"), Gone(840, 907, "boils at 907 °C") } },
            { "Mg",  new[] { Melt(650, "#D8DADC") } },
            { "Al",  new[] { Melt(660.3, "#DCDFE2") } },
            { "Ca",  new[] { Melt(842, "#D8DADC") } },
            { "Ag",  new[] { Melt(961.8, "#E6E6E4") } },

            { "NaHCO3",   new[] { Dec(80, 200, "", "Na2CO3 + H2O + CO2", "decomposes from about 80 °C, fast at 200 °C", fumes: true), Melt(856, "#F1F1EC", "sodium carbonate melts at 856 °C") } },
            { "Na2CO3",   new[] { Melt(856, "#F1F1EC") } },
            { "CuCO3",    new[] { Dec(200, 290, "#1B1A19", "CuO + CO2", "green turns black between 200 and 290 °C") } },
            { "Cu(OH)2",  new[] { Dec(80, 100, "#1F1B18", "CuO + H2O", "blue turns black near 80–100 °C") } },
            { "Cu(NO3)2", new[] { Dec(80, 170, "#5DB79C", "Cu2(NO3)(OH)3", "the hydrate loses water and acid from 80 °C"),
                                  Dec(180, 230, "#1B1A19", "CuO + NO2 + O2", "above 180 °C: black oxide and brown gas", "NO2") } },
            { "Fe(NO3)3", new[] { Melt(47.2, "#B98A4A", "the nonahydrate melts at 47.2 °C"), Dec(125, 200, "#8C3A1E", "Fe2O3 + NO2 + O2", "decomposes from 125 °C: red-brown oxide and brown gas", "NO2") } },
            { "NiCl2",    new[] { Dec(66, 133, "#D9B23C", "NiCl2 + 6H2O", "the green hydrate dries to yellow anhydrous salt (66–133 °C)") } },
            { "KMnO4",    new[] { Dec(200, 240, "#16211A", "K2MnO4 + MnO2 + O2", "decomposes at 240 °C and gives off oxygen") } },
            { "K2Cr2O7",  new[] { Melt(398, "#8E1E00"), Dec(500, 620, "#4F7A22", "K2CrO4 + Cr2O3 + O2", "decomposes from about 500 °C to green Cr2O3 and yellow chromate") } },
            { "KNO3",     new[] { Melt(334, "#E9EEF0"), Dec(400, 600, "#F2ECC2", "KNO2 + O2", "above 400 °C it gives off oxygen") } },
            { "KNO2",     new[] { Melt(440, "#EFE6A8") } },
            { "NH4NO3",   new[] { Melt(169.7, "#EEF2F4"), Gone(200, 260, "decomposes above about 200 °C: N2O and steam; can explode") } },
            { "NH4Cl",    new[] { Gone(250, 337.6, "goes to NH3 + HCl at 337.6 °C, which meet again as white smoke") } },
            { "AlCl3",    new[] { Gone(130, 180, "sublimes at 180 °C") } },
            { "P2O5",     new[] { Gone(300, 360, "sublimes at 360 °C") } },
            { "CaCO3",    new[] { Dec(700, 850, "#FBFBF7", "CaO + CO2", "turns to quicklime near 825 °C") } },
            { "Mg(OH)2",  new[] { Dec(330, 400, "", "MgO + H2O", "loses water at about 350 °C") } },
            { "Al(OH)3",  new[] { Dec(250, 320, "", "Al2O3 + H2O", "loses water at about 300 °C") } },
            { "MnO2",     new[] { Dec(535, 600, "#2B1C15", "Mn2O3 + O2", "gives off oxygen from 535 °C") } },

            { "PbI2",     new[] { Hue(100, 400, "#B8300F", "yellow deepens to orange-red when hot (about), and back on cooling"), Melt(410, "#6B170B") } },
            { "PbCl2",    new[] { Melt(501, "#EFE4AE") } },
            { "AgCl",     new[] { Melt(455, "#C08A34") } },
            { "ZnO",      new[] { Hue(250, 700, "#F1DC57", "yellow when hot (about), white again when cold") } },
            { "SnO2",     new[] { Hue(250, 700, "#F0E08A", "yellow when hot (about), white again when cold") } },
            { "TiO2",     new[] { Hue(300, 800, "#F3EAA6", "pale yellow when hot (about), white again when cold") } },
            { "Fe2O3",    new[] { Hue(200, 700, "#33130F", "darkens when hot (about), red-brown again when cold") } },
            { "V2O5",     new[] { Melt(681, "#6E2500") } },
            { "PbO",      new[] { Melt(888, "#B5651D") } },
            { "FeCl3",    new[] { Melt(307.6, "#3A1A10") } },
            { "ZnCl2",    new[] { Melt(290, "#EEF1F2") } },
            { "MgCl2",    new[] { Melt(714, "#EEF1F2") } },
            { "KCl",      new[] { Melt(770, "#EEF1F2") } },
            { "NaCl",     new[] { Melt(801, "#EEF1F2") } },
            { "CaCl2",    new[] { Melt(772, "#EEF1F2") } },

            { "C12H22O11", new[] { Dec(165, 200, "#6E3408", "caramel", "caramelises from about 170 °C, melts at 186 °C", fumes: true), Melt(186, "", "caramelises from about 170 °C, melts at 186 °C"),
                                   Dec(230, 350, "#15110E", "C + H2O", "chars: black carbon and steam", fumes: true) } },
            { "C6H12O6",   new[] { Melt(146, "#F1E3B4"), Dec(160, 200, "#6E3408", "caramel", "caramelises from about 160 °C", fumes: true),
                                   Dec(230, 350, "#15110E", "C + H2O", "chars: black carbon and steam", fumes: true) } },
        };

        public static IEnumerable<string> Formulas => Table.Keys;
        public static IReadOnlyList<HeatStage> StagesOf(string formula)
            => formula != null && Table.TryGetValue(formula.Trim(), out var s) ? s : Array.Empty<HeatStage>();

        /// <summary>
        /// The solid at <paramref name="nowC"/> after having been as hot as <paramref name="peakC"/>.
        /// r, g, b: its colour at room temperature.
        /// </summary>
        public static HeatLook At(string formula, float r, float g, float b, double nowC, double peakC)
        {
            peakC = Math.Max(nowC, peakC);
            var look = new HeatLook { R = r, G = g, B = b, Formula = (formula ?? string.Empty).Trim() };
            foreach (var s in StagesOf(formula))
            {
                double done = Progress(s, s.Reversible ? nowC : peakC), now = Progress(s, nowC);
                if (done <= 0) continue;
                look.Stage = s;
                if (TryHex(s.Hex, out float sr, out float sg, out float sb))
                {
                    float k = (float)done;
                    look.R += (sr - look.R) * k; look.G += (sg - look.G) * k; look.B += (sb - look.B) * k;
                }
                if (s.Change == HeatChange.Melt) look.Melted = done;
                if (s.Change == HeatChange.Decompose)
                {
                    look.Formula = s.Becomes;
                    look.Melted *= s.Becomes == "caramel" || s.Becomes.StartsWith("KNO2", StringComparison.Ordinal) ? 1 : 1 - done;   // a solid is left
                }
                if (s.Change == HeatChange.Vapour) look.Left = Math.Min(look.Left, 1 - done);
                // Gas comes off while the change runs: it needs heat now and something left to change.
                double coming = s.Change == HeatChange.Vapour ? (done < 1 ? 0.15 + 0.85 * now : 0) : done < 1 ? 4 * done * (1 - done) : 0;
                if (now <= 0) coming = 0;
                if (s.Gas.Length > 0 && coming > look.GasStrength) { look.Gas = s.Gas; look.GasStrength = coming; }
                if (s.Fumes) look.Fumes = Math.Max(look.Fumes, coming);
            }
            return look;
        }

        private static double Progress(HeatStage s, double c) => Math.Max(0, Math.Min(1, (c - s.FromC) / (s.FullC - s.FromC)));

        /// <summary>Red heat: strength 0..1 and colour of a solid or melt at this temperature.</summary>
        public static double Glow(double celsius, out float r, out float g, out float b)
        {
            double k = Math.Max(0, Math.Min(1, (celsius - 525) / 475));     // 525 just visible, 1000 clear cherry
            r = (float)(0.45 + 0.55 * k);
            g = (float)(0.02 + 0.13 * k * k);
            b = (float)(0.01 + 0.02 * k * k);
            return k <= 0 ? 0 : 0.08 + 0.92 * Math.Pow(k, 1.3);
        }

        /// <summary>Share of that glow a surface really shows: bright metals radiate little (low emissivity, value illustrative).</summary>
        public static double GlowShare(string formula) => formula == "Al" || formula == "Ag" || formula == "Mg" ? 0.3 : 1.0;

        public static bool TryHex(string hex, out float r, out float g, out float b)
        {
            r = g = b = 0;
            if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#'
                || !int.TryParse(hex.Substring(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int v)) return false;
            r = (v >> 16) / 255f; g = (v >> 8 & 255) / 255f; b = (v & 255) / 255f;
            return true;
        }
    }
}
