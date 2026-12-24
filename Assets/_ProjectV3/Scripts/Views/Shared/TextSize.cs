// ChemLabSim v3 — the size of every text, chosen by the player (A− / A+ in Lab Controls)
// The factor is put into the fonts themselves (FaceInfo.scale), so it reaches every label, also
// those whose size the views set later, and buttons keep their size under a finger. A text that
// has to fit a box still shrinks to fit it. Arabic is drawn in DejaVu Sans, whose letters are
// larger than those of the English font at the same size; ArabicShare evens that out.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ChemLabSimV3.Views
{
    public static class TextSize
    {
        public static readonly float[] Steps = { 0.75f, 0.85f, 1f, 1.15f };
        public const int DefaultStep = 1;
        public const float ArabicShare = 0.9f;
        private const string Key = "chemlab_text_size";

        private static readonly Dictionary<TMP_FontAsset, float> original = new Dictionary<TMP_FontAsset, float>();

        public static int Step { get; private set; } = 2;   // the fonts as they are, until Begin
        public static float Scale => Steps[Step];
        public static bool CanShrink => Step > 0;
        public static bool CanGrow => Step < Steps.Length - 1;

        public static event System.Action Changed;

        /// <summary>Takes over the fonts of the interface at the start, in the size stored last.</summary>
        public static void Begin(TMP_FontAsset arabic)
        {
            original.Clear();
            Collect(TMP_Settings.defaultFontAsset);
            if (TMP_Settings.fallbackFontAssets != null) foreach (var font in TMP_Settings.fallbackFontAssets) Collect(font);
            if (arabic != null) original[arabic] = arabic.faceInfo.scale * ArabicShare;
            Step = Mathf.Clamp(PlayerPrefs.GetInt(Key, DefaultStep), 0, Steps.Length - 1);
            Apply(Scale);
            UnityEngine.Application.quitting -= Restore;
            UnityEngine.Application.quitting += Restore;   // in the editor the fonts are project assets
        }

        public static void Change(int by)
        {
            int step = Mathf.Clamp(Step + by, 0, Steps.Length - 1);
            if (step == Step) return;
            float before = Scale;
            Step = step;
            PlayerPrefs.SetInt(Key, step);
            PlayerPrefs.Save();
            Apply(Scale);
            foreach (var label in Object.FindObjectsOfType<TMP_Text>(true))
            {
                if (label is TextMeshPro) label.fontSize *= before / Scale;   // see Fixed
                label.havePropertiesChanged = true;
                label.SetAllDirty();
            }
            Changed?.Invoke();
        }

        /// <summary>For a text in the 3D scene (numbers printed on glass): the size that gives this size whatever the player chose.</summary>
        public static float Fixed(float size) => size / Scale;

        private static void Collect(TMP_FontAsset font)
        {
            if (font == null || original.ContainsKey(font)) return;
            original[font] = font.faceInfo.scale;
            if (font.fallbackFontAssetTable != null) foreach (var next in font.fallbackFontAssetTable) Collect(next);
        }

        private static void Restore() => Apply(1f);

        private static void Apply(float scale)
        {
            foreach (var pair in original)
            {
                if (pair.Key == null) continue;
                var face = pair.Key.faceInfo;
                face.scale = pair.Value * scale;
                pair.Key.faceInfo = face;
            }
        }
    }
}
