using System.Collections.Generic;
using NUnit.Framework;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>The models behind what the beaker shows: mixing, boiling, precipitate and settling.</summary>
    public class VesselVisualModelTests
    {
        // ── Mixing ────────────────────────────────────────────────────

        [Test]
        public void WaterViscosity_MatchesMeasuredValues()
        {
            Assert.That(MixingModel.WaterViscosityPaS(25), Is.EqualTo(0.89e-3).Within(0.02e-3));
            Assert.That(MixingModel.WaterViscosityPaS(80), Is.EqualTo(0.354e-3).Within(0.01e-3));
        }

        [Test]
        public void Mixing_IsFasterWhenWarmerOrStirred()
        {
            double still = MixingModel.RatePerS(0, 25);
            Assert.That(still, Is.EqualTo(MixingModel.StillRatePerS).Within(1e-9));
            Assert.That(MixingModel.RatePerS(0, 80), Is.GreaterThan(2.5 * still));
            Assert.That(MixingModel.RatePerS(1, 25), Is.GreaterThan(5 * still));
            Assert.That(MixingModel.RatePerS(double.NaN, double.NaN), Is.EqualTo(still).Within(1e-9));
        }

        [Test]
        public void Uniformity_GoesFromZeroToOne()
        {
            Assert.That(MixingModel.Uniformity(0), Is.EqualTo(0));
            Assert.That(MixingModel.Uniformity(3), Is.EqualTo(0.95).Within(0.001));
            Assert.That(MixingModel.Uniformity(double.NaN), Is.EqualTo(0));
        }

        // ── Boiling ───────────────────────────────────────────────────

        private static ChemicalMaterial Water() => new ChemicalMaterial
        {
            formula = "H2O", state = "liquid", densityGPerMl = 0.997f,
            thermal = new MaterialThermalData { available = true, boilingPointC = 99.97f, enthalpyVaporizationJPerG = 2256.5f }
        };

        private static BoilingPoint Bp(string formula, MatterState state)
            => BoilingModel.Of(formula, state, new ChemicalMaterial { formula = formula, densityGPerMl = 0.79f }, Water());

        [TestCase("CH3OH", MatterState.Liquid, 64.7, "CH3OH")]
        [TestCase("CH3COCH3", MatterState.Liquid, 56.1, "CH3COCH3")]
        [TestCase("Br2", MatterState.Liquid, 58.8, "Br2")]
        [TestCase("NaCl", MatterState.Aqueous, 99.97, "H2O")]
        [TestCase("NaClO", MatterState.Liquid, 99.97, "H2O")]
        public void BoilingPoint_BelongsToTheSolvent(string formula, MatterState state, double celsius, string solvent)
        {
            var bp = Bp(formula, state);
            Assert.That(bp.Known, Is.True, bp.Basis);
            Assert.That(bp.Celsius, Is.EqualTo(celsius).Within(0.01));
            Assert.That(bp.Solvent, Is.EqualTo(solvent));
        }

        [Test]
        public void BoilingPoint_IsUnknownWithoutData()
        {
            var bp = Bp("C3H5(OH)3", MatterState.Liquid);
            Assert.That(bp.Known, Is.False);
            Assert.That(bp.Basis, Does.Contain("no boiling point"));
            Assert.That(BoilingModel.Look(bp, 500).Boil, Is.EqualTo(0));
            Assert.That(Bp("Zn", MatterState.Solid).Known, Is.False);
        }

        [Test]
        public void Mixture_UsesTheHighestBoilingPoint_AndSaysSo()
        {
            var bp = BoilingModel.OfMixture(new[] { Bp("CH3OH", MatterState.Liquid), Bp("HCl", MatterState.Aqueous) });
            Assert.That(bp.Celsius, Is.EqualTo(99.97).Within(0.01));
            Assert.That(bp.Basis, Does.Contain("mixture"));
            Assert.That(BoilingModel.BoiledOffMl(bp, 200, 1), Is.EqualTo(0));

            var solutions = BoilingModel.OfMixture(new[] { Bp("HCl", MatterState.Aqueous), Bp("NaOH", MatterState.Aqueous) });
            Assert.That(solutions.Basis, Does.Not.Contain("mixture"));
            Assert.That(BoilingModel.OfMixture(new List<BoilingPoint>()).Known, Is.False);
        }

        private static BoilingPoint Bp(string formula, MatterState state, double ml, double density)
        {
            var bp = BoilingModel.Of(formula, state, new ChemicalMaterial { formula = formula, densityGPerMl = (float)density }, Water());
            bp.Moles = BoilingModel.MolesIn(bp, ml);
            return bp;
        }

        [TestCase("NaHCO3", true)]
        [TestCase("K2CO3", true)]
        [TestCase("(NH4)2SO4", true)]
        [TestCase("Cu(NO3)2", true)]
        [TestCase("Zn", false)]
        [TestCase("Na", false)]
        [TestCase("CaCO3", false)]
        [TestCase("Ni", false)]
        public void SolubleByRule_CoversOnlyTheGeneralRule(string formula, bool soluble)
            => Assert.That(PrecipitateModel.SolubleByRule(formula), Is.EqualTo(soluble));

        [Test]
        public void MethanolWithALittleWater_BoilsSlightlyAboveMethanol()
        {
            var bp = BoilingModel.OfMixture(new[] { Bp("CH3OH", MatterState.Liquid, 40, 0.791), Bp("H2O", MatterState.Aqueous, 5, 1) });
            // Mole fraction of methanol 0.78: measured about 69 °C.
            Assert.That(bp.Celsius, Is.EqualTo(69).Within(2.5));
            Assert.That(bp.Basis, Does.Contain("estimated"));
        }

        [Test]
        public void BenzeneAndWater_BoilBelowBoth()
        {
            var bp = BoilingModel.OfMixture(new[] { Bp("C6H6", MatterState.Liquid, 20, 0.877), Bp("H2O", MatterState.Aqueous, 20, 1) });
            Assert.That(bp.Celsius, Is.EqualTo(69.3).Within(2.5));   // measured heteroazeotrope: 69.3 °C
        }

        [Test]
        public void LiquidTemperature_StopsAtTheBoilingPoint()
        {
            var water = Bp("NaCl", MatterState.Aqueous);
            Assert.That(BoilingModel.LiquidTemperatureC(water, 120), Is.EqualTo(99.97).Within(0.01));
            Assert.That(BoilingModel.LiquidTemperatureC(water, 60), Is.EqualTo(60));
            Assert.That(BoilingModel.LiquidTemperatureC(BoilingPoint.Unknown("x"), 300), Is.EqualTo(300));
        }

        [Test]
        public void SeventyDegrees_BoilsMethanolButNotWater()
        {
            Assert.That(BoilingModel.Look(Bp("CH3OH", MatterState.Liquid), 70).Boil, Is.GreaterThan(0.5));
            var water = BoilingModel.Look(Bp("NaCl", MatterState.Aqueous), 70);
            Assert.That(water.Boil, Is.EqualTo(0));
            Assert.That(water.Simmer, Is.GreaterThan(0.1).And.LessThan(0.5));
            Assert.That(BoilingModel.Look(Bp("NaCl", MatterState.Aqueous), 25).Simmer, Is.EqualTo(0));
            Assert.That(BoilingModel.Look(Bp("NaCl", MatterState.Aqueous), 100).Boil, Is.GreaterThan(0));
        }

        [Test]
        public void VapourPressure_FollowsClausiusClapeyron()
        {
            var water = Bp("NaCl", MatterState.Aqueous);
            Assert.That(BoilingModel.VapourFraction(water.Celsius, water), Is.EqualTo(1));
            // Measured for water: 0.467 atm at 80 °C, 0.031 atm at 25 °C.
            Assert.That(BoilingModel.VapourFraction(80, water), Is.EqualTo(0.467).Within(0.02));
            Assert.That(BoilingModel.VapourFraction(25, water), Is.EqualTo(0.031).Within(0.01));
            // Methanol has no latent heat in the data (Trouton's rule): measured 0.167 atm at 25 °C.
            Assert.That(BoilingModel.VapourFraction(25, Bp("CH3OH", MatterState.Liquid)), Is.EqualTo(0.167).Within(0.1));
        }

        [Test]
        public void BoiledOff_FollowsTheLatentHeat()
        {
            var water = Bp("NaCl", MatterState.Aqueous);
            // 100 W above the boiling point × 20 s = 2000 J / 2256.5 J/g / 0.997 g/mL
            Assert.That(BoilingModel.BoiledOffMl(water, 199.97, 1), Is.EqualTo(2000 / 2256.5 / 0.997).Within(1e-3));
            Assert.That(BoilingModel.BoiledOffMl(water, 80, 1), Is.EqualTo(0));
            Assert.That(BoilingModel.BoiledOffMl(Bp("CH3OH", MatterState.Liquid), 200, 1), Is.EqualTo(0), "no latent heat data");
        }

        // ── Precipitate ───────────────────────────────────────────────

        private static ReactionChemical C(string f, string state, int n) => new ReactionChemical { formula = f, state = state, stoich = n };

        private static PrecipitateResult Precipitate(ReactionChemical a, double molA, ReactionChemical b, double molB, double ml,
                                                     params ReactionChemical[] products)
        {
            var reaction = new ReactionEntry
            {
                reactants = new List<ReactionChemical> { a, b },
                products = new List<ReactionChemical>(products)
            };
            var amounts = LimitingReactant.Calculate(reaction, new Dictionary<string, double> { { a.formula, molA }, { b.formula, molB } });
            Assert.That(amounts.Success, Is.True, amounts.Message);
            return PrecipitateModel.Of(reaction, amounts, ml);
        }

        private static PrecipitateResult LeadChloride(double molPb, double molCl, double ml)
            => Precipitate(C("Pb(NO3)2", "aq", 1), molPb, C("NaCl", "aq", 2), molCl, ml, C("PbCl2", "s", 1), C("NaNO3", "aq", 2));

        [Test]
        public void SilverChloride_IsPracticallyAllSolid()
        {
            var p = Precipitate(C("AgNO3", "aq", 1), 0.0025, C("NaCl", "aq", 1), 0.0025, 50, C("AgCl", "s", 1), C("NaNO3", "aq", 1));
            Assert.That(p.Known && p.FromKsp, Is.True);
            Assert.That(p.SolidG, Is.EqualTo(0.3583).Within(0.0005));
            // √Ksp = 1.34e-5 M in 50 mL → 6.7e-7 mol
            Assert.That(p.DissolvedG, Is.EqualTo(6.708e-7 * 143.32).Within(1e-6));
            Assert.That(p.Habit, Is.EqualTo(PrecipitateHabit.Curdy));
        }

        [Test]
        public void LeadChloride_StaysPartlyDissolved_LessWithExcessChloride()
        {
            var exact = LeadChloride(0.0025, 0.005, 50);
            // Pure solution: s = (Ksp/4)^(1/3) = 0.0162 M × 0.050 L
            Assert.That(exact.DissolvedG / 278.1, Is.EqualTo(0.0162 * 0.050).Within(2e-6));
            var excess = LeadChloride(0.0025, 0.015, 50);
            Assert.That(excess.DissolvedG, Is.LessThan(exact.DissolvedG * 0.2), "common-ion effect");
            Assert.That(exact.SolidG + exact.DissolvedG, Is.EqualTo(exact.FormedG).Within(1e-9));
        }

        [Test]
        public void LeadChloride_DiluteSolution_GivesNoPrecipitate()
        {
            var p = LeadChloride(0.0001, 0.0002, 100);
            Assert.That(p.NothingForms, Is.True);
            Assert.That(p.LayerMl, Is.EqualTo(0));
        }

        [Test]
        public void Metal_IsTakenAsInsoluble_AndGelFillsMoreThanMetal()
        {
            var copper = Precipitate(C("Zn", "s", 1), 0.0025, C("CuSO4", "aq", 1), 0.0025, 25, C("Cu", "s", 1), C("ZnSO4", "aq", 1));
            Assert.That(copper.FromKsp, Is.False);
            Assert.That(copper.DissolvedG, Is.EqualTo(0));
            var gel = Precipitate(C("CuSO4", "aq", 1), 0.0025, C("NaOH", "aq", 2), 0.005, 50, C("Cu(OH)2", "s", 1), C("Na2SO4", "aq", 1));
            Assert.That(gel.Habit, Is.EqualTo(PrecipitateHabit.Gelatinous));
            Assert.That(gel.LayerMl, Is.GreaterThan(20 * copper.LayerMl));
        }

        [Test]
        public void WithoutAmounts_TheLayerIsUnknown()
        {
            var reaction = new ReactionEntry { products = new List<ReactionChemical> { C("AgCl", "s", 1) } };
            var p = PrecipitateModel.Of(reaction, null, 50);
            Assert.That(p.Known, Is.False);
            Assert.That(p.NothingForms, Is.False);
            Assert.That(p.Formula, Is.EqualTo("AgCl"));
        }

        // ── Settling ──────────────────────────────────────────────────

        [Test]
        public void Settling_ConservesTheSolid_AndClearsFromTheTop()
        {
            double lastTop = 1;
            for (double t = 0; t < 20; t += 0.25)
            {
                var s = PrecipitateModel.Settling(PrecipitateHabit.Gelatinous, t);
                Assert.That(s.Suspended + s.Settled, Is.EqualTo(s.Formed).Within(1e-9));
                Assert.That(s.CloudTop, Is.LessThanOrEqualTo(lastTop));
                lastTop = s.CloudTop;
            }
            Assert.That(lastTop, Is.EqualTo(0));
        }

        [Test]
        public void HeavyCrystals_SettleBeforeGels()
        {
            Assert.That(PrecipitateModel.Settling(PrecipitateHabit.Metal, 4).Settled, Is.EqualTo(1).Within(1e-9));
            Assert.That(PrecipitateModel.Settling(PrecipitateHabit.Gelatinous, 4).Settled, Is.LessThan(0.4));
        }
    }
}
