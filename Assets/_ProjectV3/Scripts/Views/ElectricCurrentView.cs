// ChemLabSim v3 — current of the DC power supply, typed in amperes
//   Current (A)   [ 0.50 ]
// Only forwards the number; LabInputController links it to the on/off switch above it.

using System;
using System.Globalization;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views
{
    public class ElectricCurrentView : MonoBehaviour
    {
        public event Action<float> OnValueChanged;

        private TMP_InputField field;
        private float amps;

        /// <summary>Adds the row right below the "Electric current (DC)" switch.</summary>
        public static ElectricCurrentView Attach(CatalystToggleView switchRow)
        {
            var row = switchRow.transform;
            var font = switchRow.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
            var go = new GameObject("CurrentAmpsRow", typeof(RectTransform));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row.parent, false);
            go.transform.SetSiblingIndex(row.GetSiblingIndex() + 1);
            go.AddComponent<LayoutElement>().preferredHeight = 32f;
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            var view = go.AddComponent<ElectricCurrentView>();
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            labelGo.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = "Current in amperes (0–10)";
            label.fontSize = 13f;
            label.color = new Color(0.78f, 0.78f, 0.78f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;

            view.field = NumberField.Create(go.transform, "CurrentField", 96f, font, 15f, "A");
            view.field.onEndEdit.AddListener(view.Read);
            return view;
        }

        public void SetValue(float value)
        {
            amps = value;
            field.SetTextWithoutNotify(value.ToString("0.0##", CultureInfo.InvariantCulture));
        }

        private void Read(string text)
        {
            float before = amps;
            // Not a number: keep what was there.
            SetValue(NumberText.TryParse(text, 0, ElectrolysisModel.MaxAmps, out double v) ? (float)v : before);
            if (!Mathf.Approximately(before, amps)) OnValueChanged?.Invoke(amps);
        }
    }
}
