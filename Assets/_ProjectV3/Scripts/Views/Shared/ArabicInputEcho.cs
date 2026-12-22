// ChemLabSim v3 — Arabic in a typing box
// TMP_InputField draws Arabic letters unjoined and from left to right, and its text cannot be
// shaped without breaking the caret. While the box holds Arabic, its own text is hidden and this
// label shows the same text shaped, right to left.

using TMPro;
using UnityEngine;

namespace ChemLabSimV3.Views
{
    public class ArabicInputEcho : MonoBehaviour
    {
        private TMP_InputField field;
        private TextMeshProUGUI echo;
        private string shown;

        public static void Attach(TMP_InputField field)
        {
            if (field == null || field.textViewport == null) return;
            var go = new GameObject("ArabicEcho", typeof(RectTransform));
            go.layer = field.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(field.textViewport, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var view = go.AddComponent<ArabicInputEcho>();
            view.field = field;
            view.echo = go.AddComponent<TextMeshProUGUI>();
            view.echo.raycastTarget = false;
            view.echo.enableWordWrapping = false;
            view.echo.alignment = TextAlignmentOptions.MidlineRight;
            if (SymbolFontFallback.Font != null) view.echo.font = SymbolFontFallback.Font;
        }

        private void LateUpdate()
        {
            if (field == null || field.textComponent == null) return;
            string text = field.text;
            bool arabic = ArabicText.HasArabic(text);
            if (text != shown)
            {
                shown = text;
                ArabicText.Set(echo, arabic ? text : string.Empty);
            }
            var source = field.textComponent;
            if (arabic)
            {
                echo.fontSize = source.fontSize;
                echo.color = new Color(source.color.r, source.color.g, source.color.b, 1f);
            }
            source.alpha = arabic ? 0f : 1f;
        }
    }
}
