// ChemLabSim V3 — interactive safety and emergency reference panel.
// This is an educational reference, not a substitute for SDS instructions or emergency care.

using ChemLabSimV3.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ChemLabSimV3.Views.Layout.UiKit;

namespace ChemLabSimV3.Views.Layout
{
    public sealed class SafetyEmergencyView : MonoBehaviour
    {
        private TextMeshProUGUI title, symptoms, actions, avoid, escalation, source;
        private Button[] scenarioButtons;
        private Image[] buttonImages;
        private int selected;

        public static SafetyEmergencyView Create(RectTransform parent)
        {
            var panel = Panel(parent, "SafetyEmergencyPanel", "SAFETY & EMERGENCY");
            var view = panel.gameObject.AddComponent<SafetyEmergencyView>();
            view.Build(panel);
            return view;
        }

        private void Build(RectTransform panel)
        {
            Text(panel, "SafetyIntro", 12f, LabTheme.MutedText).text =
                "Recognise common laboratory emergencies and learn the first safe response. Select a scenario below.";

            var scenarios = SafetyEmergencyCatalog.All;
            scenarioButtons = new Button[scenarios.Length];
            buttonImages = new Image[scenarios.Length];

            // Four compact rows keep the scenario selector usable in the existing scroll view.
            for (int rowIndex = 0; rowIndex < 3; rowIndex++)
            {
                var row = Row(panel, "SafetyScenarioRow" + rowIndex);
                int start = rowIndex * 4;
                int end = Mathf.Min(start + 4, scenarios.Length);
                for (int i = start; i < end; i++)
                {
                    int index = i;
                    var button = AddButton(row, "Safety_" + scenarios[i].Id, ShortLabel(scenarios[i].Title),
                        LabTheme.ControlColor, () => Select(index));
                    scenarioButtons[i] = button;
                    buttonImages[i] = button.GetComponent<Image>();
                }
            }

            title = Text(panel, "ScenarioTitle", 16f, LabTheme.TitleColor);
            symptoms = Text(panel, "Symptoms", 13f, LabTheme.TextColor);
            actions = Text(panel, "ImmediateActions", 13f, LabTheme.TextColor);
            avoid = Text(panel, "Avoid", 12.5f, LabTheme.Partial);
            escalation = Text(panel, "Escalation", 13f, LabTheme.TextColor);
            source = Text(panel, "Sources", 10.5f, LabTheme.MutedText);

            Text(panel, "EmergencyDisclaimer", 10.5f, LabTheme.MutedText).text =
                "TRAINING REFERENCE ONLY. In a real incident, protect yourself, alert the lab supervisor and contact local emergency services. Follow the exact product SDS and local emergency plan. Never delay emergency care.";

            Select(0);
        }

        private void Select(int index)
        {
            if (index < 0 || index >= SafetyEmergencyCatalog.All.Length) return;
            selected = index;
            var s = SafetyEmergencyCatalog.All[selected];
            title.text = s.Title;
            symptoms.text = "<b>RECOGNISE</b>\n" + s.Symptoms;
            actions.text = "<b>IMMEDIATE RESPONSE</b>\n" + s.ImmediateActions;
            avoid.text = "<b>DO NOT</b>\n" + s.Avoid;
            escalation.text = "<b>WHEN TO GET HELP</b>\n" + s.Escalation;
            source.text = "<b>REFERENCE</b>  " + s.Sources;

            for (int i = 0; i < buttonImages.Length; i++)
                if (buttonImages[i] != null)
                    buttonImages[i].color = i == selected ? LabTheme.Accent : LabTheme.ControlColor;
        }

        private static string ShortLabel(string title)
        {
            if (title == "Chemical in the eyes") return "Eye splash";
            if (title == "Chemical on the skin") return "Skin splash";
            if (title == "Inhaled vapour, gas or dust") return "Inhalation";
            if (title == "Chemical swallowed") return "Swallowed";
            if (title == "Thermal burn or scald") return "Thermal burn";
            if (title == "Chemical burn") return "Chemical burn";
            if (title == "UV / intense light exposure to eyes") return "UV / bright light";
            if (title == "Heat exhaustion") return "Heat exhaustion";
            if (title == "Heat stroke — life-threatening emergency") return "Heat stroke";
            if (title == "Electric shock / electrical injury") return "Electric shock";
            if (title == "Cold injury / frostbite") return "Cold injury";
            return "Chemical spill";
        }
    }
}
