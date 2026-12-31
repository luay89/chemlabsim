// ChemLabSim v3 — why a mixture does nothing
//
// "No entry in the database" is not "no reaction". This class gives a reason only where a rule of chemistry covers every
// substance in the beaker, and otherwise says that the lab has no data:
//   • a stored reaction of these substances lacks its temperature, catalyst, medium or water
//   • ions: every pair of them is soluble (solubility rules) and none is an oxidiser next to a reducer
//   • a precipitate whose ion product stays below Ksp
//   • metals: activity series (standard potentials); lead coated by its insoluble salt, aluminium and chromium by their oxide
//   • liquids that do not mix with water (benzene 0.18 g, ethyl acetate 8.7 g per 100 mL) float; alcohols and acetone mix
//   • insoluble solids, unreactive gases, dry solids
// Sources: solubility rules, activity series and passivation as in LibreTexts General Chemistry and chemguide.co.uk;
// solvent miscibility tables of the ACS / LibreTexts.

using System;
using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Assistant;

namespace ChemLabSimV3.Engine.Chemistry
{
    public static class NoReaction
    {
        public const string NoData = "The lab has no data for this mixture. That does not mean that nothing happens, or that mixing it is safe.";
        public const string IonsStay = "All the ions stay dissolved: no solid, gas or water can form from them. The liquids only mix.";
        public const string NeedsWater = "These substances react only when they are dissolved: add water (H₂O).";
        public const string DrySolids = "Dry solids hardly react at this temperature: their particles touch only at the surface.";

        public const string GasesMix = "These gases only mix: they do not react with each other at this temperature.";
        private static readonly HashSet<string> CalmGases = new HashSet<string> { "N2", "O2", "H2", "CH4", "C2H4", "C2H2", "CO2", "He", "Ne", "Ar" };

        // A slightly soluble salt stays as it is only among these ions; others would turn it into a less soluble one.
        private static readonly Dictionary<string, HashSet<string>> CalmWith = new Dictionary<string, HashSet<string>>
        {
            { "AgCl", new HashSet<string> { "Cl-", "NO3-", "H+", "Na+", "K+", "SO4-2", "Ca+2", "Ba+2", "Mg+2" } }, { "PbCl2", new HashSet<string> { "Cl-", "NO3-", "Na+", "K+", "H+" } },
            { "PbI2", new HashSet<string> { "I-", "NO3-", "Na+", "K+" } }, { "CaSO4", new HashSet<string> { "Cl-", "NO3-", "SO4-2", "Br-", "I-", "Na+", "K+", "Mg+2" } }
        };

        // Most active first; the number is E° in volts.
        private static readonly List<(string metal, string ion, double e)> Series = new List<(string, string, double)>
        {
            ("Mg", "Mg+2", -2.37), ("Al", "Al+3", -1.66), ("Mn", "Mn+2", -1.19), ("Zn", "Zn+2", -0.76), ("Cr", "Cr+3", -0.74), ("Fe", "Fe+2", -0.45),
            ("Ni", "Ni+2", -0.26), ("Sn", "Sn+2", -0.14), ("Pb", "Pb+2", -0.13), ("Cu", "Cu+2", 0.34), ("Ag", "Ag+", 0.80)
        };
        private static readonly HashSet<string> Alkali = new HashSet<string> { "Na+", "K+", "Li+", "NH4+" };
        private static readonly HashSet<string> Oxidisers = new HashSet<string>
            { "MnO4-", "Cr2O7-2", "CrO4-2", "ClO-", "Fe+3", "Cu+2", "Ag+", "H2O2|aq", "Br2|l", "Br2|aq", "I2|s", "I2|aq", "Cl2|g", "O3|g", "MnO2|s", "NO2|g" };
        private static readonly HashSet<string> Reducers = new HashSet<string>
            { "I-", "Br-", "Fe+2", "Sn+2", "S2O3-2", "SO3-2", "S-2", "Mn+2", "SCN-", "SO2|g", "H2S|g", "H2O2|aq", "C2H5OH|l", "CH3OH|l", "CH3COCH3|l",
              "C12H22O11|s", "C6H12O6|s", "C6H8O7|aq", "C2H4|g", "C2H2|g", "NH3|aq" };
        private static readonly HashSet<string> StrongOxidisers = new HashSet<string>
            { "MnO4-", "Cr2O7-2", "ClO-", "H2O2|aq", "Br2|l", "Br2|aq", "I2|s", "I2|aq", "Cl2|g", "O3|g", "NO2|g" };
        private static readonly HashSet<string> Mixing = new HashSet<string> { "C2H5OH", "CH3OH", "CH3COCH3" };
        private static readonly HashSet<string> Floating = new HashSet<string> { "C6H6", "CH3COOC2H5", "C10H22", "C3H5(C18H35O2)3" };
        private static readonly HashSet<string> InertSolids = new HashSet<string> { "C", "S", "Si", "SiO2", "BaSO4", "TiO2", "Pt" };
        private static readonly HashSet<string> InsolubleSolids = new HashSet<string>
            { "CaCO3", "CuCO3", "CuO", "ZnO", "Fe2O3", "Fe3O4", "Cr2O3", "Al2O3", "MnO2", "Mg(OH)2", "Al(OH)3", "CaF2", "MgO", "V2O5", "I2" };
        private static readonly HashSet<string> LazyGases = new HashSet<string> { "O2", "H2", "CH4", "C2H4", "C2H2" };

        public static void Explain(MixOutcome m, IList<ReagentAmountInput> amounts, float celsius)
        {
            var reasons = m.Reasons;
            var covered = new HashSet<string> { "H2O" };
            var pool = m.Pool;
            // A substance that would break up on strong heating (CaCO3, KNO3) says nothing about the mixture.
            var blocked = m.Blocked.Where(b => m.Reagents.Count == 1 || b.Reaction.reactants.Count > 1).ToList();
            string F(string formula) => ReactionWhyAr.Unicode(formula);

            if (celsius < 100f && blocked.Count == 0 && m.Reagents.Count(f => f != "H2O") <= 1 && !m.Reagents.Contains("H2O"))
            {
                foreach (string f in m.Reagents) reasons.Add($"{F(f)} alone stays as it is: there is nothing in the beaker for it to react with.");
                m.Explained = true;
                return;
            }

            foreach (var step in blocked.OrderBy(b => b.Reaction.activationTempC).Take(2))
            {
                foreach (var c in step.Conditions.Conditions.Where(c => c.Failed))
                    if (c.Name == "Temperature") reasons.Add($"{step.Reaction.name_en}: this reaction needs about {step.Reaction.activationTempC:0} °C.");
                    else if (c.Name == "Catalyst") reasons.Add($"{step.Reaction.name_en}: this reaction needs a catalyst.");
                    else if (c.Name == "Medium") reasons.Add($"{step.Reaction.name_en}: this reaction needs another medium.");
                foreach (var c in step.Reaction.reactants) covered.Add(c.formula);
            }

            var fromBlocked = new HashSet<string>(reasons);
            bool Ion(string s) => pool.ContainsKey(s);
            var ions = pool.Keys.Where(k => k.IndexOf('|') < 0).ToList();
            var cations = ions.Where(i => NetIonicEquation.Charge(i) > 0).ToList();
            var anions = ions.Where(i => NetIonicEquation.Charge(i) < 0).ToList();
            bool strongAcid = Ion("H+"), weakAcid = pool.Keys.Any(k => k == "CH3COOH|aq" || k == "H3PO4|aq" || k == "HF|aq" || k == "C6H8O7|aq");
            bool acid = strongAcid || weakAcid, basic = Ion("OH-"), nitric = m.Reagents.Contains("HNO3");
            bool alkaliOnly = cations.All(c => Alkali.Contains(c) || c == "H+" || c == "Ca+2" || c == "Ba+2" || c == "Mg+2");
            bool oxidiser = pool.Keys.Any(k => StrongOxidisers.Contains(k) && k != "I2|s") || nitric;

            if (!m.Wet)
            {
                if (m.WouldReactInWater) { reasons.Add(NeedsWater); m.Explained = true; return; }
                if (celsius < 100f && blocked.Count == 0 && m.Reagents.All(CalmGases.Contains)) { reasons.Add(GasesMix); m.Explained = true; return; }
                bool solids = m.Reagents.All(f => pool.ContainsKey(f + "|s"));
                if (solids && celsius < 100f) { reasons.Add(DrySolids); m.Explained = true; return; }
                Nitrogen();
                Finish();
                return;
            }

            // ── Dissolved substances ──
            foreach (string f in m.TooDilute) reasons.Add($"{F(f)} does not come down: the mixture is too dilute to pass its solubility product.");
            bool redox = pool.Keys.Any(o => Oxidisers.Contains(o) && pool.Keys.Any(r => r != o && Reducers.Contains(r) && !FromOneReagent(m, o, r) && CanTake(o, r)))
                         || nitric && (Ion("Fe+2") || Ion("I-") || Ion("S2O3-2") || Ion("Sn+2"));
            bool acidTaken = acid && anions.Any(a => a != "Cl-" && a != "Br-" && a != "I-" && a != "NO3-" && a != "SO4-2" && a != "SCN-" && a != "MnO4-" && a != "Cr2O7-2" && !(a == "CH3COO-" && !strongAcid && pool.Keys.All(k => k != "H3PO4|aq" && k != "HF|aq" && k != "C6H8O7|aq")));
            bool complexing = (Ion("SCN-") || pool.ContainsKey("H3PO4|aq") || pool.ContainsKey("HF|aq") || pool.ContainsKey("C6H8O7|aq")) && !cations.All(c => Alkali.Contains(c) || c == "H+" || c == "Mg+2" && !Ion("SCN-") && !pool.ContainsKey("HF|aq"))
                              || pool.ContainsKey("NH3|aq") && !alkaliOnly;
            bool soluble = cations.All(c => anions.All(a => Soluble(c, a, m)));
            var dissolved = m.Reagents.Where(f => NetIonicEquation.IsStrongElectrolyte(f) || pool.ContainsKey(f + "|aq")).ToList();
            bool peroxide = pool.ContainsKey("H2O2|aq") && basic && (Ion("Ba+2") || Ion("Ca+2"));     // BaO2·8H2O comes down
            bool plain = !peroxide && soluble && !redox && !acidTaken && !complexing && !dissolved.Contains("Milk") && !dissolved.Contains("C18H35O2Na") && !dissolved.Contains("C20H14O4");
            if (plain && dissolved.Count > 0)
            {
                if (dissolved.Count > 1 && m.TooDilute.Count == 0) reasons.Add(IonsStay);
                else if (dissolved.Count == 1 && m.Reagents.Count == 2 && m.Reagents.Contains("H2O"))
                    reasons.Add($"The {F(dissolved[0])} solution is only diluted: no new substance forms.");
                foreach (string f in dissolved) covered.Add(f);
            }

            // ── Everything else, one by one ──
            foreach (string f in m.Reagents)
            {
                if (covered.Contains(f)) continue;
                if (pool.ContainsKey(f + "|l"))
                {
                    if (Mixing.Contains(f) && !oxidiser) Say(f, $"{F(f)} mixes completely with water. No new substance forms.");
                    else if (Floating.Contains(f) && !basic && !oxidiser) Say(f, $"{F(f)} does not mix with water: it floats on top as a layer of its own.");
                }
                else if (Series.Any(s => s.metal == f)) Metal(f);
                else if (InertSolids.Contains(f) && !oxidiser && !(basic && f != "C") && !pool.ContainsKey("HF|aq"))
                    Say(f, $"{F(f)} neither dissolves nor reacts here: it stays a solid.");
                else if (CalmWith.TryGetValue(f, out var calm))
                {
                    if (pool.Keys.All(k => k == f + "|s" || calm.Contains(k) || k == "H2|g")) Say(f, $"{F(f)} hardly dissolves in water: it stays a solid.");
                }
                else if (f == "Milk")
                {
                    if (!acid && !basic && !oxidiser && cations.All(c => c == "Na+" || c == "K+")) Say(f, "Milk only gets thinner: water does not make its protein clump together.");
                }
                else if (InsolubleSolids.Contains(f) && !acid && !basic && alkaliOnly && !pool.ContainsKey("H2O2|aq") && !pool.ContainsKey("NH3|aq") && !Ion("NH4+") && !Ion("S2O3-2") && plain)
                    Say(f, $"{F(f)} hardly dissolves in water: it stays a solid.");
                else if (LazyGases.Contains(f) && !oxidiser && !redox && !(f == "O2" && pool.Keys.Any(k => Reducers.Contains(k) || k.EndsWith("|s", StringComparison.Ordinal))) && (alkaliOnly || f != "C2H2"))
                    Say(f, $"{F(f)} hardly dissolves in water and does not react at this temperature.");
            }
            Nitrogen();
            Finish();

            void Say(string f, string text) { reasons.Add(text); covered.Add(f); }
            void Nitrogen()
            {
                foreach (string noble in new[] { "He", "Ne", "Ar" })
                    if (m.Reagents.Contains(noble)) Say(noble, $"{noble} is a noble gas: its outer electron shell is full, so it does not react.");
                if (m.Reagents.Contains("N2") && !covered.Contains("N2") && !m.Reagents.Contains("Li"))
                    Say("N2", "N₂ is held together by a triple bond and hardly reacts at this temperature.");
            }
            void Finish()
            {
                m.Explained = m.Reagents.All(covered.Contains) && reasons.Count > 0;
                if (m.Explained) return;
                reasons.RemoveAll(r => !fromBlocked.Contains(r));      // half an explanation would read as the whole
                reasons.Add(NoData);
            }

            void Metal(string f)
            {
                var me = Series.First(s => s.metal == f);
                if (pool.Keys.Any(StrongOxidisers.Contains) || Ion("Fe+3") || !plain && !acid) return;
                bool film = f == "Al" || f == "Cr";
                if (acid)
                {
                    if (nitric) { if (film) Say(f, $"{F(f)} is protected by its oxide layer, which nitric acid does not dissolve."); return; }
                    if (me.e > 0) { Say(f, $"{F(f)} stands below hydrogen in the activity series: this acid cannot dissolve it."); return; }
                    string salt = Ion("SO4-2") ? "PbSO4" : Ion("Cl-") ? "PbCl2" : Ion("Br-") ? "PbBr2" : Ion("I-") ? "PbI2" : null;
                    if (f == "Pb" && salt != null) { Say(f, $"{F(f)} is covered at once by insoluble {F(salt)}, which stops the reaction."); return; }
                    if (film) Say(f, $"{F(f)} is protected by its oxide layer, which this acid hardly dissolves in the cold.");
                    return;
                }
                if (basic)
                {
                    if (f != "Pb" && f != "Sn" && f != "Al" && f != "Zn") Say(f, $"{F(f)} does not dissolve in a base; amphoteric metals such as Al and Zn do.");
                    return;
                }
                // Salts of other metals: could this metal push one of them out?
                var others = Series.Where(s => Ion(s.ion)).ToList();
                if (others.Count == 1 && others[0].metal == f && !(f == "Cu" && Ion("Cl-")))
                {
                    Say(f, $"{F(f)} in a solution of its own salt: as many atoms dissolve as come back, so nothing changes.");
                    return;
                }
                foreach (var other in others)
                {
                    if (other.metal == f) continue;
                    if (other.e < me.e) { Say(f, $"{F(f)} is less active than {F(other.metal)}, so it cannot push it out of its salt."); return; }
                    if (film) { Say(f, $"{F(f)} is protected by its oxide layer, so the reaction does not start."); return; }
                    if (f == "Pb" && (Ion("Cl-") || Ion("SO4-2"))) { Say(f, $"{F(f)} is covered at once by insoluble {F(Ion("SO4-2") ? "PbSO4" : "PbCl2")}, which stops the reaction."); return; }
                    return;
                }
                if (alkaliOnly && !Ion("NH4+") && !pool.ContainsKey("NH3|aq") && !Ion("S2O3-2"))
                    Say(f, cations.Count == 0 ? $"{F(f)} hardly reacts with cold water."
                              : $"{F(f)} hardly reacts with cold water and is less active than the metals of these salts.");
            }
        }

        // Fe3+, Cu2+ and Ag+ take electrons only from the stronger reducers.
        private static bool CanTake(string oxidiser, string reducer)
        {
            switch (oxidiser)
            {
                case "Cu+2": return reducer == "I-" || reducer == "S2O3-2" || reducer == "SO3-2" || reducer == "S-2" || reducer == "SCN-" || reducer == "H2S|g" || reducer == "SO2|g" || reducer == "Sn+2";
                case "Fe+3": return reducer != "Br-" && reducer != "Mn+2" && reducer != "Fe+2" && !reducer.EndsWith("|l", StringComparison.Ordinal) && !reducer.EndsWith("|s", StringComparison.Ordinal);
                case "Ag+":  return reducer == "Fe+2" || reducer == "S2O3-2" || reducer == "SO3-2" || reducer == "Sn+2" || reducer == "C6H12O6|s" || reducer == "SO2|g" || reducer == "C2H2|g" || reducer == "SCN-";
                default:     return true;
            }
        }

        private static bool FromOneReagent(MixOutcome m, string a, string b)
            => m.Reagents.Any(f => Gives(f, a) && Gives(f, b)) && m.Reagents.Count(f => Gives(f, a) || Gives(f, b)) == 1;

        private static bool Gives(string formula, string species)
            => species.IndexOf('|') > 0 ? species.Substring(0, species.IndexOf('|')) == formula : NetIonicEquation.IonsOf(formula).Any(i => i.ion == species);

        /// <summary>The solubility rules: true only when this pair is known to stay dissolved here.</summary>
        private static bool Soluble(string cation, string anion, MixOutcome m)
        {
            if (cation == "H+") return true;                       // acids: looked at separately
            string solid = m.TooDilute.FirstOrDefault(f => PrecipitateModel.TryIons(f, out string c, out _, out string a, out _)
                                                          && c == NetIonicEquation.Body(cation) && a == NetIonicEquation.Body(anion));
            if (solid != null) return true;                        // below its solubility product
            if (cation == "Li+") return anion != "CO3-2" && anion != "PO4-3" && anion != "F-";
            if (Alkali.Contains(cation)) return !(cation == "NH4+" && anion == "OH-");
            switch (anion)
            {
                case "NO3-": case "MnO4-": return true;
                case "ClO-": return cation == "Ca+2" || cation == "Mg+2" || cation == "Ba+2";
                case "CH3COO-": return cation != "Ag+" && cation != "Fe+3" && cation != "Al+3";
                case "Cl-": case "Br-": return cation != "Ag+" && cation != "Pb+2";
                case "I-": return cation != "Ag+" && cation != "Pb+2" && cation != "Cu+2" && cation != "Fe+3";
                case "SO4-2": return cation != "Ba+2" && cation != "Pb+2" && cation != "Ca+2" && cation != "Ag+";
                case "OH-": return cation == "Ba+2" || cation == "Ca+2";
                case "SCN-": case "S2O3-2": return cation == "Ca+2" || cation == "Mg+2" || cation == "Ba+2" && anion == "SCN-";
                case "Cr2O7-2": return cation == "Mg+2" || cation == "Ca+2";
                default: return false;
            }
        }
    }
}
