using NUnit.Framework;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Data;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    public class ConservationAndPressureTests
    {
        [Test]
        public void CopperElectrolysis_IncludesImplicitSolventWater_InAtomAndMassBalance()
        {
            var reaction = new ReactionEntry
            {
                id = "rxn_123",
                name_en = "Copper Electroplating",
                solvent_water = 2,
                reactants = new System.Collections.Generic.List<ReactionChemical>
                {
                    new ReactionChemical { formula = "CuSO4", state = "aq", stoich = 2 }
                },
                products = new System.Collections.Generic.List<ReactionChemical>
                {
                    new ReactionChemical { formula = "Cu", state = "s", stoich = 2 },
                    new ReactionChemical { formula = "O2", state = "g", stoich = 1 },
                    new ReactionChemical { formula = "H2SO4", state = "aq", stoich = 2 }
                }
            };

            var report = ConservationValidator.Validate(reaction);
            Assert.That(report.IsValid, Is.True, report.Summary);
            Assert.That(report.IsClean, Is.True, report.Summary);
        }

        [Test]
        public void MissingSolventWater_IsReportedAsAnAtomBalanceError()
        {
            var reaction = new ReactionEntry
            {
                name_en = "Unbalanced electrolysis",
                solvent_water = 1,
                reactants = new System.Collections.Generic.List<ReactionChemical>
                {
                    new ReactionChemical { formula = "CuSO4", state = "aq", stoich = 2 }
                },
                products = new System.Collections.Generic.List<ReactionChemical>
                {
                    new ReactionChemical { formula = "Cu", state = "s", stoich = 2 },
                    new ReactionChemical { formula = "O2", state = "g", stoich = 1 },
                    new ReactionChemical { formula = "H2SO4", state = "aq", stoich = 2 }
                }
            };

            var report = ConservationValidator.Validate(reaction);
            Assert.That(report.IsValid, Is.False);
        }

        [Test]
        public void OpenVesselPressure_RemainsAtAmbientDespiteGasProduction()
        {
            var state = new ReactionState
            {
                IsClosedContainer = false,
                InitialPressureAtm = 1f,
                HeadspaceVolumeLiters = 0.25f,
                TemperatureC = 80f,
                Products = new[] { new SpeciesState { Phase = Phase.Gas, Moles = 0.5f } }
            };

            Assert.That(GasPressureModel.CalculateAtm(state), Is.EqualTo(1f).Within(1e-6));
        }

        [Test]
        public void ClosedVesselPressure_IncludesGasPartialPressureAndAmbientPressure()
        {
            var state = new ReactionState
            {
                IsClosedContainer = true,
                InitialPressureAtm = 1f,
                HeadspaceVolumeLiters = 1f,
                TemperatureC = 25f,
                Products = new[] { new SpeciesState { Phase = Phase.Gas, Moles = 0.1f } }
            };

            float pressure = GasPressureModel.CalculateAtm(state);
            Assert.That(pressure, Is.GreaterThan(1f));
            Assert.That(pressure, Is.EqualTo(1f + EnergyModel.CalcPressure(0.1f, 298.15f, 1f)).Within(1e-4));
        }

        [Test]
        public void OpenVessel_GasEscapeUsesStableFirstOrderDecayAndTracksEscapedMoles()
        {
            var gas = new SpeciesState { Formula = "O2", Phase = Phase.Gas, Moles = 1f };
            var state = new ReactionState
            {
                IsClosedContainer = false,
                GasEscapeRatePerSec = 1f,
                Products = new[] { gas }
            };

            float escaped = PhaseInteractionModel.ApplyGasEscape(state, 1f);
            float expected = 1f - UnityEngine.Mathf.Exp(-1f);
            Assert.That(escaped, Is.EqualTo(expected).Within(1e-5));
            Assert.That(gas.Moles, Is.EqualTo(UnityEngine.Mathf.Exp(-1f)).Within(1e-5));
            Assert.That(state.EscapedGasMoles, Is.EqualTo(expected).Within(1e-5));
        }


        [Test]
        public void LabInputViewModel_SealedVesselConfiguresClosedPressureBoundary()
        {
            var input = new LabInputViewModel { IsClosedContainer = true };
            var request = input.ToMixRequest();
            Assert.That(request.IsClosedContainer, Is.True);
            Assert.That(request.PressureAtm, Is.EqualTo(1f));
            Assert.That(request.HeadspaceVolumeLiters, Is.EqualTo(0.05f));
            Assert.That(request.GasEscapeRatePerSec, Is.EqualTo(0f));
            Assert.That(request.MaxPressureAtm, Is.EqualTo(4f));
        }

        [Test]
        public void LabInputViewModel_DefaultVesselRemainsOpenAndVented()
        {
            var request = new LabInputViewModel().ToMixRequest();
            Assert.That(request.IsClosedContainer, Is.False);
            Assert.That(request.GasEscapeRatePerSec, Is.EqualTo(0.5f));
            Assert.That(request.HeadspaceVolumeLiters, Is.EqualTo(1f));
        }

        [Test]
        public void ClosedVessel_DoesNotVentGas()
        {
            var gas = new SpeciesState { Formula = "O2", Phase = Phase.Gas, Moles = 1f };
            var state = new ReactionState
            {
                IsClosedContainer = true,
                GasEscapeRatePerSec = 10f,
                Products = new[] { gas }
            };

            Assert.That(PhaseInteractionModel.ApplyGasEscape(state, 1f), Is.EqualTo(0f));
            Assert.That(gas.Moles, Is.EqualTo(1f));
            Assert.That(state.EscapedGasMoles, Is.EqualTo(0f));
        }
    }
}
