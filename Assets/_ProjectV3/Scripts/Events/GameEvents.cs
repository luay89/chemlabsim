// ChemLabSim v3 — Game Event Definitions
// All event structs implement IGameEvent for type-safety with EventBus.
// Each struct is a plain data carrier — no logic.

namespace ChemLabSimV3.Events
{
    /// <summary>Marker interface for all events flowing through <see cref="EventBus"/>.</summary>
    public interface IGameEvent { }

    // ----------------------------------------------
    //  Reaction Events
    // ----------------------------------------------

    /// <summary>Fired after a reaction is evaluated (success, fail, or partial).</summary>
    public struct ReactionEvaluatedEvent : IGameEvent
    {
        public ReactionEvaluationInput Input;
        public ReactionEvaluationResult Result;

        public ReactionEvaluatedEvent(ReactionEvaluationInput input, ReactionEvaluationResult result)
        {
            Input = input;
            Result = result;
        }
    }

    /// <summary>
    /// Fired after every mix: moles, limiting reactant and theoretical yield from the student's
    /// amounts. Evaluation is null when no amounts were given or no reaction was found.
    /// </summary>
    public struct StoichiometryEvaluatedEvent : IGameEvent
    {
        public Engine.Chemistry.AmountEvaluation Evaluation;
        public ReactionEntry Reaction;
        public bool Proceeded;   // the engine let the reaction run (Success or Partial)
        public bool Complete;    // the engine ran it to completion (Success)
        public Engine.Chemistry.MixOutcome Mixture;   // every step and what is left; null without amounts
    }

    /// <summary>The student added drops of an acid–base indicator to the beaker (ordinary mixing), or took it away.</summary>
    public struct MixIndicatorChangedEvent : IGameEvent
    {
        public int Indicator;                           // index in Indicators.All, −1 = none
    }

    /// <summary>
    /// Stage 6 titration: the state after setting up or adding titrant. Active = false ends the
    /// titration (the pH meter goes back to the beaker's experiment).
    /// </summary>
    public struct TitrationUpdatedEvent : IGameEvent
    {
        public bool Active;
        public bool Supported;
        public string Message;                          // reason when unsupported
        public Engine.Chemistry.TitrationPoint Point;   // valid when Supported
        public double EquivalenceMl;
        public string Analyte;
        public string Titrant;
        public double AnalyteMl;
        public int Indicator;                           // index in Indicators.All, −1 = none
    }

    /// <summary>
    /// Heating lab (physical change): the sample's state from PhaseHeatingModel. Active = false
    /// ends the experiment; Supported = false carries the reason in Message.
    /// </summary>
    public struct HeatingUpdatedEvent : IGameEvent
    {
        public bool Active;
        public bool Supported;
        public string Message;
        public string Formula;
        public double TemperatureC;
        public Engine.Chemistry.SamplePhase Phase;
        public double LiquidMl;          // NaN when unknown
        public double SolidMl;           // 0 when there is no solid
        public double VaporizedG;
        public double TimeS;             // simulated time
        public bool HeaterOn;
        public double PowerW;
        public double BoilingPointC;
        public float EvaporationVisual;  // 0..1, illustrative only (evaporation is not modelled)
    }

    /// <summary>Stage 6 flame test of reagent A.</summary>
    public struct FlameTestEvent : IGameEvent
    {
        public Engine.Chemistry.FlameTestResult Result;
    }

    /// <summary>Fired when the user's mix request cannot be matched to any known reaction.</summary>
    public struct ReactionNotFoundEvent : IGameEvent
    {
        public string Message;
        public Engine.Chemistry.MixOutcome Mixture;   // the unreacted mixture and the reasons; null without amounts
    }

    // ----------------------------------------------
    //  Progress Events
    // ----------------------------------------------

    /// <summary>Fired after ProgressController updates session state (score, level, counters).</summary>
    public struct ProgressUpdatedEvent : IGameEvent
    {
        public Data.ProgressState State;
        public int ScoreDelta;
    }

    /// <summary>Fired when the player advances to a new level.</summary>
    public struct LevelUpEvent : IGameEvent
    {
        public int NewLevel;
        public string LessonTitle;
    }

    // ----------------------------------------------
    //  Achievement Events
    // ----------------------------------------------

    /// <summary>Fired when an achievement is unlocked.</summary>
    public struct AchievementUnlockedEvent : IGameEvent
    {
        public string AchievementId;
        public string DisplayName;
    }

    // ----------------------------------------------
    //  Challenge Events
    // ----------------------------------------------

    /// <summary>Fired when a new challenge is assigned for the current level.</summary>
    public struct ChallengeAssignedEvent : IGameEvent
    {
        public string ChallengeId;
        public string Title;
        public int Level;
    }

    /// <summary>Fired when the current challenge is completed.</summary>
    public struct ChallengeCompletedEvent : IGameEvent
    {
        public string ChallengeId;
        public int RewardPoints;
    }

    // ----------------------------------------------
    //  Objective Events
    // ----------------------------------------------

    /// <summary>Fired when a new objective is assigned for the current level.</summary>
    public struct ObjectiveAssignedEvent : IGameEvent
    {
        public string ObjectiveId;
        public string Title;
        public int Level;
    }

    /// <summary>Fired when the current lesson objective is completed.</summary>
    public struct ObjectiveCompletedEvent : IGameEvent
    {
        public string ObjectiveId;
    }

    // ----------------------------------------------
    //  Quiz Events
    // ----------------------------------------------

    /// <summary>Fired when it is time to show a quiz question.</summary>
    public struct QuizRequestedEvent : IGameEvent
    {
        public string ReactionId;
    }

    /// <summary>Fired after the player answers a quiz question.</summary>
    public struct QuizAnsweredEvent : IGameEvent
    {
        public string QuestionId;
        public bool Correct;
    }

    /// <summary>Fired by QuizPanelView when the student clicks an answer button.
    /// QuizController determines correctness — the view has no logic.</summary>
    public struct QuizOptionSelectedEvent : IGameEvent
    {
        public int SelectedIndex;
    }

    // ----------------------------------------------
    //  Language Events
    // ----------------------------------------------

    /// <summary>Fired when the display language changes.</summary>
    public struct LanguageChangedEvent : IGameEvent
    {
        public int LanguageIndex;  // 0 = English, 1 = Arabic
    }

    // ----------------------------------------------
    //  Input Events
    // ----------------------------------------------

    /// <summary>Fired when any lab input control changes (reagent, slider, toggle).</summary>
    public struct InputChangedEvent : IGameEvent { }

    /// <summary>Fired when the temperature or stirring sliders move. Carries the raw
    /// values so subscribers (e.g. <see cref="Controllers.FXController"/>) can drive
    /// continuous environmental VFX without reaching into the input layer.</summary>
    public struct EnvironmentChangedEvent : IGameEvent
    {
        public float Temperature; // °C, 0–100
        public float Stirring;    // 0–1
    }

    /// <summary>Fired by <see cref="Controllers.FXController"/> with the computed
    /// continuous environmental VFX parameters (heat / steam / vortex). Views
    /// translate these into particle emission rates, rotation, distortion, etc.</summary>
    public struct EnvironmentFxChangedEvent : IGameEvent
    {
        public float HeatIntensity;     // 0–1, 0 below 50°C, ramps to 1 at 100°C
        public float SteamEmissionRate; // particles per second (0–30)
        public float ScreenDistortion;  // 0–1 normalised distortion strength
        public float VortexSpinSpeed;   // deg/sec around vessel axis (0 below 20% stirring)
        public bool  ShowVortex;        // true when stirring > 0.20
    }

    /// <summary>Fired when the primary (Reagent A) material selection changes,
    /// carrying enough data for views to render an idle physical-state preview
    /// of the chemical inside the reaction vessel (powder / liquid / gas).</summary>
    public struct MaterialPreviewChangedEvent : IGameEvent
    {
        public string Formula;
        public string State;     // "solid", "liquid", "gas", "aqueous"
        public string ColorHex;  // e.g. "#33AAEE" or empty for default
    }

    // ----------------------------------------------
    //  Guidance Events
    // ----------------------------------------------

    /// <summary>Fired by GuidanceController when guidance state changes.</summary>
    public struct GuidanceUpdatedEvent : IGameEvent
    {
        public Data.GuidanceState State;
    }

    // ----------------------------------------------
    //  Quiz Update Events
    // ----------------------------------------------

    /// <summary>Fired by QuizController with a contextual question after a reaction.</summary>
    public struct QuizUpdatedEvent : IGameEvent
    {
        public Data.QuizState State;
    }

    // ----------------------------------------------
    //  FX Events
    // ----------------------------------------------

    /// <summary>Fired by FXController describing which effects to play/stop.</summary>
    public struct FxTriggeredEvent : IGameEvent
    {
        public Data.FxState State;
    }

    /// <summary>Fired by ChemFXController / SimulationBridge with a rich
    /// snapshot of chemistry visuals (continuous + discrete) for view components.</summary>
    public struct ChemFxTriggeredEvent : IGameEvent
    {
        public Data.ChemFxState State;
    }

    // ----------------------------------------------
    //  Chemistry / Simulation Events
    // ----------------------------------------------

    /// <summary>Fired after the ChemistryEngine processes a one-shot mix request,
    /// carrying the full <see cref="Engine.Chemistry.ChemistryOutput"/> snapshot.</summary>
    public struct ChemistryProcessedEvent : IGameEvent
    {
        public Engine.Chemistry.ChemistryOutput Output;

        public ChemistryProcessedEvent(Engine.Chemistry.ChemistryOutput output)
        {
            Output = output;
        }
    }

    /// <summary>Fired by SimulationStepper when a live reaction simulation begins.</summary>
    public struct SimulationStartedEvent : IGameEvent
    {
        public Engine.Chemistry.ReactionState State;
    }

    /// <summary>Fired by SimulationStepper every simulation tick with the
    /// current evolving <see cref="Engine.Chemistry.ReactionState"/>.</summary>
    public struct SimulationTickEvent : IGameEvent
    {
        public Engine.Chemistry.ReactionState State;
    }

    /// <summary>Fired by SimulationStepper when a live reaction simulation ends.</summary>
    public struct SimulationCompletedEvent : IGameEvent
    {
        public Engine.Chemistry.ReactionState State;
        public Engine.Chemistry.StopReason Reason;
    }

    /// <summary>Fired by StirringController whenever stir intensity meaningfully changes.</summary>
    public struct StirringChangedEvent : IGameEvent
    {
        public float Intensity;
        public bool  IsActive;
        public float RateMultiplier;
        public float DissolutionMultiplier;
    }

    // ----------------------------------------------
    //  Heating Events
    // ----------------------------------------------

    /// <summary>Fired by HeatingController when a burner session begins.</summary>
    public struct HeatingStartedEvent : IGameEvent
    {
        public float PowerWatts;
    }

    /// <summary>Fired by HeatingController every frame while a burner is active.</summary>
    public struct HeatingTickEvent : IGameEvent
    {
        public float PowerWatts;
        public float DeltaTempC;
        public float CurrentTempC;
        public float TotalEnergyKJ;
        public bool  IsBoiling;
    }

    /// <summary>Fired by HeatingController when a burner session ends.</summary>
    public struct HeatingStoppedEvent : IGameEvent
    {
        public float TotalEnergyKJ;
        public float FinalTempC;
    }

    // ----------------------------------------------
    //  Liquid Transfer Events
    // ----------------------------------------------

    /// <summary>Fired by LiquidTransferController when a pour session begins.</summary>
    public struct LiquidTransferStartedEvent : IGameEvent
    {
        public string SourceContainerId;
        public string TargetContainerId;
        public float  FlowRateLPerSec;
    }

    /// <summary>Fired by LiquidTransferController every frame while pouring.</summary>
    public struct LiquidTransferTickEvent : IGameEvent
    {
        public string SourceContainerId;
        public string TargetContainerId;
        public float  DeltaVolumeLiters;
        public float  TotalTransferredLiters;
    }

    /// <summary>Fired by LiquidTransferController when a pour session ends.</summary>
    public struct LiquidTransferStoppedEvent : IGameEvent
    {
        public string SourceContainerId;
        public string TargetContainerId;
        public float  TotalTransferredLiters;
        public bool   SourceExhausted;
    }

    // ----------------------------------------------
    //  Notebook Events
    // ----------------------------------------------

    /// <summary>Fired after NotebookController updates its entry list.</summary>
    public struct NotebookUpdatedEvent : IGameEvent
    {
        public System.Collections.Generic.IReadOnlyList<Data.NotebookEntry> Entries;
        public int EntryCounter;
    }

    // ----------------------------------------------
    //  Scene Events
    // ----------------------------------------------

    /// <summary>Fired just before a scene transition begins.</summary>
    public struct SceneTransitionEvent : IGameEvent
    {
        public string TargetScene;
    }
}
