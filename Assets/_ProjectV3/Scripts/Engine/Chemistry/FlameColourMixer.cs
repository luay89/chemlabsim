// ChemLabSim v3 — colour of a flame that contains one or more salts
// The colour of each salt comes from FlameTest (boron, which is not a metal ion, is added here).
// Several salts are mixed in proportion to   moles × how strongly the ion shows in a flame,
// so sodium's yellow hides nearly everything else, as in a real flame test. Cobalt-blue glass
// absorbs that yellow and lets potassium's lilac through.
// Fidelity: the visibility and glass factors are ILLUSTRATIVE orders of magnitude, not measured
// intensities; they reproduce the qualitative rules (Vogel, Qualitative Inorganic Analysis).

using System;
using System.Collections.Generic;
using System.Linq;

namespace ChemLabSimV3.Engine.Chemistry
{
    public struct FlameLook
    {
        public float R, G, B;          // colour given by salts or by a burning element
        public float Tint;             // 0 = the fuel's own flame, 1 = fully coloured
        public float Soot;             // glowing yellow soot of the fuel, 0..1
        public string Dominant;        // element that decides the colour; null when nothing colours it
        public string Description;     // e.g. "lilac"
        public string Explanation;
    }

    public struct FlameAdditive
    {
        public string Formula, Element, ColourName, Emission;
        public float R, G, B;
        public double Visibility;      // relative to potassium = 1
        public double CobaltPass;      // share that gets through cobalt-blue glass
    }

    public static class FlameColourMixer
    {
        private const double HalfTint = 0.2;        // mmol × visibility that colours the flame halfway
        private const float CobaltSoot = 0.12f;     // soot glow is mostly yellow and red

        public static readonly FlameAdditive[] Additives =
        {
            Salt("LiCl", 10, 0.05), Salt("NaCl", 100, 0.0005), Salt("KCl", 1, 0.9), Salt("CaCl2", 5, 0.02),
            Salt("SrCl2", 5, 0.05), Salt("BaCl2", 3, 0.02), Salt("CuCl2", 5, 0.4),
            new FlameAdditive
            {
                Formula = "H3BO3", Element = "B", ColourName = "bright green", Emission = "BO2 bands, strongest near 518 and 546 nm",
                R = 0.25f, G = 1f, B = 0.25f, Visibility = 5, CobaltPass = 0.05
            },
        };

        public static bool IsAdditive(string formula) => Additives.Any(a => a.Formula == formula);

        public static FlameLook Mix(BurnFuel fuel, IReadOnlyDictionary<string, int> pinches, bool cobalt)
        {
            if (!fuel.IsLiquid)
                return new FlameLook
                {
                    R = fuel.R, G = fuel.G, B = fuel.B, Tint = 1, Dominant = fuel.ColourElement, Description = fuel.ColourName,
                    Explanation = ElementExplanation(fuel)
                };

            var present = new List<(FlameAdditive a, double bare, double seen)>();
            if (pinches != null)
                foreach (var a in Additives)
                    if (pinches.TryGetValue(a.Formula, out int n) && n > 0)
                    {
                        double mmol = n * BurnSession.PinchMg / MolarMass.Of(a.Formula).GramsPerMole;
                        double bare = mmol * a.Visibility;
                        present.Add((a, bare, cobalt ? bare * a.CobaltPass : bare));
                    }

            float soot = (float)fuel.Soot * (cobalt ? CobaltSoot : 1f);
            double total = present.Sum(p => p.seen);
            if (total <= 0)
                return new FlameLook
                {
                    Soot = soot, Description = fuel.Soot < 0.3 ? "blue" : "yellow",
                    Explanation = fuel.Soot < 0.3
                        ? "The blue comes from CH and C2 fragments in a flame with very little soot."
                        : "The yellow is hot soot glowing, not an element's colour; the blue base has little soot."
                };

            double r = 0, g = 0, b = 0;
            foreach (var p in present) { r += p.a.R * p.seen; g += p.a.G * p.seen; b += p.a.B * p.seen; }
            var top = present.OrderByDescending(p => p.seen).First();
            double tint = total / (total + HalfTint);
            return new FlameLook
            {
                R = (float)(r / total), G = (float)(g / total), B = (float)(b / total),
                Tint = (float)tint, Soot = soot,
                Dominant = top.a.Element, Description = top.seen / total > 0.8 ? top.a.ColourName : "mixed, mostly " + top.a.ColourName,
                Explanation = Explain(present, top.a, top.seen / total, cobalt)
            };
        }

        private static string Explain(List<(FlameAdditive a, double bare, double seen)> present, FlameAdditive top, double share, bool cobalt)
        {
            string text = $"{top.Element}: {top.ColourName} ({top.Emission}).";
            bool sodium = present.Any(p => p.a.Element == "Na");
            if (present.Count > 1 && sodium && !cobalt)
                text += " Sodium's yellow is so strong that it hides the other colours" +
                        (present.Any(p => p.a.Element == "K") ? "; look through cobalt-blue glass to find potassium." : ".");
            else if (cobalt && sodium && top.Element != "Na")
                text += " The cobalt-blue glass absorbs sodium's yellow, so this colour can be seen.";
            else if (present.Count > 1 && share <= 0.8)
                text += " The colours of the salts are mixed by amount and by how strongly each one shows.";
            return text;
        }

        private static string ElementExplanation(BurnFuel f)
        {
            foreach (var e in FlameTest.Entries)
                if (e.Element == f.ColourElement) return $"{f.Name}: {e.ColourName}, the same colour as in its flame test ({e.Emission}).";
            switch (f.Formula)
            {
                case "Mg": return "The white light comes from solid MgO glowing at a very high temperature, not from a flame-test colour.";
                case "S":  return "The blue light comes from excited S2 and SO2 molecules.";
                default:   return "The sparks are glowing particles of iron and iron oxide.";
            }
        }

        private static FlameAdditive Salt(string formula, double visibility, double cobaltPass)
        {
            var e = FlameTest.Test(formula).Entry;
            return new FlameAdditive
            {
                Formula = formula, Element = e.Element, ColourName = e.ColourName, Emission = e.Emission,
                R = e.R, G = e.G, B = e.B, Visibility = visibility, CobaltPass = cobaltPass
            };
        }
    }
}
