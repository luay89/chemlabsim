// ChemLabSim v3 — TemperatureSliderView
// Temperature input (0–1000 °C, matches ReactionEngine/ChemistryEngine limits): a slider for a quick
// setting in whole degrees and a box to type the exact number. No chemistry — value changes go out
// through OnValueChanged.

using System;
using System.Globalization;
using ChemLabSimV3.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views
{
    public class TemperatureSliderView : V3ViewBase
    {
        // Upper bound matches ReactionEngine.MaxReasonableTemperatureC and ChemistryEngine.MaxTempC,
        // so high-activation reactions (thermal decompositions, combustion) are reachable.
        private const float MaxTemperatureC = 1000f;

        [Header("UI")]
        [SerializeField] private Slider slider;
        [SerializeField] private TextMeshProUGUI valueLabel;

        private TMP_InputField field;
        private float current = 25f;

        /// <summary>Fires when the user changes the temperature. Value is in °C.</summary>
        public event Action<float> OnValueChanged;

        private void Awake()
        {
            if (slider != null)
            {
                slider.minValue = 0f;
                slider.maxValue = MaxTemperatureC;
                slider.wholeNumbers = false;   // a typed 36.5 must not move the slider to 37
                slider.onValueChanged.AddListener(HandleSliderChanged);
            }
            if (valueLabel == null) return;

            // The box takes the place of the read-only number at the end of the row.
            field = NumberField.Create(valueLabel.transform.parent, "TemperatureField", 96f, valueLabel.font, 15f, "°C");
            field.transform.SetSiblingIndex(valueLabel.transform.GetSiblingIndex() + 1);
            field.onEndEdit.AddListener(HandleTyped);
            valueLabel.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (slider != null)
                slider.onValueChanged.RemoveListener(HandleSliderChanged);
        }

        /// <summary>Set the temperature programmatically.</summary>
        public void SetValue(float temperature)
        {
            current = temperature;
            if (slider != null)
                slider.SetValueWithoutNotify(temperature);
            UpdateLabel();
        }

        /// <summary>Get current temperature value.</summary>
        public float GetValue() => current;

        private void HandleSliderChanged(float value)
        {
            Change(Mathf.Round(value));
        }

        private void HandleTyped(string text)
        {
            if (NumberText.TryParse(text, 0, MaxTemperatureC, out double value)) Change((float)value);
            else UpdateLabel();   // not a number: show the temperature that is still set
        }

        private void Change(float value)
        {
            bool changed = !Mathf.Approximately(current, value);
            SetValue(value);
            if (changed) OnValueChanged?.Invoke(value);
        }

        private void UpdateLabel()
        {
            string number = current.ToString("0.##", CultureInfo.InvariantCulture);
            if (field != null) field.SetTextWithoutNotify(number);
            if (valueLabel != null) valueLabel.text = number + "°C";
        }
    }
}
