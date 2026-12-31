// ChemLabSim v3 — Arabic name, observation and conditions of a reaction, built from its data
// The authored texts of the reactions are in English. In Arabic the same facts are written
// from the structured fields: the reaction type and the substances' Arabic names, the visible
// effects, and the conditions. They are shorter than the authored English texts.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChemLabSimV3.Engine.Assistant
{
    public static class ReactionTextAr
    {
        private static readonly Dictionary<string, string> Types = new Dictionary<string, string>
        {
            { "Precipitation", "ترسيب" }, { "Neutralization", "تعادل" }, { "Redox", "أكسدة واختزال" }, { "Gas Evolution", "تفاعل يطلق غازاً" },
            { "Thermal", "تفاعل حراري" }, { "Synthesis", "اتحاد" }, { "Combustion", "احتراق" }, { "Single Displacement", "إحلال بسيط" },
            { "Addition", "إضافة" }, { "Reduction", "اختزال" }, { "Oxidation", "أكسدة" }, { "Decomposition", "تفكك" },
            { "Complexation", "تكوين معقد" }, { "Substitution", "استبدال" }, { "Catalytic Decomposition", "تفكك بحفّاز" },
            { "Thermal Decomposition", "تفكك حراري" }, { "Catalytic", "تفاعل محفّز" }, { "Esterification", "أسترة" }, { "Hydrolysis", "تحلل مائي" },
            { "Electrochemistry", "تحليل كهربائي" }, { "Indicator", "تفاعل كاشف" }, { "Elimination", "حذف" }, { "Polymerization", "بلمرة" },
            { "Dissociation", "تأيّن" }, { "Equilibrium", "اتزان" }, { "Dissolving", "ذوبان" }
        };

        public static string Type(string reactionType)
            => reactionType != null && Types.TryGetValue(reactionType, out string ar) ? ar : "تفاعل";

        /// <summary>"تعادل: حمض الهيدروكلوريك + هيدروكسيد الصوديوم".</summary>
        /// <param name="nameAr">Arabic name of a formula, or null when there is none.</param>
        public static string Name(ReactionEntry r, Func<string, string> nameAr)
        {
            if (r?.reactants == null || r.reactants.Count == 0) return string.Empty;
            string type = ElectricityCondition.IsElectrolysis(r) ? "تحليل كهربائي" : Type(r.reactionType);
            return type + ": " + string.Join(" + ", r.reactants.Where(c => c != null)
                .Select(c => { string n = nameAr?.Invoke(c.formula); return string.IsNullOrEmpty(n) ? ReactionWhyAr.Unicode(c.formula) : n; }));
        }

        /// <summary>What can be seen, from the visible effects and the new products.</summary>
        public static string Observation(ReactionEntry r)
        {
            var v = r?.visual_effects;
            if (v == null) return string.Empty;
            var left = new HashSet<string>((r.reactants ?? new List<ReactionChemical>()).Select(c => c.formula));
            var products = (r.products ?? new List<ReactionChemical>()).Where(c => !left.Contains(c.formula)).ToList();
            var gases = products.Where(c => c.state == "g").Select(c => ReactionWhyAr.Unicode(c.formula)).ToList();
            var solids = products.Where(c => c.state == "s").Select(c => ReactionWhyAr.Unicode(c.formula)).ToList();
            var seen = new List<string>();

            if (ElectricityCondition.IsElectrolysis(r))
            {
                foreach (var p in products)
                {
                    if (p.formula == "H2" || p.state == "s" || p.formula == "Na")
                        seen.Add($"يتكوّن {ReactionWhyAr.Unicode(p.formula)} عند المهبط (القطب السالب)");
                    else if (p.state == "g") seen.Add($"تتصاعد فقاعات {ReactionWhyAr.Unicode(p.formula)} عند المصعد (القطب الموجب)");
                }
                return Sentences(seen);
            }
            if (v.precipitate) seen.Add(solids.Count > 0 ? $"يتكوّن راسب من {string.Join(" و", solids)}" : "يتكوّن راسب صلب");
            else if (solids.Count > 0) seen.Add($"يتكوّن {string.Join(" و", solids)} صلباً");
            if (v.gas) seen.Add(gases.Count > 0 ? $"ينطلق غاز {string.Join(" و", gases)}" : "ينطلق غاز");
            if (!string.IsNullOrEmpty(v.color_change)) seen.Add("يتغير لون المحتويات");
            if (v.glow) seen.Add("يظهر ضوء أو توهج");
            if (v.smoke) seen.Add("يتصاعد دخان");
            if (v.dissolution && !v.precipitate) seen.Add("تذوب المادة الصلبة");
            if (r.enthalpyKJPerMol < -1f || v.temperature_delta > 2f) seen.Add("ترتفع الحرارة");
            else if (r.enthalpyKJPerMol > 1f || v.temperature_delta < -2f) seen.Add("تنخفض الحرارة أو يلزم تسخين مستمر");
            return seen.Count == 0 ? "لا يظهر تغير واضح للعين." : Sentences(seen);
        }

        public static string Conditions(ReactionEntry r)
        {
            if (r == null) return string.Empty;
            var needs = new List<string>();
            if (ElectricityCondition.IsElectrolysis(r)) needs.Add("تيار كهربائي مستمر");
            if (r.activationTempC > 30f) needs.Add($"حرارة لا تقل عن {r.activationTempC.ToString("0", CultureInfo.InvariantCulture)} °C");
            if (r.requiredMedium == "Acidic") needs.Add("وسط حمضي");
            else if (r.requiredMedium == "Basic") needs.Add("وسط قاعدي");
            if (r.requiresCatalyst) needs.Add("حفّاز");
            string text = needs.Count == 0 ? "يجري في ظروف الغرفة العادية." : "يلزم: " + string.Join("، ", needs) + ".";
            if (!r.requiresCatalyst && r.catalystAllowed && r.catalystDeltaTempC > 0f)
                text += $" الحفّاز يخفض الحرارة اللازمة بمقدار {r.catalystDeltaTempC.ToString("0", CultureInfo.InvariantCulture)} °C.";
            return text;
        }

        /// <summary>Puts the Arabic texts of a reaction in the dictionary of the interface.</summary>
        /// <param name="nameAr">Arabic name of a formula, or null when there is none.</param>
        public static void AddReaction(this Data.ArabicUi ui, ReactionEntry r, Func<string, string> nameAr)
        {
            if (r == null) return;
            ui.Add(r.name_en, Name(r, nameAr));
            ui.Add(r.explanation_en, ReactionWhyAr.Explain(r));
            ui.Add(r.observation_en, Observation(r));
            ui.Add(r.condition_notes, Conditions(r));
        }

        private static string Sentences(List<string> parts) => parts.Count == 0 ? string.Empty : string.Join("، و", parts) + ".";
    }
}
