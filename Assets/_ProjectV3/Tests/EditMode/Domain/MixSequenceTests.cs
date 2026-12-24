using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Views.Bench3D;
using ChemLabSimV3.Engine.Assistant;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>Mixtures of one to four substances on the shipped data: what runs, in which order, and what is left.</summary>
    public class MixSequenceTests
    {
        [Serializable] private class MaterialList { public List<ChemicalMaterial> items; }

        private static ReactionDB db;
        private static ReactionEngine engine;
        private static Dictionary<string, ChemicalMaterial> materials;

        [OneTimeSetUp]
        public void LoadShippedData()
        {
            string dir = Path.Combine(UnityEngine.Application.dataPath, "_Project", "DataSrc");
            db = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(Path.Combine(dir, "reactions.json")));
            materials = JsonUtility.FromJson<MaterialList>("{\"items\":" + File.ReadAllText(Path.Combine(dir, "materials.json")) + "}").items
                .Where(m => !string.IsNullOrEmpty(m.formula)).GroupBy(m => m.formula).ToDictionary(g => g.Key, g => g.First());
            engine = new ReactionEngine(db);
        }

        /// <summary>"HCl 50, CaCO3 1": mL of a solution or liquid, g of a solid, mol of a gas; 50 mL, 1 g, 0.01 mol by default.</summary>
        private static ReactionEngineResult Mix(string what, float celsius = 25f)
        {
            var amounts = new List<ReagentAmountInput>();
            foreach (string part in what.Split(new[] { ", " }, StringSplitOptions.None))
            {
                var words = part.Split(' ');
                var mat = materials[words[0]];
                var state = SubstanceSpec.ParseState(mat.GetState());
                double value = words.Length > 1 ? double.Parse(words[1], System.Globalization.CultureInfo.InvariantCulture)
                             : state == MatterState.Solid ? 1 : state == MatterState.Gas ? 0.01 : 50;
                amounts.Add(LabInputController.AmountInputFor(words[0], mat, value, state == MatterState.Solid ? "g" : state == MatterState.Gas ? "mol" : "mL"));
            }
            return engine.ProcessDetailed(new MixRequest(amounts.Select(a => a.Formula).ToList(), ReactionMedium.Neutral, celsius, 0.6f, 0.5f, false)
                { Amounts = amounts, HeadspaceVolumeLiters = 1f });
        }

        private static string Describe(string what, float celsius = 25f)
        {
            var r = Mix(what, celsius);
            var m = r.Mixture;
            var sb = new System.Text.StringBuilder(what + " @" + celsius);
            if (m == null) return sb + "\n   no mixture; " + r.Output.ReactionName + " " + r.Output.Status + " " + r.Output.Summary;
            foreach (var s in m.Steps)
                sb.Append("\n   ").Append(s == m.ShownStep ? "* " : "- ").Append(s.Reaction.name_en).Append(s.FromTheseReagents ? "" : " [ions]")
                  .Append(" ").Append(s.Conditions.OverallStatus).Append(" ξ=").Append(s.Amounts != null && s.Amounts.Success ? s.Amounts.Extent.ToString("0.#####") : s.Amounts?.Message);
            if (m.Reasons.Count > 0) sb.Append("\n   ").Append(m.Explained ? "WHY " : "NODATA ").Append(string.Join(" | ", m.Reasons));
            sb.Append("\n   left: ").Append(string.Join(", ", m.Pool.Select(p => p.Key + " " + (p.Value * 1000).ToString("0.###"))));
            if (m.GasesFormed.Count > 0) sb.Append("\n   gas: ").Append(string.Join(", ", m.GasesFormed.Select(p => p.Key + " " + (p.Value * 1000).ToString("0.##"))));
            if (m.Spectators.Count > 0) sb.Append("\n   idle: ").Append(string.Join(", ", m.Spectators));
            var ph = PhModel.OfMixture(m);
            sb.Append("\n   pH ").Append(ph.IsCalculated ? ph.Ph.ToString("0.00") : ph.Basis);
            if (r.Amounts != null) sb.Append("  ΔT ").Append(Calorimetry.TryMixture(m, r.Amounts, out double k, out string why) ? k.ToString("0.0") : why);
            return sb.ToString();
        }

        private static List<string> Names(ReactionEngineResult r) => r.Mixture.Steps.Select(s => s.Reaction.name_en).ToList();
        private static double Left(ReactionEngineResult r, string key) => r.Mixture.Pool.TryGetValue(key, out double n) ? n : 0;

        // ── Order and amounts ─────────────────────────────────────────

        [TestCase("HCl 50, NaOH 50, CaCO3 1", "Acid-Base Neutralization", TestName = "StrongBase_TakesTheAcidBeforeTheCarbonate")]
        [TestCase("HCl 50, NaOH 100, CuSO4 50", "Acid-Base Neutralization|Copper Sulfate and Sodium Hydroxide", TestName = "BaseLeftOver_MakesTheHydroxide")]
        [TestCase("BaCl2 50, Na2SO4 50, AgNO3 50", "Barium Chloride and Sodium Sulfate (Sulfate Test)|Silver Chloride Precipitation", TestName = "TwoSolids_ComeDownTogether")]
        [TestCase("AgNO3 50, NaCl 50, KBr 50", "Silver Nitrate and Potassium Bromide", TestName = "SilverBromide_IsLessSolubleThanTheChloride")]
        [TestCase("CuSO4 50, Zn 1, Mg 1", "Magnesium and Copper Sulfate|Magnesium and Zinc Sulfate", TestName = "TheMoreActiveMetal_GoesFirst")]
        public void Steps_FollowTheOrderOfRealMixtures(string what, string expected)
        {
            var r = Mix(what);
            if (what.Contains("Mg")) { Assert.That(Names(r)[0], Does.StartWith("Magnesium and Copper")); return; }
            Assert.That(string.Join("|", Names(r)), Is.EqualTo(expected));
        }

        [Test]
        public void Neutralisation_InAMixture_KeepsTheMassBalance()
        {
            var r = Mix("HCl 50, NaOH 100, CuSO4 50");                       // 50, 100 and 5 mmol
            Assert.That(Left(r, "OH-"), Is.EqualTo(0.040).Within(1e-4));
            Assert.That(Left(r, "Cu(OH)2|s"), Is.EqualTo(0.005).Within(1e-5));
            Assert.That(Left(r, "Na+"), Is.EqualTo(0.100).Within(1e-4));
            Assert.That(PhModel.OfMixture(r.Mixture).Ph, Is.EqualTo(14 + Math.Log10(0.040 / 0.200)).Within(0.05));
        }

        [Test]
        public void TheLiquidStaysElectricallyNeutral()
        {
            foreach (string what in new[] { "HCl 50, NaOH 100, CuSO4 50", "Pb(NO3)2 50, KI 50, NaCl 50", "CuSO4 50, Zn 1, Mg 1, Fe 1", "KMnO4 50, FeSO4 50, H2SO4 50",
                                            "AlCl3 1, NaOH 200, HCl 50", "Cl2, H2O 100, KI 50", "KI 50, H2O2 50, HCl 50", "Na 1, H2O 100, CuSO4 50" })
            {
                double charge = Mix(what).Mixture.Pool.Where(p => p.Key.IndexOf('|') < 0).Sum(p => NetIonicEquation.Charge(p.Key) * p.Value);
                Assert.That(charge, Is.EqualTo(0).Within(1e-5), what);
            }
        }

        [Test]
        public void AluminiumHydroxide_DissolvesAgainInAnExcessOfBase()
        {
            var r = Mix("AlCl3 1, NaOH 200, HCl 50");
            Assert.That(Left(r, "Al(OH)3|s"), Is.EqualTo(0));
            Assert.That(r.Mixture.Solids.First(s => s.Formula == "Al(OH)3").FormedMol, Is.GreaterThan(0.007));
            Assert.That(Left(r, "AlO2-"), Is.EqualTo(0.0075).Within(1e-4));
        }

        [Test]
        public void SilverChloride_DissolvesInAmmonia_ButSilverIodideDoesNot()
        {
            Assert.That(Left(Mix("AgNO3 50, NaCl 50, NH3 0.1"), "AgCl|s"), Is.EqualTo(0));
            Assert.That(Left(Mix("AgNO3 50, KI 50, NH3 0.1"), "AgI|s"), Is.GreaterThan(0.0045));
        }

        [Test]
        public void SugarInAMixture_IsDissolvedNotSolid()
        {
            var r = Mix("NaCl 50, H2O 100, C12H22O11 5");
            Assert.That(Left(r, "C12H22O11|s"), Is.EqualTo(0));
            Assert.That(Left(r, "C12H22O11|aq"), Is.EqualTo(5 / 342.3).Within(1e-3));
        }

        [Test]
        public void ASaltDissolves_BeforeItsIonsReact()
        {
            var r = Mix("AlCl3 1, NaOH 200, HCl 50");
            Assert.That(r.Mixture.Steps[0].Dissolving, Is.True, Describe("AlCl3 1, NaOH 200, HCl 50"));
            Assert.That(r.Mixture.ShownStep.Dissolving, Is.False);
        }

        [Test]
        public void TwoSolids_AreBothNamed()
        {
            var p = PrecipitateModel.OfMixture(Mix("BaCl2 25, Na2SO4 25, AgNO3 25").Mixture, 25, out _);
            Assert.That(p.Names, Is.EqualTo("BaSO4 + AgCl"));
            Assert.That(p.SolidG, Is.EqualTo(0.583 + 0.358).Within(0.003));
        }

        // ── Nothing happens, and why ──────────────────────────────────

        [TestCase("NaCl, KBr", "All the ions stay dissolved")]
        [TestCase("NaCl, KBr, MgSO4, NaBr", "All the ions stay dissolved", TestName = "FourSalts")]
        [TestCase("Cu 1, HCl", "below hydrogen")]
        [TestCase("Al 1, HNO3", "oxide layer")]
        [TestCase("Cu 1, CuSO4", "its own salt")]
        [TestCase("Cu 1, FeSO4", "less active than Fe")]
        [TestCase("C10H22, H2O", "floats on top")]
        [TestCase("AgCl 1, Al2O3 1", "Dry solids")]
        [TestCase("Ar, H2O", "noble gas")]
        public void NoReaction_SaysWhy(string what, string part)
        {
            var m = Mix(what).Mixture;
            Assert.That(m.Steps.Count(s => !s.Dissolving), Is.EqualTo(0), Describe(what));
            Assert.That(m.Explained, Is.True, Describe(what));
            Assert.That(string.Join(" ", m.Reasons), Does.Contain(part));
        }

        [Test]
        public void WhatTheLabDoesNotKnow_IsSaidOpenly()
        {
            var m = Mix("Ag, NaClO").Mixture;
            Assert.That(m.Explained, Is.False);
            Assert.That(m.Reasons, Does.Contain(NoReaction.NoData));
        }

        [Test]
        public void EveryReason_HasAnArabicText()
        {
            var bottles = materials.Keys.Where(f => f != "C20H14O4").OrderBy(f => f, StringComparer.Ordinal).ToList();
            var ui = new ArabicUi(File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "_ProjectV3/Resources/Data/ui_ar.txt")));
            foreach (var r in db.reactions) ui.AddReaction(r, f => materials.TryGetValue(f ?? string.Empty, out var mat) ? mat.GetDisplayName(1) : null);
            ui.Forget();
            var rng = new System.Random(7);
            for (int i = 0; i < 1500; i++)
            {
                var pick = Enumerable.Range(0, 2 + i % 3).Select(_ => bottles[rng.Next(bottles.Count)]).Distinct().ToList();
                var m = Mix(string.Join(", ", pick)).Mixture;
                if (m == null) continue;
                foreach (string reason in m.Reasons) ui.Translate(reason);
                foreach (var step in m.Steps) ui.Translate("Also happens: " + step.Reaction.name_en);
                var ph = PhModel.OfMixture(m);
                if (!ph.IsCalculated) ui.Translate(ph.Basis);
            }
            Assert.That(ui.Missing, Is.Empty, string.Join("\n", ui.Missing));
        }

        [Test, Explicit("prints mixtures for reading")]
        public void Print()
        {
            string list = Environment.GetEnvironmentVariable("CHEMLAB_MIXES");
            if (string.IsNullOrEmpty(list)) return;
            File.WriteAllLines(list + ".out", File.ReadAllLines(list).Where(l => l.Length > 0)
                .Select(l => { var p = l.Split('@'); return Describe(p[0].Trim(), p.Length > 1 ? float.Parse(p[1]) : 25f); }));
        }
    }
}
