// ChemLabSim v3 — symbol font fallback
// LiberationSans (the TMP default) has no ✓ ✗ ⚠ ▶ ▸ ● ■ and no chemistry super/subscripts
// (H⁺, H₂O), so TMP draws □ instead. This registers DejaVu Sans (Resources/Fonts) as a
// global dynamic TMP fallback before the first scene loads. Glyphs are rasterized on demand.

using TMPro;
using UnityEngine;

namespace ChemLabSimV3.Views
{
    public static class SymbolFontFallback
    {
        private const string FontResource = "Fonts/DejaVuSans";

        private static TMP_FontAsset fallback, arabic;

        /// <summary>
        /// DejaVu Sans as a TMP font, for labels in Arabic (null in edit mode). As a mere fallback it comes
        /// after NotoSansArabic-Regular SDF, which holds only some letter shapes: lines then mix two
        /// fonts, and Noto's line height (2.1 em) doubles the height of the lines it appears in.
        /// </summary>
        public static TMP_FontAsset Font => arabic;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (fallback != null || TMP_Settings.instance == null) return;

            var font = Resources.Load<Font>(FontResource);
            if (font == null)
            {
                Debug.LogWarning($"[SymbolFontFallback] Resources/{FontResource} not found; symbols may render as boxes.");
                return;
            }

            fallback = TMP_FontAsset.CreateFontAsset(font);
            if (fallback == null)
            {
                Debug.LogWarning("[SymbolFontFallback] Could not create a TMP font asset from DejaVu Sans.");
                return;
            }
            fallback.name = "DejaVuSans SDF (runtime fallback)";

            var list = TMP_Settings.fallbackFontAssets;
            if (list != null && !list.Contains(fallback))
                list.Add(fallback);

            // Arabic gets its own copy, because its size is corrected (TextSize.ArabicShare).
            arabic = TMP_FontAsset.CreateFontAsset(font);
            if (arabic == null) arabic = fallback;
            else arabic.name = "DejaVuSans SDF (Arabic)";
            TextSize.Begin(arabic == fallback ? null : arabic);
        }
    }
}
