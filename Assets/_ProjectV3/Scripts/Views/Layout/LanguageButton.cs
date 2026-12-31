// ChemLabSim v3 — language button (Arabic / English)
// Shows the language it switches to, written in that language, so it can be found by someone
// who does not read the current one. UiLocalizer leaves its label alone.

using ChemLabSimV3.Core;
using ChemLabSimV3.Events;
using ChemLabSimV3.Services;
using TMPro;
using UnityEngine;

namespace ChemLabSimV3.Views.Layout
{
    public class LanguageButton : MonoBehaviour
    {
        private TextMeshProUGUI label;

        public static LanguageButton Create(RectTransform row)
        {
            LanguageButton view = null;
            var button = UiKit.AddButton(row, "LanguageButton", string.Empty, LabTheme.ControlColor, () => view.Toggle());
            button.gameObject.AddComponent<UntranslatedText>();
            view = button.gameObject.AddComponent<LanguageButton>();
            view.label = button.GetComponentInChildren<TextMeshProUGUI>();
            view.Show();
            return view;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<LanguageChangedEvent>(OnLanguageChanged);
            if (label != null) Show();   // the language may have changed while it was hidden
        }

        private void OnDisable() => EventBus.Unsubscribe<LanguageChangedEvent>(OnLanguageChanged);
        private void OnLanguageChanged(LanguageChangedEvent e) => Show();

        private void Toggle()
        {
            var service = ServiceLocator.Get<LanguageService>();
            if (service == null) return;
            service.Toggle();
        }

        private void Show()
        {
            var service = ServiceLocator.Get<LanguageService>();
            bool arabic = service != null && service.IsArabic;
            UiKit.SetArabic(label, arabic ? "English" : "العربية");
        }
    }
}
