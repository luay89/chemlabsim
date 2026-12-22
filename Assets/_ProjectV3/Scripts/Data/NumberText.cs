// ChemLabSim v3 — reading a number the student typed
// Accepts Arabic-Indic (٠–٩) and Persian (۰–۹) digits, "٫" and "," as the decimal mark and a
// leading sign, so an Arabic keyboard works as well as an English one. No Unity types.

using System;
using System.Globalization;
using System.Text;

namespace ChemLabSimV3.Data
{
    public static class NumberText
    {
        /// <summary>The ASCII character a typed character stands for, or '\0' when it cannot be part of a number.</summary>
        public static char ToAscii(char c)
        {
            if (c >= '0' && c <= '9') return c;
            if (c >= '\u0660' && c <= '\u0669') return (char)('0' + (c - '\u0660'));
            if (c >= '\u06F0' && c <= '\u06F9') return (char)('0' + (c - '\u06F0'));
            if (c == '.' || c == ',' || c == '\u066B' || c == '\u060C') return '.';
            if (c == '-' || c == '\u2212') return '-';
            return '\0';
        }

        /// <summary>What to insert when a character is typed: '\0' for a character that would break the number.</summary>
        public static char Accept(string text, int at, char typed)
        {
            char c = ToAscii(typed);
            text = text ?? string.Empty;
            if (c == '.' && text.IndexOf('.') >= 0) return '\0';
            if (c == '-' && (at != 0 || text.IndexOf('-') >= 0)) return '\0';
            return c;
        }

        public static bool TryParse(string text, out double value)
        {
            value = double.NaN;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var sb = new StringBuilder(text.Length);
            foreach (char typed in text.Trim())
            {
                char c = ToAscii(typed);
                if (c == '\0') return false;
                sb.Append(c);
            }
            if (!double.TryParse(sb.ToString(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                                 CultureInfo.InvariantCulture, out double v)) return false;
            value = v;
            return true;
        }

        /// <summary>A typed number limited to a range; false when it is not a number.</summary>
        public static bool TryParse(string text, double min, double max, out double value)
        {
            if (!TryParse(text, out value)) return false;
            value = Math.Max(min, Math.Min(max, value));
            return true;
        }
    }
}
