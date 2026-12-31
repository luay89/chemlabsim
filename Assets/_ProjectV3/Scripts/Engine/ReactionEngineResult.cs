// ChemLabSim v3 — Reaction Engine Detailed Result
// Full output from ReactionEngine.ProcessDetailed(), including the matched
// reaction entry and pipeline evaluation needed by SimulationStepper.

namespace ChemLabSimV3.Engine
{
    /// <summary>
    /// Complete result of processing a mix request through ReactionEngine,
    /// including data required to start a live SimulationStepper run.
    /// </summary>
    public struct ReactionEngineResult
    {
        public ReactionOutput Output;
        public ReactionEntry Reaction;
        public PipelineResult Pipeline;
        public ConditionInput ConditionInput;

        /// <summary>Moles, limiting reactant and theoretical yield from the student's amounts; null without amounts.</summary>
        public Chemistry.AmountEvaluation Amounts;

        /// <summary>Every reaction of the mixture and what is left at the end; null without amounts.</summary>
        public Chemistry.MixOutcome Mixture;

        public bool Found => Output.Found;
    }
}
