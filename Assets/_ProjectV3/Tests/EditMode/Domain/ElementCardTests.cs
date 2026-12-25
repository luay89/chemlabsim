using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Views.Layout;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>The element card: shells, orbital clouds, emission lines and the Arabic data.</summary>
    public class ElementCardTests
    {
        private static ElementTable table;
        private static ElementCardData cards;

        [OneTimeSetUp]
        public void Load()
        {
            string folder = Path.Combine(UnityEngine.Application.dataPath, "_ProjectV3", "Resources", "Data");
            table = ElementTable.FromJson(File.ReadAllText(Path.Combine(folder, "elements.json")));
            cards = ElementCardData.FromJson(File.ReadAllText(Path.Combine(folder, "element_card.json")));
        }

        private static ElementRecord Element(string symbol)
        {
            Assert.That(table.TryGet(symbol, out var e), Is.True, symbol);
            return e;
        }

        private static List<Subshell> Shells(string symbol)
        {
            var e = Element(symbol);
            Assert.That(ElectronShells.TryParse(e.electronConfiguration.text, e.z, out var shells), Is.True, symbol);
            return shells;
        }

        private static ElementCardRecord Card(string symbol)
        {
            Assert.That(cards.TryGet(Element(symbol).z, out var card), Is.True, symbol);
            return card;
        }

        // ── Shells ─────────────────────────────────────────────────────

        [Test]
        public void EveryConfiguration_AccountsForAllElectrons()
        {
            foreach (var e in table.All)
                Assert.That(ElectronShells.TryParse(e.electronConfiguration.text, e.z, out _), Is.True, e.symbol);
        }

        [TestCase("Fe", "K2 · L8 · M14 · N2", "3d")]
        [TestCase("Hg", "K2 · L8 · M18 · N32 · O18 · P2", "5d")]
        [TestCase("Cr", "K2 · L8 · M13 · N1", "3d")]
        [TestCase("Na", "K2 · L8 · M1", "3s")]
        [TestCase("U", "K2 · L8 · M18 · N32 · O21 · P9 · Q2", "6d")]
        public void Shells_AndTheSubshellShownFirst(string symbol, string perShell, string first)
        {
            var shells = Shells(symbol);
            Assert.That(ElectronShells.ShellText(shells), Is.EqualTo(perShell));
            Assert.That(ElectronShells.Characteristic(shells).Name, Is.EqualTo(first));
        }

        [TestCase("[Ar]4s2 3d6", 27)]      // one electron short
        [TestCase("[Xx]4s2", 20)]
        [TestCase("", 1)]
        [TestCase("1s3", 3)]
        [TestCase("[Ar]4s2 3d6 ?", 26)]
        public void BadConfigurations_AreRefused(string text, int z)
            => Assert.That(ElectronShells.TryParse(text, z, out _), Is.False);

        // ── Orbitals ───────────────────────────────────────────────────

        [Test]
        public void SlaterCharges_MatchTheTextbookValues()
        {
            Assert.That(OrbitalModel.EffectiveCharge(6, Shells("C"), 2, 1), Is.EqualTo(3.25).Within(1e-9));
            Assert.That(OrbitalModel.EffectiveCharge(26, Shells("Fe"), 4, 0), Is.EqualTo(3.75).Within(1e-9));
            Assert.That(OrbitalModel.EffectiveCharge(26, Shells("Fe"), 3, 2), Is.EqualTo(6.25).Within(1e-9));
            Assert.That(OrbitalModel.EffectiveCharge(2, Shells("He"), 1, 0), Is.EqualTo(1.70).Within(1e-9));
        }

        [Test]
        public void Hydrogen1s_HasItsExactMeanRadius()
        {
            // <r> = 1.5 bohr = 79.4 pm
            Assert.That(OrbitalModel.MeanRadiusPm(1, Shells("H"), 1, 0), Is.EqualTo(79.38).Within(0.01));
            var points = OrbitalModel.SampleOrbital(1, Shells("H"), 1, 0, 0, 20000);
            Assert.That(points.Average(Radius), Is.EqualTo(79.38).Within(1.2));
        }

        [TestCase(1, 0, 0)]
        [TestCase(3, 0, 2)]
        [TestCase(3, 1, 1)]
        [TestCase(3, 2, 0)]
        [TestCase(4, 3, 0)]
        [TestCase(7, 0, 6)]
        public void Radial_HasTheRightNumberOfNodes(int n, int l, int nodes)
        {
            int changes = 0;
            double last = OrbitalModel.Radial(n, l, 0.001);
            for (double rho = 0.01; rho < 6 * n + 14; rho += 0.01)
            {
                double now = OrbitalModel.Radial(n, l, rho);
                if (now * last < 0) changes++;
                if (now != 0) last = now;
            }
            Assert.That(changes, Is.EqualTo(nodes));
        }

        [Test]
        public void AngularParts_AreOrthogonal_AndNeverAboveOne()
        {
            var random = new Random(3);
            var directions = Enumerable.Range(0, 40000).Select(_ =>
            {
                double z = 2 * random.NextDouble() - 1, phi = 2 * Math.PI * random.NextDouble(), s = Math.Sqrt(1 - z * z);
                return (X: s * Math.Cos(phi), Y: s * Math.Sin(phi), Z: z);
            }).ToList();
            for (int l = 0; l <= 3; l++)
            for (int a = 0; a < 2 * l + 1; a++)
            {
                Assert.That(directions.Max(d => Math.Abs(OrbitalModel.Angular(l, a, d.X, d.Y, d.Z))), Is.LessThanOrEqualTo(1.0 + 1e-6));
                for (int b = 0; b < a; b++)
                    Assert.That(directions.Average(d => OrbitalModel.Angular(l, a, d.X, d.Y, d.Z) * OrbitalModel.Angular(l, b, d.X, d.Y, d.Z)),
                                Is.EqualTo(0).Within(0.01), $"l={l}: {a}, {b}");
            }
        }

        [Test]
        public void PzCloud_AvoidsItsNodalPlane_AndHasTwoPhases()
        {
            var points = OrbitalModel.SampleOrbital(6, Shells("C"), 2, 1, 0, 4000);
            Assert.That(points.Count(p => Math.Abs(p.Z) < 0.1 * Radius(p)), Is.LessThan(points.Count / 100));
            Assert.That(points.All(p => p.Positive == p.Z >= 0), Is.True);   // 2p has no radial node
            Assert.That(points.Count(p => p.Positive), Is.EqualTo(2000).Within(200));
        }

        [Test]
        public void EveryOrbitalOfEveryElement_CanBeDrawn()
        {
            foreach (var e in table.All)
            {
                var shells = Shells(e.symbol);
                foreach (var s in shells)
                {
                    double mean = OrbitalModel.MeanRadiusPm(e.z, shells, s.N, s.L);
                    Assert.That(mean, Is.InRange(0.4, 700.0), $"{e.symbol} {s.Name}");
                    var points = OrbitalModel.SampleOrbital(e.z, shells, s.N, s.L, s.OrbitalCount - 1, 40);
                    Assert.That(points.All(p => !float.IsNaN(p.X + p.Y + p.Z)), Is.True, $"{e.symbol} {s.Name}");
                }
                Assert.That(OrbitalModel.SampleAtom(e.z, shells, 500).Count, Is.InRange(450, 650), e.symbol);
            }
        }

        private static double Radius(OrbitalPoint p) => Math.Sqrt(p.X * p.X + p.Y * p.Y + p.Z * p.Z);

        [TestCase(75f, 50f)]
        [TestCase(210f, 200f)]
        [TestCase(1.4f, 1f)]
        [TestCase(9.9f, 5f)]
        public void ScaleBar_IsARoundLength(float available, float expected)
            => Assert.That(OrbitalModel.RoundLength(available), Is.EqualTo(expected).Within(1e-3f));

        // ── Colours of light ───────────────────────────────────────────

        [Test]
        public void Wavelengths_HaveTheRightHue()
        {
            EmissionSpectrum.LinearRgb(656.3, out double r, out double g, out double b);
            Assert.That(r, Is.EqualTo(1).Within(1e-9));
            Assert.That(Math.Max(g, b), Is.LessThan(0.15));
            EmissionSpectrum.LinearRgb(530, out r, out g, out b);
            Assert.That(g, Is.EqualTo(1).Within(1e-9));
            EmissionSpectrum.LinearRgb(450, out r, out g, out b);
            Assert.That(b, Is.EqualTo(1).Within(1e-9));
            EmissionSpectrum.LinearRgb(589.3, out r, out g, out b);     // sodium: orange-yellow, no blue
            Assert.That(r, Is.EqualTo(1).Within(1e-9));
            Assert.That(g, Is.InRange(0.15, 0.7));
            Assert.That(b, Is.LessThan(0.05));
        }

        [Test]
        public void EndsOfTheSpectrum_StayVioletAndRed()
        {
            for (int nm = 380; nm <= 420; nm++)
            {
                EmissionSpectrum.LinearRgb(nm, out double r, out double g, out double b);
                Assert.That(b, Is.EqualTo(1).Within(1e-9), nm + " nm");
                Assert.That(g, Is.LessThan(r).And.LessThan(0.1), nm + " nm");
            }
            for (int nm = 640; nm <= 750; nm++)
            {
                EmissionSpectrum.LinearRgb(nm, out double r, out double g, out double b);
                Assert.That(r, Is.EqualTo(1).Within(1e-9), nm + " nm");
                Assert.That(System.Math.Max(g, b), Is.LessThan(0.03), nm + " nm");
            }
        }

        [Test]
        public void KnownLines_AreInTheData()
        {
            AssertLine("H", 656.3f);
            AssertLine("H", 486.1f);
            AssertLine("He", 587.6f);
            AssertLine("Na", 589.0f);
            AssertLine("Na", 589.6f);
            AssertLine("Hg", 546.1f);
            AssertLine("Hg", 435.8f);
            AssertLine("Li", 670.8f);
            AssertLine("Ne", 640.2f);
        }

        private static void AssertLine(string symbol, float nm)
            => Assert.That(Card(symbol).lines.Any(l => Math.Abs(l.nm - nm) < 0.15f), Is.True, $"{symbol} {nm} nm");

        [Test]
        public void Lines_AreVisible_Positive_AndNamedAfterTheirAtom()
        {
            Assert.That(cards.LinesSource, Does.Contain("NIST"));
            foreach (var card in cards.All)
            foreach (var l in card.lines)
            {
                Assert.That(l.nm, Is.InRange(EmissionSpectrum.MinNm, EmissionSpectrum.MaxNm), card.symbol);
                Assert.That(l.intensity, Is.GreaterThan(0), card.symbol);
                Assert.That(l.spectrum, Is.EqualTo(card.symbol + " I"), "lines of the neutral atom only");
            }
        }

        // ── Arabic data ────────────────────────────────────────────────

        [Test]
        public void EveryElement_HasAnArabicCard()
        {
            Assert.That(cards.All.Select(c => c.z).OrderBy(z => z), Is.EqualTo(Enumerable.Range(1, 118)));
            foreach (var card in cards.All)
            {
                Assert.That(table.TryGet(card.z, out var e) && e.symbol == card.symbol, Is.True, card.symbol);
                foreach (var text in new[] { card.nameAr, card.originAr, card.lookAr })
                    Assert.That(text != null && text.Any(c => c >= 0x0621 && c <= 0x064A), Is.True, card.symbol);
            }
            Assert.That(cards.All.Select(c => c.nameAr).Distinct().Count(), Is.EqualTo(118));
        }

        private static bool HasArabic(string text) => text.Any(c => c >= 0x0600 && c <= 0x06FF);

        [Test]
        public void EveryElement_HasAnEnglishCard_WithoutArabic()
        {
            foreach (var card in cards.All)
            {
                table.TryGet(card.z, out var e);
                string facts = ElementCardText.Facts(e, Shells(card.symbol), false);
                foreach (var text in new[] { card.originEn, card.lookEn, facts, ElementCardText.CategoryEn(e.category),
                                             ElementCardText.State(e.stateAtRoomConditions, false), ElementCardText.Spectrum(card, false) })
                    Assert.That(!string.IsNullOrEmpty(text) && !HasArabic(text), Is.True, card.symbol + ": " + text);
                Assert.That(string.IsNullOrEmpty(card.lampEn), Is.EqualTo(!card.HasLamp), card.symbol);
            }
        }

        [Test]
        public void Samples_MatchTheStateInTheTable()
        {
            foreach (var card in cards.All.Where(c => c.HasSample))
            {
                table.TryGet(card.z, out var e);
                string state = card.finish == "gas" ? "gas" : card.finish.StartsWith("liquid") ? "liquid" : "solid";
                Assert.That(e.stateAtRoomConditions.text, Is.EqualTo(state), card.symbol);
                Assert.That(card.FinishCode, Is.GreaterThan(0f), card.symbol);
                Assert.That(card.colour, Does.Match("^[0-9A-F]{6}$"), card.symbol);
            }
        }

        [Test]
        public void ElementsNeverSeen_HaveNoSample()
            => Assert.That(cards.All.Where(c => !c.HasSample).Select(c => c.z).OrderBy(z => z),
                           Is.EqualTo(new[] { 85, 87 }.Concat(Enumerable.Range(100, 19))));

        [Test]
        public void Lamps_AreOnlyForGlowsOfSingleAtoms()
            => Assert.That(cards.All.Where(c => c.HasLamp).OrderBy(c => c.z).Select(c => c.symbol),
                           Is.EqualTo(new[] { "H", "He", "Ne", "Ar", "Kr", "Xe", "Hg" }));

        [Test]
        public void Facts_ShowThreeUnits_AndSayWhatIsUncertain()
        {
            Assert.That(ElementCardText.Temperature(1811), Is.EqualTo("1811 K | 1538 °C | 2800 °F"));
            Assert.That(ElementCardText.Temperature(234.32), Is.EqualTo("234.3 K | −38.8 °C | −37.9 °F"));
            string helium = ElementCardText.Facts(Element("He"), Shells("He"));
            Assert.That(helium, Does.Contain("بشروط خاصة"));      // helium does not solidify at 1 atm
            Assert.That(ElementCardText.Facts(Element("Og"), Shells("Og")), Does.Not.Contain("الكتلة الذرية"));
        }
    }
}
