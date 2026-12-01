using System;
using System.Linq;
using NUnit.Framework;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>Weak acid (CH3COOH) + strong base titration: buffer, pH = pKa, basic equivalence point.</summary>
    public class WeakAcidTitrationTests
    {
        private const double Ka = 1.75e-5;
        private static readonly double PKa = -Math.Log10(Ka);   // 4.757

        private static TitrationModel Vinegar(double acidM = 0.1, double acidMl = 25, double baseM = 0.1, string titrant = "NaOH")
            => TitrationModel.Create(new TitrationSetup
            { Analyte = "CH3COOH", AnalyteMolar = acidM, AnalyteMl = acidMl, Titrant = titrant, TitrantMolar = baseM });

        private static double PhAt(TitrationModel m, double ml)
        {
            Assert.That(m.TryPointAt(ml, out var p, out string error), Is.True, error);
            return p.Ph;
        }

        // Charge balance residual, relative to the largest term: the solver must satisfy it.
        private static double Residual(double ph, double cA, double cB)
        {
            double h = Math.Pow(10, -ph), oh = 1e-14 / h, a = cA * Ka / (Ka + h);
            return Math.Abs(h + cB - oh - a) / Math.Max(Math.Max(h, cB), Math.Max(oh, a));
        }

        [Test]
        public void Setup_EquivalenceAndHalfEquivalence()
        {
            var m = Vinegar();
            Assert.That(m.Supported, Is.True, m.Reason);
            Assert.That(m.IsWeakAcid, Is.True);
            Assert.That(m.AcidInBeaker, Is.True);
            Assert.That(m.Ka, Is.EqualTo(Ka));
            Assert.That(m.PKa, Is.EqualTo(4.757).Within(1e-3));
            Assert.That(m.EquivalenceMl, Is.EqualTo(25.0).Within(1e-9));
            Assert.That(m.HalfEquivalenceMl, Is.EqualTo(12.5).Within(1e-9));
            Assert.That(m.RegionAt(12.5), Is.EqualTo(TitrationRegion.HalfEquivalence));
            Assert.That(m.RegionAt(25), Is.EqualTo(TitrationRegion.Equivalence));
        }

        [Test]
        public void CurvePoints_MatchTextbookValues()
        {
            var m = Vinegar();
            // Start: weak acid alone, x²/(C − x) = Ka → pH 2.88
            double h0 = (-Ka + Math.Sqrt(Ka * Ka + 4 * Ka * 0.1)) / 2;
            Assert.That(PhAt(m, 0), Is.EqualTo(-Math.Log10(h0)).Within(1e-4));
            Assert.That(PhAt(m, 0), Is.EqualTo(2.88).Within(0.01));

            // Buffer: Henderson–Hasselbalch holds closely in the middle of the buffer region.
            Assert.That(PhAt(m, 5), Is.EqualTo(PKa + Math.Log10(5.0 / 20.0)).Within(0.01));    // 4.15
            Assert.That(PhAt(m, 12.5), Is.EqualTo(PKa).Within(0.005));                          // pH = pKa
            Assert.That(PhAt(m, 20), Is.EqualTo(PKa + Math.Log10(20.0 / 5.0)).Within(0.01));   // 5.36

            // Equivalence: 0.05 M acetate, Kb = Kw/Ka → [OH−] = √(Kb·C) → pH 8.73 (basic, not 7)
            double ohEq = Math.Sqrt(1e-14 / Ka * 0.05);
            Assert.That(PhAt(m, 25), Is.EqualTo(14 + Math.Log10(ohEq)).Within(0.005));
            Assert.That(PhAt(m, 25), Is.GreaterThan(8.5));

            // Excess base: the strong base sets the pH, as in a strong acid titration.
            Assert.That(PhAt(m, 30), Is.EqualTo(14 + Math.Log10(5e-4 / 0.055)).Within(0.005));  // 11.96
        }

        [TestCase(0.0)]
        [TestCase(3.0)]
        [TestCase(12.5)]
        [TestCase(24.99)]
        [TestCase(25.0)]
        [TestCase(26.0)]
        [TestCase(50.0)]
        public void SolverSatisfiesTheChargeBalance(double ml)
        {
            var m = Vinegar();
            double litres = (25 + ml) / 1000.0;
            double ph = PhAt(m, ml);
            Assert.That(Residual(ph, 0.0025 / litres, 0.1 * ml / 1000.0 / litres), Is.LessThan(1e-6), $"at {ml} mL");
        }

        [Test]
        public void CurveIsMonotonic_AndFlatterInTheBuffer()
        {
            var m = Vinegar();
            var curve = m.Curve(50, 0.25);
            Assert.That(curve.Any(p => p.Region == TitrationRegion.Equivalence), Is.True);
            for (int i = 1; i < curve.Count; i++)
                Assert.That(curve[i].Ph, Is.GreaterThanOrEqualTo(curve[i - 1].Ph - 1e-9), $"at {curve[i].AddedMl} mL");

            // Buffer: 10 → 15 mL changes the pH far less than 24 → 26 mL across the equivalence point.
            double buffer = PhAt(m, 15) - PhAt(m, 10);
            double jump = PhAt(m, 26) - PhAt(m, 24);
            Assert.That(buffer, Is.LessThan(0.4));
            Assert.That(jump, Is.GreaterThan(3.0));
            Assert.That(m.InBufferRegion(10), Is.True);
            Assert.That(m.InBufferRegion(0), Is.False);
            Assert.That(m.InBufferRegion(25), Is.False);
            Assert.That(m.InBufferRegion(30), Is.False);
        }

        [Test]
        public void BaseInBeaker_TitratedWithVinegar()
        {
            var m = TitrationModel.Create(new TitrationSetup
            { Analyte = "NaOH", AnalyteMolar = 0.1, AnalyteMl = 25, Titrant = "CH3COOH", TitrantMolar = 0.1 });
            Assert.That(m.Supported, Is.True, m.Reason);
            Assert.That(m.AcidInBeaker, Is.False);
            Assert.That(m.EquivalenceMl, Is.EqualTo(25.0).Within(1e-9));
            Assert.That(double.IsNaN(m.HalfEquivalenceMl), Is.True);
            Assert.That(PhAt(m, 0), Is.EqualTo(13.0).Within(1e-4));
            Assert.That(PhAt(m, 25), Is.EqualTo(PhAt(Vinegar(), 25)).Within(1e-6));   // the same acetate solution
            // Past the equivalence point: acetate + excess acetic acid is a buffer.
            Assert.That(PhAt(m, 50), Is.EqualTo(PKa).Within(0.005));
            Assert.That(m.InBufferRegion(40), Is.True);
            Assert.That(m.InBufferRegion(10), Is.False);

            var ba = TitrationModel.Create(new TitrationSetup
            { Analyte = "CH3COOH", AnalyteMolar = 0.1, AnalyteMl = 25, Titrant = "Ba(OH)2", TitrantMolar = 0.05 });
            Assert.That(ba.EquivalenceMl, Is.EqualTo(25.0).Within(1e-9));   // 2 OH− per Ba(OH)2
        }

        [Test]
        public void BenchStock_IsFlaggedApproximate()
        {
            var m = Vinegar(1.0, 20, 1.0);
            Assert.That(m.TryPointAt(10, out var p, out _), Is.True);
            Assert.That(p.Approximate, Is.True);
            Assert.That(Vinegar().TryPointAt(10, out var dilute, out _), Is.True);
            Assert.That(dilute.Approximate, Is.False);
        }

        [Test]
        public void TemperatureRise_UsesTheWeakAcidEnthalpy()
        {
            // 20 mL 1.0 M CH3COOH + 1.0 M NaOH: 20 mmol react, 56.065 kJ/mol, in 40 mL at equivalence.
            var m = Vinegar(1.0, 20, 1.0);
            m.TryPointAt(20, out var eq, out _);
            m.TryPointAt(30, out var after, out _);
            Assert.That(eq.TemperatureRiseK, Is.EqualTo(0.020 * 56065.0 / (40 * 4.184)).Within(1e-9));   // 6.70 K
            Assert.That(after.TemperatureRiseK, Is.EqualTo(0.020 * 56065.0 / (50 * 4.184)).Within(1e-9));
            Assert.That(Calorimetry.AceticAcidNeutralisationJPerMol, Is.EqualTo((486.01 + 285.83 - 485.76 - 230.015) * 1000).Within(1e-6));
        }

        [Test]
        public void IndicatorChoice_FollowsTheEquivalencePh()
        {
            var php = Indicators.All.First(i => i.Name == "phenolphthalein");
            var btb = Indicators.All.First(i => i.Name == "bromothymol blue");
            var mo = Indicators.All.First(i => i.Name == "methyl orange");

            // Weak acid + strong base: only phenolphthalein changes on the steep part (pH 8.73 at equivalence).
            var weak = Vinegar();
            Assert.That(weak.Fit(php), Is.EqualTo(IndicatorFit.Suitable));
            Assert.That(weak.Fit(btb), Is.EqualTo(IndicatorFit.ChangesTooEarly));
            Assert.That(weak.Fit(mo), Is.EqualTo(IndicatorFit.ChangesTooEarly));

            // Strong acid + strong base: the jump is wide enough for all three.
            var strong = TitrationModel.Create(new TitrationSetup
            { Analyte = "HCl", AnalyteMolar = 0.1, AnalyteMl = 25, Titrant = "NaOH", TitrantMolar = 0.1 });
            foreach (var ind in Indicators.All)
                Assert.That(strong.Fit(ind), Is.EqualTo(IndicatorFit.Suitable), ind.Name);

            // Base in the beaker, vinegar from the burette: the pH falls, so methyl orange changes too late.
            var reverse = TitrationModel.Create(new TitrationSetup
            { Analyte = "NaOH", AnalyteMolar = 0.1, AnalyteMl = 25, Titrant = "CH3COOH", TitrantMolar = 0.1 });
            Assert.That(reverse.Fit(php), Is.EqualTo(IndicatorFit.Suitable));
            Assert.That(reverse.Fit(mo), Is.EqualTo(IndicatorFit.ChangesTooLate));

            Assert.That(weak.TryEndPointWindow(out double low, out double high), Is.True);
            Assert.That(low, Is.LessThan(8.73));
            Assert.That(high, Is.GreaterThan(8.73));
        }

        [Test]
        public void PhSolver_RefusesBadInput()
        {
            Assert.That(PhModel.PhWeakAcidWithStrongBase(-1, Ka, 0), Is.NaN);
            Assert.That(PhModel.PhWeakAcidWithStrongBase(0.1, 0, 0), Is.NaN);
            Assert.That(PhModel.PhWeakAcidWithStrongBase(double.NaN, Ka, 0), Is.NaN);
            Assert.That(PhModel.PhWeakAcidWithStrongBase(0, Ka, 0), Is.EqualTo(7.0).Within(1e-6));   // pure water
            Assert.That(PhModel.WeakAcidKa("CH3COOH"), Is.EqualTo(Ka));
            Assert.That(PhModel.WeakAcidKa("HCl"), Is.NaN);
        }
    }
}
