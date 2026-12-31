// ChemLabSim v3 — reaction headline above the beaker
// After each mix: a status chip, the reaction name and its balanced equation in large type,
// centred over the 3D beaker (like an equation written on the board during a demo).

using ChemLabSimV3.Data;
using ChemLabSimV3.Engine;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class ReactionHeadline : MonoBehaviour
    {
        private TextMeshProUGUI status, title, equation;
        private string statusLabel = string.Empty;
        private CanvasGroup group;
        private RectTransform plate;
        private float targetAlpha;

        public bool Visible => targetAlpha > 0f && !Covered && !LabScreenLayout.HintOff;
        /// <summary>Something else is open where the headline stands.</summary>
        public bool Covered { get; set; }
        /// <summary>Height of the lines shown, before the headline is scaled.</summary>
        public float Height => LayoutUtility.GetPreferredHeight((RectTransform)transform);

        public static ReactionHeadline Create(RectTransform parent)
        {
            var go = new GameObject("ReactionHeadline", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(900f, 140f);

            var headline = go.AddComponent<ReactionHeadline>();
            headline.group = go.AddComponent<CanvasGroup>();
            headline.group.alpha = 0f;
            headline.group.blocksRaycasts = false;
            headline.group.interactable = false;

            // A plate behind the lines, as wide as the longest of them: the wall is too light for bare text.
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image));
            plate.layer = go.layer;
            headline.plate = (RectTransform)plate.transform;
            headline.plate.SetParent(rect, false);
            headline.plate.anchorMin = new Vector2(0.5f, 0f);
            headline.plate.anchorMax = new Vector2(0.5f, 1f);
            LabTheme.Round(plate.GetComponent<Image>(), LabTheme.PanelColor);
            plate.GetComponent<Image>().raycastTarget = false;
            plate.AddComponent<LayoutElement>().ignoreLayout = true;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 7, 9);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = 2f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;   // the title and the equation can take two lines each

            headline.status   = headline.AddText("Status", 14, FontStyles.Bold, LabTheme.Success);
            headline.status.characterSpacing = 5;
            headline.title    = headline.AddText("Title", 28, FontStyles.Bold, LabTheme.TextColor);
            headline.equation = headline.AddText("Equation", 26, FontStyles.Normal, LabTheme.TextColor);
            return headline;
        }

        private TextMeshProUGUI AddText(string name, float size, FontStyles style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = true;
            text.raycastTarget = false;
            text.richText = true;
            // One font for both languages: the outline gives the label a material of its own, tied to
            // the letters of the font it was made with, so a later change of font garbles the text.
            if (SymbolFontFallback.Font != null) text.font = SymbolFontFallback.Font;
            text.outlineWidth = 0.15f;
            text.outlineColor = new Color32(0, 0, 0, 160);
            return text;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnEvaluated);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnNotFound);
            EventBus.Subscribe<MaterialPreviewChangedEvent>(OnNewReagent);
            EventBus.Subscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Subscribe<StoichiometryEvaluatedEvent>(OnStoichiometry);
            EventBus.Subscribe<MixIndicatorChangedEvent>(OnIndicator);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnEvaluated);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnNotFound);
            EventBus.Unsubscribe<MaterialPreviewChangedEvent>(OnNewReagent);
            EventBus.Unsubscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Unsubscribe<StoichiometryEvaluatedEvent>(OnStoichiometry);
            EventBus.Unsubscribe<MixIndicatorChangedEvent>(OnIndicator);
        }

        // A new reagent A starts a new experiment: the last reaction's headline no longer applies.
        private void OnNewReagent(MaterialPreviewChangedEvent e) => targetAlpha = 0f;

        // Titration: the burette stands where the headline is drawn, so the headline steps aside;
        // the titration panel names the reaction and its net ionic equation.
        private void OnTitration(TitrationUpdatedEvent e) => targetAlpha = 0f;

        // ── What there is to see ───────────────────────────────────────

        private int indicator = -1;
        private StoichiometryEvaluatedEvent lastMix;

        private void OnIndicator(MixIndicatorChangedEvent e)
        {
            indicator = e.Indicator;
            ShowNote();
        }

        // Published right after the evaluation of the same mix.
        private void OnStoichiometry(StoichiometryEvaluatedEvent e)
        {
            lastMix = e;
            var step = e.Mixture?.ShownStep;
            if (step != null && !step.FromTheseReagents)
            {
                // The stored entry names other bottles with the same ions, so only the ions are shown.
                title.text = "Reaction between the dissolved ions";
                equation.text = NetIonicEquation.Of(step.Reaction).Text();
            }
            ShowNote();
        }

        private void ShowNote()
        {
            string also = AlsoText(lastMix.Mixture);
            string note = lastMix.Reaction == null ? string.Empty
                : NoteFor(lastMix.Reaction, lastMix.Proceeded, indicator >= 0, Bench3D.LabInstruments.PhAfterMix(lastMix).IsCalculated);
            string text = note.Length > 0 || !lastMix.Proceeded ? note : also;
            // On the status line: a line of its own would push the headline onto the beaker on a phone.
            status.text = text.Length == 0 ? statusLabel
                : statusLabel + "  ·  <color=#" + ColorUtility.ToHtmlStringRGB(LabTheme.Partial) + ">" + text + "</color>";
        }

        /// <summary>The other reactions of a mixture, or the reagents that take no part.</summary>
        public static string AlsoText(MixOutcome mixture)
        {
            if (mixture == null || !mixture.NeedsMixtureModel) return string.Empty;
            var others = mixture.Steps.FindAll(s => s != mixture.ShownStep && !s.Dissolving);
            if (others.Count > 0)
            {
                // The entry's name lists its reagents; one from other bottles is told by what it makes.
                string first = others[0].FromTheseReagents ? others[0].Reaction.name_en : NetIonicEquation.Of(others[0].Reaction).Text();
                return others.Count == 1 ? $"Also happens: {first}" : $"Also happens: {first}, and {others.Count - 1} more";
            }
            return mixture.Spectators.Count > 0 && mixture.Spectators.Count < mixture.Reagents.Count
                ? $"Takes no part: {string.Join(", ", mixture.Spectators.ConvertAll(ChemText.Formula))}" : string.Empty;
        }

        /// <summary>Says when a reaction has nothing to see, and when the indicator cannot show its pH.</summary>
        public static string NoteFor(ReactionEntry reaction, bool proceeded, bool indicatorAdded, bool phKnown)
        {
            if (!proceeded || !VisibleChange.None(reaction)) return string.Empty;
            if (indicatorAdded)
                return phKnown ? string.Empty : "The indicator's colour is not shown: the pH of this mixture is not modelled.";
            return phKnown
                ? "No visible change in reality: follow the thermometer and the pH meter, or add an indicator."
                : "No visible change in reality: follow the thermometer.";
        }

        private void Update()
        {
            if (targetAlpha > 0f)
            {
                float width = ((RectTransform)transform).rect.width, line = 0f;
                foreach (var text in new[] { status, title, equation })
                    if (text.gameObject.activeSelf && text.text.Length > 0)
                        line = Mathf.Max(line, text.GetPreferredValues(text.text, 4000f, 100f).x);
                plate.sizeDelta = new Vector2(Mathf.Min(width, line + 44f), 0f);
            }
            group.alpha = Mathf.MoveTowards(group.alpha, Covered || LabScreenLayout.HintOff ? 0f : targetAlpha, Time.unscaledDeltaTime * 3f);   // also while paused
        }

        private void OnEvaluated(ReactionEvaluatedEvent e)
        {
            var reaction = e.Input.reaction;
            bool valid = e.Result.IsValid;
            var s = e.Result.Status;

            string label; Color color;
            if (!valid || s == ReactionStatus.Fail) { label = "NO REACTION UNDER THESE CONDITIONS"; color = LabTheme.Fail; }
            else if (s == ReactionStatus.Partial)   { label = "PARTIAL REACTION"; color = LabTheme.Partial; }
            else                                    { label = "REACTION"; color = LabTheme.Success; }

            Show(label, color,
                 reaction != null && !string.IsNullOrEmpty(reaction.name_en) ? reaction.name_en : string.Empty,
                 ChemText.Equation(reaction, withStates: true));
        }

        private void OnNotFound(ReactionNotFoundEvent e)
        {
            lastMix = default;
            var m = e.Mixture;
            if (m == null || m.Reasons.Count == 0) Show("NO REACTION", LabTheme.Fail, e.Message ?? string.Empty, string.Empty);
            else if (m.Explained) Show("NO REACTION", LabTheme.Fail, m.Reasons.Count > 2 ? m.Reasons[0] + " " + m.Reasons[1] : string.Join(" ", m.Reasons), string.Empty);
            else Show("NO DATA FOR THIS MIXTURE", LabTheme.Partial, NoReaction.NoData, string.Empty);
            ShowNote();
        }

        private void Show(string label, Color color, string name, string eq)
        {
            statusLabel = status.text = label;
            status.color = color;
            title.text = name;
            title.fontSize = name.Length > 48 ? 20 : 28;
            equation.text = eq;
            equation.gameObject.SetActive(!string.IsNullOrEmpty(eq));
            group.alpha = 0f;
            targetAlpha = 1f;
        }
    }
}
