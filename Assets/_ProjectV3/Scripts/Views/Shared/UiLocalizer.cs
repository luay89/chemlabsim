// ChemLabSim v3 — shows the interface in Arabic
// Views and controllers write their texts in English, as before. While the language is Arabic this
// component replaces the text of every label with its translation (ArabicUi) right before it is
// drawn: shaped, right to left, in one font and right-aligned where it was left-aligned. Switching
// back to English restores each label. Labels with both languages (BilingualText: element card,
// material picker, beaker contents) and what the student types stay as they are.
//
// A label counts as changed when its text is not the text put there last, so a view only has to
// set label.text and never needs to know about languages.

using System.Collections.Generic;
using ChemLabSimV3.Core;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Assistant;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Engine.Materials;
using ChemLabSimV3.Events;
using ChemLabSimV3.Services;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChemLabSimV3.Views
{
    [DefaultExecutionOrder(1000)]   // after the views have written their texts
    public class UiLocalizer : MonoBehaviour
    {
        private const string TargetScene = "LabV3";
        private const string Dictionary = "Data/ui_ar";
        private static readonly string[] BilingualData = { "Data/lessons", "Data/challenges", "Data/achievements", "Data/quiz_questions" };

        private const float CharacterWidth = 0.62f;   // of the font size, for DejaVu Sans (rather too wide than too narrow)

        private class Entry
        {
            public TMP_Text Label;
            public string Last;       // the text as this component left it
            public string Source;     // the English text, while Arabic is shown
            public bool Shown;        // Arabic is shown and the four values below are to be restored
            public TMP_FontAsset Font;
            public HorizontalAlignmentOptions Alignment;
            public float Spacing;
        }

        private readonly List<Entry> entries = new List<Entry>();
        private readonly HashSet<TMP_Text> known = new HashSet<TMP_Text>();
        private readonly List<TMP_Text> found = new List<TMP_Text>();
        private ArabicUi ui;
        private bool dataAdded, arabic;

        public static UiLocalizer Instance { get; private set; }

        /// <summary>English texts that were shown in Arabic mode without a translation.</summary>
        public IEnumerable<string> Missing => ui != null ? ui.Missing : System.Array.Empty<string>();

        // ── Bootstrap ───────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryCreate(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate(scene);

        private static void TryCreate(Scene scene)
        {
            if (scene.name != TargetScene || FindObjectOfType<UiLocalizer>() != null) return;
            new GameObject("UiLocalizer").AddComponent<UiLocalizer>();
        }

        // ── Lifecycle ───────────────────────────────────────────────────

        private void OnEnable()
        {
            Instance = this;
            EventBus.Subscribe<LanguageChangedEvent>(OnLanguageChanged);
            TextSize.Changed += OnTextSize;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextDrawn);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LanguageChangedEvent>(OnLanguageChanged);
            TextSize.Changed -= OnTextSize;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextDrawn);
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            var service = ServiceLocator.Get<LanguageService>();
            arabic = service != null && service.IsArabic;
            foreach (var label in FindObjectsOfType<TMP_Text>(true)) Track(label);
        }

        private void OnLanguageChanged(LanguageChangedEvent e)
        {
            arabic = e.LanguageIndex == 1;
            foreach (var entry in entries)
                if (entry.Label != null) Show(entry, entry.Shown && entry.Label.text == entry.Last ? entry.Source : entry.Label.text);
        }

        // Long equations are broken for the width of a line, which now holds more or fewer letters.
        private void OnTextSize()
        {
            foreach (var entry in entries)
                if (entry.Label != null && entry.Shown && entry.Label.text == entry.Last) Show(entry, entry.Source);
        }

        // Labels made later (lists, bubbles, cards) are met when they are first drawn. That is inside
        // the canvas rebuild, where a text must not change, so they wait for the next LateUpdate.
        private void OnTextDrawn(Object drawn)
        {
            if (drawn is TMP_Text label && !known.Contains(label)) found.Add(label);
        }

        private void LateUpdate()
        {
            foreach (var label in found) if (label != null) Track(label);
            found.Clear();
            if (arabic && !dataAdded) AddData();

            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                if (entry.Label == null)
                {
                    known.Remove(entry.Label);
                    entries[i] = entries[entries.Count - 1];
                    entries.RemoveAt(entries.Count - 1);
                    continue;
                }
                if (!entry.Label.isActiveAndEnabled) continue;
                string text = entry.Label.text;
                if (ReferenceEquals(text, entry.Last)) continue;
                if (text == entry.Last) entry.Last = text;
                else Show(entry, text);
            }
        }

        private void Track(TMP_Text label)
        {
            if (!known.Add(label) || label.GetComponentInParent<UntranslatedText>(true) != null || label.GetComponent<BilingualText>() != null) return;
            var input = label.GetComponentInParent<TMP_InputField>(true);
            if (input != null && input.textComponent == label)
            {
                if (input.contentType == TMP_InputField.ContentType.Standard) ArabicInputEcho.Attach(input);
                return;
            }
            if (label.GetComponent<ArabicInputEcho>() != null) return;
            entries.Add(new Entry { Label = label });
        }

        /// <summary>For a label that takes over its own two languages (BilingualText), also when it was met before.</summary>
        public void Forget(TMP_Text label)
        {
            int i = entries.FindIndex(e => e.Label == label);
            if (i < 0) return;
            if (entries[i].Shown)
            {
                label.horizontalAlignment = entries[i].Alignment;
                label.characterSpacing = entries[i].Spacing;
            }
            entries.RemoveAt(i);   // it stays in "known", so it is not met again
        }

        // ── One label ───────────────────────────────────────────────────

        private void Show(Entry entry, string text)
        {
            var label = entry.Label;
            string result = arabic && !string.IsNullOrEmpty(text) && !IsShaped(text) ? Translator().Translate(text) : text;
            if (arabic && !IsShaped(text) && ArabicText.HasArabic(result))
            {
                if (!entry.Shown)
                {
                    entry.Font = label.font;
                    entry.Alignment = label.horizontalAlignment;
                    entry.Spacing = label.characterSpacing;
                    entry.Shown = true;
                }
                var font = SymbolFontFallback.Font;
                if (font != null && label.font != font) label.font = font;
                // A reagent's label shares its row with the search box on the right, so it stays left.
                if (entry.Alignment == HorizontalAlignmentOptions.Left && label.GetComponentInChildren<TMP_InputField>(true) == null) label.horizontalAlignment = HorizontalAlignmentOptions.Right;
                label.characterSpacing = 0f;   // spacing would break the joined letters apart
                entry.Source = text;
                float size = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
                if (label.enableWordWrapping && size > 0f)
                    result = ArabicUi.BreakLeftToRight(result, Mathf.FloorToInt(label.rectTransform.rect.width / (size * CharacterWidth * TextSize.Scale * TextSize.ArabicShare)));
                ArabicText.Set(label, result);
            }
            else
            {
                if (entry.Shown)
                {
                    label.font = entry.Font;
                    label.horizontalAlignment = entry.Alignment;
                    label.characterSpacing = entry.Spacing;
                    entry.Shown = false;
                }
                bool shaped = IsShaped(text);
                if (!shaped) label.isRightToLeftText = false;
                if (label.text != text) label.text = text;
            }
            entry.Last = label.text;
        }

        /// <summary>Already shaped by ArabicText: its letters are presentation forms.</summary>
        private static bool IsShaped(string text)
        {
            if (text == null) return false;
            foreach (char c in text)
                if (c >= '\uFB50' && c <= '\uFDFF' || c >= '\uFE70' && c <= '\uFEFC') return true;
            return false;
        }

        /// <summary>For panels that are always Arabic: an English text of the engine in Arabic, whatever the language button says.</summary>
        public static string Arabic(string english)
        {
            if (Instance == null) return english;
            if (!Instance.dataAdded) Instance.AddData();
            return Instance.Translator().Translate(english);
        }

        // ── Dictionary ──────────────────────────────────────────────────

        private ArabicUi Translator()
        {
            if (ui != null) return ui;
            var asset = Resources.Load<TextAsset>(Dictionary);
            if (asset == null) Debug.LogWarning($"[UiLocalizer] Resources/{Dictionary} not found; the interface stays in English.");
            ui = new ArabicUi(asset != null ? asset.text : null);
            foreach (string path in BilingualData)
            {
                var data = Resources.Load<TextAsset>(path);
                if (data != null) ui.AddPairs(data.text);
            }
            return ui;
        }

        /// <summary>Names of the substances and texts of the reactions, once the lab has loaded them.</summary>
        private void AddData()
        {
            var input = FindObjectOfType<Controllers.LabInputController>();
            var db = AppManager.Instance != null ? AppManager.Instance.ReactionDatabase : null;
            if (input == null || db == null || db.reactions == null || input.AvailableReagents.Count == 0) return;
            dataAdded = true;

            var names = new Dictionary<string, string>();
            foreach (var m in input.AllMaterials)
            {
                string ar = m.GetDisplayName(1);
                if (!ArabicText.HasArabic(ar)) continue;
                names[m.formula] = ar;
                Translator().Add(m.GetDisplayName(0), ar);
            }
            names["C20H14O4"] = "الفينولفثالين";   // the only reactant that is not on the materials list
            var elements = ElementTable.Load();
            foreach (var card in ElementCardData.Load().All)
                if (elements.TryGet(card.z, out var element)) Translator().Add(element.name, card.nameAr);
            foreach (var item in HouseholdCatalog.Load().items) Translator().Add(item.nameEn, item.nameAr);
            foreach (var r in db.reactions) Translator().AddReaction(r, f => names.TryGetValue(f ?? string.Empty, out string ar) ? ar : null);
            Translator().Forget();
            foreach (var entry in entries)   // what was shown before the data was there
                if (entry.Label != null && !IsShaped(entry.Label.text)) entry.Last = null;
                else if (entry.Label != null && entry.Shown) Show(entry, entry.Source);
        }
    }
}
