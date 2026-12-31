using System.IO;
using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    public class ReactionDatabaseConservationTests
    {
        [Test]
        public void ShippedReactionDatabase_AllBalanceableEntriesConserveAtomsAndMass()
        {
            const string path = "Assets/_Project/DataSrc/reactions.json";
            Assert.That(File.Exists(path), Is.True, "Shipped reaction data file is missing.");
            var database = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(path));
            Assert.That(database, Is.Not.Null);
            Assert.That(database.reactions, Is.Not.Null);
            Assert.That(database.reactions.Count, Is.GreaterThan(0));

            int skipped = 0;
            int checkedCount = 0;
            var failures = new System.Text.StringBuilder();
            foreach (var reaction in database.reactions)
            {
                if (reaction == null) continue;
                if (reaction.skip_balance) { skipped++; continue; }
                checkedCount++;
                var report = ConservationValidator.Validate(reaction);
                if (!report.IsValid)
                {
                    failures.AppendLine(reaction.id + " " + reaction.name_en + ": " + report.Summary);
                    if (report.Issues != null)
                        foreach (var issue in report.Issues)
                            if (issue.Severity == ValidationSeverity.Error)
                                failures.AppendLine("  " + issue.Law + ": " + issue.Detail);
                }
            }

            Assert.That(failures.Length, Is.EqualTo(0), failures.ToString());
            Assert.That(checkedCount + skipped, Is.EqualTo(database.reactions.Count));
            Assert.That(checkedCount, Is.GreaterThan(700));
        }
    }
}
