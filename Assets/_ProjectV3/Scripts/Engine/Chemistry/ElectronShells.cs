// ChemLabSim v3 — electron shells and subshells from a ground-state configuration
// Reads the text in elements.json ("[Ar]4s2 3d6"), expands the noble-gas core, and gives the
// subshells with their electrons, the electrons per shell (K, L, M …) and the orbitals of each
// subshell. Nothing is assumed about the filling order: exceptions (Cr, Cu, Pd …) are whatever
// the data says. The electron count must equal Z, or the parse fails.

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ChemLabSimV3.Engine.Chemistry
{
    public struct Subshell
    {
        public int N;            // principal quantum number
        public int L;            // 0 s, 1 p, 2 d, 3 f
        public int Electrons;

        public string Name => N.ToString() + ElectronShells.Letters[L];
        public int Capacity => 2 * (2 * L + 1);
        public int OrbitalCount => 2 * L + 1;
    }

    public static class ElectronShells
    {
        public const string Letters = "spdf";
        private const string ShellLetters = "KLMNOPQ";

        private static readonly Dictionary<string, string> Cores = new Dictionary<string, string>
        {
            { "He", "1s2" },
            { "Ne", "[He]2s2 2p6" },
            { "Ar", "[Ne]3s2 3p6" },
            { "Kr", "[Ar]3d10 4s2 4p6" },
            { "Xe", "[Kr]4d10 5s2 5p6" },
            { "Rn", "[Xe]4f14 5d10 6s2 6p6" },
        };

        private static readonly Regex Core = new Regex(@"^\s*\[([A-Z][a-z]?)\]");
        private static readonly Regex Term = new Regex(@"([1-7])([spdf])(\d{1,2})");

        /// <summary>All occupied subshells ordered by n, then l. False when the text does not describe Z electrons.</summary>
        public static bool TryParse(string configuration, int z, out List<Subshell> subshells)
        {
            subshells = new List<Subshell>();
            if (!Expand(configuration, subshells)) return false;
            subshells = subshells.OrderBy(s => s.N).ThenBy(s => s.L).ToList();
            return subshells.Sum(s => s.Electrons) == z
                && subshells.All(s => s.L < s.N && s.Electrons >= 1 && s.Electrons <= s.Capacity)
                && subshells.Select(s => s.Name).Distinct().Count() == subshells.Count;
        }

        private static bool Expand(string text, List<Subshell> into)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var core = Core.Match(text);
            if (core.Success)
            {
                if (!Cores.TryGetValue(core.Groups[1].Value, out var inner) || !Expand(inner, into)) return false;
                text = text.Substring(core.Length);
            }
            foreach (Match m in Term.Matches(text))
                into.Add(new Subshell
                {
                    N = int.Parse(m.Groups[1].Value),
                    L = Letters.IndexOf(m.Groups[2].Value[0]),
                    Electrons = int.Parse(m.Groups[3].Value),
                });
            return Term.Replace(text, string.Empty).Trim().Length == 0;   // nothing left unread
        }

        /// <summary>Electrons per shell, innermost first: iron gives 2, 8, 14, 2.</summary>
        public static int[] PerShell(IEnumerable<Subshell> subshells)
        {
            var list = subshells.ToList();
            var shells = new int[list.Count == 0 ? 0 : list.Max(s => s.N)];
            foreach (var s in list) shells[s.N - 1] += s.Electrons;
            return shells;
        }

        /// <summary>"K2 · L8 · M14 · N2"</summary>
        public static string ShellText(IEnumerable<Subshell> subshells)
            => string.Join(" · ", PerShell(subshells).Select((e, i) => ShellLetters[i].ToString() + e));

        /// <summary>
        /// The subshell shown first: the one that gives the element its block (the last one in the
        /// n + l order), e.g. 3d for iron, 2p for carbon, 3s for sodium.
        /// </summary>
        public static Subshell Characteristic(IEnumerable<Subshell> subshells)
            => subshells.OrderBy(s => s.N + s.L).ThenBy(s => s.N).Last();
    }
}
