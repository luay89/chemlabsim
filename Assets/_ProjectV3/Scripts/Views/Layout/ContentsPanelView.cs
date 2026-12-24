// ChemLabSim v3 — live contents of the beaker (first panel of the Result tab), in both languages
// Every substance with its amount, mass, state and concentration; the liquid volume; pH and
// temperature as the probes on the bench show them (K, °C and °F); the indicators' colours at that
// pH; then the balanced equation, the net ionic equation and why the reaction happens.
// Display only: amounts come from VesselContents, equations from ChemText / NetIonicEquation, the
// reason from ReactionWhyAr. During a titration or in the heating lab the amounts belong to those
// models, so the panel points to their own panels and keeps only pH and temperature.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Assistant;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Engine.Materials;
using ChemLabSimV3.Events;
using ChemLabSimV3.Views.Bench3D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class ContentsPanelView : MonoBehaviour
    {
        private const float RefreshSeconds = 0.25f;
        private const string Muted = "#9FB3C8", Amber = "#FFBD47", Green = "#4DD980";

        private LabInputController input;
        private LabInstruments instruments;
        private TextMeshProUGUI stageText, readingText, equationTitle, equationText, ionicTitle, ionicText, whyTitle, whyText;
        private RectTransform rows, indicatorRow;
        private readonly List<(GameObject Row, TextMeshProUGUI Name, TextMeshProUGUI Amount)> lines
            = new List<(GameObject, TextMeshProUGUI, TextMeshProUGUI)>();
        private readonly List<(Image Dot, TextMeshProUGUI Label)> indicators = new List<(Image, TextMeshProUGUI)>();

        // What the last mix gave; null reaction with mixed = true means "not in the database".
        private bool mixed, titrating, heating;
        private StoichiometryEvaluatedEvent outcome;
        private MixOutcome unreacted;     // of a mix without a reaction: the reasons
        private ReactionEvaluationResult result;
        private double fraction;
        private string signature = string.Empty;
        private float nextRefresh;

        public string StageText { get; private set; } = string.Empty;
        public string ContentsText { get; private set; } = string.Empty;
        public string WhyText { get; private set; } = string.Empty;
        public string IonicText => ionicText != null && ionicText.gameObject.activeSelf ? ionicText.text : string.Empty;

        // ── Construction ───────────────────────────────────────────────

        public static ContentsPanelView Create(RectTransform list)
        {
            var panel = UiKit.Panel(list, "ContentsPanel", "BEAKER CONTENTS");
            var view = panel.gameObject.AddComponent<ContentsPanelView>();
            view.Build(panel);
            return view;
        }

        private void Build(RectTransform panel)
        {
            BilingualText.Set(panel.Find("PanelTitle").GetComponent<TextMeshProUGUI>(), "IN THE BEAKER NOW", "محتويات الكأس الآن");

            stageText = Sided(panel, "Stage", 14f, LabTheme.MutedText);
            rows = Column(panel, "Rows", 4f);
            readingText = UiKit.Text(panel, "Readings", 15f, LabTheme.TextColor);

            indicatorRow = UiKit.Row(panel, "Indicators");
            indicatorRow.GetComponent<LayoutElement>().preferredHeight = 40f;
            for (int i = Indicators.All.Length - 1; i >= 0; i--)
            {
                var cell = new GameObject("Indicator_" + i, typeof(RectTransform), typeof(Image));
                cell.layer = gameObject.layer;
                cell.transform.SetParent(indicatorRow, false);
                var dot = cell.GetComponent<Image>();
                LabTheme.Round(dot, LabTheme.ControlColor, 2.5f);
                var label = UiKit.Text((RectTransform)cell.transform, "Label", 12f, Color.white);
                Fill(label.rectTransform, 4f);
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 9f;
                label.fontSizeMax = 12f;
                BilingualText.Set(label, IndicatorNameEn(Indicators.All[i].Name), IndicatorNameAr(Indicators.All[i].Name));
                indicators.Insert(0, (dot, label));
            }

            equationTitle = Heading(panel, "EquationTitle", "Balanced equation", "المعادلة الموزونة");
            equationText = UiKit.Text(panel, "Equation", 16f, LabTheme.TextColor);
            ionicTitle = Heading(panel, "IonicTitle", "Net ionic equation", "المعادلة الأيونية الصافية");
            ionicText = UiKit.Text(panel, "Ionic", 16f, LabTheme.TextColor);
            whyTitle = Heading(panel, "WhyTitle", "Why does this happen?", "لماذا يحدث هذا؟");
            whyText = Sided(panel, "Why", 16f, LabTheme.TextColor);
        }

        /// <summary>At the left; BilingualText moves it to the right in Arabic.</summary>
        private static TextMeshProUGUI Sided(RectTransform parent, string name, float size, Color colour)
        {
            var t = UiKit.Text(parent, name, size, colour);
            t.alignment = TextAlignmentOptions.TopLeft;
            return t;
        }

        private static TextMeshProUGUI Heading(RectTransform parent, string name, string english, string arabic)
        {
            var t = Sided(parent, name, 13f, LabTheme.TitleColor);
            t.fontStyle = FontStyles.Bold;
            BilingualText.Set(t, english, arabic);
            return t;
        }

        private static RectTransform Column(RectTransform parent, string name, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        private static void Fill(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, 0f);
            rect.offsetMax = new Vector2(-inset, 0f);
        }

        // ── Events (Awake/OnDestroy: the tab is often hidden) ──────────

        private void Awake()
        {
            EventBus.Subscribe<InputChangedEvent>(OnInput);
            EventBus.Subscribe<MaterialPreviewChangedEvent>(OnPreview);
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnEvaluated);
            EventBus.Subscribe<StoichiometryEvaluatedEvent>(OnStoichiometry);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnNotFound);
            EventBus.Subscribe<SimulationTickEvent>(OnTick);
            EventBus.Subscribe<SimulationCompletedEvent>(OnCompleted);
            EventBus.Subscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Subscribe<HeatingUpdatedEvent>(OnHeating);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<InputChangedEvent>(OnInput);
            EventBus.Unsubscribe<MaterialPreviewChangedEvent>(OnPreview);
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnEvaluated);
            EventBus.Unsubscribe<StoichiometryEvaluatedEvent>(OnStoichiometry);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnNotFound);
            EventBus.Unsubscribe<SimulationTickEvent>(OnTick);
            EventBus.Unsubscribe<SimulationCompletedEvent>(OnCompleted);
            EventBus.Unsubscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Unsubscribe<HeatingUpdatedEvent>(OnHeating);
        }

        private void OnEnable() => nextRefresh = 0f;

        private void OnPreview(MaterialPreviewChangedEvent e) => StartOver();

        // Conditions alone do not start a new experiment; other reagents, amounts or bottles do (as on the bench).
        private void OnInput(InputChangedEvent e)
        {
            if (Signature() != signature) StartOver();
        }

        private void StartOver()
        {
            signature = Signature();
            mixed = false;
            outcome = default;
            fraction = 0;
            nextRefresh = 0f;
        }

        private void OnEvaluated(ReactionEvaluatedEvent e)
        {
            result = e.Result;
            fraction = 0;
        }

        private void OnStoichiometry(StoichiometryEvaluatedEvent e)
        {
            signature = Signature();
            outcome = e;
            mixed = true;
            nextRefresh = 0f;
        }

        private void OnNotFound(ReactionNotFoundEvent e)
        {
            signature = Signature();
            outcome = default;
            unreacted = e.Mixture;
            mixed = true;
            nextRefresh = 0f;
        }

        private void OnTick(SimulationTickEvent e) { if (e.State != null) fraction = e.State.Progress; }

        private void OnCompleted(SimulationCompletedEvent e)
        {
            if (e.Reason != StopReason.ManualStop) fraction = 1;
            nextRefresh = 0f;
        }

        private void OnTitration(TitrationUpdatedEvent e) { titrating = e.Active; nextRefresh = 0f; }
        private void OnHeating(HeatingUpdatedEvent e) => heating = e.Active && e.Supported;

        private string Signature()
        {
            if (!FindLab()) return string.Empty;
            var sb = new StringBuilder();
            foreach (var a in input.CurrentAmounts())
                sb.Append(a.Formula).Append(':').Append(a.Value.ToString(CultureInfo.InvariantCulture)).Append(a.Unit).Append(a.StockLabel).Append('|');
            return sb.ToString();
        }

        private bool FindLab()
        {
            if (input == null) input = FindObjectOfType<LabInputController>();
            if (instruments == null) instruments = FindObjectOfType<LabInstruments>();
            return input != null;
        }

        // ── Display ────────────────────────────────────────────────────

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh || !FindLab()) return;
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh();
        }

        // The simulation starts when Mix is pressed; the amounts change once the pour reaches the beaker.
        private bool Poured => instruments == null || instruments.ReactionVisible;

        private void Refresh()
        {
            bool elsewhere = titrating || heating;
            var contents = mixed && outcome.Reaction != null && outcome.Proceeded && outcome.Mixture != null && outcome.Mixture.NeedsMixtureModel
                ? VesselContents.AfterMixture(outcome.Mixture, outcome.Evaluation, outcome.Complete, Poured ? fraction : 0)
                : mixed && outcome.Reaction != null
                ? VesselContents.After(outcome.Reaction, outcome.Evaluation, outcome.Proceeded, outcome.Complete, Poured ? fraction : 0)
                : mixed ? VesselContents.After(null, new AmountEvaluation { Lines = Lines(input.CurrentAmounts()) }, false, false, 0)
                        : VesselContents.Before(input.CurrentAmounts());

            bool notFound = mixed && outcome.Reaction == null;
            string stageEn = titrating ? "Titration running. Volume and concentration are in the titration panel (Tests tab)."
                           : heating ? "Heating experiment. The amounts of liquid and vapour are in the heating panel (Tests tab)."
                           : StageEn(contents, notFound);
            string stageAr = titrating ? "معايرة جارية. الحجم والتركيز في لوحة المعايرة (تبويب «تجارب» (Tests))."
                           : heating ? "تجربة تسخين. كمية السائل والبخار في لوحة التسخين (تبويب «تجارب» (Tests))."
                           : StageAr(contents, notFound);
            StageText = BilingualText.InArabic ? stageAr : stageEn;
            BilingualText.Set(stageText, stageEn, stageAr);

            var text = new StringBuilder();
            int shown = elsewhere ? 0 : contents.Lines.Count;
            for (int i = 0; i < shown; i++)
            {
                if (i == lines.Count) lines.Add(NewLine());
                string amount = Amount(contents.Lines[i]);
                lines[i].Row.SetActive(true);
                BilingualText.Set(lines[i].Name, Name(contents.Lines[i], false), Name(contents.Lines[i], true));
                BilingualText.Set(lines[i].Amount, amount, amount);
                text.Append(contents.Lines[i].Formula).Append(' ').Append(amount).Append('\n');
            }
            for (int i = shown; i < lines.Count; i++) lines[i].Row.SetActive(false);
            ContentsText = text.ToString();

            ShowReadings(elsewhere ? VolumeReading.Unknown(string.Empty) : contents.Volume, elsewhere);
            ShowReaction(elsewhere);
        }

        private static List<AmountLine> Lines(List<ReagentAmountInput> amounts)
            => amounts.Select(a => new AmountLine { Input = a }).ToList();

        private void ShowReadings(VolumeReading volume, bool elsewhere)
        {
            var sb = new StringBuilder();
            var ph = instruments != null ? instruments.ShownPh : PhResult.Unsupported("no meter");
            float c = instruments != null ? instruments.ShownTemperatureC : float.NaN;
            if (!elsewhere) sb.Append("<b>V</b>  ").Append(volume.Known ? Number(volume.Ml) + " mL" : "?").Append('\n');
            sb.Append("<b>pH</b>  ").Append(ph.IsCalculated ? ph.Ph.ToString("0.00", CultureInfo.InvariantCulture) : TypicalPh());
            if (!float.IsNaN(c)) sb.Append("\n<b>T</b>  ").Append(Temperatures(c));
            readingText.text = sb.ToString();

            indicatorRow.gameObject.SetActive(ph.IsCalculated);
            if (!ph.IsCalculated) return;
            for (int i = 0; i < indicators.Count; i++)
            {
                var rgba = Indicators.ColourAt(Indicators.All[i], ph.Ph);
                var colour = new Color(rgba[0], rgba[1], rgba[2], 1f);
                indicators[i].Dot.color = colour;
                indicators[i].Label.color = Readable(colour);
            }
        }

        /// <summary>A product whose pH is not calculated (milk) shows the range from its source, before mixing only.</summary>
        private string TypicalPh()
        {
            var product = mixed ? null : input.BottleOf(input.CurrentInput.ReagentA)?.Product;
            return product != null && !string.IsNullOrEmpty(product.typicalPh)
                ? $"{product.typicalPh}  <size=80%><color={Muted}>(typical, not calculated)</color></size>"
                : $"<color={Muted}>--</color>";
        }

        private void ShowReaction(bool elsewhere)
        {
            var reaction = mixed && !elsewhere ? outcome.Reaction : null;
            bool notFound = mixed && !elsewhere && reaction == null;

            var steps = reaction != null && outcome.Mixture != null && outcome.Mixture.NeedsMixtureModel ? outcome.Mixture.Steps : null;
            // An entry that stands for the same ions from other bottles is shown by its ions only.
            string equation = steps != null ? string.Join("\n", steps.Where(s => s.FromTheseReagents).Select(s => ChemText.Equation(s.Reaction)))
                            : reaction != null ? ChemText.Equation(reaction) : string.Empty;
            Toggle(equationTitle, equationText, equation);
            Toggle(ionicTitle, ionicText, steps != null ? string.Join("\n", steps.Select(s => NetIonicEquation.Of(s.Reaction).Text()).Where(t => t.Length > 0))
                : reaction != null && outcome.Proceeded ? NetIonicEquation.Of(reaction).Text() : string.Empty);

            string whyEn = string.Empty, whyAr = string.Empty;
            if (notFound && unreacted != null && unreacted.Reasons.Count > 0)
            {
                whyEn = string.Join("\n", unreacted.Reasons);
                whyAr = UiLocalizer.Arabic(whyEn);
            }
            else if (notFound)
            {
                var reagents = input.CurrentAmounts().ConvertAll(a => a.Formula);
                whyEn = ReactionWhyEn.NoReaction(reagents);
                whyAr = ReactionWhyAr.NoReaction(reagents);
            }
            else if (reaction != null)
            {
                whyEn = Why(reaction.explanation_en ?? string.Empty, WhyNot(reaction, false), "\nUnder the right conditions: ") + Others(steps, false);
                whyAr = Why(ReactionWhyAr.Explain(reaction), WhyNot(reaction, true), "\nعند توفر الظروف: ") + Others(steps, true);
            }
            WhyText = BilingualText.InArabic ? whyAr : whyEn;
            whyTitle.gameObject.SetActive(WhyText.Length > 0);
            whyText.gameObject.SetActive(WhyText.Length > 0);
            BilingualText.Set(whyText, whyEn, whyAr);
        }

        /// <summary>The other reactions of the mixture in the order they run, and the reagents that take no part.</summary>
        private string Others(List<MixStep> steps, bool arabic)
        {
            if (steps == null) return string.Empty;
            var sb = new StringBuilder();
            if (steps.Count > 1) sb.Append(arabic ? "\nما يحدث في الكأس بالترتيب:" : "\nWhat happens in the beaker, in order:");
            for (int i = 0; steps.Count > 1 && i < steps.Count; i++)
            {
                var step = steps[i].Reaction;
                string type = steps[i].Dissolving ? "Dissolving" : step.reactionType;
                sb.Append('\n').Append(i + 1).Append(". ").Append(arabic ? ReactionTextAr.Type(type) : type)
                  .Append(": ").Append(ReactionWhyAr.Unicode(arabic ? ReactionTextAr.Observation(step) : step.observation_en ?? string.Empty));
            }
            var idle = outcome.Mixture.Spectators;
            if (idle.Count > 0)
                sb.Append(arabic ? "\nلا يشارك في التفاعل: " : "\nTakes no part: ")
                  .Append(string.Join(arabic ? "، " : ", ", idle.ConvertAll(ReactionWhyAr.Unicode))).Append('.');
            return sb.ToString();
        }

        private string Why(string explain, string whyNot, string otherwise)
        {
            if (outcome.Proceeded && outcome.Complete) return explain;
            return outcome.Proceeded ? whyNot + "\n" + explain : whyNot + otherwise + explain;
        }

        private string WhyNot(ReactionEntry reaction, bool arabic)
        {
            var c = input.CurrentInput;
            return arabic ? ReactionWhyAr.WhyNot(reaction, result, c.Temperature, c.HasElectricCurrent, c.HasCatalyst)
                          : ReactionWhyEn.WhyNot(reaction, result, c.Temperature, c.HasElectricCurrent, c.HasCatalyst);
        }

        private static void Toggle(TextMeshProUGUI title, TextMeshProUGUI body, string text)
        {
            title.gameObject.SetActive(text.Length > 0);
            body.gameObject.SetActive(text.Length > 0);
            body.text = text;
        }

        // ── One substance ──────────────────────────────────────────────

        private (GameObject, TextMeshProUGUI, TextMeshProUGUI) NewLine()
        {
            var row = Column(rows, "Substance", 0f);
            var name = Sided(row, "Name", 15f, LabTheme.TextColor);
            var amount = UiKit.Text(row, "Amount", 14f, LabTheme.TextColor);
            amount.alignment = TextAlignmentOptions.TopLeft;
            return (row.gameObject, name, amount);
        }

        private string Name(ContentLine line, bool arabic)
        {
            string name = input.TryGetMaterial(line.Formula, out var material) ? material.GetDisplayName(arabic ? 1 : 0) : string.Empty;
            string formula = ReactionWhyAr.Unicode(line.Formula), mixture = Mixture(line.Formula, arabic);
            // Names of mixtures (milk, casein, whey) are not formulas.
            string head = name.Length == 0 ? mixture ?? $"<b>{formula}</b>"
                        : mixture != null || name == line.Formula ? $"<b>{name}</b>" : $"<b>{name}</b>  {formula}";
            string state = arabic ? StateAr(line) : StateEn(line);
            return state.Length > 0 ? $"{head}  <color={Muted}>{state}</color>" : head;
        }

        private static string Mixture(string formula, bool arabic)
        {
            switch (formula)
            {
                case "Milk":   return arabic ? "حليب" : "Milk";
                case "Casein": return arabic ? "كازين متخثر" : "Curdled casein";
                case "Whey":   return arabic ? "مصل الحليب" : "Whey";
                default:       return null;
            }
        }

        private static string StateEn(ContentLine line)
        {
            if (line.State == VesselContents.IonState) return "dissolved ion";
            if (line.Role == ContentRole.Waiting) return MaterialCatalog.StateEn(line.State) + ", waiting to be poured";
            if (line.Role != ContentRole.Product) return MaterialCatalog.StateEn(line.State);
            switch (line.State)
            {
                case "s":  return "solid product";
                case "g":  return "gas formed, leaving the beaker";
                case "aq": return "dissolved product";
                default:   return MaterialCatalog.StateEn(line.State) + " product";
            }
        }

        private static string StateAr(ContentLine line)
        {
            if (line.State == VesselContents.IonState) return "أيون ذائب";
            if (line.Role == ContentRole.Waiting) return MaterialCatalog.StateAr(line.State) + "، ينتظر الصب";
            if (line.Role != ContentRole.Product) return MaterialCatalog.StateAr(line.State);
            switch (line.State)
            {
                case "s":  return "ناتج صلب";
                case "g":  return "غاز ناتج يخرج من الكأس";
                case "aq": return "ناتج ذائب";
                default:   return "ناتج " + MaterialCatalog.StateAr(line.State);
            }
        }

        private static string Amount(ContentLine line)
        {
            if (double.IsNaN(line.Moles)) return $"<color={Muted}>--</color>";
            var sb = new StringBuilder(line.Moles < 0.1 ? Number(line.Moles * 1000.0) + " mmol" : Number(line.Moles) + " mol");
            if (!double.IsNaN(line.Grams))
                sb.Append("  ·  ").Append(line.Grams < 0.1 ? Number(line.Grams * 1000.0) + " mg" : Number(line.Grams) + " g");
            if (!double.IsNaN(line.Molar)) sb.Append("  ·  ").Append(BottleChoice.Molar(line.Molar));
            return sb.ToString();
        }

        private static string StageEn(VesselContents contents, bool notFound)
        {
            if (contents.Lines.Count == 0) return "The beaker is empty. Choose a substance from the coloured bar.";
            switch (contents.Stage)
            {
                case ContentsStage.BeforeMixing:
                    return contents.Lines.Count > 1 ? "Before mixing. Press Mix to pour in the second substance." : "One substance in the beaker.";
                case ContentsStage.NotReacted:
                    return notFound ? "The substances are mixed; no reaction between them is on record." : $"<color={Amber}>The reaction has not started.</color>";
                case ContentsStage.Reacting:       return $"<color={Amber}>The reaction is running.</color>";
                case ContentsStage.Finished:       return $"<color={Green}>The reaction is complete.</color> The water of the solutions is not listed.";
                case ContentsStage.PartlyReacted:  return $"<color={Amber}>Partial reaction.</color> No amounts are given, because how far it went is not known.";
                case ContentsStage.Equilibrium:    return $"<color={Amber}>Reversible reaction.</color> It stops at equilibrium, for which the lab calculates no amounts.";
                default:                           return $"<color={Amber}>Amounts not calculated</color>: data of one of the substances is missing.";
            }
        }

        private static string StageAr(VesselContents contents, bool notFound)
        {
            if (contents.Lines.Count == 0) return "الكأس فارغة. اختر مادة من الشريط الملوّن.";
            switch (contents.Stage)
            {
                case ContentsStage.BeforeMixing:
                    return contents.Lines.Count > 1 ? "قبل الخلط. اضغط «اخلط» (Mix) لصب المادة الثانية." : "مادة واحدة في الكأس.";
                case ContentsStage.NotReacted:
                    return notFound ? "خُلطت المواد ولم يحدث تفاعل معروف بينها." : $"<color={Amber}>لم يبدأ التفاعل.</color>";
                case ContentsStage.Reacting:       return $"<color={Amber}>التفاعل يجري الآن.</color>";
                case ContentsStage.Finished:       return $"<color={Green}>انتهى التفاعل.</color> ماء المحاليل غير محسوب ضمن المواد.";
                case ContentsStage.PartlyReacted:  return $"<color={Amber}>تفاعل جزئي.</color> لا تُحسب الكميات لأن مدى التفاعل غير معروف.";
                case ContentsStage.Equilibrium:    return $"<color={Amber}>تفاعل عكوس.</color> يتوقف عند التوازن، ولا يحسب المختبر الكميات عنده.";
                default:                           return $"<color={Amber}>الكميات غير محسوبة</color> لأن بيانات إحدى المواد ناقصة.";
            }
        }

        /// <summary>One temperature in the three units: "298.2 K  |  25.0 °C  |  77.0 °F".</summary>
        public static string Temperatures(double celsius)
            => string.Format(CultureInfo.InvariantCulture, "{0:0.0} K  |  {1:0.0} °C  |  {2:0.0} °F",
                             celsius + 273.15, celsius, celsius * 9.0 / 5.0 + 32.0);

        public static string IndicatorNameEn(string name)
            => string.IsNullOrEmpty(name) ? string.Empty : char.ToUpperInvariant(name[0]) + name.Substring(1);

        public static string IndicatorNameAr(string name)
        {
            switch (name)
            {
                case "phenolphthalein":  return "فينولفثالين";
                case "bromothymol blue": return "أزرق البروموثيمول";
                case "methyl orange":    return "برتقالي الميثيل";
                default:                 return name;
            }
        }

        /// <summary>Black or white, whichever reads better on a colour.</summary>
        public static Color Readable(Color background)
            => 0.299f * background.r + 0.587f * background.g + 0.114f * background.b > 0.55f ? new Color(0.06f, 0.08f, 0.12f) : Color.white;

        private static string Number(double v)
            => v.ToString(Math.Abs(v) >= 100 ? "0.#" : Math.Abs(v) >= 10 ? "0.##" : "0.###", CultureInfo.InvariantCulture);
    }
}
