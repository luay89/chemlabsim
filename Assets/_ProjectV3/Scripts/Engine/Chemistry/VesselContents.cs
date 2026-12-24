// ChemLabSim v3 — what is in the beaker, line by line
// Before mixing: every selected reagent with its amount (A is in the beaker, the others wait).
// After mixing: the same reagents and the products, at the fraction of the reaction the live
// simulation has reached:
//   reactant   n = n₀ − f · ν ξ         product   n = f · ν ξ        (ξ from LimitingReactant)
//   concentration of a dissolved substance   c = n / V, V = total liquid volume (volumes additive)
//   mass   m = n · M
// The numbers are only given when the engine ran the reaction to completion. A reaction that ran
// partly, or that stops at an equilibrium, has an unknown extent, so its lines carry no amounts, only a note; one that did not run
// leaves the reagents as they were. A value that cannot be worked out is NaN, never a guess.

using System;
using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Data;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum ContentRole { InBeaker, Waiting, Product }

    public enum ContentsStage { BeforeMixing, NotReacted, Reacting, Finished, PartlyReacted, Equilibrium, AmountsUnknown }

    public class ContentLine
    {
        public string Formula;
        public string State;             // "s", "l", "g" or "aq"
        public ContentRole Role;
        public double Moles = double.NaN;
        public double Grams = double.NaN;
        public double Molar = double.NaN;   // dissolved substances only
    }

    public class VesselContents
    {
        /// <summary>Below this fraction of what was there, a reagent counts as used up.</summary>
        private const double Trace = 1e-6;

        public ContentsStage Stage;
        public List<ContentLine> Lines = new List<ContentLine>();
        public VolumeReading Volume = VolumeReading.Unknown("the beaker is empty");

        public static VesselContents Before(IReadOnlyList<ReagentAmountInput> amounts)
        {
            var contents = new VesselContents { Stage = ContentsStage.BeforeMixing };
            if (amounts == null || amounts.Count == 0) return contents;
            for (int i = 0; i < amounts.Count; i++)
            {
                var own = VesselVolume.Of(amounts[i]);
                contents.Lines.Add(LineFor(amounts[i], i == 0 ? ContentRole.InBeaker : ContentRole.Waiting, own));
            }
            contents.Volume = VesselVolume.Of(amounts[0]);
            return contents;
        }

        /// <param name="fraction">How far the live simulation has run, 0–1.</param>
        public static VesselContents After(ReactionEntry reaction, AmountEvaluation evaluation, bool proceeded, bool complete, double fraction)
        {
            var amounts = evaluation != null ? evaluation.Lines.Select(l => l.Input).ToList() : new List<ReagentAmountInput>();
            var contents = new VesselContents { Volume = VesselVolume.Total(amounts) };

            if (reaction == null || !proceeded)
            {
                contents.Stage = ContentsStage.NotReacted;
                foreach (var a in amounts) contents.Lines.Add(LineFor(a, ContentRole.InBeaker, contents.Volume));
                return contents;
            }

            var solved = evaluation?.Stoichiometry;
            if (!complete || StopsAtEquilibrium(reaction) || solved == null || !solved.Success)
            {
                contents.Stage = !complete ? ContentsStage.PartlyReacted
                               : StopsAtEquilibrium(reaction) ? ContentsStage.Equilibrium : ContentsStage.AmountsUnknown;
                foreach (var a in amounts)
                    contents.Lines.Add(new ContentLine { Formula = a.Formula, State = Short(a.State), Role = ContentRole.InBeaker });
                foreach (var p in reaction.products)
                    if (contents.Lines.All(l => l.Formula != p.formula))
                        contents.Lines.Add(new ContentLine { Formula = p.formula, State = p.state, Role = ContentRole.Product });
                return contents;
            }

            double f = double.IsNaN(fraction) ? 0 : Math.Max(0, Math.Min(1, fraction));
            contents.Stage = f >= 1 ? ContentsStage.Finished : ContentsStage.Reacting;

            foreach (var a in amounts)
            {
                var share = solved.Reactants.Find(r => r.Formula == a.Formula);
                if (share.Formula == null) { contents.Lines.Add(LineFor(a, ContentRole.InBeaker, contents.Volume)); continue; }
                double left = f >= 1 ? share.LeftOverMol : share.AvailableMol - f * share.UsedMol;
                if (left <= share.AvailableMol * Trace) continue;
                contents.Lines.Add(contents.Line(a.Formula, Short(a.State), ContentRole.InBeaker, left));
            }
            foreach (var p in solved.Products)
            {
                double n = f * p.TheoreticalMol;
                if (n <= 0) continue;
                // A catalyst or solvent stands on both sides: one substance, one line.
                var same = contents.Lines.Find(l => l.Formula == p.Formula && l.State == p.State);
                if (same != null) same.Moles += n;
                else contents.Lines.Add(contents.Line(p.Formula, p.State, ContentRole.Product, n));
            }
            foreach (var line in contents.Lines) contents.Derive(line);
            return contents;
        }

        /// <summary>Several reactions, or reagents that take no part: the reagents while it runs, then everything left in the beaker.</summary>
        public static VesselContents AfterMixture(MixOutcome mixture, AmountEvaluation evaluation, bool complete, double fraction)
        {
            var amounts = evaluation != null ? evaluation.Lines.Select(l => l.Input).ToList() : new List<ReagentAmountInput>();
            var contents = new VesselContents { Volume = VesselVolume.Total(amounts) };
            if (!complete || !mixture.RanToCompletion || !mixture.AmountsKnown)
            {
                contents.Stage = complete && mixture.RanToCompletion ? ContentsStage.AmountsUnknown : ContentsStage.PartlyReacted;
                foreach (var a in amounts) contents.Lines.Add(new ContentLine { Formula = a.Formula, State = Short(a.State), Role = ContentRole.InBeaker });
                foreach (var p in mixture.Steps.SelectMany(s => s.Reaction.products))
                    if (contents.Lines.All(l => l.Formula != p.formula))
                        contents.Lines.Add(new ContentLine { Formula = p.formula, State = p.state, Role = ContentRole.Product });
                return contents;
            }
            if (double.IsNaN(fraction) || fraction < 1)
            {
                contents.Stage = ContentsStage.Reacting;
                foreach (var a in amounts) contents.Lines.Add(LineFor(a, ContentRole.InBeaker, contents.Volume));
                return contents;
            }
            contents.Stage = ContentsStage.Finished;
            foreach (var p in mixture.Pool.OrderBy(p => p.Key.EndsWith("|s", StringComparison.Ordinal) ? 0 : p.Key.IndexOf('|') > 0 ? 1 : 2))
            {
                int bar = p.Key.IndexOf('|');
                if (bar < 0)
                {
                    var ion = new ContentLine { Formula = NetIonicEquation.Plain(p.Key), State = IonState, Role = ContentRole.InBeaker, Moles = p.Value };
                    if (contents.Volume.HasLiquid) ion.Molar = p.Value / (contents.Volume.Ml / 1000.0);
                    contents.Lines.Add(ion);
                    continue;
                }
                string f = p.Key.Substring(0, bar);
                contents.Lines.Add(contents.Line(f, p.Key.Substring(bar + 1), mixture.Reagents.Contains(f) ? ContentRole.InBeaker : ContentRole.Product, p.Value));
            }
            foreach (var gas in mixture.GasesFormed) contents.Lines.Add(contents.Line(gas.Key, "g", ContentRole.Product, gas.Value));
            return contents;
        }

        public const string IonState = "ion";

        /// <summary>
        /// Reactions that stop well before completion: a weak acid ionising, a slightly soluble salt, an
        /// esterification, and ammonia synthesis. How far they go is not calculated here.
        /// </summary>
        public static bool StopsAtEquilibrium(ReactionEntry r)
            => r.isReversible || r.reactionType == "Equilibrium" || r.reactionType == "Dissociation" || r.reactionType == "Esterification"
               || (r.reactants.Any(c => c.formula == "N2") && r.products.Any(c => c.formula == "NH3"));

        private ContentLine Line(string formula, string state, ContentRole role, double moles)
        {
            var line = new ContentLine { Formula = formula, State = state, Role = role, Moles = moles };
            Derive(line);
            return line;
        }

        private void Derive(ContentLine line)
        {
            var mass = MolarMass.Of(line.Formula);
            line.Grams = mass.Success ? line.Moles * mass.GramsPerMole : double.NaN;
            line.Molar = line.State == "aq" && Volume.HasLiquid ? line.Moles / (Volume.Ml / 1000.0) : double.NaN;
        }

        private static ContentLine LineFor(ReagentAmountInput a, ContentRole role, VolumeReading volume)
        {
            double n = double.NaN;
            if (AmountEvaluator.TryUnit(a.Unit, out var unit) && Quantity.TryCreate(a.Value, unit, out var quantity, out _))
            {
                var converted = QuantityConverter.ToMoles(quantity, AmountEvaluator.ToSpec(a));
                if (converted.Success) n = converted.Moles;
            }
            return new VesselContents { Volume = volume }.Line(a.Formula, Short(a.State), role, n);
        }

        private static string Short(string state)
        {
            switch (SubstanceSpec.ParseState(state))
            {
                case MatterState.Solid:   return "s";
                case MatterState.Liquid:  return "l";
                case MatterState.Gas:     return "g";
                case MatterState.Aqueous: return "aq";
                default:                  return string.Empty;
            }
        }
    }
}
