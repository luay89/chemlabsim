// ChemLabSim v3 — Molecular view of a reaction (overall bond changes)
// Pure C#: no Unity types, so every number here is covered by EditMode tests.
//
// What it shows: which bonds break and which form when reactants turn into products, with every
// atom kept from one side to the other (atoms are conserved). The broken and formed bonds are not
// typed in: they are COMPUTED by comparing the reactant and product bond sets.
//
// What it does not show: the mechanism. Real reactions go through intermediate steps (for H2 + O2 a
// radical chain with H•, O• and OH•); the animation only moves atoms from the reactant structures to
// the product structures. The view must say so (IllustrationNote).
//
// Geometry: bond lengths and angles are measured gas-phase equilibrium values (MolecularGeometry,
// with the source). Positions on screen are a 2D layout of those structures; atom sizes are not to
// scale.

using System;
using System.Collections.Generic;
using System.Linq;

namespace ChemLabSimV3.Domain.MolecularSimulation
{
    /// <summary>Measured gas-phase structures used by the molecular view (lengths in ångström).</summary>
    public static class MolecularGeometry
    {
        // Checked on 2026-12-13 against the NIST Computational Chemistry Comparison and Benchmark
        // Database (CCCBDB), "Experimental data: geometry" pages for each species:
        //   H2  https://cccbdb.nist.gov/exp2x.asp?casno=1333740  rHH 0.741 (internal coordinates, ref 1979HUB/HER);
        //       0.7414 is the H–H distance from the page's Cartesian coordinates.
        //   O2  https://cccbdb.nist.gov/exp2x.asp?casno=7782447  rOO 1.208 (internal coordinates, ref 1979HUB/HER);
        //       1.2075 is the O–O distance from the page's Cartesian coordinates.
        //   H2O https://cccbdb.nist.gov/exp2x.asp?casno=7732185  rOH 0.958, aHOH 104.4776 (ref 1979Hoy/Bun:1).
        // 1979HUB/HER: K.P. Huber, G. Herzberg, Constants of Diatomic Molecules (1979).
        // 1979Hoy/Bun:1: A.R. Hoy, P.R. Bunker, J. Mol. Spectrosc. 74, 1–8 (1979).
        public const string Source =
            "NIST CCCBDB experimental geometries (H2, O2: Huber & Herzberg 1979; H2O: Hoy & Bunker 1979)";

        public const double HH = 0.7414;       // H2, r(H–H)
        public const double OO = 1.2075;       // O2, r(O=O)
        public const double OH = 0.958;        // H2O, r(O–H)
        public const double HOH = 104.4776;    // H2O, angle H–O–H in degrees
    }

    public struct Vec2
    {
        public double X, Y;
        public Vec2(double x, double y) { X = x; Y = y; }
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, double k) => new Vec2(a.X * k, a.Y * k);
        public double Length => Math.Sqrt(X * X + Y * Y);
        public static Vec2 Lerp(Vec2 a, Vec2 b, double t) => a + (b - a) * t;
        public override string ToString() => $"({X:0.###}, {Y:0.###})";
    }

    /// <summary>A bond between two atom ids; order 1 = single, 2 = double, 3 = triple.</summary>
    public struct ScriptBond : IEquatable<ScriptBond>
    {
        public string A, B;
        public int Order;

        public ScriptBond(string a, string b, int order = 1)
        {
            // Stored with the ids sorted, so A–B and B–A are the same bond.
            if (string.CompareOrdinal(a, b) <= 0) { A = a; B = b; } else { A = b; B = a; }
            Order = order;
        }

        public bool Equals(ScriptBond o) => A == o.A && B == o.B && Order == o.Order;
        public override bool Equals(object obj) => obj is ScriptBond o && Equals(o);
        public override int GetHashCode() => (A + "|" + B + "|" + Order).GetHashCode();
        public override string ToString() => $"{A}{(Order == 2 ? "=" : Order == 3 ? "≡" : "–")}{B}";
    }

    /// <summary>One molecule on one side of the equation: its formula and the ids of its atoms.</summary>
    public class ScriptMolecule
    {
        public string Formula;
        public List<string> AtomIds = new List<string>();
        public List<ScriptBond> Bonds = new List<ScriptBond>();
        public Dictionary<string, Vec2> Positions = new Dictionary<string, Vec2>();
    }

    public enum MolecularPhase { Reactants, BondsBreak, AtomsRearrange, BondsForm, Products }

    /// <summary>One moment of the animation.</summary>
    public class MolecularFrame
    {
        public MolecularPhase Phase;
        public Dictionary<string, Vec2> Positions = new Dictionary<string, Vec2>();
        /// <summary>Every bond that can be drawn now, with its opacity (0–1).</summary>
        public List<(ScriptBond Bond, double Alpha)> Bonds = new List<(ScriptBond, double)>();
    }

    public class MolecularReactionScript
    {
        public string ReactionId;
        public string Title;
        /// <summary>How the reaction gets started in reality, shown when it did not run in the lab.</summary>
        public string ConditionsNote;
        /// <summary>Element symbol of every atom id.</summary>
        public Dictionary<string, string> Elements = new Dictionary<string, string>();
        public List<ScriptMolecule> Reactants = new List<ScriptMolecule>();
        public List<ScriptMolecule> Products = new List<ScriptMolecule>();

        public const string IllustrationNote =
            "Illustration of the overall change: which bonds break and which form, with every atom kept. " +
            "It is not the mechanism: the real reaction goes through short-lived intermediates that are not shown. " +
            "Bond lengths and angles are measured gas-phase values; atom sizes and the timing are not to scale.";

        // Phase boundaries on the 0–1 timeline.
        public const double BreakStart = 0.20, RearrangeStart = 0.45, FormStart = 0.75, ProductsStart = 0.90;
        private const double Spread = 1.6;   // how far atoms drift apart while bonds are broken

        public IEnumerable<ScriptBond> ReactantBonds => Reactants.SelectMany(m => m.Bonds);
        public IEnumerable<ScriptBond> ProductBonds => Products.SelectMany(m => m.Bonds);

        /// <summary>Bonds present before and absent after (computed, not typed in).</summary>
        public List<ScriptBond> BrokenBonds => ReactantBonds.Except(ProductBonds).ToList();
        /// <summary>Bonds absent before and present after (computed, not typed in).</summary>
        public List<ScriptBond> FormedBonds => ProductBonds.Except(ReactantBonds).ToList();
        public List<ScriptBond> KeptBonds => ReactantBonds.Intersect(ProductBonds).ToList();

        /// <summary>Text such as "2 H–H, 1 O=O".</summary>
        public string Describe(IEnumerable<ScriptBond> bonds) =>
            string.Join(", ", bonds
                .Select(b => (Elements[b.A], Elements[b.B], b.Order))
                .Select(k => string.CompareOrdinal(k.Item1, k.Item2) <= 0 ? k : (k.Item2, k.Item1, k.Order))
                .GroupBy(k => k)
                .OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2)
                .Select(g => $"{g.Count()} {g.Key.Item1}{(g.Key.Order == 2 ? "=" : g.Key.Order == 3 ? "≡" : "–")}{g.Key.Item2}"));

        // ── Validation ───────────────────────────────────────────────

        /// <summary>
        /// Checks the script against itself (atoms conserved, each molecule matches its formula) and
        /// against the equation stored for the reaction (same species and coefficients). Returns an
        /// empty list when everything matches; otherwise the reasons, for the "not available" text.
        /// </summary>
        public List<string> Validate(IEnumerable<(string Formula, double Count)> equationReactants,
                                     IEnumerable<(string Formula, double Count)> equationProducts)
        {
            var problems = new List<string>();

            var before = Reactants.SelectMany(m => m.AtomIds).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var after = Products.SelectMany(m => m.AtomIds).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (!before.SequenceEqual(after)) problems.Add("atoms are not the same on both sides");
            if (before.Distinct().Count() != before.Count) problems.Add("an atom is used twice on the reactant side");
            if (after.Distinct().Count() != after.Count) problems.Add("an atom is used twice on the product side");

            foreach (var m in Reactants.Concat(Products))
            {
                if (!FormulaParser.TryCount(m.Formula, out var expected))
                {
                    problems.Add($"cannot read the formula {m.Formula}");
                    continue;
                }
                var actual = m.AtomIds.GroupBy(id => Elements.TryGetValue(id, out var e) ? e : "?")
                                      .ToDictionary(g => g.Key, g => g.Count());
                if (!SameCounts(expected, actual)) problems.Add($"the atoms drawn for {m.Formula} do not match its formula");
                foreach (var b in m.Bonds)
                    if (!m.AtomIds.Contains(b.A) || !m.AtomIds.Contains(b.B))
                        problems.Add($"bond {b} of {m.Formula} leaves the molecule");
                foreach (var id in m.AtomIds)
                    if (!m.Positions.ContainsKey(id)) problems.Add($"atom {id} of {m.Formula} has no position");
            }

            if (!SameSpecies(Reactants, equationReactants)) problems.Add("the reactants differ from the reaction's equation");
            if (!SameSpecies(Products, equationProducts)) problems.Add("the products differ from the reaction's equation");
            return problems;
        }

        private static bool SameSpecies(List<ScriptMolecule> molecules, IEnumerable<(string Formula, double Count)> equation)
        {
            if (equation == null) return false;
            var drawn = molecules.GroupBy(m => m.Formula).ToDictionary(g => g.Key, g => (double)g.Count());
            var stored = equation.GroupBy(e => e.Formula).ToDictionary(g => g.Key, g => g.Sum(e => e.Count));
            return drawn.Count == stored.Count &&
                   drawn.All(kv => stored.TryGetValue(kv.Key, out var n) && Math.Abs(n - kv.Value) < 1e-9);
        }

        private static bool SameCounts(Dictionary<string, int> a, Dictionary<string, int> b) =>
            a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var n) && n == kv.Value);

        // ── Animation ────────────────────────────────────────────────

        public static MolecularPhase PhaseAt(double t) =>
            t < BreakStart ? MolecularPhase.Reactants :
            t < RearrangeStart ? MolecularPhase.BondsBreak :
            t < FormStart ? MolecularPhase.AtomsRearrange :
            t < ProductsStart ? MolecularPhase.BondsForm : MolecularPhase.Products;

        /// <summary>Atom positions and bond opacities at time t (0 = reactants, 1 = products).</summary>
        public MolecularFrame Evaluate(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            var frame = new MolecularFrame { Phase = PhaseAt(t) };
            var start = Positions(Reactants, 1.0);
            var apart = Positions(Reactants, Spread);
            var near = Positions(Products, Spread);
            var end = Positions(Products, 1.0);

            double breakT = Ease((t - BreakStart) / (RearrangeStart - BreakStart));
            double moveT = Ease((t - RearrangeStart) / (FormStart - RearrangeStart));
            double formT = Ease((t - FormStart) / (ProductsStart - FormStart));

            foreach (var id in Elements.Keys)
            {
                Vec2 p;
                if (t < RearrangeStart) p = Vec2.Lerp(start[id], apart[id], breakT);
                else if (t < FormStart) p = Vec2.Lerp(apart[id], near[id], moveT);
                else p = Vec2.Lerp(near[id], end[id], formT);
                frame.Positions[id] = p;
            }

            var formed = new HashSet<ScriptBond>(FormedBonds);
            foreach (var b in KeptBonds) frame.Bonds.Add((b, 1.0));
            foreach (var b in BrokenBonds) frame.Bonds.Add((b, 1.0 - breakT));
            foreach (var b in formed) frame.Bonds.Add((b, formT));
            return frame;
        }

        /// <summary>Positions of every atom, with each molecule spread about its centre by a factor.</summary>
        private static Dictionary<string, Vec2> Positions(List<ScriptMolecule> molecules, double spread)
        {
            var result = new Dictionary<string, Vec2>();
            foreach (var m in molecules)
            {
                var c = new Vec2(m.Positions.Values.Average(p => p.X), m.Positions.Values.Average(p => p.Y));
                foreach (var kv in m.Positions) result[kv.Key] = c + (kv.Value - c) * spread;
            }
            return result;
        }

        private static double Ease(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);   // smoothstep
        }
    }

    /// <summary>Element counts of simple formulas such as H2O or CH3COOH (no brackets, charges or hydrates).</summary>
    public static class FormulaParser
    {
        public static bool TryCount(string formula, out Dictionary<string, int> counts)
        {
            counts = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(formula)) return false;
            int i = 0;
            while (i < formula.Length)
            {
                char c = formula[i];
                if (c < 'A' || c > 'Z') return false;
                string symbol = c.ToString();
                i++;
                if (i < formula.Length && formula[i] >= 'a' && formula[i] <= 'z') symbol += formula[i++];
                int n = 0;
                while (i < formula.Length && char.IsDigit(formula[i])) n = n * 10 + (formula[i++] - '0');
                counts[symbol] = (counts.TryGetValue(symbol, out var have) ? have : 0) + (n == 0 ? 1 : n);
            }
            return true;
        }
    }

    /// <summary>
    /// The reactions that have a molecular view. A reaction is listed only when every species has a
    /// measured structure in MolecularGeometry; others report why there is no view.
    /// </summary>
    public static class MolecularReactionCatalog
    {
        public const string HydrogenCombustionId = "rxn_308";

        public static IReadOnlyCollection<string> SupportedIds { get; } = new[] { HydrogenCombustionId };

        public static bool TryGet(string reactionId, out MolecularReactionScript script, out string reason)
        {
            script = null;
            reason = null;
            if (reactionId == HydrogenCombustionId)
            {
                script = HydrogenCombustion();
                return true;
            }
            reason = "No molecular view for this reaction yet: it is shown only where the structure of every " +
                     "substance is taken from measured data.";
            return false;
        }

        /// <summary>2 H2 + O2 → 2 H2O (g). Atoms: Ha1 Ha2 (first H2), Hb1 Hb2 (second H2), O1 O2.</summary>
        public static MolecularReactionScript HydrogenCombustion()
        {
            var s = new MolecularReactionScript
            {
                ReactionId = HydrogenCombustionId,
                Title = "Hydrogen burns in oxygen",
                // Qualitative on purpose: autoignition temperatures depend on mixture, pressure and vessel,
                // and no sourced value is stored, so none is quoted here.
                ConditionsNote =
                    "In reality a hydrogen–oxygen mixture is usually started by a spark or a flame, which can ignite it " +
                    "at room temperature. Without an ignition source it ignites by itself only when heated to its " +
                    "autoignition temperature, which depends on the mixture, the pressure and the container. Once " +
                    "started, it keeps going because it gives out heat.",
            };
            foreach (var id in new[] { "Ha1", "Ha2", "Hb1", "Hb2" }) s.Elements[id] = "H";
            s.Elements["O1"] = "O";
            s.Elements["O2"] = "O";

            // Reactants on the left: two H2 (horizontal), one O2 (vertical, O1 on top).
            s.Reactants.Add(Diatomic("H2", "Ha1", "Ha2", 1, new Vec2(-3.4, 1.3), MolecularGeometry.HH, horizontal: true));
            s.Reactants.Add(Diatomic("H2", "Hb1", "Hb2", 1, new Vec2(-3.4, -1.3), MolecularGeometry.HH, horizontal: true));
            s.Reactants.Add(Diatomic("O2", "O1", "O2", 2, new Vec2(-0.9, 0.0), MolecularGeometry.OO, horizontal: false));

            // Products on the right: each O keeps its place on top / bottom and takes one H2's atoms.
            s.Products.Add(Water("O1", "Ha1", "Ha2", new Vec2(2.9, 1.9)));
            s.Products.Add(Water("O2", "Hb1", "Hb2", new Vec2(2.9, -1.9)));
            return s;
        }

        private static ScriptMolecule Diatomic(string formula, string a, string b, int order, Vec2 centre, double length, bool horizontal)
        {
            var half = horizontal ? new Vec2(length / 2, 0) : new Vec2(0, length / 2);
            var m = new ScriptMolecule { Formula = formula };
            m.AtomIds.AddRange(new[] { a, b });
            m.Bonds.Add(new ScriptBond(a, b, order));
            m.Positions[a] = horizontal ? centre - half : centre + half;
            m.Positions[b] = horizontal ? centre + half : centre - half;
            return m;
        }

        /// <summary>H2O with the measured O–H length and H–O–H angle; the H atoms point left.</summary>
        private static ScriptMolecule Water(string o, string h1, string h2, Vec2 oxygen)
        {
            double half = MolecularGeometry.HOH / 2 * Math.PI / 180;
            var up = new Vec2(-Math.Cos(half), Math.Sin(half)) * MolecularGeometry.OH;
            var down = new Vec2(-Math.Cos(half), -Math.Sin(half)) * MolecularGeometry.OH;
            var m = new ScriptMolecule { Formula = "H2O" };
            m.AtomIds.AddRange(new[] { o, h1, h2 });
            m.Bonds.Add(new ScriptBond(o, h1));
            m.Bonds.Add(new ScriptBond(o, h2));
            m.Positions[o] = oxygen;
            m.Positions[h1] = oxygen + up;
            m.Positions[h2] = oxygen + down;
            return m;
        }
    }
}
