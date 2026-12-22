using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>Net ionic equations of the shipped reactions: textbook cases, and atoms and charge conserved in all.</summary>
    public class NetIonicEquationTests
    {
        private static ReactionDB db;

        [OneTimeSetUp]
        public void LoadShippedData()
            => db = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(
                Path.Combine(UnityEngine.Application.dataPath, "_Project", "DataSrc", "reactions.json")));

        private static NetIonicEquation Net(string id) => NetIonicEquation.Of(db.reactions.First(r => r.id == id));

        private static string Plain(List<IonicTerm> side)
            => string.Join(" + ", side.Select(t => (t.Count == 1 ? "" : t.Count + " ") + t.Species).OrderBy(s => s, System.StringComparer.Ordinal));

        [TestCase("rxn_001", "H+ + OH-", "H2O", "Cl-,Na+")]                          // HCl + NaOH
        [TestCase("rxn_025", "H+ + OH-", "H2O", "Na+,SO4-2")]                        // H2SO4 + 2 NaOH, divided by 2
        [TestCase("rxn_006", "Ag+ + Cl-", "AgCl", "NO3-,Na+")]                       // AgNO3 + NaCl
        [TestCase("rxn_005", "2 H+ + Zn", "H2 + Zn+2", "Cl-")]                       // Zn + HCl
        [TestCase("rxn_150", "CH3COOH + OH-", "CH3COO- + H2O", "Na+")]               // a weak acid stays whole
        [TestCase("rxn_010", "2 MnO4- + 5 H2O2 + 6 H+", "2 Mn+2 + 5 O2 + 8 H2O", "K+,SO4-2")]
        public void KnownReactions_MatchTheTextbook(string id, string left, string right, string spectators)
        {
            var net = Net(id);
            Assert.That(net.Available, Is.True, net.WhyNot);
            Assert.That(Plain(net.Left), Is.EqualTo(left));
            Assert.That(Plain(net.Right), Is.EqualTo(right));
            Assert.That(string.Join(",", net.Spectators.OrderBy(s => s, System.StringComparer.Ordinal)), Is.EqualTo(spectators));
        }

        [Test]
        public void EveryNetIonicEquation_ConservesAtomsAndCharge()
        {
            int available = 0;
            foreach (var r in db.reactions)
            {
                var net = NetIonicEquation.Of(r);
                if (!net.Available) { Assert.That(net.WhyNot, Is.Not.Empty, r.id); continue; }
                available++;
                Assert.That(Charge(net.Left), Is.EqualTo(Charge(net.Right)).Within(1e-6), $"{r.id}: charge");
                var left = Atoms(net.Left);
                var right = Atoms(net.Right);
                CollectionAssert.AreEquivalent(left.Keys, right.Keys, r.id);
                foreach (var pair in left) Assert.That(right[pair.Key], Is.EqualTo(pair.Value).Within(1e-6), $"{r.id}: {pair.Key}");
            }
            Assert.That(available, Is.GreaterThan(200));
        }

        [Test]
        public void ReactionsWithoutDissolvedIons_HaveNoNetIonicEquation()
        {
            Assert.That(Net("rxn_032").Available, Is.False);   // CH4 + O2
            Assert.That(Net("rxn_107").Available, Is.False);   // electrolysis of water
            Assert.That(Net("rxn_443").Available, Is.False);   // milk + vinegar: names, not formulas
        }

        [TestCase("rxn_001")]   // NaCl
        [TestCase("rxn_012")]   // NaAlO2
        [TestCase("rxn_019")]   // KOH
        [TestCase("rxn_105")]   // BaCl2
        public void SolutionsOfColourlessIons_AreNotTinted(string id)
            => Assert.That(db.reactions.First(r => r.id == id).visual_effects.color_change, Is.Empty);

        [Test]
        public void Charges_AreReadFromTheSpeciesName()
        {
            Assert.That(NetIonicEquation.Charge("SO4-2"), Is.EqualTo(-2));
            Assert.That(NetIonicEquation.Charge("Fe+3"), Is.EqualTo(3));
            Assert.That(NetIonicEquation.Charge("H2O"), Is.EqualTo(0));
            StringAssert.Contains("<sup>2−</sup>", NetIonicEquation.Pretty("SO4-2"));
        }

        private static double Charge(IEnumerable<IonicTerm> side) => side.Sum(t => t.Count * NetIonicEquation.Charge(t.Species));

        private static Dictionary<string, double> Atoms(IEnumerable<IonicTerm> side)
        {
            var atoms = new Dictionary<string, double>();
            foreach (var t in side)
                foreach (var pair in ConservationValidator.ParseFormula(NetIonicEquation.Body(t.Species)))
                {
                    atoms.TryGetValue(pair.Key, out double had);
                    atoms[pair.Key] = had + t.Count * pair.Value;
                }
            return atoms;
        }
    }
}
