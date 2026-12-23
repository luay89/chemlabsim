// ChemLabSim v3 — a box the student types a number into
// Shared by the temperature, the electrolysis current and the reagent amounts. It opens the
// number keyboard on phones and tablets and turns Arabic digits into 0–9 while they are typed
// (Unity's own decimal field rejects them).

using ChemLabSimV3.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views
{
    public static class NumberField
    {
        private static readonly Color Border = new Color(0.36f, 0.58f, 0.95f, 0.9f), UnitColour = new Color(0.62f, 0.74f, 0.92f);
        private const float UnitWidth = 24f;

        /// <param name="unit">Shown at the right end of the box, behind the number; null for none.</param>
        public static TMP_InputField Create(Transform parent, string name, float width, TMP_FontAsset font, float size, string unit = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.SetActive(false);   // configure before TMP_InputField.OnEnable runs
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.10f);
            var border = go.AddComponent<Outline>();   // a dark box alone does not look like something to type in
            border.effectColor = Border;
            border.effectDistance = new Vector2(1.5f, -1.5f);
            border.useGraphicAlpha = false;
            var element = go.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = width;

            var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            var ar = Fill(area, go.transform);
            ar.offsetMin = new Vector2(6f, 0f);
            ar.offsetMax = new Vector2(string.IsNullOrEmpty(unit) ? -6f : -UnitWidth - 6f, 0f);
            if (!string.IsNullOrEmpty(unit)) AddUnit(go.transform, unit, font, size);

            var textGo = new GameObject("Text", typeof(RectTransform));
            Fill(textGo, ar);
            var text = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineRight;
            text.enableWordWrapping = false;
            text.raycastTarget = false;

            var field = go.AddComponent<TMP_InputField>();
            field.textViewport = ar;
            field.textComponent = text;
            field.contentType = TMP_InputField.ContentType.Custom;
            field.characterValidation = TMP_InputField.CharacterValidation.None;
            field.keyboardType = TouchScreenKeyboardType.DecimalPad;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.onValidateInput = NumberText.Accept;
            field.characterLimit = 8;
            field.selectionColor = new Color(0.25f, 0.58f, 1f, 0.5f);
            field.onFocusSelectAll = true;
            field.targetGraphic = go.GetComponent<Image>();
            go.SetActive(true);
            return field;
        }

        private static void AddUnit(Transform box, string unit, TMP_FontAsset font, float size)
        {
            var go = new GameObject("Unit", typeof(RectTransform));
            var rect = Fill(go, box);
            rect.anchorMin = new Vector2(1f, 0f);
            rect.offsetMin = new Vector2(-UnitWidth - 4f, 0f);
            rect.offsetMax = new Vector2(-4f, 0f);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = unit;
            text.fontSize = size;
            text.color = UnitColour;
            text.alignment = TextAlignmentOptions.Midline;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
        }

        private static RectTransform Fill(GameObject go, Transform parent)
        {
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
