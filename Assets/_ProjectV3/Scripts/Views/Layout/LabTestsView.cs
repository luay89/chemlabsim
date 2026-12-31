// ChemLabSim v3 — "Tests" tab: titration and flame test (Stage 6)
//
// Titration   strong acid / strong base, or a weak acid (vinegar, CH3COOH) with a strong base.
//             beaker = reagent A (its volume from the amount row, in mL), burette = reagent B;
//             concentrations are the configured bench-stock bottles. The student adds titrant in
//             steps; every pH comes from TitrationModel, plotted on TitrationGraph. Unsupported
//             pairs show the model's reason and no numbers.
// Flame test  holds reagent A in the burner flame; colour and explanation from FlameTest.
// Heating    reagent A in the beaker on the hot plate (HeatingLabController + PhaseHeatingModel):
//             temperature, phase, liquid left, a temperature–time plot and what is happening.
// Burning    a fuel on a watch glass, with its own bench: BurnLabView (added at the top).
// Left in air a substance out of its jar, with its own bench and fast time: ExposureLabView.
// Changing reagent A/B or A's amount ends the titration, so no stale curve is ever shown.
// Display/presenter only — the chemistry lives in Engine/Chemistry.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Core;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ChemLabSimV3.Views.Layout.UiKit;

namespace ChemLabSimV3.Views.Layout
{
    public enum LabTest { Burning, Air, Titration, Heating, Flame, Safety }

    public class LabTestsView : MonoBehaviour
    {
        private BurnLabView burning;
        private ExposureLabView air;
        private readonly Dictionary<LabTest, GameObject> panels = new Dictionary<LabTest, GameObject>();

        /// <summary>Shows one test, or all of them below each other (null).</summary>
        public void ShowOnly(LabTest? test)
        {
            foreach (var pair in panels) pair.Value.SetActive(test == null || pair.Key == test);
        }

        /// <summary>Back to the beaker from the burn bench or the air bench.</summary>
        public void CloseBenches()
        {
            burning.SetOpen(false);
            air.SetOpen(false);
        }

        /// <summary>
        /// Makes a test ready when it is chosen on the home screen: its bench is in front, and when the
        /// reagents do not suit it, well-known ones take their place.
        /// </summary>
        public void Prepare(LabTest test)
        {
            burning.SetOpen(test == LabTest.Burning);
            air.SetOpen(test == LabTest.Air);
            if (input == null) input = FindObjectOfType<LabInputController>();
            if (test == LabTest.Burning || test == LabTest.Air || input == null) return;
            string a = input.CurrentInput.ReagentA;
            switch (test)
            {
                case LabTest.Titration:
                    SetUp();
                    if (model == null)
                    {
                        Take(0, "HCl", 20.0);
                        Take(1, "NaOH", double.NaN);
                        SetUp();
                    }
                    if (indicator < 0) NextIndicator();   // or a clear liquid stays clear
                    break;
                case LabTest.Heating:
                    if (a != "H2O" && a != "C2H5OH") Take(0, "H2O", 50.0);
                    break;
                case LabTest.Flame:
                    if (FlameTest.Test(a).Status != FlameTestStatus.Characteristic) Take(0, "CuSO4", double.NaN);
                    RunFlameTest();   // the burner stands on the bench while a sample is in its flame
                    break;
            }
        }

        private void Take(int slot, string formula, double amount)
        {
            if (slot == 0) for (int i = 1; i < 4; i++) input.ClearReagent(i);
            input.SelectBottle(slot, new Engine.Materials.BottleChoice { Formula = formula });
            if (!double.IsNaN(amount)) input.SetAmount(slot, amount);
        }

        private static readonly double[] Steps = { 0.1, 1.0, 5.0 };

        private TextMeshProUGUI titrationSetup, titrationReadout, flameResult, flameNote;
        private TitrationGraph graph;
        private Button[] addButtons;
        private Image flameSwatch;
        private string flameSample;
        private LabInputController input;

        private TitrationModel model;
        private int indicator = -1;                    // index in Indicators.All, −1 = none
        private TextMeshProUGUI indicatorLabel;
        private readonly List<TitrationPoint> taken = new List<TitrationPoint>();
        private double addedMl;
        private string setupSignature;

        public string TitrationText => titrationReadout != null ? titrationReadout.text : string.Empty;
        public string HeatingText => heatingReadout != null ? heatingReadout.text + "\n" + heatingExplain.text : string.Empty;

        // Heating lab
        private HeatingLabController heating;
        private TextMeshProUGUI heatingReadout, heatingExplain, powerLabel, frozenLabel;
        private TitrationGraph heatingGraph;
        private readonly List<Vector2> heatingCurve = new List<Vector2>();
        public string FlameText => flameResult != null ? flameResult.text : string.Empty;

        public static LabTestsView Create(RectTransform list)
        {
            var go = new GameObject("LabTests", typeof(RectTransform));
            go.layer = list.gameObject.layer;
            go.transform.SetParent(list, false);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var view = go.AddComponent<LabTestsView>();
            view.burning = BurnLabView.Create((RectTransform)go.transform);
            view.panels[LabTest.Burning] = view.burning.gameObject;
            view.air = ExposureLabView.Create((RectTransform)go.transform);
            view.panels[LabTest.Air] = view.air.gameObject;
            view.BuildTitration((RectTransform)go.transform);
            view.BuildHeating((RectTransform)go.transform);
            view.BuildFlameTest((RectTransform)go.transform);
            var safety = SafetyEmergencyView.Create((RectTransform)go.transform);
            view.panels[LabTest.Safety] = safety.gameObject;
            view.ClearTitration("Choose an acid as reagent A (with its volume in mL) and a base as reagent B, or the other way round, then press Set up. " +
                                "Try HCl or vinegar (CH3COOH) with NaOH and compare the curves.");
            view.flameResult.text = "Choose a salt as reagent A, then hold it in the flame.";
            return view;
        }

        // Awake/OnDestroy: the panel lives in a tab that is often hidden.
        private void Awake()
        {
            EventBus.Subscribe<HeatingUpdatedEvent>(OnHeating);
            EventBus.Subscribe<InputChangedEvent>(OnInputChanged);
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnMix);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnMixNotFound);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<HeatingUpdatedEvent>(OnHeating);
            EventBus.Unsubscribe<InputChangedEvent>(OnInputChanged);
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnMix);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnMixNotFound);
        }

        private void OnInputChanged(InputChangedEvent e)
        {
            // A flame-test result belongs to the sample it was made with.
            string sample = input != null ? input.CurrentInput.ReagentA : null;
            if (flameSample != null && sample != flameSample)
            {
                flameSample = null;
                flameSwatch.color = new Color(0f, 0f, 0f, 0f);
                flameResult.text = "Choose a salt as reagent A, then hold it in the flame.";
            }
            // Also clears an "unsupported" message that was about the previous reagents.
            if (setupSignature != null && Signature() != setupSignature)
                ClearTitration("The reagents or the volume changed. Press Set up to start a new titration.");
        }

        // A mix replaces the beaker's contents: the titration is over.
        private void OnMix(ReactionEvaluatedEvent e) { if (setupSignature != null) ClearTitration("The beaker was used for a mix. Press Set up to titrate again."); }
        private void OnMixNotFound(ReactionNotFoundEvent e) { if (setupSignature != null) ClearTitration("The beaker was used for a mix. Press Set up to titrate again."); }

        // ── Titration ──────────────────────────────────────────────────

        private void BuildTitration(RectTransform parent)
        {
            var panel = Panel(parent, "TitrationPanel", "TITRATION  ·  ACID / BASE");
            panels[LabTest.Titration] = panel.gameObject;
            AddHowTo(panel, "TitrationHowTo", "How to perform a titration",
                "1. Put the acid in reagent A and set its volume in mL.\n" +
                "2. Put the known base in reagent B. The bench-stock bottle supplies its concentration.\n" +
                "3. Press Set up. The beaker is the analyte; the burette is the titrant.\n" +
                "4. Choose an indicator and add the base in small measured steps (0.1, 1 or 5 mL).\n" +
                "5. Watch the pH curve. The equivalence point is where the acid and base have reacted in their stoichiometric amounts. Compare the indicator colour change with that point.\n" +
                "Tip: use smaller additions near the steep part of the curve. A colour change is an endpoint clue, not the definition of equivalence.");
            titrationSetup = Text(panel, "Setup", 14f, LabTheme.TextColor);

            var row = Row(panel, "TitrationButtons");
            AddButton(row, "TitrationSetup", "Set up", LabTheme.Accent, SetUp);
            addButtons = new Button[Steps.Length];
            for (int i = 0; i < Steps.Length; i++)
            {
                double step = Steps[i];
                addButtons[i] = AddButton(row, "Add" + step.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', '_'),
                                          "+" + step.ToString("0.#", CultureInfo.InvariantCulture) + " mL", LabTheme.ControlColor, () => Add(step));
            }

            var indicatorRow = Row(panel, "IndicatorRow");
            var indicatorButton = AddButton(indicatorRow, "IndicatorButton", "Indicator: none", LabTheme.ControlColor, NextIndicator);
            indicatorLabel = indicatorButton.GetComponentInChildren<TextMeshProUGUI>();

            titrationReadout = Text(panel, "Readout", 15f, LabTheme.TextColor);

            var graphGo = new GameObject("TitrationGraph", typeof(RectTransform), typeof(CanvasRenderer));
            graphGo.layer = panel.gameObject.layer;
            graphGo.transform.SetParent(panel, false);
            graphGo.AddComponent<LayoutElement>().preferredHeight = 170f;
            graph = graphGo.AddComponent<TitrationGraph>();
            graph.raycastTarget = false;

            var note = UiKit.Note(panel, "Scope");
            note.text = "Model: complete reaction at 25 °C, ideal solution, volumes additive, Kw = 1.0 × 10⁻¹⁴. " +
                        "y axis pH 0–14, dashed line = equivalence volume. Weak acid (CH3COOH, Ka = 1.75 × 10⁻⁵, CRC) solved exactly from the charge balance. " +
                        "Weak bases (NH3) and H2SO4 are not modelled. An indicator is marked suitable when the middle of its range lies on the steep part of the curve (±0.5 % of the equivalence volume). " +
                        "Indicator ranges: " + Indicators.Source + " (colours illustrative).";
        }

        private void SetUp()
        {
            if (input == null) input = FindObjectOfType<LabInputController>();
            var s = new TitrationSetup { AnalyteMolar = double.NaN, AnalyteMl = double.NaN, TitrantMolar = double.NaN };
            if (input != null)
            {
                s.Analyte = input.CurrentInput.ReagentA?.Trim();
                s.Titrant = input.CurrentInput.ReagentB?.Trim();
                if (input.TryGetAmount(0, out double v, out string unit) && unit == "mL") s.AnalyteMl = v;
                if (input.TryGetStockConcentration(s.Analyte, out double ca)) s.AnalyteMolar = ca;
                if (input.TryGetStockConcentration(s.Titrant, out double ct)) s.TitrantMolar = ct;
            }

            var m = TitrationModel.Create(s);
            if (!m.Supported)
            {
                string reason = double.IsNaN(s.AnalyteMl) && m.Reason.Contains("volume")
                    ? "measure reagent A in mL so the volume in the beaker is known" : m.Reason;
                ClearTitration("<color=#FFBD47>Not supported: " + reason + "</color>");
                setupSignature = Signature();
                EventBus.Publish(new TitrationUpdatedEvent { Active = true, Supported = false, Message = reason, Indicator = -1 });
                return;
            }

            model = m;
            setupSignature = Signature();
            addedMl = 0;
            taken.Clear();
            double range = System.Math.Ceiling(2.0 * m.EquivalenceMl);
            graph.SetModel(m.Curve(range, range / 200.0), range, m.EquivalenceMl);
            titrationSetup.text =
                $"Beaker: <b>{ChemText.Formula(s.Analyte)}</b> {N(s.AnalyteMl)} mL of {N(s.AnalyteMolar)} M (bench stock)\n" +
                $"Burette: <b>{ChemText.Formula(s.Titrant)}</b> {N(s.TitrantMolar)} M (bench stock)\n" +
                (m.IsWeakAcid
                    ? "Net ionic equation: CH<sub>3</sub>COOH(aq) + OH<sup>−</sup>(aq) → CH<sub>3</sub>COO<sup>−</sup>(aq) + H<sub>2</sub>O(l)\n" +
                      $"Weak acid: K<sub>a</sub> = 1.75 × 10<sup>−5</sup>, pK<sub>a</sub> = {m.PKa.ToString("0.00", CultureInfo.InvariantCulture)}\n" +
                      (m.AcidInBeaker ? $"Half-equivalence at <b>{m.HalfEquivalenceMl.ToString("0.00", CultureInfo.InvariantCulture)} mL</b> (pH = pK<sub>a</sub>)\n" : string.Empty)
                    : "Net ionic equation: H<sup>+</sup>(aq) + OH<sup>−</sup>(aq) → H<sub>2</sub>O(l)\n") +
                $"Equivalence point at <b>{m.EquivalenceMl.ToString("0.00", CultureInfo.InvariantCulture)} mL</b>" +
                (m.EquivalenceMl > 50.0 ? "\n<color=#FFBD47>More than one 50 mL burette is needed (it would be refilled).</color>" : string.Empty);
            foreach (var b in addButtons) b.interactable = true;
            Record();
        }

        private void NextIndicator()
        {
            indicator = indicator + 1 >= Indicators.All.Length ? -1 : indicator + 1;
            indicatorLabel.text = "Indicator: " + (indicator < 0 ? "none" : Indicators.All[indicator].Name);
            if (model != null && taken.Count > 0) Show(taken[taken.Count - 1]);
        }

        private void Add(double ml)
        {
            if (model == null) return;
            if (addedMl >= graph.MaxMl - 1e-9)
            {
                titrationReadout.text += "\n<color=#FFBD47>End of the plotted range.</color>";
                return;
            }
            addedMl = System.Math.Min(System.Math.Round(addedMl + ml, 6), graph.MaxMl);
            Record();
        }

        private void Record()
        {
            if (!model.TryPointAt(addedMl, out var p, out string error))
            {
                ClearTitration("<color=#FFBD47>" + error + "</color>");
                return;
            }
            taken.Add(p);
            graph.SetTaken(taken);
            Show(p);
        }

        private void Show(TitrationPoint p)
        {
            titrationReadout.text = Readout(p, model);
            if (indicator >= 0)
            {
                var ind = Indicators.All[indicator];
                titrationReadout.text += $"\n{char.ToUpperInvariant(ind.Name[0])}{ind.Name.Substring(1)}: <b>{Indicators.ColourNameAt(ind, p.Ph)}</b>" +
                                         $"  <size=85%>(changes at pH {N(ind.LowPh)}–{N(ind.HighPh)})</size>" +
                                         "\n" + FitText(model.Fit(ind));
            }
            EventBus.Publish(new TitrationUpdatedEvent
            {
                Active = true, Supported = true, Point = p, EquivalenceMl = model.EquivalenceMl,
                Analyte = model.Setup.Analyte, Titrant = model.Setup.Titrant, AnalyteMl = model.Setup.AnalyteMl,
                Indicator = indicator
            });
        }

        public static string FitText(IndicatorFit fit)
        {
            switch (fit)
            {
                case IndicatorFit.Suitable:        return "<color=#7BD88F>Suitable: it changes on the steep part of this curve.</color>";
                case IndicatorFit.ChangesTooEarly: return "<color=#FFBD47>Poor choice: it changes before the equivalence point.</color>";
                default:                           return "<color=#FFBD47>Poor choice: it changes after the equivalence point.</color>";
            }
        }

        public static string Readout(TitrationPoint p, TitrationModel m)
        {
            string region;
            switch (p.Region)
            {
                case TitrationRegion.Start:            region = "no titrant added yet"; break;
                case TitrationRegion.HalfEquivalence:
                    region = "<color=#FFBD47>half-equivalence point</color>: [CH<sub>3</sub>COOH] = [CH<sub>3</sub>COO<sup>−</sup>], so pH = pK<sub>a</sub> = " +
                             m.PKa.ToString("0.00", CultureInfo.InvariantCulture);
                    break;
                case TitrationRegion.Equivalence when m.IsWeakAcid:
                    region = "<color=#FFBD47>equivalence point</color>: only CH<sub>3</sub>COO<sup>−</sup> is left, and it makes the solution basic (pH above 7)";
                    break;
                case TitrationRegion.BeforeEquivalence when m.InBufferRegion(p.AddedMl):
                case TitrationRegion.AfterEquivalence when m.InBufferRegion(p.AddedMl):
                    region = "buffer region: CH<sub>3</sub>COOH and CH<sub>3</sub>COO<sup>−</sup> together keep the pH from changing quickly";
                    break;
                case TitrationRegion.Equivalence:      region = "<color=#FFBD47>equivalence point</color>: all the " + (m.AcidInBeaker ? "acid" : "base") + " is neutralised"; break;
                case TitrationRegion.BeforeEquivalence: region = "before the equivalence point: excess " + (m.AcidInBeaker ? "acid" : "base"); break;
                default:                               region = "after the equivalence point: excess " + (m.AcidInBeaker ? "base" : "acid"); break;
            }
            return $"Added <b>{p.AddedMl.ToString("0.00", CultureInfo.InvariantCulture)} mL</b>   pH <b>{p.Ph.ToString("0.00", CultureInfo.InvariantCulture)}</b>" +
                   (p.Approximate ? "  <size=85%>(approx., concentrated)</size>" : "  <size=85%>(calculated)</size>") +
                   "\n" + region;
        }

        private void ClearTitration(string message)
        {
            bool wasActive = setupSignature != null;
            model = null;
            setupSignature = null;
            taken.Clear();
            graph.Clear();
            titrationSetup.text = message;
            titrationReadout.text = string.Empty;
            foreach (var b in addButtons) b.interactable = false;
            if (wasActive) EventBus.Publish(new TitrationUpdatedEvent { Active = false });
        }

        private string Signature()
        {
            if (input == null) input = FindObjectOfType<LabInputController>();
            if (input == null) return string.Empty;
            input.TryGetAmount(0, out double v, out string unit);
            return $"{input.CurrentInput.ReagentA}|{input.CurrentInput.ReagentB}|{v.ToString(CultureInfo.InvariantCulture)}|{unit}";
        }

        // ── Heating (physical change) ─────────────────────────────────

        private void BuildHeating(RectTransform parent)
        {
            heating = gameObject.AddComponent<HeatingLabController>();
            var panel = Panel(parent, "HeatingPanel", "HEATING  ·  PHYSICAL CHANGE");
            panels[LabTest.Heating] = panel.gameObject;
            AddHowTo(panel, "HeatingHowTo", "How to use the heating bench",
                "1. Choose a supported sample (water or ethanol) as reagent A and set its amount.\n" +
                "2. Set the starting temperature with the Temperature control.\n" +
                "3. Press Heat. Follow the temperature–time graph and the sample's phase.\n" +
                "4. Change Power to compare heating rates. Press Heater off to watch the sample cool.\n" +
                "5. Press Reset before trying another starting condition.\n" +
                "What to notice: during melting or boiling, added energy can change the phase while temperature stays near the transition point. This model represents physical heating; it does not claim every substance has measured thermal data.");
            var intro = Text(panel, "Setup", 13f, LabTheme.MutedText);
            intro.text = "Reagent A (its amount) in the beaker on the hot plate, starting at the Temperature slider's value. " +
                         "Works for substances with sourced heat data: water and ethanol.";

            var row = Row(panel, "HeatingButtons");
            AddButton(row, "HeatButton", "Heat", LabTheme.Accent, () =>
            {
                if (!heating.Heat(out string why)) heatingReadout.text = "<color=#FFBD47>" + why + "</color>";
            });
            AddButton(row, "HeaterOffButton", "Heater off", LabTheme.ControlColor, () => heating.HeaterOff());
            AddButton(row, "HeatResetButton", "Reset", LabTheme.ControlColor, () =>
            {
                heating.End();
                heatingCurve.Clear();
                heatingGraph.Clear();
                heatingReadout.text = "Press Heat to start.";
                heatingExplain.text = string.Empty;
            });

            var row2 = Row(panel, "HeatingOptions");
            powerLabel = AddButton(row2, "PowerButton", PowerText(), LabTheme.ControlColor, () =>
            {
                heating.NextPower();
                powerLabel.text = PowerText();
            }).GetComponentInChildren<TextMeshProUGUI>();
            frozenLabel = AddButton(row2, "FrozenButton", "Start frozen: no", LabTheme.ControlColor, () =>
            {
                heating.StartFrozen = !heating.StartFrozen;
                string frozenAt = string.Empty;
                if (heating.StartFrozen && input != null && input.TryGetMaterial(input.CurrentInput.ReagentA, out var selected)
                    && selected?.thermal != null)
                    frozenAt = $" ({selected.thermal.meltingPointC:0.##} °C)";
                frozenLabel.text = "Start frozen: " + (heating.StartFrozen ? "yes" + frozenAt : "no");
            }).GetComponentInChildren<TextMeshProUGUI>();

            heatingReadout = Text(panel, "HeatingReadout", 15f, LabTheme.TextColor);
            heatingReadout.text = "Press Heat to start.";
            var graphGo = new GameObject("HeatingGraph", typeof(RectTransform), typeof(CanvasRenderer));
            graphGo.layer = panel.gameObject.layer;
            graphGo.transform.SetParent(panel, false);
            graphGo.AddComponent<LayoutElement>().preferredHeight = 130f;
            heatingGraph = graphGo.AddComponent<TitrationGraph>();
            heatingGraph.raycastTarget = false;
            heatingExplain = Text(panel, "HeatingExplain", 13f, LabTheme.TextColor);
            var note = UiKit.Note(panel, "HeatingAssumptions");
            note.text = PhaseHeatingModel.Assumptions + $" Simulated time runs {HeatingLabController.Acceleration:0}× faster than real time.";
        }

        private string PowerText() => $"Power: {heating.PowerW:0} W";

        private void OnHeating(HeatingUpdatedEvent e)
        {
            if (!e.Active)
            {
                heatingCurve.Clear();
                heatingGraph.Clear();
                heatingReadout.text = string.IsNullOrEmpty(e.Message) ? "Press Heat to start." : e.Message;
                heatingExplain.text = string.Empty;
                return;
            }
            if (!e.Supported)
            {
                heatingReadout.text = "<color=#FFBD47>" + e.Message + "</color>";
                heatingExplain.text = string.Empty;
                return;
            }
            powerLabel.text = PowerText();
            string phase = e.Phase switch
            {
                SamplePhase.Solid => "solid",
                SamplePhase.Melting => "melting",
                SamplePhase.Boiling => "boiling",
                SamplePhase.Freezing => "freezing",
                SamplePhase.Empty => "boiled dry",
                _ => "liquid",
            };
            string liquid = double.IsNaN(e.LiquidMl) ? "?" : e.LiquidMl.ToString("0.0", CultureInfo.InvariantCulture);
            string solid = e.SolidMl > 0 ? $" + {e.SolidMl.ToString("0.0", CultureInfo.InvariantCulture)} mL solid" : string.Empty;
            int seconds = (int)e.TimeS;
            heatingReadout.text =
                $"<b>{e.TemperatureC.ToString("0.0", CultureInfo.InvariantCulture)} °C</b>  ·  <b>{phase}</b>  ·  heater {(e.HeaterOn ? "on" : "off")}\n" +
                $"{liquid} mL liquid{solid}  ·  {e.VaporizedG.ToString("0.00", CultureInfo.InvariantCulture)} g boiled off  ·  {seconds / 60}:{seconds % 60:00} simulated";
            heatingExplain.text = heating.Sample != null ? PhaseHeatingModel.Explain(heating.Sample, e.HeaterOn) : string.Empty;

            // Temperature against simulated time (thinned out to stay light).
            if (heatingCurve.Count == 0 || e.TimeS > heatingCurve[heatingCurve.Count - 1].x + 0.5)
                heatingCurve.Add(new Vector2((float)e.TimeS, (float)e.TemperatureC));
            if (heatingCurve.Count > 400)
                for (int i = heatingCurve.Count - 2; i > 0; i -= 2) heatingCurve.RemoveAt(i);
            var d = heating.Sample?.Data;
            double top = Math.Max(e.BoilingPointC + 15, 40);
            double bottom = d != null && heatingCurve.Any(p => p.y < 15) ? Math.Min(0, d.meltingPointC) - 5 : 15;
            var guides = d != null && d.meltingPointC > bottom
                ? new[] { (double)d.boilingPointC, d.meltingPointC }
                : new[] { e.BoilingPointC };
            heatingGraph.SetLine(heatingCurve, Math.Max(60, e.TimeS * 1.15), bottom, top, guides);
        }

        // ── Flame test ─────────────────────────────────────────────────

        private void BuildFlameTest(RectTransform parent)
        {
            var panel = Panel(parent, "FlameTestPanel", "FLAME TEST");
            panels[LabTest.Flame] = panel.gameObject;
            AddHowTo(panel, "FlameHowTo", "How to perform a flame test",
                "1. Select a supported salt as reagent A. The test examines the metal ion, not the whole salt molecule.\n" +
                "2. Press Hold reagent A in the flame. The result panel shows the characteristic colour and the ion responsible.\n" +
                "3. Compare different salts and note that sodium's strong yellow emission can mask weaker colours.\n" +
                "The colour is a clue for identification, not a unique proof on its own. In a real laboratory this test requires a trained supervisor, a clean wire loop and eye protection; never reproduce it at home.");
            var row = Row(panel, "FlameRow");
            AddButton(row, "FlameButton", "Hold reagent A in the flame", LabTheme.Accent, RunFlameTest);
            var swatch = new GameObject("Swatch", typeof(RectTransform), typeof(Image));
            swatch.transform.SetParent(row, false);
            var se = swatch.AddComponent<LayoutElement>();
            se.preferredWidth = se.minWidth = 34f;
            flameSwatch = swatch.GetComponent<Image>();
            LabTheme.Round(flameSwatch, new Color(0f, 0f, 0f, 0f), 2f);

            flameResult = Text(panel, "Result", 15f, LabTheme.TextColor);
            flameNote = UiKit.Note(panel, "Note");
            flameNote.text = "A salt on a clean wire loop in a hot burner flame. Colours: " + FlameTest.Source +
                             ". On screen: " + FlameTest.Fidelity + ". Done by a teacher with eye protection.";
        }

        private void RunFlameTest()
        {
            if (input == null) input = FindObjectOfType<LabInputController>();
            string sample = input != null ? input.CurrentInput.ReagentA : null;
            flameSample = sample;
            var result = FlameTest.Test(sample);
            switch (result.Status)
            {
                case FlameTestStatus.Characteristic:
                    flameSwatch.color = new Color(result.Entry.R, result.Entry.G, result.Entry.B);
                    flameResult.text = $"<b>{ChemText.Formula(result.Formula)}</b>: <b>{result.Entry.ColourName}</b> flame ({result.Entry.Ion})\n{result.Explanation}";
                    break;
                case FlameTestStatus.NoColour:
                    flameSwatch.color = new Color(0.35f, 0.55f, 1f, 0.6f);
                    flameResult.text = $"<b>{ChemText.Formula(result.Formula)}</b>: no characteristic colour\n{result.Explanation}";
                    break;
                default:
                    flameSwatch.color = new Color(0f, 0f, 0f, 0f);
                    flameResult.text = "<color=#FFBD47>Not supported: " + result.Explanation + "</color>";
                    break;
            }
            EventBus.Publish(new FlameTestEvent { Result = result });
        }

        // ── Dismissible experiment instructions ───────────────────────

        private static void AddHowTo(RectTransform panel, string name, string heading, string body)
        {
            var row = Row(panel, name + "Row");
            var content = Text(panel, name + "Content", 13f, LabTheme.MutedText);
            content.text = "<b>" + heading + "</b>\n" + body;
            content.gameObject.SetActive(false);
            TextMeshProUGUI buttonLabel = null;
            var button = AddButton(row, name + "Button", "How to use this experiment", LabTheme.ControlColor, () =>
            {
                bool open = !content.gameObject.activeSelf;
                content.gameObject.SetActive(open);
                if (buttonLabel != null) buttonLabel.text = open ? "Hide instructions" : "How to use this experiment";
            });
            buttonLabel = button.GetComponentInChildren<TextMeshProUGUI>();
            buttonLabel.fontStyle = FontStyles.Normal;
            buttonLabel.fontSizeMax = 13f;
            buttonLabel.color = LabTheme.MutedText;
        }

        // ── Building blocks ────────────────────────────────────────────

        private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
