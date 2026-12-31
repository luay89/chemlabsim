// ChemLabSim v3 — A− and A+: the player's text size (TextSize), next to the language button
// At the smallest or largest size the button that has nothing left to do is dimmed.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class TextSizeButtons : MonoBehaviour
    {
        private const float Width = 42f;
        private Button smaller, larger;

        public static TextSizeButtons Create(RectTransform row)
        {
            var view = row.gameObject.AddComponent<TextSizeButtons>();
            // The other buttons of the row share the width that these two leave.
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            foreach (Transform other in row) other.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            view.smaller = Add(row, "TextSmaller", "A−", 13f, -1);
            view.larger = Add(row, "TextLarger", "A+", 18f, 1);
            view.Show();
            return view;
        }

        private static Button Add(RectTransform row, string name, string label, float size, int by)
        {
            var button = UiKit.AddButton(row, name, label, LabTheme.ControlColor, () => TextSize.Change(by));
            button.gameObject.AddComponent<UntranslatedText>();
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.enableAutoSizing = false;
            text.fontSize = size;
            var element = button.gameObject.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = Width;
            element.flexibleWidth = 0f;
            return button;
        }

        private void OnEnable() => TextSize.Changed += Show;
        private void OnDisable() => TextSize.Changed -= Show;

        private void Show()
        {
            if (smaller == null || larger == null) return;
            smaller.interactable = TextSize.CanShrink;
            larger.interactable = TextSize.CanGrow;
        }
    }
}
