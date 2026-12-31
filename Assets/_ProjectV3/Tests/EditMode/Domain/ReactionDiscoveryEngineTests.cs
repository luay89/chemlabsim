using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Engine;
using ChemLabSimV3.Engine.Assistant;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    public class ReactionDiscoveryEngineTests
    {
        private ReactionDiscoveryEngine engine;

        [SetUp]
        public void SetUp()
        {
            const string path = "Assets/_Project/DataSrc/reactions.json";
            Assert.That(File.Exists(path), Is.True, "Reaction database source file is required.");
            var db = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(path));
            engine = new ReactionDiscoveryEngine(new ReactionRegistry(db));
        }

        [Test]
        public void Search_HeatAndGas_ReturnsOnlyDatabaseReactionsWithBothEvidenceTypes()
        {
            var results = engine.Search("Find reactions that produce heat and gas");
            Assert.That(results, Is.Not.Empty);
            Assert.That(results.All(x => x.Reaction.GetProducesGas() || x.Reaction.products.Any(p => p != null && p.state == "g")), Is.True);
            Assert.That(results.All(x => x.Reaction.enthalpyKJPerMol < 0f || (x.Reaction.visual_effects != null && x.Reaction.visual_effects.temperature_delta > 0f)), Is.True);
            Assert.That(results.All(x => !string.IsNullOrWhiteSpace(x.MatchReason)), Is.True);
        }

        [Test]
        public void Search_GasOnly_ContainsVinegarAndBakingSodaReaction()
        {
            var results = engine.Search("gas and bubbles", 100);
            Assert.That(results.Any(x => x.Reaction.id == "rxn_002"), Is.True);
        }

        [Test]
        public void Search_UnknownFreeText_ReturnsNoInventedResults()
        {
            Assert.That(engine.Search("xyzzy quantum moon cheese").Count, Is.EqualTo(0));
        }

        [Test]
        public void Search_RespectsMaximumResultCount()
        {
            Assert.That(engine.Search("gas", 3).Count, Is.LessThanOrEqualTo(3));
        }
    }
}
