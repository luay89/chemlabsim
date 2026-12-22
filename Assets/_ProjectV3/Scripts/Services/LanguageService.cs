// ChemLabSim v3 — Language Service
// The language of the interface: Arabic or English. Arabic is the starting language of a new
// player; the choice is stored with the save (SaveData.languageIndex) and every change is
// announced with LanguageChangedEvent.

using ChemLabSimV3.Core;
using ChemLabSimV3.Data;
using ChemLabSimV3.Events;
using UnityEngine;

namespace ChemLabSimV3.Services
{
    public enum AppLanguage
    {
        English = 0,
        Arabic = 1
    }

    public class LanguageService : IService
    {
        // "-chemlab-lang en" or "ar" sets the language of one run without storing it (screenshot checks).
        private const string LanguageArg = "-chemlab-lang";

        public AppLanguage CurrentLanguage { get; private set; } = AppLanguage.Arabic;

        public void Initialize()
        {
            var save = ServiceLocator.Get<SaveService>();
            var data = save != null ? save.GetSaveData() : null;
            // Saves from the English-only versions hold index 0 although nobody chose it.
            if (data != null && data.languageChosen)
                CurrentLanguage = data.languageIndex == 0 ? AppLanguage.English : AppLanguage.Arabic;

            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, LanguageArg);
            if (i >= 0 && i + 1 < args.Length)
                CurrentLanguage = args[i + 1] == "en" ? AppLanguage.English : AppLanguage.Arabic;

            V3Labels.CurrentLanguage = (int)CurrentLanguage;
            Debug.Log($"[LanguageService] Initialized ({CurrentLanguage}).");
        }

        public bool IsArabic => CurrentLanguage == AppLanguage.Arabic;

        public void Dispose() { }

        /// <summary>Arabic to English and back.</summary>
        public void Toggle() => SetArabic(!IsArabic);

        public void SetArabic(bool arabic) => SetLanguage(arabic ? AppLanguage.Arabic : AppLanguage.English);

        public void SetLanguage(AppLanguage language)
        {
            if (language == CurrentLanguage) return;
            CurrentLanguage = language;
            V3Labels.CurrentLanguage = (int)language;
            EventBus.Publish(new LanguageChangedEvent { LanguageIndex = (int)language });
        }

        /// <summary>Inline localization helper.</summary>
        public string Localize(string english, string arabic)
            => CurrentLanguage == AppLanguage.Arabic && !string.IsNullOrEmpty(arabic) ? arabic : english;
    }
}
