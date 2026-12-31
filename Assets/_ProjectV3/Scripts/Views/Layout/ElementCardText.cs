// ChemLabSim v3 — the sentences of the element card in both languages (pure, so they can be tested)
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
        public static string CategoryEn(string key) => key.Replace("post_transition", "post-transition").Replace('_', ' ');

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

        public static string State(ElementProperty p, bool arabic = true)
        {
            if (p == null || !p.HasValue) return arabic ? "الحالة غير معروفة" : "state unknown";
            if (!arabic) return p.text + Certainty(p, false);
            string s = p.text == "solid" ? "صلب" : p.text == "liquid" ? "سائل" : p.text == "gas" ? "غاز" : p.text;
            return s + Certainty(p);
        }

        /// <summary>One value per line: position, mass, density, melting and boiling points, shells.</summary>
        public static string Facts(ElementRecord e, IList<Subshell> shells, bool arabic = true)
        {
            var sb = new StringBuilder();
            string Certain(ElementProperty p) => Certainty(p, arabic);
            void Add(string en, string ar, string value) => Line(sb, arabic ? ar : en, value);
            Add("Atomic number", "العدد الذري", arabic ? $"{e.z} (بروتونات = إلكترونات)" : $"{e.z} (protons = electrons)");
            Add("Position", "الموقع", arabic ? $"الدورة {e.period}، " + (e.group > 0 ? $"المجموعة {e.group}" : "الفئة f")
                                             : $"period {e.period}, " + (e.group > 0 ? $"group {e.group}" : "f-block"));
            if (e.standardAtomicWeight.status == "standard") Add("Atomic weight", "الكتلة الذرية", Num(e.standardAtomicWeight.value));
            else if (e.referenceIsotopeMass.HasValue) Add("Mass of a reference isotope", "كتلة نظير مرجعي", Num(e.referenceIsotopeMass.value) + " u");
            if (e.density.HasValue) Add("Density", "الكثافة", Num(e.density.value) + " g/cm³" + Certain(e.density));
            if (e.meltingPoint.HasValue) Add("Melts at", "الانصهار", Temperature(e.meltingPoint.value) + Certain(e.meltingPoint));
            if (e.boilingPoint.HasValue) Add("Boils at", "الغليان", Temperature(e.boilingPoint.value) + Certain(e.boilingPoint));
            if (e.electronegativity.HasValue) Add("Electronegativity", "السالبية الكهربائية", Num(e.electronegativity.value));
            if (shells != null && shells.Count > 0) Add("Shells", "الأغلفة", ElectronShells.ShellText(shells));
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

        public static string Orbital(string name, int electrons, int capacity, double meanPm, bool hydrogen, bool arabic = true)
            => !arabic
               ? $"Orbital <b>{name}</b>: this subshell holds {electrons} of {capacity} electrons. " +
                 $"Mean distance from the nucleus {(hydrogen ? string.Empty : "≈")}{meanPm.ToString("0", CultureInfo.InvariantCulture)} pm"
               : $"المدار <b>{name}</b>: في هذا المستوى الفرعي {electrons} من {capacity} إلكترونات. " +
               $"متوسط البعد عن النواة {(hydrogen ? string.Empty : "≈")}{meanPm.ToString("0", CultureInfo.InvariantCulture)} pm";

        public const string WholeAtom = "الذرة كاملة: كل نقطة موضع محتمل لإلكترون، والكثافة تعني احتمالاً أكبر.";

        public const string WholeAtomEn = "The whole atom: every dot is a possible position of an electron; denser means more likely.";

        public static string OrbitalNoteEn(bool hydrogen) => hydrogen
            ? "The two colours are the signs of the wave function, not charges. Shape and size are exact for hydrogen."
            : "The two colours are the signs of the wave function, not charges. The shape is that of hydrogen, the size an estimate by Slater's rules.";

        public static string OrbitalNote(bool hydrogen) => hydrogen
            ? "اللونان إشارتا الدالة الموجية لا شحنتان. الشكل والحجم دقيقان لذرة الهيدروجين."
            : "اللونان إشارتا الدالة الموجية لا شحنتان. الشكل من حل ذرة الهيدروجين، والحجم تقريبي بقواعد سليتر.";

        /// <summary>The strongest visible lines, or the reason there are none.</summary>
        public static string Spectrum(ElementCardRecord card, bool arabic = true)
        {
            bool none = card.lines == null || card.lines.Count == 0;
            if (none && !arabic)
                return card.HasSample ? "The source used lists no visible line among the strong lines of the neutral atom."
                                      : "The source used has no measured visible spectrum of this element.";
            if (none)
                return card.HasSample ? "لا توجد خطوط مرئية للذرة المتعادلة بين الخطوط القوية في المصدر المستعمل."
                                      : "لم يُقَس طيف مرئي لهذا العنصر في المصدر المستعمل.";
            var strongest = card.lines.OrderByDescending(l => l.intensity).Take(4)
                .Select(l => $"{l.nm.ToString("0.0", CultureInfo.InvariantCulture)} nm ({(arabic ? EmissionSpectrum.RegionAr(l.nm) : EmissionSpectrum.RegionEn(l.nm))})");
            if (!arabic) return "Strongest lines: " + string.Join(", ", strongest);
            return "أقوى الخطوط: " + string.Join("، ", strongest);
        }

        public const string SpectrumNoteEn =
            "Lines of single excited neutral atoms. They are drawn on a logarithmic scale, and strengths compare only within one element.";

        public const string SpectrumNote =
            "خطوط الذرة المتعادلة المفردة عند إثارتها. شدة الرسم لوغاريتمية، والشدات تُقارن داخل العنصر الواحد فقط.";

        public static string Certainty(ElementProperty p, bool arabic = true)
        {
            if (!arabic)
                return p.status == "estimated" || p.status == "predicted" ? $" ({p.status})"
                     : p.status == "reference_dependent" ? " (special conditions, see the note below)" : string.Empty;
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
