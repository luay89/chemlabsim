// ChemLabSim v3 — acid–base indicator for an ordinary mix
//   [ Indicator: none ]   each press takes the next one of Indicators.All
// Only forwards the choice; the bench colours the liquid from the pH its meter shows.

using System;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Views.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views
{
    public class MixIndicatorView : MonoBehaviour
    {
        public event Action<int> OnValueChanged;

        private TextMeshProUGUI label;

        /// <summary>Index in Indicators.All, −1 = none.</summary>
        public int Value { get; private set; } = -1;

        /// <summary>Adds the button right below a row of the controls.</summary>
        public static MixIndicatorView Attach(Transform row)
        {
            var font = row.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
            var go = new GameObject("MixIndicatorRow", typeof(RectTransform));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row.parent, false);
            go.transform.SetSiblingIndex(row.GetSiblingIndex() + 1);
            go.AddComponent<LayoutElement>().preferredHeight = 34f;
            var image = go.AddComponent<Image>();
            LabTheme.Round(image, LabTheme.ControlColor, 1.5f);

            var view = go.AddComponent<MixIndicatorView>();
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(view.Next);

            var textGo = new GameObject("Text", typeof(RectTransform));
            var rect = (RectTransform)textGo.transform;
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(8f, 0f);
            rect.offsetMax = new Vector2(-8f, 0f);
            view.label = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null) view.label.font = font;
            view.label.fontSize = 14f;
            view.label.color = LabTheme.TextColor;
            view.label.alignment = TextAlignmentOptions.Center;
            view.label.enableWordWrapping = false;
            view.label.overflowMode = TextOverflowModes.Ellipsis;
            view.label.raycastTarget = false;
            view.Show();
            return view;
        }

        public void Next()
        {
            Value = Value + 1 >= Indicators.All.Length ? -1 : Value + 1;
            Show();
            OnValueChanged?.Invoke(Value);
        }

        private void Show() => label.text = "Indicator: " + (Value < 0 ? "none" : Indicators.All[Value].Name);
    }
}
