using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using NUnit.Framework;
using UnityEngine;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>Colours of solutions and gases from absorption, and what heat does to solids.</summary>
    public class SubstanceLookTests
    {
        private static DissolvedMix Mix(params (string Formula, double Molar)[] what)
        {
            var mix = new DissolvedMix { Litres = 1 };
            foreach (var (f, m) in what) Speciation.Add(mix, f, m);
            return mix;
        }

        private static SeenColour Seen(DissolvedMix mix, double celsius = 25, double cm = SolutionColour.BeakerCm)
            => SolutionColour.Through(Speciation.Solve(mix, celsius), cm);

        // ── Absorption ────────────────────────────────────────────────

        [TestCase(Chromophore.CopperAqua, 810, 11.3, 0.1)]
        [TestCase(Chromophore.CopperAqua, 635, 2.6, 0.2)]        // the usual colorimeter wavelength
        [TestCase(Chromophore.Permanganate, 525, 2455, 60)]
        [TestCase(Chromophore.Chromate, 372, 4830, 100)]
        [TestCase(Chromophore.Iodine, 460.7, 722, 1)]
        [TestCase(Chromophore.IronThiocyanate, 447, 4700, 1)]
        [TestCase(Chromophore.ChlorineGas, 330, 66.7, 1)]
        [TestCase(Chromophore.ChlorineGas, 400, 6.8, 1.0)]
        public void Absorptivity_AtKnownWavelengths(Chromophore s, double nm, double expected, double within)
            => Assert.That(SolutionColour.Epsilon(s, nm), Is.EqualTo(expected).Within(within));

        [Test]
        public void NothingAbsorbing_IsExactlyWhite()
        {
            foreach (string f in new[] { "NaCl", "H2SO4", "ZnCl2", "KI", "Pb(NO3)2", "MnSO4" })
                Assert.That(SolutionColour.Hex(Seen(Mix((f, 0.1)))), Is.EqualTo("#FFFFFF"), f);
        }

        [Test]
        public void Hues_AreTheKnownOnes()
        {
            var copper = Seen(Mix(("CuSO4", 0.1)));
            Assert.That(copper.B > copper.G && copper.G > copper.R, "copper(II) sulfate is blue");
            var nickel = Seen(Mix(("NiCl2", 0.1)));
            Assert.That(nickel.G > nickel.B && nickel.B > nickel.R, "nickel(II) is green");
            var chromate = Seen(Mix(("K2CrO4", 0.05)));
            Assert.That(chromate.R > 0.9 && chromate.G > 0.75 && chromate.B < 0.3, "chromate is yellow");
            var dichromate = Seen(Mix(("K2Cr2O7", 0.05)));
            Assert.That(dichromate.R > 0.9 && dichromate.G < 0.6 && dichromate.G > 0.1, "dichromate is orange");
            var ammine = Seen(Mix(("Cu(NH3)4SO4", 0.05)));
            Assert.That(ammine.B > 3 * ammine.G && ammine.B > 2 * ammine.R, "tetraamminecopper(II) is deep blue-violet");
            var iron = Seen(Mix(("FeCl3", 0.1)));
            Assert.That(iron.R > 0.9 && iron.G > 0.8 && iron.B < 0.5, "iron(III) chloride is yellow");
            var pink = Seen(Mix(("KMnO4", 1e-4)));
            Assert.That(pink.R > pink.B && pink.B > pink.G + 0.3, "dilute permanganate is pink");
            var strong = Seen(Mix(("KMnO4", 0.02)));
            Assert.That(strong.R < 0.6 && strong.B > 0.2 && strong.G < 0.1, "strong permanganate is dark purple");
        }

        [Test]
        public void Dilution_AndAThinnerLayer_AreTheSameToTheLight()
        {
            var half = Seen(Mix(("CuSO4", 0.05)));
            var thin = Seen(Mix(("CuSO4", 0.1)), cm: SolutionColour.BeakerCm / 2);
            Assert.That(half.R, Is.EqualTo(thin.R).Within(1e-4));
            Assert.That(half.Absorbed, Is.LessThan(Seen(Mix(("CuSO4", 0.1))).Absorbed));
        }

        // ── Equilibria ────────────────────────────────────────────────

        [Test]
        public void IronThiocyanate_FadesWhenHeated()
        {
            var mix = Mix(("Fe(NO3)3", 0.002), ("KSCN", 0.0005));
            double cold = Speciation.Solve(mix, 5)[Chromophore.IronThiocyanate], hot = Speciation.Solve(mix, 90)[Chromophore.IronThiocyanate];
            Assert.That(hot, Is.LessThan(0.75 * cold));
            Assert.That(Seen(mix, 90).Absorbed, Is.LessThan(Seen(mix, 5).Absorbed));
        }

        [Test]
        public void CopperChloride_IsGreenWhenConcentrated_AndGreenerWhenHot()
        {
            var dilute = Seen(Mix(("CuCl2", 0.1)));
            var strong = Seen(Mix(("CuCl2", 1.0)));
            Assert.That(dilute.B, Is.GreaterThan(dilute.G));
            Assert.That(strong.G, Is.GreaterThan(strong.B));
            var hot = Seen(Mix(("CuCl2", 1.0)), 90);
            Assert.That(hot.B / hot.G, Is.LessThan(strong.B / strong.G));
        }

        [TestCase(20, 806)]
        [TestCase(35, 593)]
        public void TriiodideConstant_FollowsTheMeasuredValues(double celsius, double k)
            => Assert.That(Speciation.TriiodideK(celsius), Is.EqualTo(k).Within(0.03 * k));

        [Test]
        public void Iodine_StopsAtItsSolubility_AndIodideTakesMore()
        {
            var water = new DissolvedMix { Litres = 1, SolidIodine = 0.05 };
            Assert.That(Speciation.Solve(water, 25)[Chromophore.Iodine], Is.EqualTo(1.33e-3).Within(1e-5));
            var iodide = Mix(("KI", 0.1));
            iodide.SolidIodine = 0.05;
            var c = Speciation.Solve(iodide, 25);
            Assert.That(c[Chromophore.Triiodide], Is.InRange(0.03, 0.05));
        }

        [Test]
        public void Species_NeverExceedWhatWasPutIn()
        {
            foreach (double t in new[] { 0.0, 25, 100, 900, double.NaN })
            {
                var c = Speciation.Solve(Mix(("CuCl2", 0.7), ("FeCl3", 0.3), ("KSCN", 0.2), ("HCl", 1)), t);
                double cu = c.Where(p => p.Key == Chromophore.CopperAqua || p.Key.ToString().StartsWith("CuCl")).Sum(p => p.Value);
                Assert.That(cu, Is.EqualTo(0.7).Within(1e-6));
                double fe = c[Chromophore.IronThiocyanate] + c[Chromophore.IronIIIChloro] + 2 * c[Chromophore.IronIIIHydroxoDimer];
                Assert.That(fe, Is.LessThan(0.3));
                Assert.That(c.Values.All(v => v >= 0 && !double.IsNaN(v) && !double.IsInfinity(v)));
            }
        }

        [Test]
        public void UnknownLiquids_AreNotCalledColourless()
        {
            foreach (string f in new[] { "Milk", "C18H35O2Na", "CoCl2", "VOSO4", "" }) Assert.That(Speciation.Covers(f), Is.False, f);
            foreach (string f in new[] { "NaCl", "CuSO4", "C2H5OH", "C6H12O6" }) Assert.That(Speciation.Covers(f), Is.True, f);
            Assert.That(Mix(("Milk", 1)).Known, Is.False);
        }

        [Test]
        public void NitrogenDioxide_IsBrownerWhenWarm()
        {
            Assert.That(Speciation.NitrogenDioxideKp(25), Is.EqualTo(0.148).Within(1e-9));
            Assert.That(Speciation.TryGas("NO2", 0, 1, out var cold) && Speciation.TryGas("NO2", 60, 1, out var warm)
                        && warm[Chromophore.NitrogenDioxideGas] > 2 * cold[Chromophore.NitrogenDioxideGas]);
            Assert.That(Speciation.TryGas("CO2", 25, 1, out _), Is.False);
        }

        // ── From amounts ──────────────────────────────────────────────

        private static ReagentAmountInput Amount(string f, string state, double value, string unit, double stock) => new ReagentAmountInput
            { Formula = f, State = state, Value = value, Unit = unit, StockConcentrationM = stock };

        [Test]
        public void MixingTwoSolutions_DilutesBoth()
        {
            var mix = Speciation.Unreacted(new[] { Amount("CuSO4", "aqueous", 20, "mL", 0.1), Amount("NaCl", "aqueous", 20, "mL", 0.1) });
            Assert.That(mix.Known);
            Assert.That(mix.Ions["Cu"] / mix.Litres, Is.EqualTo(0.05).Within(1e-6));
        }

        private static List<ReactionEntry> Reactions()
            => JsonUtility.FromJson<ReactionDB>(File.ReadAllText(Find("Assets/_Project/DataSrc/reactions.json"))).reactions;

        private static string Find(string relative, [System.Runtime.CompilerServices.CallerFilePath] string here = "")
            => Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", "..", "..", relative);

        [Test]
        public void ExcessCopperSulfate_StaysBlue_AndSpentCopperSulfateDoesNot()
        {
            var r = Reactions().First(x => x.id == "rxn_014");   // CuSO4 + 2 NaOH
            var excess = LimitingReactant.Calculate(r, new Dictionary<string, double> { { "CuSO4", 0.004 }, { "NaOH", 0.002 } });
            Assert.That(Speciation.AfterReaction(r, excess, 60).Ions["Cu"], Is.EqualTo(0.003).Within(1e-9));
            var spent = LimitingReactant.Calculate(r, new Dictionary<string, double> { { "CuSO4", 0.001 }, { "NaOH", 0.01 } });
            Assert.That(Seen(Speciation.AfterReaction(r, spent, 60)).Absorbed, Is.LessThan(0.02));
        }

        [Test]
        public void StoredLiquidColours_AgreeWithTheModel()
        {
            var wrong = new List<string>();
            foreach (var r in Reactions())
            {
                if (r.visual_effects.color_from_indicator || r.id == "rxn_124") continue;   // molten NaCl is not a solution
                if (!r.products.Any(p => p.state == "aq")) continue;
                var mix = Speciation.AfterReaction(r, null, double.NaN);
                if (!mix.Known) continue;
                var seen = Seen(mix);
                string stored = r.visual_effects.color_change ?? string.Empty;
                bool ok = seen.Absorbed < 0.05 ? stored == "" || stored == "#FFFFFF"
                    : HeatResponse.TryHex(stored, out float red, out float g, out float b)
                      && Math.Abs(red - seen.R) + Math.Abs(g - seen.G) + Math.Abs(b - seen.B) < 0.03;
                if (!ok) wrong.Add($"{r.id} {r.name_en}: stored '{stored}', model {SolutionColour.Hex(seen)}");
            }
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        [Test]
        public void DryReactions_HaveAColourForTheirSolid()
        {
            foreach (var r in Reactions())
                if (r.products.Any(p => p.state == "s") && !r.products.Any(p => p.state == "aq") && !r.reactants.Any(p => p.state == "aq" || p.state == "l"))
                    Assert.That(r.visual_effects.precipitate_color, Does.Match("^#[0-9A-F]{6}$"), r.id);
        }

        // ── Solubility and temperature ────────────────────────────────

        [Test]
        public void LeadIodide_DissolvesInHotWater_LikeMeasured()
        {
            double Solubility(double c) => Math.Pow(PrecipitateModel.KspAt("PbI2", c) / 4, 1.0 / 3);
            Assert.That(Solubility(100) / Solubility(20), Is.EqualTo(4.1 / 0.76).Within(1.5));
            Assert.That(PrecipitateModel.KspAt("Ca(OH)2", 90), Is.LessThan(PrecipitateModel.KspAt("Ca(OH)2", 25)));
            Assert.That(PrecipitateModel.KspAt("BaSO4", 90), Is.EqualTo(PrecipitateModel.KspAt("BaSO4", 25)));
        }

        // ── Heated solids ─────────────────────────────────────────────

        [Test]
        public void Elements_MeltWhereTheElementTableSays()
        {
            var expected = new Dictionary<string, double> { { "I2", 113.7 }, { "S", 115.2 }, { "P", 44.2 }, { "Na", 97.8 }, { "K", 63.4 },
                { "Li", 180.5 }, { "Sn", 231.9 }, { "Pb", 327.5 }, { "Zn", 419.5 }, { "Mg", 649.9 }, { "Al", 660.3 }, { "Ca", 841.9 }, { "Ag", 961.8 } };
            foreach (var e in expected)
                Assert.That(HeatResponse.StagesOf(e.Key).First(s => s.Change == HeatChange.Melt).FromC, Is.EqualTo(e.Value).Within(0.2), e.Key);
        }

        private static HeatLook Look(string f, double now, double peak) => HeatResponse.At(f, 0.5f, 0.7f, 0.6f, now, peak);

        [Test]
        public void Decomposition_IsKeptOnCooling_ButMeltingAndHotColoursAreNot()
        {
            Assert.That(Look("CuCO3", 25, 400).Formula, Is.EqualTo("CuO + CO2"));
            Assert.That(Look("CuCO3", 25, 400).R, Is.LessThan(0.15));
            Assert.That(Look("ZnO", 25, 900).R, Is.EqualTo(0.5f).Within(1e-6));
            Assert.That(Look("ZnO", 900, 900).B, Is.LessThan(0.4));
            Assert.That(Look("Sn", 300, 300).Melted, Is.EqualTo(1));
            Assert.That(Look("Sn", 25, 300).Melted, Is.EqualTo(0));
        }

        [Test]
        public void Iodine_GivesVioletVapour_OnlyWhileHot()
        {
            Assert.That(Look("I2", 25, 25).GasStrength, Is.EqualTo(0));
            Assert.That(Look("I2", 120, 120).Gas, Is.EqualTo("I2"));
            Assert.That(Look("I2", 25, 120).GasStrength, Is.EqualTo(0));
            Assert.That(Look("I2", 190, 190).Left, Is.EqualTo(0));
        }

        [Test]
        public void EveryStage_IsWellFormed()
        {
            foreach (string f in HeatResponse.Formulas)
                foreach (var s in HeatResponse.StagesOf(f))
                {
                    Assert.That(s.FullC, Is.GreaterThan(s.FromC), f);
                    Assert.That(s.Note, Is.Not.Empty, f);
                    Assert.That(s.Hex == "" || HeatResponse.TryHex(s.Hex, out _, out _, out _), f);
                    Assert.That(s.Change != HeatChange.Decompose || s.Becomes.Length > 0, f);
                }
            for (double t = -20; t <= 1000; t += 7)
                foreach (string f in HeatResponse.Formulas)
                {
                    var l = Look(f, t, t);
                    Assert.That(l.Left >= 0 && l.Left <= 1 && l.Melted >= 0 && l.Melted <= 1 && l.R >= 0 && l.R <= 1, f + " at " + t);
                }
        }

        [Test]
        public void RedHeat_StartsAt525()
        {
            Assert.That(HeatResponse.Glow(500, out _, out _, out _), Is.EqualTo(0));
            Assert.That(HeatResponse.Glow(540, out _, out _, out _), Is.InRange(0.05, 0.2));
            Assert.That(HeatResponse.Glow(1000, out float r, out float g, out _), Is.EqualTo(1).Within(1e-6));
            Assert.That(r, Is.GreaterThan(3 * g));
            Assert.That(HeatResponse.GlowShare("Al"), Is.LessThan(HeatResponse.GlowShare("Fe")));
        }

        [Test]
        public void HeatNotes_HaveArabic()
        {
            var ar = new ArabicUi(File.ReadAllText(Find("Assets/_ProjectV3/Resources/Data/ui_ar.txt")));
            foreach (string f in HeatResponse.Formulas)
                foreach (var s in HeatResponse.StagesOf(f))
                    Assert.That(ar.Translate(s.Note), Does.Match("[\u0600-\u06FF]"), s.Note);
        }
    }
}
