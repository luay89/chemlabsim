// ChemLabSim v3 — the English counterpart of ReactionWhyAr for a mix that gave no full reaction
// (why a reaction happens is written in English in the data: explanation_en).

using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Assistant
{
    public static class ReactionWhyEn
    {
        /// <summary>Why a known reaction did not start, or only ran partly, under the student's conditions.</summary>
        public static string WhyNot(ReactionEntry r, ReactionEvaluationResult result, float temperatureC, bool hasCurrent, bool hasCatalyst)
        {
            if (r == null) return string.Empty;
            var missing = new List<string>();
            if (ElectricityCondition.IsElectrolysis(r) && !hasCurrent) missing.Add("the electric current switched on, because this is an electrolysis");
            if (r.requiresCatalyst && !hasCatalyst) missing.Add("the catalyst");
            if (result.ActivationNotReached || result.LowTemperature)
                missing.Add($"at least {result.ActivationThresholdC:0} °C (it is {temperatureC:0} °C now)");
            if (result.MediumMismatch) missing.Add(r.requiredMedium == "Acidic" ? "an acidic medium" : r.requiredMedium == "Basic" ? "a basic medium" : "a neutral medium");
            if (result.LowContactQuality) missing.Add(ContactModel.HasSolidReactant(r) ? "a finer powder and more stirring" : "more stirring");
            bool partly = result.IsValid && result.Status == ReactionStatus.Partial;
            string head = partly ? "The reaction ran only partly." : "The reaction did not start under these conditions.";
            return missing.Count == 0 ? head : head + " It needs " + string.Join(", and ", missing) + ".";
        }

        /// <summary>No reaction in the database: say only that, not that nothing would happen in reality.</summary>
        public static string NoReaction(IReadOnlyList<string> reagents)
            => reagents != null && reagents.Count == 1
                ? $"The lab has no decomposition of {ReactionWhyAr.Unicode(reagents[0])} alone on record. Add a second substance."
                : "The lab's database has no reaction between these substances. That does not mean that mixing them is safe in reality.";
    }
}
