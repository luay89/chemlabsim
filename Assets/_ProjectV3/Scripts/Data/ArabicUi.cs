// ChemLabSim v3 — the interface in Arabic (pure, no Unity types)
// Every text of the lab is written in English in the code and in the data; this class turns a
// finished English text into Arabic just before it is shown. The dictionary is
// Resources/Data/ui_ar.txt: one entry per line, English, a tab, Arabic ("\n" = a new line). "{0}", "{1}" … stand for
// a part that changes ("Activation: {0}°C"); such parts are translated on their own when they can be.
//
// A text without an entry is taken apart: lines, tags around it, a symbol in front, " · " and " | "
// separators, sentences. What is still unknown stays in English and is kept in Missing, so the
// screenshot tour can list it. Formulas, equations, numbers and units are the same in both languages.

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ChemLabSimV3.Data
{
    public class ArabicUi
    {
        private class Template
        {
            public Regex Pattern;
            public string Longest;      // a fast test before the pattern
            public string Arabic;
            public int Literal;         // letters outside the placeholders
        }

        private const int CacheLimit = 6000, MaxDepth = 6, ShortTemplate = 8;

        private readonly Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> loose = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Template> templates = new List<Template>();
        private readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> missing = new HashSet<string>(StringComparer.Ordinal);

        private static readonly Regex Placeholder = new Regex(@"\{(\d)\}", RegexOptions.CultureInvariant);
        private static readonly Regex Tag = new Regex(@"</?[a-z#][^<>]*>", RegexOptions.CultureInvariant);
        private static readonly Regex TagSplit = new Regex(@"(</?[a-z#][^<>]*>)", RegexOptions.CultureInvariant);
        private static readonly Regex Wrapped = new Regex(@"^(<([a-z]+)[^<>]*>)(.*)(</\2>)(\W*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex Marked = new Regex(@"^([^A-Za-zΔΣξ<]+)(.+)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex Bullet = new Regex(@"^([\s•⚠✓✗▸▶●–—\-]+)(.+)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex Named = new Regex(@"^([^:]{2,60})(:\s+)(.+)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex Noted = new Regex(@"^(.+?)(\s+)\(([^()]+)\)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex SentenceEnd = new Regex(@"(?<=[a-z0-9)>°⁰-₎][.!?])\s+(?=[A-Z<ΔΣ(])", RegexOptions.CultureInvariant);
        private static readonly string[] Separators = { "  ·  ", " · ", "  |  ", " | ", "  —  ", " — ", "  -  ", ", " };

        // Words that belong to chemistry notation, not to a language.
        private static readonly HashSet<string> Neutral = new HashSet<string>(StringComparer.Ordinal)
        {
            "g", "mg", "kg", "mL", "L", "mol", "mmol", "M", "mM", "K", "C", "J", "kJ", "MJ", "kW", "W", "A", "V", "atm", "kPa", "nm", "cm", "mm",
            "s", "min", "h", "pH", "pKa", "Ka", "Kb", "Kw", "Ksp", "Keq", "aq", "l", "x", "n", "m", "c", "T", "Q", "UV", "SDS", "GHS01", "GHS02", "GHS03", "GHS04", "GHS05", "GHS06", "GHS07", "GHS08", "GHS09", "g/cm³", "cm³", "pm", "eV", "u",
            "ΔH", "ΔG", "ΔS", "A:", "B", "D", "II", "III", "IV", "VI", "VII", "I"
        };

        public int Count => exact.Count + templates.Count;
        public IEnumerable<string> Missing => missing;

        public ArabicUi(string dictionary)
        {
            foreach (string raw in (dictionary ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
            {
                if (raw.Length == 0 || raw[0] == '#') continue;
                int tab = raw.IndexOf('\t');
                if (tab > 0) Add(raw.Substring(0, tab), raw.Substring(tab + 1).Trim().Replace("\\n", "\n"));
            }
            templates.Sort((a, b) => b.Literal.CompareTo(a.Literal));   // the most specific first
        }

        /// <summary>Adds one entry (names and descriptions of the reactions come from the data).</summary>
        public void Add(string english, string arabic)
        {
            english = (english ?? string.Empty).Trim();
            if (english.Length == 0 || string.IsNullOrEmpty(arabic)) return;
            if (!Placeholder.IsMatch(english)) { exact[Key(english)] = loose[Key(english)] = arabic; return; }

            string longest = string.Empty;
            int literal = 0, at = 0;
            var pattern = new StringBuilder("^");
            foreach (Match m in Placeholder.Matches(english))
            {
                Literal(english.Substring(at, m.Index - at));
                // Only the last part may run over several lines (it is taken apart itself). Any other part would
                // swallow the lines before it: "{0} formed: …" would take a whole readout for its {0}.
                bool lines = m.Index + m.Length == english.Length || english.IndexOf('\n') >= 0;
                pattern.Append("(?<p").Append(m.Groups[1].Value).Append(lines ? ">.+?)" : @">[^\n]+?)");
                at = m.Index + m.Length;
            }
            Literal(english.Substring(at));
            pattern.Append('$');
            templates.Add(new Template
            {
                Pattern = new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline),
                Longest = longest, Arabic = arabic, Literal = literal
            });

            void Literal(string text)
            {
                pattern.Append(Regex.Escape(text));
                literal += text.Length;
                if (text.Length > longest.Length) longest = text;
            }
        }

        private static readonly Regex Pair = new Regex(
            @"""(\w+?)(_?)en""\s*:\s*""((?:\\.|[^""\\])*)""\s*,\s*""\1\2ar""\s*:\s*""((?:\\.|[^""\\])*)""",
            RegexOptions.CultureInvariant);

        /// <summary>Adds every "…_en" : "…", "…_ar" : "…" pair of a data file (lessons, challenges, achievements, quiz).</summary>
        public void AddPairs(string json)
        {
            foreach (Match m in Pair.Matches(json ?? string.Empty))
                Add(Unescape(m.Groups[3].Value), Unescape(m.Groups[4].Value));
        }

        private static string Unescape(string json) => Regex.Unescape(json.Replace("\\/", "/"));

        /// <summary>Drops remembered results after entries were added.</summary>
        public void Forget()
        {
            cache.Clear();
            missing.Clear();
        }

        /// <summary>The same letters for spellings that are typed alike (أ إ آ ا, ة ه, ى ي), without diacritics: for searching.</summary>
        public static string Fold(string arabic)
        {
            var sb = new StringBuilder();
            foreach (char c in arabic ?? string.Empty)
            {
                if (c >= '\u064B' && c <= '\u0652' || c == '\u0640') continue;
                sb.Append(c == 'أ' || c == 'إ' || c == 'آ' ? 'ا' : c == 'ة' ? 'ه' : c == 'ى' ? 'ي' : char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        // The panels write H2O as H₂O or H<sub>2</sub>O; one entry serves all three.
        private static string Key(string english)
        {
            if (english.IndexOf("<su", StringComparison.Ordinal) >= 0)
                english = english.Replace("<sub>", "").Replace("</sub>", "").Replace("<sup>", "").Replace("</sup>", "");
            StringBuilder sb = null;
            for (int i = 0; i < english.Length; i++)
            {
                char c = english[i];
                if (c < '₀' || c > '₉') continue;
                sb = sb ?? new StringBuilder(english);
                sb[i] = (char)('0' + c - '₀');
            }
            return sb != null ? sb.ToString() : english;
        }

        /// <summary>The text in Arabic; the same text when there is nothing to translate.</summary>
        public string Translate(string text)
        {
            if (string.IsNullOrEmpty(text) || IsNeutral(text)) return text;
            if (cache.TryGetValue(text, out string known)) return known;
            string result = Parts(text, 0);
            if (cache.Count >= CacheLimit) cache.Clear();
            cache[text] = result;
            return result;
        }

        // ── Taking a text apart ────────────────────────────────────────

        private string Parts(string text, int depth)
        {
            if (Known(text, depth, out string result)) return result;
            if (text.IndexOf('\n') >= 0) return Join(text.Split('\n'), "\n", depth);

            var wrapped = Wrapped.Match(text);
            if (wrapped.Success && wrapped.Groups[3].Value.IndexOf("</" + wrapped.Groups[2].Value + ">", StringComparison.Ordinal) < 0)
                return wrapped.Groups[1].Value + Parts(wrapped.Groups[3].Value, depth + 1) + wrapped.Groups[4].Value + wrapped.Groups[5].Value;

            var bullet = Bullet.Match(text);   // "• ", "✓ ", "▸ " in front of a text
            if (bullet.Success) return bullet.Groups[1].Value + Parts(bullet.Groups[2].Value, depth + 1);

            string[] sentences = SentenceEnd.Split(text);
            if (sentences.Length > 1) return Join(sentences, " ", depth);

            foreach (string separator in Separators)
                if (text.IndexOf(separator, StringComparison.Ordinal) >= 0)
                {
                    var parts = text.Split(new[] { separator }, StringSplitOptions.None);
                    // A comma also stands inside sentences: only split a list whose every item is known.
                    if (separator == ", " && !Array.TrueForAll(parts, p => IsNeutral(p) || Known(p, depth, out _))) continue;
                    return Join(parts, separator == ", " ? "، " : separator, depth);
                }

            // Text with tags in the middle: translated when every piece between the tags is known.
            var pieces = TagSplit.Split(text);
            if (pieces.Length > 1 && Array.TrueForAll(pieces, p => p.Length == 0 || p[0] == '<' || IsNeutral(p) || Known(p, depth, out _)))
            {
                for (int i = 0; i < pieces.Length; i++)
                    if (pieces[i].Length > 0 && pieces[i][0] != '<' && Known(pieces[i], depth, out string piece)) pieces[i] = piece;
                return string.Concat(pieces);
            }

            var named = Named.Match(text);     // "Density: 7.9 g"
            if (named.Success && Known(named.Groups[1].Value, depth, out string name))
                return name + named.Groups[2].Value + Parts(named.Groups[3].Value, depth + 1);
            var noted = Noted.Match(text);     // "Reached  (25 °C / 20 °C)"
            if (noted.Success && Known(noted.Groups[1].Value, depth, out name))
                return name + noted.Groups[2].Value + "(" + Parts(noted.Groups[3].Value, depth + 1) + ")";

            var marked = Marked.Match(text);
            if (marked.Success) return marked.Groups[1].Value + Parts(marked.Groups[2].Value, depth + 1);

            missing.Add(text.Trim());
            return text;
        }

        private string Join(string[] parts, string with, int depth)
        {
            for (int i = 0; i < parts.Length; i++) parts[i] = Parts(parts[i], depth + 1);
            return string.Join(with, parts);
        }

        /// <summary>Neutral text, an exact entry, one with or without its final mark, or a template.</summary>
        private bool Known(string text, int depth, out string arabic)
        {
            arabic = text;
            if (IsNeutral(text)) return true;

            string core = text.Trim();
            int start = text.IndexOf(core, StringComparison.Ordinal);
            string before = text.Substring(0, start), after = text.Substring(start + core.Length);
            if (exact.TryGetValue(Key(core), out string found)) { arabic = before + found + after; return true; }

            char last = core[core.Length - 1];
            if (".:!?…".IndexOf(last) >= 0 && exact.TryGetValue(Key(core.Substring(0, core.Length - 1).TrimEnd()), out found))
            {
                arabic = before + found.TrimEnd('.', ':') + (last == '?' ? '؟' : last) + after;
                return true;
            }
            if (exact.TryGetValue(Key(core) + ".", out found)) { arabic = before + found.TrimEnd('.') + after; return true; }
            if (loose.TryGetValue(Key(core), out found)) { arabic = before + found + after; return true; }
            if (depth > MaxDepth) return false;
            if (core.Length > 2 && core[0] == ':' && Known(core.Substring(1), depth + 1, out found))   // behind a bold name
            {
                arabic = before + ":" + found + after;
                return true;
            }
            if (core.Length > 2 && core[0] == '(' && core.IndexOf(')') == core.Length - 1 && Known(core.Substring(1, core.Length - 2), depth + 1, out found))
            {
                arabic = before + "(" + found + ")" + after;
                return true;
            }

            foreach (var t in templates)
            {
                if (core.IndexOf(t.Longest, StringComparison.Ordinal) < 0) continue;
                var match = t.Pattern.Match(core);
                if (!match.Success) continue;
                // "{0} and {1}" fits half of all sentences: it counts only when its parts are known.
                if (t.Literal < ShortTemplate && !AllKnown(match, depth + 1)) continue;
                arabic = before + Placeholder.Replace(t.Arabic, m => Argument(match.Groups["p" + m.Groups[1].Value].Value, depth + 1)) + after;
                return true;
            }
            return false;
        }

        private bool AllKnown(Match match, int depth)
        {
            for (int i = 0; i < 10; i++)
            {
                var part = match.Groups["p" + i];
                if (part.Success && !Known(part.Value, depth, out _)) return false;
            }
            return true;
        }

        // A changing part is often a formula or a number; an unknown word in it is reported by Parts.
        private string Argument(string text, int depth) => Known(text, depth, out string arabic) ? arabic : Parts(text, depth);

        /// <summary>
        /// Breaks the lines without Arabic (long equations, quoted sources) at spaces after at most
        /// <paramref name="width"/> characters: in a right-to-left label a line that wraps by itself
        /// would show its end first. Tags do not count.
        /// </summary>
        public static string BreakLeftToRight(string text, int width)
        {
            if (string.IsNullOrEmpty(text) || width < 8) return text;
            string[] lines = text.Split('\n');
            for (int l = 0; l < lines.Length; l++)
            {
                string line = lines[l];
                if (line.Length <= width || HasArabicLetter(line)) continue;
                var sb = new StringBuilder(line);
                int column = 0, space = -1, sinceSpace = 0;
                bool tag = false;
                for (int i = 0; i < line.Length; i++)
                {
                    if (line[i] == '<') tag = true;
                    if (!tag)
                    {
                        column++;
                        sinceSpace++;
                        if (line[i] == ' ') { space = i; sinceSpace = 0; }
                        if (column > width && space >= 0) { sb[space] = '\n'; space = -1; column = sinceSpace; }
                    }
                    if (line[i] == '>') tag = false;
                }
                lines[l] = sb.ToString();
            }
            return string.Join("\n", lines);
        }

        private static bool HasArabicLetter(string text)
        {
            foreach (char c in text) if (c >= '\u0600' && c <= '\u06FF' || c >= '\uFB50' && c <= '\uFEFC') return true;
            return false;
        }

        /// <summary>Nothing to translate: Arabic already, or only symbols, numbers, units, formulas and equations.</summary>
        public static bool IsNeutral(string text)
        {
            string plain = Tag.Replace(text, string.Empty);
            bool letters = false;
            foreach (char c in plain)
            {
                if (c >= '\u0600' && c <= '\u06FF' || c >= '\uFB50' && c <= '\uFEFC') return true;
                letters |= c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z';
            }
            if (!letters) return true;

            foreach (string word in plain.Split(Breaks, StringSplitOptions.RemoveEmptyEntries))
            {
                string w = word.Trim('.', ':', ';', '=', '!', '?', '−', '+', '\u2009');
                if (w.Length == 0 || Neutral.Contains(w) || !HasLetter(w)) continue;
                if (!IsFormula(w) && !HazardCode.IsMatch(w)) return false;
            }
            return true;
        }

        private static readonly Regex HazardCode = new Regex(@"^H\d{3}[A-Za-z]{0,2}$", RegexOptions.CultureInvariant);   // H314, H360FD
        private static readonly char[] Breaks = { ' ', '\n', '/', '·', '→', '⇌', '←', ',', '|', '×', '*', '\u00A0', '(', ')', '[', ']', '“', '”', '"', '%', '°' };

        private static bool HasLetter(string w)
        {
            foreach (char c in w) if (c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z') return true;
            return false;
        }

        private static readonly Regex FormulaWord = new Regex(
            @"^[≈≥≤<>~=\-+−\d.,½]*(?:(?:H|He|Li|Be|B|C|N|O|F|Ne|Na|Mg|Al|Si|P|S|Cl|Ar|K|Ca|Sc|Ti|V|Cr|Mn|Fe|Co|Ni|Cu|Zn|Ga|Ge|As|Se|Br|Kr|Rb|Sr|Y|Zr|Nb|Mo|Ag|Cd|In|Sn|Sb|Te|I|Xe|Cs|Ba|Pt|Au|Hg|Pb|Bi|U)[\d₀-₉⁰-⁹⁺⁻²³¹+\-−^.]*)+$",
            RegexOptions.CultureInvariant);
        private static readonly HashSet<string> WordsLikeFormulas = new HashSet<string>(StringComparer.Ordinal)
        { "No", "In", "As", "At", "Is", "He", "On", "Of", "Us", "Why", "Pb", "Hint", "Us", "Basic", "Both", "I", "Cover" };

        private static bool IsFormula(string w)
            => FormulaWord.IsMatch(w) && !(WordsLikeFormulas.Contains(w) && w != "Pb") || Regex.IsMatch(w, @"^\d+[.,]?\d*(g|mg|mL|L|mol|mmol|M|K|J|kJ|A|V|s|min|cm|mm|nm)$");
    }
}
