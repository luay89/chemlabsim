// ChemLabSim v3 — the Arabic sentences of the element card (pure, so they can be tested)
// Every number comes from ElementTable; an estimated or predicted value says so next to the number.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Views.Layout
{
    public static class ElementCardText
    {
        public static string Category(string key)
        {
            switch (key)
            {
                case "alkali_metal": return "فلز قلوي";
                case "alkaline_earth_metal": return "فلز قلوي ترابي";
                case "transition_metal": return "فلز انتقالي";
                case "post_transition_metal": return "فلز بعد انتقالي";
                case "metalloid": return "شبه فلز";
                case "other_nonmetal": return "لا فلز";
                case "halogen": return "هالوجين";
                case "noble_gas": return "غاز نبيل";
                case "lanthanide": return "لانثانيد";
                case "actinide": return "أكتينيد";
                default: return key;
            }
        }

        public static string State(ElementProperty p)
        {
            if (p == null || !p.HasValue) return "الحالة غير معروفة";
            string s = p.text == "solid" ? "صلب" : p.text == "liquid" ? "سائل" : p.text == "gas" ? "غاز" : p.text;
            return s + Certainty(p);
        }

        /// <summary>One value per line: position, mass, density, melting and boiling points, shells.</summary>
        public static string Facts(ElementRecord e, IList<Subshell> shells)
        {
            var sb = new StringBuilder();
            Line(sb, "العدد الذري", $"{e.z} (بروتونات = إلكترونات)");
            Line(sb, "الموقع", e.group > 0 ? $"الدورة {e.period}، المجموعة {e.group}" : $"الدورة {e.period}، الفئة f");
            if (e.standardAtomicWeight.status == "standard") Line(sb, "الكتلة الذرية", Num(e.standardAtomicWeight.value));
            else if (e.referenceIsotopeMass.HasValue) Line(sb, "كتلة نظير مرجعي", Num(e.referenceIsotopeMass.value) + " u");
            if (e.density.HasValue) Line(sb, "الكثافة", Num(e.density.value) + " g/cm³" + Certainty(e.density));
            if (e.meltingPoint.HasValue) Line(sb, "الانصهار", Temperature(e.meltingPoint.value) + Certainty(e.meltingPoint));
            if (e.boilingPoint.HasValue) Line(sb, "الغليان", Temperature(e.boilingPoint.value) + Certainty(e.boilingPoint));
            if (e.electronegativity.HasValue) Line(sb, "السالبية الكهربائية", Num(e.electronegativity.value));
            if (shells != null && shells.Count > 0) Line(sb, "الأغلفة", ElectronShells.ShellText(shells));
            return sb.ToString().TrimEnd();
        }

        /// <summary>"1811 K | 1538 °C | 2800 °F"</summary>
        public static string Temperature(double kelvin)
        {
            double c = kelvin - 273.15;
            string format = System.Math.Abs(c) < 100 ? "0.#" : "0";
            return string.Format(CultureInfo.InvariantCulture, "{0} K | {1} °C | {2} °F",
                                 Signed(kelvin, format), Signed(c, format), Signed(c * 1.8 + 32, format));
        }

        public static string Orbital(string name, int electrons, int capacity, double meanPm, bool hydrogen)
            => $"المدار <b>{name}</b>: في هذا المستوى الفرعي {electrons} من {capacity} إلكترونات. " +
               $"متوسط البعد عن النواة {(hydrogen ? string.Empty : "≈")}{meanPm.ToString("0", CultureInfo.InvariantCulture)} pm";

        public const string WholeAtom = "الذرة كاملة: كل نقطة موضع محتمل لإلكترون، والكثافة تعني احتمالاً أكبر.";

        public static string OrbitalNote(bool hydrogen) => hydrogen
            ? "اللونان إشارتا الدالة الموجية لا شحنتان. الشكل والحجم دقيقان لذرة الهيدروجين."
            : "اللونان إشارتا الدالة الموجية لا شحنتان. الشكل من حل ذرة الهيدروجين، والحجم تقريبي بقواعد سليتر.";

        /// <summary>The strongest visible lines, or the reason there are none.</summary>
        public static string Spectrum(ElementCardRecord card)
        {
            if (card.lines == null || card.lines.Count == 0)
                return card.HasSample ? "لا توجد خطوط مرئية للذرة المتعادلة بين الخطوط القوية في المصدر المستعمل."
                                      : "لم يُقَس طيف مرئي لهذا العنصر في المصدر المستعمل.";
            var strongest = card.lines.OrderByDescending(l => l.intensity).Take(4)
                .Select(l => $"{l.nm.ToString("0.0", CultureInfo.InvariantCulture)} nm ({EmissionSpectrum.RegionAr(l.nm)})");
            return "أقوى الخطوط: " + string.Join("، ", strongest);
        }

        public const string SpectrumNote =
            "خطوط الذرة المتعادلة المفردة عند إثارتها. شدة الرسم لوغاريتمية، والشدات تُقارن داخل العنصر الواحد فقط.";

        public static string Certainty(ElementProperty p)
        {
            switch (p.status)
            {
                case "estimated": return " (تقدير)";
                case "predicted": return " (متوقع)";
                case "reference_dependent": return " (بشروط خاصة، انظر الملاحظة أدناه)";
                default: return string.Empty;
            }
        }

        private static void Line(StringBuilder sb, string label, string value)
            => sb.Append($"<color=#9FB3C8>{label}:</color> {value}\n");

        private static string Num(double v)
            => v.ToString(System.Math.Abs(v) >= 100 ? "0.##" : "0.####", CultureInfo.InvariantCulture);

        private static string Signed(double v, string format)
            => v.ToString(format, CultureInfo.InvariantCulture).Replace('-', '−');
    }
}
