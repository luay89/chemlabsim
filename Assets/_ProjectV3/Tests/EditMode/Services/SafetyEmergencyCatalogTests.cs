using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ChemLabSimV3.Data;

namespace ChemLabSimV3.Tests.EditMode.Services
{
    public class SafetyEmergencyCatalogTests
    {
        [Test]
        public void CatalogContainsAllCoreEmergencyCategories()
        {
            var ids = new HashSet<string>(SafetyEmergencyCatalog.All.Select(s => s.Id));
            string[] required =
            {
                "eye_chemical", "skin_chemical", "inhalation", "ingestion",
                "thermal_burn", "chemical_burn", "uv_eye", "heat_exhaustion",
                "heat_stroke", "electrical", "cold_injury", "spill"
            };

            foreach (string id in required)
                Assert.IsTrue(ids.Contains(id), "Missing safety scenario: " + id);
        }

        [Test]
        public void EveryScenarioHasSymptomsActionsEscalationAndSources()
        {
            Assert.GreaterOrEqual(SafetyEmergencyCatalog.All.Length, 12);
            foreach (var scenario in SafetyEmergencyCatalog.All)
            {
                Assert.IsNotEmpty(scenario.Id);
                Assert.IsNotEmpty(scenario.Title);
                Assert.IsNotEmpty(scenario.Symptoms, scenario.Id);
                Assert.IsNotEmpty(scenario.ImmediateActions, scenario.Id);
                Assert.IsNotEmpty(scenario.Avoid, scenario.Id);
                Assert.IsNotEmpty(scenario.Escalation, scenario.Id);
                Assert.IsNotEmpty(scenario.Sources, scenario.Id);
            }
        }

        [Test]
        public void ChemicalIngestionWarnsAgainstInducingVomiting()
        {
            var scenario = SafetyEmergencyCatalog.All.Single(s => s.Id == "ingestion");
            StringAssert.Contains("Do NOT induce vomiting", scenario.Avoid);
        }

        [Test]
        public void HeatStrokeRequiresEmergencyServicesAndRapidCooling()
        {
            var scenario = SafetyEmergencyCatalog.All.Single(s => s.Id == "heat_stroke");
            StringAssert.Contains("Call local emergency services", scenario.ImmediateActions);
            StringAssert.Contains("rapid active cooling", scenario.ImmediateActions);
        }

        [Test]
        public void ThermalBurnIncludesTwentyMinuteCoolingAndNoIce()
        {
            var scenario = SafetyEmergencyCatalog.All.Single(s => s.Id == "thermal_burn");
            StringAssert.Contains("20 minutes", scenario.ImmediateActions);
            StringAssert.Contains("Do not use ice", scenario.Avoid);
        }
    }
}
