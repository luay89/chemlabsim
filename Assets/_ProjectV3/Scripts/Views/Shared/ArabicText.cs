// ChemLabSim v3 — Arabic text for TextMeshPro
// ArabicText.Set(label, "التركيز 0.5 M") shapes the letters (RTLTMPro's GlyphFixer) and orders the
// line for TMP's right-to-left mode, in which characters are laid out from right to left in string order.
//
// RTLTMPro's own ordering step breaks chemistry text: "H₂O", "HCl(aq)", "−55.8" and "25.0 °C" come out
// in pieces, because ₂, ( ), − and ° are neither letters nor digits to it. Here Latin letters, digits,
// sub/superscripts and the signs attached to them form one left-to-right run:
//   • spaces and punctuation between two left-to-right characters stay inside the run ("0.5 M", "HCl + NaOH")
//   • + − ± ≈ ≥ ≤ in front of a number or formula, and % ° behind one, belong to it
//   • brackets belong to a formula they touch: HCl(aq), (NH4)2SO4
//   • everything else follows the Arabic direction, with brackets mirrored
// Rich-text tags are carried by the characters they cover, so <b>, <color> and <size> may enclose
// Arabic, formulas or both. Lines wrap normally; only a wrapped left-to-right run longer than the
// line would read out of order, so put long equations in their own label. Diacritics are dropped.

using System.Collections.Generic;
using System.Text;
using RTLTMPro;
using TMPro;

namespace ChemLabSimV3.Views
{
    public static class ArabicText
    {
        private const int Consumed = 0xFFFF;   // GlyphFixer's mark for the alef joined into a lam-alef

        /// <summary>Shows a text in a label; Arabic is shaped and set right to left, other text is left as it is.</summary>
        public static void Set(TMP_Text label, string text)
        {
            if (label == null) return;
            bool arabic = HasArabic(text);
            label.isRightToLeftText = arabic;
            label.text = arabic ? Shape(text) : text ?? string.Empty;
        }

        public static bool HasArabic(string text)
        {
            if (text == null) return false;
            foreach (char c in text)
                if (TextUtils.IsArabicCharacter(c)) return true;
            return false;
        }

        /// <summary>The string TMP needs when isRightToLeftText is on: its characters run from right to left.</summary>
        public static string Shape(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var output = new StringBuilder(text.Length + 16);
            var open = new List<string>();
            string[] lines = text.Replace("\r", string.Empty).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) output.Append('\n');
                AppendLine(lines[i], open, output);
            }
            return output.ToString();
        }

        /// <summary>The same line as the eye reads it from left to right, without tags (for tests and logs).</summary>
        public static string Visual(string line)
        {
            string shaped = Shape(line);
            var sb = new StringBuilder();
            for (int i = shaped.Length - 1; i >= 0; i--)
            {
                int start = shaped[i] == '>' ? shaped.LastIndexOf('<', i) : -1;
                if (start >= 0 && IsTag(shaped, start, out int end) && end == i) i = start;
                else sb.Append(shaped[i]);
            }
            return sb.ToString();
        }

        // ── One line ───────────────────────────────────────────────────

        private static void AppendLine(string line, List<string> open, StringBuilder output)
        {
            var chars = new StringBuilder(line.Length);
            var tags = new List<string[]>(line.Length);   // tags open at each character
            string[] current = open.ToArray();
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '<' && IsTag(line, i, out int end))
                {
                    string tag = line.Substring(i, end - i + 1);
                    if (tag[1] == '/') CloseTag(open, TagName(tag));
                    else open.Add(tag);
                    current = open.ToArray();
                    i = end;
                    continue;
                }
                if (line[i] >= '\u064B' && line[i] <= '\u0652') continue;   // diacritics
                chars.Append(line[i]);
                tags.Add(current);
            }

            int[] glyphs = ShapeLetters(chars.ToString());
            bool[] ltr = LeftToRight(chars.ToString());

            string[] active = System.Array.Empty<string>();
            for (int i = 0; i < glyphs.Length;)
            {
                int run = i + 1;
                if (ltr[i]) while (run < glyphs.Length && ltr[run]) run++;
                for (int k = 0; k < run - i; k++)
                {
                    int at = ltr[i] ? run - 1 - k : i;
                    if (glyphs[at] == Consumed) continue;
                    SwitchTags(output, active, tags[at]);
                    active = tags[at];
                    output.Append(ltr[at] ? (char)glyphs[at] : Mirror((char)glyphs[at]));
                }
                i = run;
            }
            SwitchTags(output, active, System.Array.Empty<string>());
        }

        private static int[] ShapeLetters(string chars)
        {
            var input = new FastStringBuilder(chars);
            var fixedText = new FastStringBuilder(chars.Length + 1);
            if (chars.Length > 0) GlyphFixer.Fix(input, fixedText, true, false, false);
            var glyphs = new int[chars.Length];
            for (int i = 0; i < glyphs.Length; i++)
                glyphs[i] = fixedText.Length == chars.Length ? fixedText.Get(i) : chars[i];
            return glyphs;
        }

        // ── Direction ──────────────────────────────────────────────────

        private static bool[] LeftToRight(string s)
        {
            int n = s.Length;
            var ltr = new bool[n];
            if (!HasArabic(s))   // a line of an equation: "AgNO₃ + NaCl → AgCl +"
            {
                for (int i = 0; i < n; i++) ltr[i] = true;
                return ltr;
            }
            for (int i = 0; i < n; i++) ltr[i] = IsStrongLeftToRight(s[i]);

            for (int i = n - 2; i >= 0; i--)
                if ("+-−±≈~≥≤<>".IndexOf(s[i]) >= 0 && ltr[i + 1] && (i == 0 || !ltr[i - 1])) ltr[i] = true;
            for (int i = 1; i < n; i++)
                if ("%°‰".IndexOf(s[i]) >= 0 && ltr[i - 1]) ltr[i] = true;

            // Brackets around left-to-right content that touch a formula: HCl(aq), Fe(OH)3, (NH4)2SO4.
            var stack = new Stack<int>();
            for (int i = 0; i < n; i++)
            {
                if (s[i] == '(' || s[i] == '[') { stack.Push(i); continue; }
                if ((s[i] != ')' && s[i] != ']') || stack.Count == 0) continue;
                int start = stack.Pop();
                bool touches = start > 0 && ltr[start - 1] || i + 1 < n && ltr[i + 1]
                               || start > 1 && s[start - 1] == ' ' && ltr[start - 2];   // "2.5 mL (0.06 mol)"
                bool latin = i > start + 1;
                for (int k = start + 1; k < i && latin; k++) latin = !TextUtils.IsArabicCharacter(s[k]);
                if (touches && latin) ltr[start] = ltr[i] = true;
            }

            // Neutral characters between two left-to-right ones stay in the run.
            for (int i = 0; i < n; i++)
            {
                if (ltr[i] || TextUtils.IsArabicCharacter(s[i])) continue;
                int end = i;
                while (end < n && !ltr[end] && !TextUtils.IsArabicCharacter(s[end])) end++;
                if (i > 0 && ltr[i - 1] && end < n && ltr[end])
                    for (int k = i; k < end; k++) ltr[k] = true;
                i = end - 1;
            }
            return ltr;
        }

        private static bool IsStrongLeftToRight(char c)
        {
            if (TextUtils.IsArabicCharacter(c)) return false;
            return char.IsLetterOrDigit(c)
                || c >= '\u2070' && c <= '\u209C'                    // ⁰–⁹ ⁺ ⁻ ₀–₉ …
                || c == '\u00B2' || c == '\u00B3' || c == '\u00B9'; // ² ³ ¹
        }

        private static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '«': return '»';
                case '»': return '«';
                default:  return c;
            }
        }

        // ── Rich-text tags ─────────────────────────────────────────────

        private static bool IsTag(string s, int start, out int end)
        {
            end = s.IndexOf('>', start);
            if (end <= start + 1) return false;
            char first = s[start + 1];
            if (first != '/' && first != '#' && !(first >= 'a' && first <= 'z')) return false;
            return s.IndexOf('<', start + 1, end - start - 1) < 0;
        }

        private static string TagName(string tag)
        {
            int i = tag[1] == '/' ? 2 : 1, start = i;
            if (tag[i] == '#') return "color";
            while (i < tag.Length && (char.IsLetterOrDigit(tag[i]) || tag[i] == '-')) i++;
            return tag.Substring(start, i - start);
        }

        private static void CloseTag(List<string> open, string name)
        {
            for (int i = open.Count - 1; i >= 0; i--)
                if (TagName(open[i]) == name) { open.RemoveAt(i); return; }
        }

        private static void SwitchTags(StringBuilder output, string[] from, string[] to)
        {
            if (ReferenceEquals(from, to)) return;
            int same = 0;
            while (same < from.Length && same < to.Length && from[same] == to[same]) same++;
            for (int i = from.Length - 1; i >= same; i--) output.Append("</").Append(TagName(from[i])).Append('>');
            for (int i = same; i < to.Length; i++) output.Append(to[i]);
        }
    }
}
