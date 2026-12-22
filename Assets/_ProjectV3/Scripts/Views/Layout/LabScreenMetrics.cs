// ChemLabSim v3 — how large the interface is drawn on a screen (pure, tested)
//
// One canvas unit is one density-independent pixel (1/160 inch) on a phone, a little more on a
// tablet, which is held further away. So a 44-unit button is as large under a finger on a small
// phone as on an iPad, instead of shrinking with the height of the screen. A desktop window is
// drawn 900 units tall whatever its size.
//
// Compact: the space between the two side columns would be too narrow for the beaker (phones,
// iPads and most tablets), so the columns become drawers and only one is open at a time.

using System;

namespace ChemLabSimV3.Views.Layout
{
    public enum ScreenKind { Desktop, Tablet, Phone }

    public struct LabScreenMetrics
    {
        public const float PhoneMaxDiagonalInches = 7f;
        public const float ControlsWidth = 350f;
        private const float TabletZoom = 1.15f;
        private const float MinFreeWidth = 420f;

        public ScreenKind Kind;
        public float ScaleFactor;      // screen pixels per canvas unit
        public float Width, Height;    // canvas size in units
        public float ColumnWidth;      // right column
        public float Margin;
        public bool Compact;

        public bool Phone => Kind == ScreenKind.Phone;

        /// <param name="dpi">Pixels per inch, 0 when the device does not report it.</param>
        /// <param name="touch">Phone or tablet; false = a desktop window.</param>
        public static LabScreenMetrics For(float widthPx, float heightPx, float dpi, bool touch)
        {
            float w = Math.Max(1f, widthPx), h = Math.Max(1f, heightPx);
            float shortSide = Math.Min(w, h), longSide = Math.Max(w, h);
            var m = new LabScreenMetrics();

            float unitsShort;
            if (!touch)
            {
                m.Kind = ScreenKind.Desktop;
                unitsShort = 900f;
            }
            else
            {
                bool known = dpi >= 60f && dpi <= 1200f;
                float diagonal = known ? (float)Math.Sqrt(w * w + h * h) / dpi : 0f;
                bool phone = known ? diagonal < PhoneMaxDiagonalInches : longSide / shortSide > 1.7f;
                m.Kind = phone ? ScreenKind.Phone : ScreenKind.Tablet;
                float dp = known ? shortSide / dpi * 160f : phone ? 410f : 860f;
                unitsShort = phone ? Clamp(dp, 390f, 480f) : Clamp(dp / TabletZoom, 600f, 900f);
            }

            // A window narrower than the two drawers' handles and the beaker need is drawn smaller.
            float minLong = m.Kind == ScreenKind.Desktop ? 1150f : 640f;
            m.ScaleFactor = Math.Min(h / unitsShort, w / minLong);
            m.Width = w / m.ScaleFactor;
            m.Height = h / m.ScaleFactor;
            m.Margin = MarginOf(m.Kind);
            m.ColumnWidth = m.Phone ? 390f : 430f;
            m.Compact = m.Width - ControlsWidth - m.ColumnWidth - 5f * m.Margin < MinFreeWidth;
            return m;
        }

        private static float MarginOf(ScreenKind kind) => kind == ScreenKind.Phone ? 8f : 14f;
        private static float Clamp(float v, float min, float max) => Math.Max(min, Math.Min(max, v));
    }
}
