// Faraday's law on the three electrolysis reactions; expected values worked out by hand.

using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using NUnit.Framework;
using System.Collections.Generic;

namespace ChemLabSimV3.Tests
{
    public class ElectrolysisModelTests
    {
        private static ReactionEntry Reaction(params (string formula, string state, float n)[] products)
        {
            var r = new ReactionEntry { visual_effects = new ReactionVisualEffects { electrical = true }, products = new List<ReactionChemical>() };
            foreach (var p in products) r.products.Add(new ReactionChemical { formula = p.formula, state = p.state, stoich = p.n });
            return r;
        }

        private static readonly ReactionEntry Water = Reaction(("H2", "g", 2), ("O2", "g", 1));
        private static readonly ReactionEntry Copper = Reaction(("Cu", "s", 2), ("O2", "g", 1), ("H2SO4", "aq", 2));
        private static readonly ReactionEntry Salt = Reaction(("Na", "l", 2), ("Cl2", "g", 1));

        [Test]
        public void Water_OneAmpereForTenMinutes()
        {
            // 600 C / (4 · 96485.332) = 1.55464e-3 mol → H2 3.10928e-3 mol = 76.07 mL, O2 38.03 mL
            Assert.IsTrue(ElectrolysisModel.TryState(Water, 1, 600, 600, double.NaN, out var s));
            Assert.AreEqual(76.07, s.Products[0].MilliLitres, 0.02);
            Assert.AreEqual(38.03, s.Products[1].MilliLitres, 0.02);
            Assert.IsTrue(s.Products[0].AtCathode);
            Assert.IsFalse(s.Products[1].AtCathode);
            Assert.IsFalse(s.Finished);
        }

        [Test]
        public void Copper_TwoElectronsPerAtom()
        {
            // 0.5 A for 30 min = 900 C → 900 / (2 · 96485.332) = 4.6639e-3 mol Cu = 0.2964 g
            Assert.IsTrue(ElectrolysisModel.TryState(Copper, 0.5, 1800, 900, double.NaN, out var s));
            Assert.AreEqual(2, s.Products.Count, "H2SO4 stays in the solution");
            Assert.AreEqual("Cu", s.Products[0].Formula);
            Assert.IsTrue(s.Products[0].AtCathode);
            Assert.AreEqual(0.2964, s.Products[0].Grams, 0.0005);
        }

        [Test]
        public void MoltenSalt_OneElectronPerSodium()
        {
            Assert.AreEqual(2, ElectrolysisModel.ElectronsPerReaction(Salt));
            Assert.IsTrue(ElectrolysisModel.TryState(Salt, 1, 96485.332, 96485.332, double.NaN, out var s));
            Assert.AreEqual(1.0, s.Products[0].Moles, 1e-9);
            Assert.AreEqual(0.5, s.Products[1].Moles, 1e-9);
        }

        [Test]
        public void StopsWhenTheReagentIsUsedUp()
        {
            Assert.IsTrue(ElectrolysisModel.TryState(Water, 5, 1e6, 5e6, 0.01, out var s));
            Assert.IsTrue(s.Finished);
            Assert.AreEqual(0.02, s.Products[0].Moles, 1e-12);
        }

        [Test]
        public void OtherReactionsAreNotElectrolysis()
        {
            var burning = Reaction(("O2", "g", 1));
            burning.visual_effects.electrical = false;
            Assert.IsFalse(ElectrolysisModel.TryState(burning, 1, 1, 1, double.NaN, out _));
        }

        [TestCase(-3, 0)]
        [TestCase(2.5, 2.5)]
        [TestCase(99, 10)]
        [TestCase(double.NaN, 0)]
        public void CurrentIsLimited(double typed, double expected) => Assert.AreEqual(expected, ElectrolysisModel.ClampAmps(typed));
    }

    public class NumberTextTests
    {
        [TestCase("36.5", 36.5)]
        [TestCase("٣٦٫٥", 36.5)]
        [TestCase("۱۲۰", 120)]
        [TestCase(" 801 ", 801)]
        [TestCase("0,25", 0.25)]
        [TestCase("−5", -5)]
        public void Reads(string text, double expected)
        {
            Assert.IsTrue(NumberText.TryParse(text, out double v));
            Assert.AreEqual(expected, v, 1e-9);
        }

        [TestCase("")]
        [TestCase("abc")]
        [TestCase("1.2.3")]
        [TestCase("-")]
        [TestCase(null)]
        public void Rejects(string text) => Assert.IsFalse(NumberText.TryParse(text, out _));

        [Test]
        public void KeepsToTheRange()
        {
            Assert.IsTrue(NumberText.TryParse("5000", 0, 1000, out double v));
            Assert.AreEqual(1000, v);
        }

        [Test]
        public void TypingTurnsArabicDigitsIntoAscii()
        {
            Assert.AreEqual('7', NumberText.Accept("12", 2, '٧'));
            Assert.AreEqual('.', NumberText.Accept("12", 2, '٫'));
            Assert.AreEqual('\0', NumberText.Accept("1.2", 3, '.'));
            Assert.AreEqual('\0', NumberText.Accept("12", 2, 'x'));
            Assert.AreEqual('\0', NumberText.Accept("12", 1, '-'));
        }
    }
}
