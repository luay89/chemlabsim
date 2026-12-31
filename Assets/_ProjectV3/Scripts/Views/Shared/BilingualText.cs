// ChemLabSim v3 — a label that holds its text in both languages
// For texts whose Arabic and English come from data or are built from numbers (material picker,
// beaker contents, element card). The label follows the language by itself; UiLocalizer, which
// translates the English texts of the other views, leaves it alone.
// A label aligned to a side stands at the right in Arabic and at the left in English.

using ChemLabSimV3.Core;
using ChemLabSimV3.Data;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;

namespace ChemLabSimV3.Views
{
    public class BilingualText : MonoBehaviour
    {
        private TMP_Text label;
        private float spacing;
        private string english = string.Empty, arabic = string.Empty;

        public static bool InArabic => V3Labels.CurrentLanguage == 1;

        public static void Set(TMP_Text label, string english, string arabic)
        {
            if (label == null) return;
            var view = label.GetComponent<BilingualText>();
            if (view == null)
            {
                if (UiLocalizer.Instance != null) UiLocalizer.Instance.Forget(label);
                view = label.gameObject.AddComponent<BilingualText>();
                view.spacing = label.characterSpacing;
            }
            else if (view.label != null && view.english == english && view.arabic == arabic) return;
            view.label = label;
            view.english = english ?? string.Empty;
            view.arabic = arabic ?? string.Empty;
            view.Show();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<LanguageChangedEvent>(OnLanguageChanged);
            Show();   // the language may have changed while the label was hidden
        }

        private void OnDisable() => EventBus.Unsubscribe<LanguageChangedEvent>(OnLanguageChanged);
        private void OnLanguageChanged(LanguageChangedEvent e) => Show();

        private void Show()
        {
            if (label == null) return;
            bool ar = InArabic;
            var font = ar ? SymbolFontFallback.Font : TMP_Settings.defaultFontAsset;
            if (font != null && label.font != font) label.font = font;
            label.characterSpacing = ar ? 0f : spacing;   // spacing would break the joined letters apart
            if (label.horizontalAlignment == HorizontalAlignmentOptions.Left || label.horizontalAlignment == HorizontalAlignmentOptions.Right)
                label.horizontalAlignment = ar ? HorizontalAlignmentOptions.Right : HorizontalAlignmentOptions.Left;
            ArabicText.Set(label, ar ? arabic : english);
        }
    }
}
