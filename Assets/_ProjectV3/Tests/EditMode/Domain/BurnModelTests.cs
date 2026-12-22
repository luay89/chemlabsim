// Burn bench: watch-glass geometry, combustion stoichiometry and heat, burning, flame colours.

using System.Linq;
using ChemLabSimV3.Engine.Chemistry;
using NUnit.Framework;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    public class BurnModelTests
    {
        private static BurnFuel Ethanol => BurnModel.Find("C2H5OH");

        private static BurnSession Lit(string formula, double amount, params string[] salts)
        {
            var s = new BurnSession(BurnModel.Find(formula));
            Assert.That(s.TryAddFuel(amount, out string why), Is.True, why);
            foreach (var salt in salts) Assert.That(s.TryAddSalt(salt, out why), Is.True, why);
            Assert.That(s.TryLight(out why), Is.True, why);
            return s;
        }

        // ── Level 1: the model ─────────────────────────────────────────

        [TestCase(0.05)] [TestCase(1.0)] [TestCase(10.0)]
        public void WatchGlass_DepthGivesBackTheVolume(double ml)
            => Assert.That(WatchGlass.VolumeMl(WatchGlass.DepthForMl(ml)), Is.EqualTo(ml).Within(1e-9));

        [Test]
        public void WatchGlass_FullDepthReachesTheRim()
            => Assert.That(WatchGlass.RadiusAt(WatchGlass.Depth), Is.EqualTo(WatchGlass.RimRadius).Within(1e-12));

        [TestCase("CH3OH", "2CH3OH + 3O2 → 2CO2 + 4H2O")]
        [TestCase("C2H5OH", "C2H5OH + 3O2 → 2CO2 + 3H2O")]
        [TestCase("(CH3)2CHOH", "2(CH3)2CHOH + 9O2 → 6CO2 + 8H2O")]
        [TestCase("CH3COCH3", "CH3COCH3 + 4O2 → 3CO2 + 3H2O")]
        [TestCase("C6H14", "2C6H14 + 19O2 → 12CO2 + 14H2O")]
        public void LiquidEquations(string formula, string equation)
            => Assert.That(BurnModel.Find(formula).Equation, Is.EqualTo(equation));

        [Test]
        public void EveryEquationIsBalanced()
        {
            foreach (var f in BurnModel.Fuels)
            {
                var sides = f.Equation.Split('→').Select(Atoms).ToArray();
                Assert.That(sides[0], Is.EquivalentTo(sides[1]), f.Equation);
            }
        }

        private static string[] Atoms(string side)
            => side.Split('+').Select(t => t.Trim()).SelectMany(t =>
               {
                   int d = t.TakeWhile(char.IsDigit).Count();
                   float n = d == 0 ? 1 : float.Parse(t.Substring(0, d));
                   return ConservationValidator.ParseFormula(t.Substring(d)).Select(kv => (kv.Key, Count: kv.Value * n));
               }).GroupBy(x => x.Key).Select(g => g.Key + g.Sum(x => x.Count)).ToArray();

        [Test]
        public void NetHeat_LeavesOutTheCondensationOfWater()
            => Assert.That(Ethanol.NetKjPerMol, Is.EqualTo(1366.8 - 3 * 44.0).Within(1e-9));

        [Test]
        public void BurningRates_AreInTheRangeOfSmallPoolFires()
        {
            Assert.That(Ethanol.MassFlux, Is.EqualTo(0.015).Within(1e-9));
            foreach (var f in BurnModel.Fuels.Where(f => f.IsLiquid))
                Assert.That(f.MassFlux, Is.InRange(0.010, 0.030), f.Name);
            // The easier a liquid evaporates for the heat it gets back, the faster it burns.
            Assert.That(BurnModel.Find("C6H14").MassFlux, Is.GreaterThan(BurnModel.Find("CH3COCH3").MassFlux));
            Assert.That(BurnModel.Find("CH3COCH3").MassFlux, Is.GreaterThan(Ethanol.MassFlux));
        }

        // ── Level 2: a burning session ─────────────────────────────────

        [Test]
        public void FlameGrowsWithTheAmountOfFuel()
        {
            var h = new[] { 0.05, 0.5, 1.0, 5.0, 10.0 }.Select(ml => Lit("C2H5OH", ml).State.FlameHeightM).ToArray();
            Assert.That(h, Is.Ordered.Ascending);
            Assert.That(h[2], Is.InRange(0.10, 0.17));   // 1 mL: a flame of about 13 cm
        }

        [Test]
        public void FlameShrinksAsTheFuelBurns_AndGoesOutWhenItIsGone()
        {
            var s = Lit("C2H5OH", 1.0);
            double last = s.State.FlameHeightM, expected = s.State.RemainingS;
            Assert.That(expected, Is.InRange(60, 150));
            for (int i = 0; i < 9; i++)
            {
                s.Step(expected / 10);
                Assert.That(s.State.FlameHeightM, Is.LessThan(last));
                last = s.State.FlameHeightM;
            }
            s.Step(expected);
            var end = s.State;
            Assert.That(end.Phase, Is.EqualTo(BurnPhase.BurntOut));
            Assert.That(end.Amount, Is.EqualTo(0));
            Assert.That(end.TimeS, Is.EqualTo(expected).Within(1e-6));
            double mol = 0.789 / MolarMass.Of("C2H5OH").GramsPerMole;
            Assert.That(end.BurntMol, Is.EqualTo(mol).Within(1e-9));
            Assert.That(end.HeatKj, Is.EqualTo(mol * (1366.8 - 132.0)).Within(1e-6));
            Assert.That(end.Co2G + end.H2oG, Is.EqualTo(0.789 + end.O2Mol * 31.998).Within(0.002));   // mass is conserved
        }

        [Test]
        public void HeatRateAgreesWithTheHeatGivenOut()
        {
            var s = Lit("C2H5OH", 5.0);
            double kw = s.State.HeatRateKw;
            s.Step(0.01);
            Assert.That(s.State.HeatKj / 0.01, Is.EqualTo(kw).Within(kw * 0.001));
        }

        [Test]
        public void StepSizeDoesNotChangeTheResult()
        {
            var a = Lit("CH3COCH3", 2.0); var b = Lit("CH3COCH3", 2.0);
            a.Step(30);
            for (int i = 0; i < 300; i++) b.Step(0.1);
            Assert.That(a.State.Amount, Is.EqualTo(b.State.Amount).Within(1e-9));
        }

        [Test]
        public void CoverPutsItOut_TheRestCanBeLitAgain()
        {
            var s = Lit("C2H5OH", 1.0);
            s.Step(20);
            double left = s.State.Amount, burnt = s.State.BurntMol;
            Assert.That(s.Cover(), Is.True);
            s.Step(20);
            Assert.That(s.State.Amount, Is.EqualTo(left));
            Assert.That(s.State.FlameHeightM, Is.EqualTo(0));
            Assert.That(s.TryLight(out _), Is.True);
            s.Step(1);
            Assert.That(s.State.BurntMol, Is.GreaterThan(burnt));
        }

        [Test]
        public void Refusals()
        {
            var s = new BurnSession(Ethanol);
            Assert.That(s.TryLight(out string why), Is.False);
            Assert.That(why, Does.Contain("fuel"));
            Assert.That(s.TryAddFuel(double.NaN, out _), Is.False);
            Assert.That(s.TryAddFuel(10.5, out why), Is.False);
            Assert.That(why, Does.Contain("10 mL"));
            Assert.That(s.TryAddSalt("AgCl", out _), Is.False);
            s = Lit("C2H5OH", 1.0);
            Assert.That(s.TryAddFuel(1, out why), Is.False);
            Assert.That(why, Does.Contain("Never add fuel"));
            Assert.That(Lit("Mg", 0.5).TryAddSalt("NaCl", out _), Is.False);
        }

        [Test]
        public void Magnesium_HeatFromTheOxide_NoInventedFlameNumbers()
        {
            var s = Lit("Mg", 0.5);
            Assert.That(double.IsNaN(s.State.FlameHeightM), Is.True);
            Assert.That(double.IsNaN(s.State.HeatRateKw), Is.True);
            s.Step(1000);
            Assert.That(s.State.Phase, Is.EqualTo(BurnPhase.BurntOut));
            Assert.That(s.State.HeatKj, Is.EqualTo(0.5 / 24.305 * 601.6).Within(1e-6));
        }

        // ── Flame colours ──────────────────────────────────────────────

        [TestCase("LiCl", "Li")] [TestCase("NaCl", "Na")] [TestCase("KCl", "K")] [TestCase("CaCl2", "Ca")]
        [TestCase("SrCl2", "Sr")] [TestCase("BaCl2", "Ba")] [TestCase("CuCl2", "Cu")]
        public void OneSalt_GivesItsFlameTestColour(string salt, string element)
        {
            var look = Lit("CH3OH", 1.0, salt).Look(false);
            var entry = FlameTest.Test(salt).Entry;
            Assert.That(look.Dominant, Is.EqualTo(element));
            Assert.That(look.Description, Is.EqualTo(entry.ColourName));
            Assert.That(new[] { look.R, look.G, look.B }, Is.EqualTo(new[] { entry.R, entry.G, entry.B }).Within(1e-5f));
            Assert.That(look.Tint, Is.GreaterThan(0.7f));
        }

        [Test]
        public void SodiumHidesPotassium_CobaltGlassShowsIt()
        {
            var s = Lit("CH3OH", 1.0, "KCl", "NaCl");
            Assert.That(s.Look(false).Dominant, Is.EqualTo("Na"));
            Assert.That(s.Look(false).Explanation, Does.Contain("hides"));
            Assert.That(s.Look(true).Dominant, Is.EqualTo("K"));
            Assert.That(s.Look(true).Description, Does.Contain("lilac"));
        }

        [Test]
        public void MoreSalt_ColoursTheFlameMore_AndMixesByAmount()
        {
            Assert.That(Lit("CH3OH", 1.0, "KCl", "KCl", "KCl").Look(false).Tint, Is.GreaterThan(Lit("CH3OH", 1.0, "KCl").Look(false).Tint));
            var one = Lit("CH3OH", 1.0, "CuCl2", "SrCl2").Look(false);
            var moreSr = Lit("CH3OH", 1.0, "CuCl2", "SrCl2", "SrCl2", "SrCl2").Look(false);
            Assert.That(moreSr.R, Is.GreaterThan(one.R));
            Assert.That(moreSr.G, Is.LessThan(one.G));
        }

        [Test]
        public void NoSalt_CleanFuelIsBlue_SootyFuelIsYellow()
        {
            Assert.That(Lit("CH3OH", 1).Look(false).Description, Is.EqualTo("blue"));
            Assert.That(Lit("C6H14", 1).Look(false).Description, Is.EqualTo("yellow"));
            Assert.That(Lit("CH3OH", 1).Look(false).Dominant, Is.Null);
        }

        [Test]
        public void ElementsShareTheFlameTestColours()
        {
            foreach (var symbol in new[] { "Li", "Na", "K", "Ca" })
            {
                var e = FlameTest.Entries.First(x => x.Element == symbol);
                var f = BurnModel.Find(symbol);
                Assert.That(f.ColourName, Is.EqualTo(e.ColourName));
                Assert.That(new[] { f.R, f.G, f.B }, Is.EqualTo(new[] { e.R, e.G, e.B }));
            }
        }
    }
}
