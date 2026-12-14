using System.IO;
using System.Linq;
using NUnit.Framework;
using ChemLabSimV3.Domain.MolecularSimulation;
using ChemLabSimV3.Views.Layout;
using UnityEngine;

namespace ChemLabSimV3.Tests.EditMode.Views
{
    /// <summary>
    /// "Next stage" in the molecule view. The view keeps its clock in a float, and (float)0.45 is just
    /// below the double 0.45 used by the timeline, so a jump that landed exactly on a stage start
    /// still showed the previous stage (seen on the Android emulator: stage 2 → 2, 4 → 4).
    /// </summary>
    public class MoleculeViewTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        private static ReactionEntry StoredReaction(string id)
        {
            string path = Path.Combine(UnityEngine.Application.dataPath, "_Project", "DataSrc", "reactions.json");
            var db = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(path));
            return db.reactions.Single(r => r.id == id);
        }

        [Test]
        public void NextStageVisitsEveryStageInOrderThenWraps()
        {
            root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var view = MoleculeView.Create((RectTransform)root.transform);
            view.Open(MolecularReactionCatalog.HydrogenCombustion(), StoredReaction("rxn_308"), ran: false);
            Assert.That(view.Phase, Is.EqualTo(MolecularPhase.Reactants));

            var expected = new[]
            {
                MolecularPhase.BondsBreak, MolecularPhase.AtomsRearrange, MolecularPhase.BondsForm,
                MolecularPhase.Products, MolecularPhase.Reactants,
            };
            foreach (var phase in expected)
            {
                view.NextStage();
                Assert.That(view.Phase, Is.EqualTo(phase));
            }
        }
    }
}
