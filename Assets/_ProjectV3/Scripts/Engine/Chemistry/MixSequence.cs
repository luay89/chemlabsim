// ChemLabSim v3 — everything that happens when one to four substances share a beaker
//
// In water a strong electrolyte is only its ions, so the mixture is kept as a pool of ions, dissolved molecules, solids and
// gases. A reaction of the database is reduced to what it really uses (its net ionic change); it can run when the pool holds
// that, whichever bottle it came from. The reactions run one after the other, the fastest or strongest first, each until its
// limiting substance is used up, and each sees what the earlier ones left:
//   1  alkali metals with acid or water          5  metals: strongest oxidiser first (E° of Ag+, Fe3+, Cu2+, H+, …)
//   2  acid + base, strong before weak              and precipitates that dissolve again in an excess
//   3  acids and bases with solids and gases     6  gases with plain water
//   4  precipitates, least soluble first;
//      then dissolved oxidisers and reducers
// A salt whose dissolving is an entry of its own is listed before all of them.
// A precipitate needs an ion product above Ksp. With ammonia as the only base, [OH−] is that of the NH3/NH4+ buffer.
// The order is a model: real mixtures react at the same time. The end is the same, because each step goes to completion.
// Not followed: equilibria that stop half-way, the shares of a mixture of weak acids, slow side reactions.
// Standard potentials: CRC Handbook of Chemistry and Physics (25 °C).

using System;
using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Data;

namespace ChemLabSimV3.Engine.Chemistry
{
    public class MixStep
    {
        public ReactionEntry Reaction;
        public LimitingReactantResult Amounts;
        public PipelineResult Conditions;
        public ReactionMedium? Medium;     // what the mixture itself is; null: as the student set it
        public bool FromTheseReagents;     // false: the same ions came from other bottles than the entry names
        public bool Dissolving;
    }

    /// <summary>A solid that formed in the beaker, and what later steps left of it.</summary>
    public class FormedSolid
    {
        public string Formula;
        public double FormedMol, LeftMol;
        public double DissolvedMol;        // of it, stays in the liquid by Ksp at 25 °C (its ions are in the pool)
        public ReactionEntry From;
    }

    public class MixOutcome
    {
        public List<string> Reagents = new List<string>();
        public List<MixStep> Steps = new List<MixStep>();
        public int Shown = -1;                                              // the step the bench plays
        public Dictionary<string, double> Pool = new Dictionary<string, double>();   // mol: "Ag+", "NH3|aq", "AgCl|s"
        public List<FormedSolid> Solids = new List<FormedSolid>();
        public Dictionary<string, double> GasesFormed = new Dictionary<string, double>();   // mol; they leave the open beaker
        public List<string> Spectators = new List<string>();                // reagents no step used
        public bool Wet;
        public bool AmountsKnown = true;
        public double Litres;

        /// <summary>Entries whose substances are all there but whose conditions are not met.</summary>
        public List<MixStep> Blocked = new List<MixStep>();
        public bool WouldReactInWater;
        public List<string> TooDilute = new List<string>();
        /// <summary>Why nothing happens (English, one sentence each); empty when something does.</summary>
        public List<string> Reasons = new List<string>();
        /// <summary>False: the lab has no data for this mixture, which is not the same as "no reaction".</summary>
        public bool Explained;

        public MixStep ShownStep => Shown >= 0 && Shown < Steps.Count ? Steps[Shown] : null;
        public double Molar(string species) => Litres > 0 && Pool.TryGetValue(species, out double n) ? n / Litres : 0;
        /// <summary>The first step is the stored reaction of exactly these reagents.</summary>
        public bool Exact;
        /// <summary>More than the one stored reaction: its own amounts no longer describe the beaker.</summary>
        public bool NeedsMixtureModel => Steps.Count > 0 && (!Exact || Steps.Count > 1);
        public bool RanToCompletion => Steps.TrueForAll(s => s.Conditions.OverallStatus == ReactionStatus.Success);
        public Dictionary<string, double> SolidsAdded = new Dictionary<string, double>();   // mol, as the student put them in

        /// <summary>Share of the solids the student added that is still solid at the end, 0..1.</summary>
        public double SolidShareLeft
        {
            get
            {
                double added = 0, left = 0;
                foreach (var s in SolidsAdded)
                {
                    added += s.Value;
                    Pool.TryGetValue(s.Key + "|s", out double now);
                    foreach (var f in Solids) if (f.Formula == s.Key) now -= f.LeftMol;
                    left += Math.Max(0, now);
                }
                return added > 0 ? Math.Min(1, left / added) : 0;
            }
        }
    }

    public class MixSequence
    {
        private const double Kb = 1.8e-5;           // NH3, 25 °C
        private const double BoilsAtC = 105;        // nothing in water gets hotter than this at 1 atm
        private const int MaxSteps = 10;
        private const double SlightlySoluble = -2.5;   // log Ksp per ion: Ag2SO4, CaSO4, PbCl2 leave most ions free to react on
        // Ksp per ion of solids that PrecipitateModel takes as insoluble: AgOH 2.0e-8 stands for Ag2O.
        private static readonly Dictionary<string, double> OtherSolids = new Dictionary<string, double> { { "Ag2O", -3.85 }, { "Ca3(C6H5O7)2", -3.5 } };

        private class Profile
        {
            public ReactionEntry Reaction;
            public Dictionary<string, double> Need, Make;
            public List<string> Present = new List<string>();   // on both sides (catalyst): must be there
            public bool InWater;                                  // needs a liquid with water
            public bool Hot;                                      // only without water
            public double Order;
            public string Signature;
        }

        private static readonly Dictionary<string, double> Potential = new Dictionary<string, double>
        {
            { "Ag+", 0.80 }, { "Fe+3", 0.77 }, { "Cu+2", 0.34 }, { "H+", 0.0 }, { "Pb+2", -0.13 }, { "Sn+2", -0.14 }, { "Ni+2", -0.26 },
            { "Fe+2", -0.45 }, { "Cr+3", -0.74 }, { "Zn+2", -0.76 }, { "Mn+2", -1.19 }, { "Al+3", -1.66 }, { "Mg+2", -2.37 }
        };
        private static readonly HashSet<string> WaterMetals = new HashSet<string> { "Na", "K", "Li", "Ca" };
        private static readonly HashSet<string> OtherMetals = new HashSet<string> { "Mg", "Al", "Mn", "Zn", "Cr", "Fe", "Ni", "Sn", "Pb", "Cu", "Ag" };
        private static readonly HashSet<string> WeakAcids = new HashSet<string> { "CH3COOH|aq", "H3PO4|aq", "HF|aq", "C6H8O7|aq" };
        private static readonly HashSet<string> AcidGases = new HashSet<string> { "CO2|g", "SO2|g", "SO3|g", "H2S|g", "NO2|g", "Cl2|g", "P2O5|s" };

        private readonly List<IGrouping<string, Profile>> groups;
        private readonly Dictionary<string, ReactionEntry> dissolving = new Dictionary<string, ReactionEntry>();

        public MixSequence(IEnumerable<ReactionEntry> reactions)
        {
            var profiles = new List<Profile>();
            foreach (var r in reactions ?? Enumerable.Empty<ReactionEntry>())
            {
                if (r?.reactants == null || r.products == null || r.reactants.Count == 0 || r.products.Count == 0) continue;
                if (IsDissolving(r))
                {
                    string f = r.reactants.First(c => c.formula != "H2O").formula;
                    if (r.reactants.Any(c => c.formula == f && c.state == "s") && !dissolving.ContainsKey(f)) dissolving[f] = r;
                    continue;
                }
                if (r.concentrated || ElectricityCondition.IsElectrolysis(r) || r.reactionType == "Dissociation" || r.reactionType == "Equilibrium") continue;
                var p = ProfileOf(r);
                if (p.Need.Count > 0) profiles.Add(p);
            }
            groups = profiles.GroupBy(p => p.Signature).ToList();
        }

        /// <summary>"KNO3(s) + H2O(l) → KNO3(aq) + H2O(l)": nothing but a change of state.</summary>
        public static bool IsDissolving(ReactionEntry r)
            => r?.reactants != null && r.products != null && r.reactants.Count == 2 && r.products.Count == 2
               && r.reactants.Any(c => c.formula == "H2O") && r.reactants.All(c => r.products.Any(p => p.formula == c.formula));

        // ── What a stored reaction really uses ─────────────────────────

        private static Profile ProfileOf(ReactionEntry r)
        {
            bool steam = r.reactants.Concat(r.products).Any(c => c.formula == "H2O" && c.state == "g");
            var p = new Profile
            {
                Reaction = r,
                Hot = steam || r.activationTempC > BoilsAtC,
                InWater = r.solvent_water > 0 || r.reactants.Any(c => c.state == "aq" || c.formula == "H2O" && c.state == "l")
            };
            bool wet = !p.Hot && r.products.Concat(r.reactants).Any(c => c.state == "aq" || c.formula == "H2O" && c.state == "l");
            p.Need = Expand(r.reactants, wet);
            p.Make = Expand(r.products, false);
            // The same substance on both sides is a catalyst: it must be there, although nothing of it is used up.
            foreach (var c in r.reactants)
                if (c.formula != "H2O" && r.products.Any(x => x.formula == c.formula && x.state == c.state))
                    p.Present.AddRange(Expand(new List<ReactionChemical> { c }, wet).Keys);
            foreach (var key in p.Need.Keys.ToList())
            {
                if (!p.Make.TryGetValue(key, out double made)) continue;
                double common = Math.Min(p.Need[key], made);
                p.Need[key] -= common;
                p.Make[key] -= common;
                if (p.Need[key] < 1e-9) { p.Need.Remove(key); if (!NetIonicEquation.IsIon(key) && !p.Present.Contains(key)) p.Present.Add(key); }
                if (p.Make[key] < 1e-9) p.Make.Remove(key);
            }
            p.Order = OrderOf(p) - 0.02 * p.Need.Count;
            // Divided by the smallest coefficient, so "2 AgNO3 + CaCl2" and "AgNO3 + NaCl" are one reaction of the same ions.
            double unit = p.Need.Count > 0 ? p.Need.Values.Min() : 1;
            p.Signature = string.Join("+", p.Need.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Value / unit:0.###}{k.Key}"))
                        + ">" + string.Join("+", p.Make.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Value / unit:0.###}{k.Key}"))
                        + (p.Hot ? "#hot" : string.Empty);
            return p;
        }

        private static Dictionary<string, double> Expand(List<ReactionChemical> side, bool solidsDissolve)
        {
            var terms = new Dictionary<string, double>();
            void Put(string key, double n) => terms[key] = (terms.TryGetValue(key, out double had) ? had : 0) + n;
            foreach (var c in side)
            {
                string f = c.formula.Trim(), state = c.state ?? string.Empty;
                if (f == "H2O" && state != "g") continue;            // the solvent
                var ions = NetIonicEquation.IonsOf(f);
                if (ions.Count > 0 && (state == "aq" || state == "s" && solidsDissolve)) foreach (var (ion, n) in ions) Put(ion, n * (double)c.stoich);
                else if (f == "NH4OH") Put("NH3|aq", c.stoich);
                else Put(f + "|" + state, c.stoich);
            }
            return terms;
        }

        private static double OrderOf(Profile p)
        {
            var need = p.Need;
            bool Has(string k) => need.ContainsKey(k);
            string metal = need.Keys.Where(k => k.EndsWith("|s", StringComparison.Ordinal)).Select(k => k.Substring(0, k.Length - 2))
                               .FirstOrDefault(f => WaterMetals.Contains(f) || OtherMetals.Contains(f));
            bool h = Has("H+"), oh = Has("OH-"), weak = need.Keys.Any(WeakAcids.Contains);
            bool solid = need.Keys.Any(k => k.EndsWith("|s", StringComparison.Ordinal));
            var r = p.Reaction;

            if (r.in_beaker) return 5.0;
            if (r.reactionType == "Indicator") return 6.5;
            if (metal != null && WaterMetals.Contains(metal)) return h || weak ? 0.0 : 0.2;
            if (metal != null)
            {
                if (oh) return 5.9;
                double best = need.Keys.Where(Potential.ContainsKey).Select(k => Potential[k]).DefaultIfEmpty(0).Max();
                if (Has("NO3-")) best = 0.1;
                // Of several metals the most active one goes first.
                double own = Potential.Where(e => NetIonicEquation.Body(e.Key) == metal).Select(e => e.Value).DefaultIfEmpty(0).Min();
                return 5 + (0.8 - best) / 2 + 0.001 * own;
            }
            if (Has("CaCO3|s") && Has("CO2|g")) return 5.0;
            if (solid && oh) return 5.5;
            if (Has("S2O3-2") && h) return 4.5;
            if (Has("ClO-") && h) return 1.2;
            if (Has("Cl-") && h && !Has("Ag+") && !Has("Pb+2")) return 4.3;     // permanganate, dichromate: slow
            if (r.reactionType != "Redox")
            {
                if (h && oh) return 1.0;
                if (h && !solid && r.reactionType != "Complexation") return Has("NH3|aq") ? 1.05 : Has("CO3-2") || Has("HCO3-") ? 1.1 : 1.2;
                if (weak && !solid) return oh ? 1.3 : Has("NH3|aq") ? 1.35 : 1.4;
                if (Has("HCO3-") && oh) return 1.5;
                if (h && solid) return 2.0;
                if (weak) return 2.2;
                if (need.Keys.Any(AcidGases.Contains) && oh) return 2.5;
                if (solid && need.Count == 1) return 2.3;                        // an oxide with water
                if (Has("NH4+") && oh) return 3.6;
            }
            else if (need.Keys.Any(AcidGases.Contains) && oh) return 2.5;
            if (need.Count == 1 && need.Keys.First().EndsWith("|g", StringComparison.Ordinal)) return 6.2;
            if (r.name_en == "Iodine and Potassium Iodide") return 4.6;                 // thiosulfate takes the iodine first
            if (r.reactionType == "Complexation") return 3.5;
            if (r.reactionType == "Precipitation")
            {
                double log = SolidLog(p);
                return log > SlightlySoluble ? 5.95 : 3 + 0.5 * (1 + Math.Max(-12, log) / 12);
            }
            return 4.0;
        }

        /// <summary>log10 Ksp per ion of the least soluble product; −12 for a solid without a Ksp.</summary>
        private static double SolidLog(Profile p)
        {
            double least = 0;
            foreach (var c in p.Reaction.products)
            {
                if (c.state != "s") continue;
                least = Math.Min(least, PrecipitateModel.TryIons(c.formula, out _, out int a, out _, out int b)
                    ? Math.Log10(PrecipitateModel.KspAt(c.formula, 25)) / (a + b)
                    : OtherSolids.TryGetValue(c.formula, out double log) ? log : -12);
            }
            return least;
        }

        // ── Running a mixture ──────────────────────────────────────────

        /// <param name="conditions">Evaluates an entry at the student's temperature, medium, catalyst, stirring.</param>
        /// <param name="exact">The stored reaction of exactly these reagents, when it runs: it is the first step and the one shown.</param>
        public MixOutcome Run(IList<ReagentAmountInput> amounts, float celsius, Func<ReactionEntry, ReactionMedium?, PipelineResult> conditions,
                              ReactionEntry exact = null, LimitingReactantResult exactAmounts = null)
        {
            var o = Fill(amounts);
            var known = new HashSet<string>(o.Reagents) { "H2O" };
            var done = new HashSet<string>();
            var used = new HashSet<string>();

            bool goOn = true;
            if (exact != null)
            {
                o.Exact = true;
                var p = ProfileOf(exact);
                done.Add(p.Signature);
                o.Shown = 0;
                o.Steps.Add(new MixStep { Reaction = exact, Amounts = exactAmounts, Conditions = conditions(exact, null), FromTheseReagents = true, Dissolving = IsDissolving(exact) });
                foreach (var c in exact.reactants) used.Add(c.formula);
                if (exactAmounts != null && exactAmounts.Success && !VesselContents.StopsAtEquilibrium(exact) && !exact.concentrated
                    && o.Wet && Available(p, o, out _) && !ElectricityCondition.IsElectrolysis(exact) && o.Steps[0].Conditions.OverallStatus == ReactionStatus.Success)
                    Apply(o, p, exactAmounts.Extent, known);
                else goOn = false;                 // how far it goes is not known, so nor is what follows
            }

            for (int i = 0; goOn && i < MaxSteps; i++)
            {
                var next = Next(o, celsius, conditions, done, known, out var evaluated, out double extent, out var medium);
                if (next == null) break;
                done.Add(next.Signature);
                foreach (string f in o.Reagents) if (Supplies(f, next, o.Wet)) used.Add(f);
                o.Steps.Add(new MixStep
                {
                    Reaction = next.Reaction, Conditions = evaluated, Medium = medium, FromTheseReagents = Named(next.Reaction, known),
                    Amounts = AmountsOf(next, o)
                });
                if (evaluated.OverallStatus != ReactionStatus.Success) break;     // how far it goes is not known
                Apply(o, next, extent, known);
            }

            int dissolved = 0;         // a salt dissolves before its ions react
            if (exact == null && o.Wet)
                foreach (string f in o.Reagents)
                    if (dissolving.TryGetValue(f, out var entry) && !o.Steps.Any(s => s.Reaction.reactants.Any(c => c.formula == f && c.state == "s"))
                        && amounts.Any(a => a.Formula == f && SubstanceSpec.ParseState(a.State) == MatterState.Solid))
                    {
                        used.Add(f);
                        double n = MolesOf(amounts.First(a => a.Formula == f), out _);
                        if (o.Pool.TryGetValue(f + "|s", out double grains)) { o.Pool.Remove(f + "|s"); Put(o, f + "|aq", grains); }   // sugar: whole molecules
                        o.Steps.Insert(dissolved++, new MixStep
                        {
                            Reaction = entry, Conditions = conditions(entry, null), Dissolving = true, FromTheseReagents = true,
                            Amounts = LimitingReactant.Calculate(entry, new Dictionary<string, double> { { f, n }, { "H2O", Math.Max(1, o.Litres * 55) } })
                        });
                    }

            o.Spectators = o.Reagents.Where(f => f != "H2O" && !used.Contains(f)).ToList();
            if (exact == null) o.Shown = PickShown(o);
            return o;
        }

        private static int PickShown(MixOutcome o)
        {
            int Find(Func<MixStep, bool> wanted) => o.Steps.FindIndex(s => wanted(s));
            int i = Find(s => !s.Dissolving && !VisibleChange.None(s.Reaction));
            if (i < 0) i = Find(s => !s.Dissolving);
            return i < 0 && o.Steps.Count > 0 ? 0 : i;
        }

        private static MixOutcome Fill(IList<ReagentAmountInput> amounts)
        {
            var o = new MixOutcome();
            foreach (var a in amounts)
            {
                var state = SubstanceSpec.ParseState(a.State);
                if (state == MatterState.Aqueous || a.Formula == "H2O" || state == MatterState.Liquid && NetIonicEquation.IsStrongElectrolyte(a.Formula)) o.Wet = true;
            }
            var volume = VesselVolume.Total(amounts);
            o.Litres = volume.HasLiquid ? volume.Ml / 1000.0 : 0.05;
            if (!volume.Known) o.AmountsKnown = false;
            foreach (var a in amounts)
            {
                string f = (a.Formula ?? string.Empty).Trim();
                if (f.Length == 0 || o.Reagents.Contains(f)) continue;
                o.Reagents.Add(f);
                if (f == "H2O") continue;
                double n = MolesOf(a, out bool ok);
                if (!ok) { o.AmountsKnown = false; n = 0.1 * o.Litres; }
                var ions = NetIonicEquation.IonsOf(f);
                var state = SubstanceSpec.ParseState(a.State);
                if (state == MatterState.Solid) o.SolidsAdded[f] = n;
                if (ions.Count > 0 && o.Wet) foreach (var (ion, count) in ions) Put(o, ion, n * count);
                else Put(o, f + "|" + (state == MatterState.Solid ? "s" : state == MatterState.Gas && !(o.Wet && f == "NH3") ? "g" : state == MatterState.Liquid ? "l" : "aq"), n);
            }
            return o;
        }

        private static double MolesOf(ReagentAmountInput a, out bool ok)
        {
            ok = false;
            if (!AmountEvaluator.TryUnit(a.Unit, out var unit) || !Quantity.TryCreate(a.Value, unit, out var quantity, out _)) return double.NaN;
            var moles = QuantityConverter.ToMoles(quantity, AmountEvaluator.ToSpec(a));
            ok = moles.Success;
            return ok ? moles.Moles : double.NaN;
        }

        private static void Put(MixOutcome o, string key, double n) => o.Pool[key] = (o.Pool.TryGetValue(key, out double had) ? had : 0) + n;

        private Profile Next(MixOutcome o, float celsius, Func<ReactionEntry, ReactionMedium?, PipelineResult> conditions, HashSet<string> done, HashSet<string> known,
                             out PipelineResult evaluated, out double extent, out ReactionMedium? medium)
        {
            // An acid or a base in the beaker decides the medium, not the switch on the panel.
            medium = o.Molar("H+") > 0 || WeakAcids.Any(a => o.Molar(a) > 0) ? ReactionMedium.Acidic
                                   : o.Molar("OH-") > 0 || o.Molar("NH3|aq") > 0 ? ReactionMedium.Basic : (ReactionMedium?)null;
            Profile best = null;
            evaluated = default;
            extent = 0;
            foreach (var group in groups)
            {
                if (done.Contains(group.Key)) continue;
                var any = group.First();
                double order = group.Min(p => p.Order);
                if (best != null && order >= best.Order) continue;
                if (!Available(any, o, out double possible)) continue;
                if (any.Hot && o.Wet) continue;
                if (any.InWater && !o.Wet) { if (group.Any(p => Named(p.Reaction, known) && p.Reaction.reactants.Count(c => c.formula != "H2O") > 1)) o.WouldReactInWater = true; continue; }
                if (Forbidden(any, o)) continue;
                if (!Precipitates(any, o, celsius)) continue;

                Profile pick = null;
                PipelineResult pickResult = default;
                foreach (var p in group.OrderBy(p => Named(p.Reaction, known) ? 0 : 1))
                {
                    var result = conditions(p.Reaction, medium);
                    if (result.OverallStatus != ReactionStatus.Fail) { pick = p; pickResult = result; break; }
                    if (Named(p.Reaction, known) && o.Blocked.All(b => b.Reaction != p.Reaction))
                        o.Blocked.Add(new MixStep { Reaction = p.Reaction, Conditions = result });
                }
                if (pick == null) continue;
                // An entry that stands for two reactions at once (Ba(OH)2 + H2SO4) is only for its own bottles.
                if (!Named(pick.Reaction, known) && pick.Need.Count >= 4 && pick.Reaction.reactionType != "Redox") continue;
                best = pick;
                best.Order = order;
                evaluated = pickResult;
                Available(pick, o, out possible);
                extent = Math.Min(possible, GasLimit(pick) * o.Litres);
            }
            return best;
        }

        /// <summary>mol/L of a gas that water takes up and turns into something at 1 atm, 25 °C (CO2 0.034; of 0.091 Cl2 a third hydrolyses).</summary>
        private static double GasLimit(Profile p)
            => p.Need.ContainsKey("CaCO3|s") && p.Need.ContainsKey("CO2|g") ? 0.009      // calcite under 1 atm of CO2
             : p.Need.Count != 1 ? double.PositiveInfinity : p.Need.ContainsKey("CO2|g") ? 0.034 : p.Need.ContainsKey("Cl2|g") ? 0.030 : double.PositiveInfinity;

        private static bool Named(ReactionEntry r, HashSet<string> known) => r.reactants.All(c => known.Contains(c.formula.Trim()));

        // The key under which the pool holds a needed species, in a state that can take part; null when it is not there.
        private static string Holder(MixOutcome o, string need)
        {
            if (Enough(need)) return need;
            int bar = need.IndexOf('|');
            if (bar < 0) return null;
            string f = need.Substring(0, bar), state = need.Substring(bar + 1);
            string[] others = state == "aq" ? o.Wet ? new[] { "l", "s", "g" } : new string[0]
                            : state == "l" && f == "Br2" || state == "s" && f == "I2" ? new[] { "aq", "l" } : new string[0];
            foreach (string s in others) if (Enough(f + "|" + s)) return f + "|" + s;
            return null;
            bool Enough(string key) => o.Pool.TryGetValue(key, out double n) && n > 1e-9;
        }

        private static bool Available(Profile p, MixOutcome o, out double extent)
        {
            extent = double.PositiveInfinity;
            foreach (string key in p.Present) if (Holder(o, key) == null) return false;
            foreach (var need in p.Need)
            {
                string key = Holder(o, need.Key);
                if (key == null) return false;
                extent = Math.Min(extent, o.Pool[key] / need.Value);
            }
            return extent > 1e-8;
        }

        /// <summary>What nitric acid, the protective coatings and leftover acid do to the simple picture.</summary>
        private static bool Forbidden(Profile p, MixOutcome o)
        {
            bool nitric = o.Reagents.Contains("HNO3");
            // Chlorine in water stands at an equilibrium with its two acids; the way back is not a second reaction.
            if (p.Make.ContainsKey("Cl2|g") && o.Reagents.Contains("Cl2")) return true;
            if (p.Need.Count == 1 && p.Need.ContainsKey("Cl2|g") && o.Molar("ClO-") > 0) return true;
            bool hydrogen = p.Make.ContainsKey("H2|g") && p.Need.ContainsKey("H+");
            if (hydrogen && nitric && !p.Need.ContainsKey("Mg|s") && !p.Need.Keys.Any(k => WaterMetals.Contains(k.Replace("|s", "")))) return true;
            if (!hydrogen && p.Need.ContainsKey("NO3-") && !nitric) return true;
            // Mg and nitric acid give hydrogen; with another acid any metal does.
            return p.Reaction.requiredMedium == "Neutral" && o.Molar("H+") > 1e-4;
        }

        private static bool Precipitates(Profile p, MixOutcome o, float celsius)
        {
            bool solid = false, comesDown = false;
            foreach (var made in p.Make.Keys)
            {
                if (!made.EndsWith("|s", StringComparison.Ordinal)) return true;   // something else drives it as well
                string f = made.Substring(0, made.Length - 2);
                if (!PrecipitateModel.TryIons(f, out string cation, out int a, out string anion, out int b)) return true;
                double c = MolarOf(o, cation), x = MolarOf(o, anion);
                if (anion == "OH" && p.Need.TryGetValue("NH3|aq", out _))
                {
                    double nh3 = o.Molar("NH3|aq"), nh4 = o.Molar("NH4+"), own = Math.Sqrt(Kb * nh3);
                    x = nh4 > own ? Kb * nh3 / nh4 : own;
                }
                if (x <= 0 || c <= 0) return true;                                // the ion is made on the way (HCO3− → CO3 2−)
                solid = true;
                if (o.Reagents.Contains(f) && !o.Pool.ContainsKey(f + "|s") && !o.SolidsAdded.ContainsKey(f)
                    && !o.Reagents.Any(r => r != f && NetIonicEquation.IonsOf(r).Any(i => NetIonicEquation.Body(i.ion) == cation || NetIonicEquation.Body(i.ion) == anion)))
                    continue;                                                     // its own clear solution stays clear
                if (Math.Pow(c, a) * Math.Pow(x, b) > PrecipitateModel.KspAt(f, celsius)) comesDown = true;
                else if (!o.TooDilute.Contains(f)) o.TooDilute.Add(f);
            }
            return !solid || comesDown;
        }

        /// <summary>mol/L of every ion with this body ("Fe", "SO4") in the pool.</summary>
        private static double MolarOf(MixOutcome o, string body)
            => o.Pool.Where(p => p.Key.IndexOf('|') < 0 && NetIonicEquation.Body(p.Key) == body).Sum(p => p.Value) / o.Litres;

        private static bool Supplies(string formula, Profile p, bool wet)
            => p.Need.Keys.Concat(p.Present).Any(k => wet && NetIonicEquation.IonsOf(formula).Any(i => i.ion == k)
                                                      || k.IndexOf('|') > 0 && k.Substring(0, k.IndexOf('|')) == formula);

        // Amounts by formula, for the panels: a bottle counts through the ions of it that are used.
        private static LimitingReactantResult AmountsOf(Profile p, MixOutcome o)
        {
            var moles = new Dictionary<string, double>();
            foreach (var c in p.Reaction.reactants)
            {
                string f = c.formula.Trim();
                if (f == "H2O") { moles[f] = o.Litres * 55; continue; }
                double n = double.PositiveInfinity;
                var ions = NetIonicEquation.IonsOf(f);
                foreach (var (ion, count) in ions)
                    if (p.Need.ContainsKey(ion) && o.Pool.TryGetValue(ion, out double have))
                    {
                        // One ion from two bottles of the same entry: in the proportion of the equation.
                        double here = count * c.stoich, all = p.Reaction.reactants.Sum(r => NetIonicEquation.IonsOf(r.formula).Where(i => i.ion == ion).Sum(i => i.n * r.stoich));
                        n = Math.Min(n, have * here / all / count);
                    }
                foreach (string s in new[] { c.state, "aq", "s", "l", "g" })
                    if (double.IsInfinity(n) && o.Pool.TryGetValue(f + "|" + s, out double whole) && whole > 1e-9) n = whole;
                if (double.IsInfinity(n))          // a catalyst's ions
                    foreach (var (ion, count) in ions) if (o.Pool.TryGetValue(ion, out double have)) n = Math.Min(n, have / count);
                moles[f] = double.IsInfinity(n) ? double.NaN : n;
            }
            return LimitingReactant.Calculate(p.Reaction, moles);
        }

        private static void Apply(MixOutcome o, Profile p, double extent, HashSet<string> known)
        {
            if (!(extent > 0) || double.IsInfinity(extent)) return;
            foreach (var need in p.Need)
            {
                string key = Holder(o, need.Key);
                if (key == null) continue;
                double before = o.Pool[key], after = before - need.Value * extent;
                if (after < 1e-6 * before) after = 0;
                if (after > 0) o.Pool[key] = after; else o.Pool.Remove(key);
                if (key.EndsWith("|s", StringComparison.Ordinal))
                {
                    double gone = before - after;
                    foreach (var s in o.Solids.Where(s => s.Formula + "|s" == key))
                    {
                        double take = Math.Min(s.LeftMol, gone);
                        s.LeftMol -= take;
                        gone -= take;
                        if (s.LeftMol < 1e-6 * s.FormedMol) s.LeftMol = 0;
                    }
                }
            }
            foreach (var made in p.Make)
            {
                double n = made.Value * extent;
                if (made.Key.EndsWith("|g", StringComparison.Ordinal))
                {
                    string gas = made.Key.Substring(0, made.Key.Length - 2);
                    o.GasesFormed[gas] = (o.GasesFormed.TryGetValue(gas, out double had) ? had : 0) + n;
                    continue;
                }
                Put(o, made.Key, n);
                if (!made.Key.EndsWith("|s", StringComparison.Ordinal)) continue;
                var solid = new FormedSolid { Formula = made.Key.Substring(0, made.Key.Length - 2), FormedMol = n, LeftMol = n, From = p.Reaction };
                o.Solids.Add(solid);
                KeepDissolved(o, solid, made.Key);
            }
            // A step of the same ions from other bottles does not make the salts its entry names.
            bool named = Named(p.Reaction, known);
            foreach (var c in p.Reaction.products)
                if (c.state != "g" && (named || !NetIonicEquation.IsStrongElectrolyte(c.formula))) known.Add(c.formula.Trim());
        }

        // A slightly soluble salt (PbCl2, CaSO4) leaves a real share of its ions in the liquid, free for the next steps.
        private static void KeepDissolved(MixOutcome o, FormedSolid s, string key)
        {
            if (!o.Wet || !PrecipitateModel.TryIons(s.Formula, out string cation, out int a, out string anion, out int b)) return;
            string plus = IonKey(cation, true), minus = IonKey(anion, false);
            if (plus == null || minus == null) return;
            double Have(string ion) => o.Pool.TryGetValue(ion, out double n) ? n : 0;
            double x = PrecipitateModel.DissolvedMol(PrecipitateModel.KspAt(s.Formula, 25), a, b, s.LeftMol, Have(plus), Have(minus), o.Litres);
            if (x < 0.02 * s.LeftMol) return;
            s.LeftMol -= x;
            s.DissolvedMol = x;
            o.Pool[key] -= x;
            Put(o, plus, a * x);
            Put(o, minus, b * x);
        }

        private static readonly string[] SaltIons = { "Ag+", "Ba+2", "Ca+2", "Pb+2", "Li+", "Mg+2", "Cl-", "Br-", "I-", "F-", "OH-", "SO4-2", "CO3-2", "PO4-3" };
        private static string IonKey(string body, bool cation)
            => SaltIons.FirstOrDefault(i => NetIonicEquation.Body(i) == body && NetIonicEquation.Charge(i) > 0 == cation);
    }
}
