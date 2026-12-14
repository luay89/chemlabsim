using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ChemLabSimV3.Domain.MolecularSimulation;
using UnityEngine;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>Molecular view of rxn_308 (2 H2 + O2 → 2 H2O): atoms, bonds, geometry and animation.</summary>
    public class MolecularReactionScriptTests
    {
        private const double Tol = 1e-9;
        private MolecularReactionScript script;

        [SetUp]
        public void SetUp() => script = MolecularReactionCatalog.HydrogenCombustion();

        private static ReactionEntry StoredReaction(string id)
        {
            // Fully qualified: ChemLabSimV3.Tests.EditMode.Application is a namespace and would shadow it.
            string path = Path.Combine(UnityEngine.Application.dataPath, "_Project", "DataSrc", "reactions.json");
            var db = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(path));
            return db.reactions.Single(r => r.id == id);
        }

        [Test]
        public void MatchesTheEquationStoredForRxn308()
        {
            var r = StoredReaction("rxn_308");
            var problems = script.Validate(
                r.reactants.Select(c => (c.formula, (double)c.stoich)),
                r.products.Select(c => (c.formula, (double)c.stoich)));
            Assert.That(problems, Is.Empty, string.Join("; ", problems));
        }

        [Test]
        public void BrokenAndFormedBondsAreComputedFromTheStructures()
        {
            Assert.That(script.Describe(script.BrokenBonds), Is.EqualTo("2 H–H, 1 O=O"));
            Assert.That(script.Describe(script.FormedBonds), Is.EqualTo("4 H–O"));
            Assert.That(script.KeptBonds, Is.Empty);
        }

        [Test]
        public void AtomsAreConservedAndEachIsUsedOnce()
        {
            var before = script.Reactants.SelectMany(m => m.AtomIds).OrderBy(x => x).ToList();
            var after = script.Products.SelectMany(m => m.AtomIds).OrderBy(x => x).ToList();
            Assert.That(after, Is.EqualTo(before));
            Assert.That(before.Count(id => script.Elements[id] == "H"), Is.EqualTo(4));
            Assert.That(before.Count(id => script.Elements[id] == "O"), Is.EqualTo(2));
        }

        [Test]
        public void ReactantStructuresUseMeasuredBondLengths()
        {
            var f = script.Evaluate(0);
            Assert.That((f.Positions["Ha1"] - f.Positions["Ha2"]).Length, Is.EqualTo(MolecularGeometry.HH).Within(Tol));
            Assert.That((f.Positions["Hb1"] - f.Positions["Hb2"]).Length, Is.EqualTo(MolecularGeometry.HH).Within(Tol));
            Assert.That((f.Positions["O1"] - f.Positions["O2"]).Length, Is.EqualTo(MolecularGeometry.OO).Within(Tol));
        }

        [Test]
        public void WaterHasTheMeasuredLengthAndAngle()
        {
            var f = script.Evaluate(1);
            foreach (var (o, h1, h2) in new[] { ("O1", "Ha1", "Ha2"), ("O2", "Hb1", "Hb2") })
            {
                var a = f.Positions[h1] - f.Positions[o];
                var b = f.Positions[h2] - f.Positions[o];
                Assert.That(a.Length, Is.EqualTo(MolecularGeometry.OH).Within(Tol));
                Assert.That(b.Length, Is.EqualTo(MolecularGeometry.OH).Within(Tol));
                double angle = Math.Acos((a.X * b.X + a.Y * b.Y) / (a.Length * b.Length)) * 180 / Math.PI;
                Assert.That(angle, Is.EqualTo(MolecularGeometry.HOH).Within(1e-6));
            }
        }

        [Test]
        public void BondsFadeOutAndInInTheRightPhases()
        {
            var start = script.Evaluate(0);
            Assert.That(start.Phase, Is.EqualTo(MolecularPhase.Reactants));
            Assert.That(start.Bonds.Where(b => script.BrokenBonds.Contains(b.Bond)).All(b => b.Alpha == 1.0));
            Assert.That(start.Bonds.Where(b => script.FormedBonds.Contains(b.Bond)).All(b => b.Alpha == 0.0));

            var middle = script.Evaluate(0.6);
            Assert.That(middle.Phase, Is.EqualTo(MolecularPhase.AtomsRearrange));
            Assert.That(middle.Bonds.All(b => b.Alpha == 0.0), "no bond is drawn while atoms rearrange");

            var end = script.Evaluate(1);
            Assert.That(end.Phase, Is.EqualTo(MolecularPhase.Products));
            Assert.That(end.Bonds.Where(b => script.BrokenBonds.Contains(b.Bond)).All(b => b.Alpha == 0.0));
            Assert.That(end.Bonds.Where(b => script.FormedBonds.Contains(b.Bond)).All(b => b.Alpha == 1.0));
        }

        [Test]
        public void PhasesFollowTheTimeline()
        {
            Assert.That(MolecularReactionScript.PhaseAt(0.1), Is.EqualTo(MolecularPhase.Reactants));
            Assert.That(MolecularReactionScript.PhaseAt(0.3), Is.EqualTo(MolecularPhase.BondsBreak));
            Assert.That(MolecularReactionScript.PhaseAt(0.6), Is.EqualTo(MolecularPhase.AtomsRearrange));
            Assert.That(MolecularReactionScript.PhaseAt(0.8), Is.EqualTo(MolecularPhase.BondsForm));
            Assert.That(MolecularReactionScript.PhaseAt(0.95), Is.EqualTo(MolecularPhase.Products));
        }

        [Test]
        public void StoredEnthalpyIsExothermicAndSourced()
        {
            // The view quotes this value; it must stay the sourced one (2 × ΔfH°(H2O, g), CODATA 1989).
            var r = StoredReaction("rxn_308");
            Assert.That(r.enthalpyKJPerMol, Is.EqualTo(-483.65f).Within(0.01f));
            Assert.That(r.enthalpySource, Does.Contain("CODATA"));
        }

        [Test]
        public void ValidationCatchesAMismatchedEquation()
        {
            var problems = script.Validate(new[] { ("H2", 1.0), ("O2", 1.0) }, new[] { ("H2O", 2.0) });
            Assert.That(problems, Has.Some.Contains("reactants differ"));
        }

        [Test]
        public void OtherReactionsSayWhyThereIsNoView()
        {
            Assert.That(MolecularReactionCatalog.TryGet("rxn_032", out var s, out var reason), Is.False);
            Assert.That(s, Is.Null);
            Assert.That(reason, Does.Contain("measured"));
        }

        [Test]
        public void FormulaParserCountsSimpleFormulas()
        {
            Assert.That(FormulaParser.TryCount("CH3COOH", out var c), Is.True);
            Assert.That(c["C"], Is.EqualTo(2));
            Assert.That(c["H"], Is.EqualTo(4));
            Assert.That(c["O"], Is.EqualTo(2));
            Assert.That(FormulaParser.TryCount("Ca(OH)2", out _), Is.False);
        }
    }
}
