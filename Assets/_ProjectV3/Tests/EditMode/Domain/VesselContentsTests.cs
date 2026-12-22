using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>Live contents of the beaker: hand-calculated amounts, concentrations and conservation of mass.</summary>
    public class VesselContentsTests
    {
        private static ReactionDB db;

        [OneTimeSetUp]
        public void LoadShippedData()
            => db = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(
                Path.Combine(UnityEngine.Application.dataPath, "_Project", "DataSrc", "reactions.json")));

        private static ReactionEntry Get(string id) => db.reactions.First(r => r.id == id);

        private static ReagentAmountInput Solution(string formula, double ml, float molar)
            => new ReagentAmountInput { Formula = formula, Value = ml, Unit = "mL", State = "aqueous", StockConcentrationM = molar, StockLabel = molar + " M" };

        private static ReagentAmountInput Solid(string formula, double grams)
            => new ReagentAmountInput { Formula = formula, Value = grams, Unit = "g", State = "solid" };

        private static VesselContents After(ReactionEntry r, double fraction, params ReagentAmountInput[] amounts)
            => VesselContents.After(r, AmountEvaluator.Evaluate(r, amounts), true, true, fraction);

        private static ContentLine Line(VesselContents c, string formula) => c.Lines.Find(l => l.Formula == formula);

        [Test]
        public void BeforeMixing_OnlyReagentA_IsInTheBeaker()
        {
            var c = VesselContents.Before(new List<ReagentAmountInput> { Solution("HCl", 25, 1f), Solution("NaOH", 50, 1f) });
            Assert.That(c.Stage, Is.EqualTo(ContentsStage.BeforeMixing));
            Assert.That(c.Lines.Select(l => l.Role), Is.EqualTo(new[] { ContentRole.InBeaker, ContentRole.Waiting }));
            Assert.That(c.Volume.Ml, Is.EqualTo(25));
            Assert.That(c.Lines[0].Moles, Is.EqualTo(0.025).Within(1e-9));
            Assert.That(c.Lines[1].Molar, Is.EqualTo(1.0).Within(1e-6));
        }

        [Test]
        public void Neutralisation_LeavesTheExcessAndTheSalt()
        {
            // 25 mL 1 M HCl + 50 mL 1 M NaOH: 25 mmol NaCl and 25 mmol NaOH in 75 mL → 0.333 M each.
            var c = After(Get("rxn_001"), 1, Solution("HCl", 25, 1f), Solution("NaOH", 50, 1f));
            Assert.That(c.Stage, Is.EqualTo(ContentsStage.Finished));
            Assert.That(Line(c, "HCl"), Is.Null);
            Assert.That(Line(c, "NaOH").Moles, Is.EqualTo(0.025).Within(1e-9));
            Assert.That(Line(c, "NaOH").Molar, Is.EqualTo(1.0 / 3.0).Within(1e-6));
            Assert.That(Line(c, "NaCl").Molar, Is.EqualTo(1.0 / 3.0).Within(1e-6));
            Assert.That(Line(c, "NaCl").Grams, Is.EqualTo(0.025 * 58.44).Within(0.002));
        }

        [Test]
        public void HalfWay_ShowsHalfOfTheProduct()
        {
            var c = After(Get("rxn_006"), 0.5, Solution("AgNO3", 10, 0.1f), Solution("NaCl", 10, 0.1f));
            Assert.That(c.Stage, Is.EqualTo(ContentsStage.Reacting));
            Assert.That(Line(c, "AgCl").Moles, Is.EqualTo(0.0005).Within(1e-9));
            Assert.That(Line(c, "AgCl").State, Is.EqualTo("s"));
            Assert.That(double.IsNaN(Line(c, "AgCl").Molar), "a precipitate has no concentration");
            Assert.That(Line(c, "AgNO3").Moles, Is.EqualTo(0.0005).Within(1e-9));
        }

        [TestCase(0.0)]
        [TestCase(0.37)]
        [TestCase(1.0)]
        public void Mass_IsConserved_WhileTheReactionRuns(double fraction)
        {
            var c = After(Get("rxn_009"), fraction, Solid("CaCO3", 2), Solution("HCl", 25, 1f));
            double start = 2 + 0.025 * MolarMass.Of("HCl").GramsPerMole;
            Assert.That(c.Lines.Sum(l => l.Grams), Is.EqualTo(start).Within(0.003));
        }

        [Test]
        public void ASubstanceOnBothSides_IsOneLine()
        {
            var r = Get("rxn_416");   // NaCl(s) + H2O(l) → NaCl(aq) + H2O(l)
            var water = new ReagentAmountInput { Formula = "H2O", Value = 100, Unit = "mL", State = "liquid", DensityGPerMl = 0.997f };
            var c = After(r, 1, Solid("NaCl", 5.844), water);
            Assert.That(c.Lines.Count(l => l.Formula == "H2O"), Is.EqualTo(1));
            Assert.That(Line(c, "H2O").Grams, Is.EqualTo(99.7).Within(0.1));
            Assert.That(c.Lines.Single(l => l.Formula == "NaCl").Molar, Is.EqualTo(1.0).Within(0.01));
        }

        [Test]
        public void PartlyReacted_GivesNoNumbers()
        {
            var r = Get("rxn_001");
            var evaluation = AmountEvaluator.Evaluate(r, new[] { Solution("HCl", 25, 1f), Solution("NaOH", 25, 1f) });
            var c = VesselContents.After(r, evaluation, true, false, 1);
            Assert.That(c.Stage, Is.EqualTo(ContentsStage.PartlyReacted));
            Assert.That(c.Lines.All(l => double.IsNaN(l.Moles)));
            Assert.That(Line(c, "NaCl"), Is.Not.Null);
        }

        [TestCase("rxn_112")]   // esterification
        [TestCase("rxn_137")]   // acetic acid ionising
        [TestCase("rxn_130")]   // N2 + 3 H2
        public void Equilibria_AreNotShownAsComplete(string id)
        {
            var r = Get(id);
            Assert.That(VesselContents.StopsAtEquilibrium(r), Is.True);
            var amounts = r.reactants.Select(c => new ReagentAmountInput { Formula = c.formula, Value = 1, Unit = "mol", State = c.state }).ToList();
            var c2 = VesselContents.After(r, AmountEvaluator.Evaluate(r, amounts), true, true, 1);
            Assert.That(c2.Stage, Is.EqualTo(ContentsStage.Equilibrium));
            Assert.That(c2.Lines.All(l => double.IsNaN(l.Moles)));
        }

        [Test]
        public void NotReacted_KeepsTheReagents()
        {
            var r = Get("rxn_001");
            var evaluation = AmountEvaluator.Evaluate(r, new[] { Solution("HCl", 25, 1f), Solution("NaOH", 25, 1f) });
            var c = VesselContents.After(r, evaluation, false, false, 0);
            Assert.That(c.Stage, Is.EqualTo(ContentsStage.NotReacted));
            Assert.That(c.Lines.Select(l => l.Formula), Is.EqualTo(new[] { "HCl", "NaOH" }));
            Assert.That(Line(c, "HCl").Molar, Is.EqualTo(0.5).Within(1e-6), "diluted by the other solution");
        }

        [Test]
        public void UnknownConcentration_IsNotGuessed()
        {
            var c = VesselContents.Before(new List<ReagentAmountInput> { Solution("Milk", 25, 0f) });
            Assert.That(double.IsNaN(c.Lines[0].Moles));
            Assert.That(double.IsNaN(c.Lines[0].Grams));
        }
    }
}
