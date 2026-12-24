// ChemLabSim v3 — reaction headline above the beaker
// After each mix: a status chip, the reaction name and its balanced equation in large type,
// centred over the 3D beaker (like an equation written on the board during a demo).

using ChemLabSimV3.Data;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class ReactionHeadline : MonoBehaviour
    {
        private TextMeshProUGUI status, title, equation;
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
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnEvaluated);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnNotFound);
            EventBus.Unsubscribe<MaterialPreviewChangedEvent>(OnNewReagent);
            EventBus.Unsubscribe<TitrationUpdatedEvent>(OnTitration);
        }

        // A new reagent A starts a new experiment: the last reaction's headline no longer applies.
        private void OnNewReagent(MaterialPreviewChangedEvent e) => targetAlpha = 0f;

        // Titration: the burette stands where the headline is drawn, so the headline steps aside;
        // the titration panel names the reaction and its net ionic equation.
        private void OnTitration(TitrationUpdatedEvent e) => targetAlpha = 0f;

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
            => Show("NO REACTION", LabTheme.Fail, e.Message ?? string.Empty, string.Empty);

        private void Show(string label, Color color, string name, string eq)
        {
            status.text = label;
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
