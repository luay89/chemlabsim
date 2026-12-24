// Air bench: corrosion formulas, water and CO2 taken from the air, hydrates, looks and Arabic texts.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using NUnit.Framework;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    public class AirExposureModelTests
    {
        private const double Hour = 3600, Day = 86400;

        private static ExposureSession Session(string formula, string air)
        {
            var s = new ExposureSession(AirExposureModel.Find(formula), AirExposureModel.Air(air));
            s.SetExposed(true);
            return s;
        }

        private static ExposureState After(string formula, string air, double seconds, int steps = 200)
        {
            var s = Session(formula, air);
            for (int i = 0; i < steps; i++) s.Step(seconds / steps);
            return s.State;
        }

        // ISO 9223 formulas by hand, 25 °C.
        [TestCase("Fe", "Humid", 9.8, 0.1)]
        [TestCase("Fe", "Sea", 88.5, 1.0)]
        [TestCase("Cu", "Sea", 2.93, 0.05)]
        [TestCase("Zn", "Sea", 4.4, 0.1)]
        [TestCase("Al", "Humid", 0.058, 0.002)]
        [TestCase("Fe", "Room", 0, 0)]
        public void FirstYearLossFollowsIso9223(string metal, string air, double um, double within)
        {
            Assert.AreEqual(um, AirExposureModel.FirstYearUm(AirExposureModel.Find(metal), AirExposureModel.Air(air)), within);
            if (um > 0) Assert.AreEqual(um, After(metal, air, AirExposureModel.Year).DepthUm, within);
        }

        [Test]
        public void TheResultDoesNotDependOnTheFrameRate()
        {
            foreach (var sample in AirExposureModel.Samples)
                foreach (var air in AirExposureModel.Airs)
                {
                    var few = After(sample.Formula, air.Id, 20 * Day, 7);
                    var many = After(sample.Formula, air.Id, 20 * Day, 3000);
                    Assert.AreEqual(many.DepthUm, few.DepthUm, 0.01 * many.DepthUm + 1e-6, sample.Formula + " " + air.Id);
                    Assert.AreEqual(many.MassChangeG, few.MassChangeG, 0.02 * Math.Abs(many.MassChangeG) + 1e-4, sample.Formula + " " + air.Id);
                }
        }

        [Test]
        public void IronOnlyRustsWhenAWaterFilmCanForm()
        {
            Assert.AreEqual(0, After("Fe", "Room", 5 * AirExposureModel.Year).DepthUm);
            Assert.Greater(After("Fe", "Sea", 30 * Day).DepthUm, 3 * After("Fe", "Humid", 30 * Day).DepthUm);
        }

        [Test]
        public void RustStaysWhenTheAirGetsDry()
        {
            var s = Session("Fe", "Sea");
            s.Step(30 * Day);
            double rust = s.State.DepthUm;
            s.Air = AirExposureModel.Air("Dry");
            s.Step(30 * Day);
            Assert.AreEqual(rust, s.State.DepthUm, 1e-9);
        }

        [Test]
        public void CopperOxideInRoomAirIsAFewTensOfNanometresAfterAYear()
        {
            var s = After("Cu", "Room", AirExposureModel.Year);
            Assert.AreEqual(46.5, s.DepthUm * 1000 / AirExposureModel.CopperPerOxide, 1);
        }

        [Test]
        public void LithiumHydroxideFollowsTheMeasuredSquareRootLaw()
        {
            double Nm(double t) => After("Li", "Room", t).DepthUm * 1000 / AirExposureModel.LithiumPerHydroxide;
            Assert.AreEqual(226, Nm(100), 2);
            Assert.AreEqual(2, Nm(400) / Nm(100), 0.01);
        }

        [Test]
        public void SodiumDullsInSecondsBecomesAPuddleAndThenAWhiteCrust()
        {
            Assert.Greater(After("Na", "Room", 60).Look.Film, 0.8f);
            var puddle = After("Na", "Room", 10 * Day);
            Assert.AreEqual(0, puddle.LeftFraction, 1e-9);
            Assert.Greater(puddle.SolutionMl, 1.5);
            var crust = After("Na", "Room", 120 * Day);
            Assert.AreEqual(0, crust.HydroxideMol, 1e-9);
            Assert.AreEqual(0, crust.SolutionMl, 1e-9);
            // 42.1 mmol Na → 21.05 mmol Na2CO3
            Assert.AreEqual(2.23, crust.ProductG, 0.02);
        }

        [Test]
        public void PotassiumIsFasterThanSodiumAndItsCarbonateStaysWet()
        {
            Assert.Greater(After("K", "Room", Hour).DepthUm, 1.3 * After("Na", "Room", Hour).DepthUm);
            Assert.Greater(After("K", "Room", 200 * Day).SolutionMl, 0.5);
        }

        [Test]
        public void SodiumHydroxideReachesEquilibriumWithTheHumidity()
        {
            // At 50 % humidity a NaOH solution has about 4.6 mol of water per mol (12 mol/kg).
            var s = Session("NaOH", "Room");
            s.Step(12 * Hour);
            var state = s.State;
            Assert.Less(state.WaterG / AirExposureModel.WaterM / (state.HydroxideMol + state.CarbonateMol), 4.8);
            Assert.Greater(state.SolutionMl, 0.5);
            Assert.AreEqual(0, After("NaOH", "Dry", 30 * Day).SolutionMl);
        }

        [Test]
        public void WaterGoesBackToDryAir()
        {
            var s = Session("NaOH", "Humid");
            s.Step(2 * Day);
            double wet = s.State.WaterG;
            s.Air = AirExposureModel.Air("Dry");
            s.Step(20 * Day);
            Assert.Less(s.State.WaterG, 0.2 * wet);
        }

        [TestCase("Room", 5.0)]
        [TestCase("Humid", 5.0)]
        [TestCase("Dry", 1.0)]
        public void CopperSulfateTakesTheWaterItsHumidityAllows(string air, double water)
        {
            var s = After("CuSO4", air, 60 * Day);
            Assert.AreEqual(water, s.WaterPerFormula, 1e-6);
            // 1 g CuSO4 → 1.564 g CuSO4·5H2O
            if (water == 5.0) Assert.AreEqual(0.564, s.MassChangeG, 0.002);
        }

        [Test]
        public void BlueCopperSulfateLosesWaterInDryAir()
        {
            var s = Session("CuSO4", "Humid");
            s.Step(30 * Day);
            s.Air = AirExposureModel.Air("Dry");
            s.Step(30 * Day);
            Assert.AreEqual(1, s.State.WaterPerFormula, 1e-6);
        }

        [Test]
        public void NothingHappensInTheClosedJar()
        {
            foreach (var sample in AirExposureModel.Samples)
            {
                var s = new ExposureSession(sample, AirExposureModel.Air("Sea"));
                s.Step(Day);
                Assert.AreEqual(0, s.State.TimeS);
                Assert.AreEqual(0, s.State.MassChangeG, 1e-12);
            }
        }

        [Test]
        public void MassIsKept()
        {
            // What the balance gains is the water, CO2 and O2 taken up, less the hydrogen given off.
            var na = After("Na", "Room", 5 * Day);
            double sodium = 22.98976928, start = AirExposureModel.Find("Na").StartMoles;
            double inSolids = na.HydroxideMol + 2 * na.CarbonateMol + start * na.LeftFraction;
            Assert.AreEqual(start, inSolids, 1e-9);
            double total = na.HydroxideMol * 39.997 + na.CarbonateMol * 105.988 + na.WaterG + start * na.LeftFraction * sodium;
            Assert.AreEqual(total - start * sodium, na.MassChangeG, 0.001);
            // 4Fe → 4FeO(OH): 88.851 g of rust from 55.845 g of iron
            var fe = After("Fe", "Sea", Day);
            Assert.AreEqual(88.851 / (88.851 - 55.845), fe.ProductG / fe.MassChangeG, 0.001);
        }

        [Test]
        public void LooksStayInRangeAndEveryStageCanBeReadInArabic()
        {
            var ui = new ArabicUi(File.ReadAllText(Path.Combine(Root(), "Assets/_ProjectV3/Resources/Data/ui_ar.txt")));
            var texts = new HashSet<string>(AirExposureModel.Airs.SelectMany(a => new[] { a.Name, a.Note })
                .Concat(AirExposureModel.SpeedNames).Append(AirExposureModel.Fidelity)
                .Concat(AirExposureModel.Samples.SelectMany(s => new[] { s.Name, s.Why, s.Safety })));
            foreach (var sample in AirExposureModel.Samples)
                foreach (var air in AirExposureModel.Airs)
                {
                    var s = Session(sample.Formula, air.Id);
                    texts.Add(s.State.Stage);
                    for (double t = 1; t < AirExposureModel.MaxTime; t *= 1.3)
                    {
                        s.Step(0.3 * t);
                        var state = s.State;
                        texts.Add(state.Stage);
                        foreach (float v in new[] { state.Look.Film, state.Look.Spots, state.Look.Crust, state.Look.Shine })
                            Assert.That(v, Is.InRange(0f, 1f), sample.Formula);
                    }
                }
            foreach (string text in texts) ui.Translate(text);
            Assert.IsEmpty(ui.Missing, string.Join("\n", ui.Missing));
        }

        [Test]
        public void EquationsAreBalanced()
        {
            foreach (string line in AirExposureModel.Samples.SelectMany(s => s.Equation.Split('\n')))
            {
                var sides = line.Split('→');
                CollectionAssert.AreEquivalent(Atoms(sides[0]), Atoms(sides[1]), line);
            }
        }

        private static Dictionary<string, double> Atoms(string side)
        {
            var total = new Dictionary<string, double>();
            foreach (string term in side.Split('+'))
            {
                string t = term.Trim();
                int digits = t.TakeWhile(char.IsDigit).Count();
                int n = digits > 0 ? int.Parse(t.Substring(0, digits)) : 1;
                foreach (string part in t.Substring(digits).Split('·'))   // a hydrate: CuSO4·5H2O
                {
                    int k = part.TakeWhile(char.IsDigit).Count();
                    int times = n * (k > 0 ? int.Parse(part.Substring(0, k)) : 1);
                    foreach (var a in ConservationValidator.ParseFormula(part.Substring(k)))
                        total[a.Key] = (total.TryGetValue(a.Key, out double v) ? v : 0) + times * a.Value;
                }
            }
            return total;
        }

        private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", "..", ".."));
    }
}
