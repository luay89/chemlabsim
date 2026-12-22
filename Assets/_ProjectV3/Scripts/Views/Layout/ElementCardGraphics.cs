// ChemLabSim v3 — the drawn parts of the element card
//   OrbitalCloudGraphic   points sampled from |ψ|², turned in 3D and drawn as soft dots, with a scale bar
//   SpectrumGraphic       emission lines at their wavelengths over a continuous reference strip
//   MiniTableGraphic      the whole periodic table in miniature with one cell lit
//   DragToTurn            sideways drags turn the picture, up-and-down drags still scroll the card
// Display only: every point, line and cell comes from the engine's models and data.

using System.Collections.Generic;
using ChemLabSimV3.Engine.Chemistry;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class OrbitalCloudGraphic : MaskableGraphic
    {
        private static readonly Color Positive = new Color(1.00f, 0.66f, 0.28f);
        private static readonly Color Negative = new Color(0.36f, 0.66f, 1.00f);
        private const float Tilt = 0.42f, Fill = 0.46f;
        private static Texture2D dot;

        private List<OrbitalPoint> points = new List<OrbitalPoint>();
        private float extentPm = 100f, yaw;

        public override Texture mainTexture => Dot;
        public int PointCount => points.Count;
        /// <summary>Length of the scale bar, a round number of picometres.</summary>
        public float ScaleBarPm { get; private set; } = 100f;
        /// <summary>Picometres that fit from the centre to the edge of the drawing.</summary>
        public float ExtentPm => extentPm;

        public float Yaw
        {
            get => yaw;
            set { yaw = value; SetVerticesDirty(); }
        }

        public void SetPoints(List<OrbitalPoint> cloud)
        {
            points = cloud ?? new List<OrbitalPoint>();
            extentPm = Mathf.Max(1f, OrbitalModel.RadiusHolding(points, 0.97));
            ScaleBarPm = OrbitalModel.RoundLength(extentPm * 0.6f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            float scale = Mathf.Min(rect.width, rect.height) * Fill / extentPm;
            float size = Mathf.Max(1.6f, Mathf.Min(rect.width, rect.height) * 0.011f);
            float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw), ct = Mathf.Cos(Tilt), st = Mathf.Sin(Tilt);
            foreach (var p in points)
            {
                // The model's z axis is drawn upright.
                float x = cy * p.X + sy * p.Y, depth = cy * p.Y - sy * p.X;
                float y = ct * p.Z - st * depth;
                depth = st * p.Z + ct * depth;
                float near = Mathf.Clamp01(0.5f - 0.5f * depth / extentPm);
                var at = rect.center + new Vector2(x, y) * scale;
                if (!rect.Contains(at)) continue;
                var c = p.Positive ? Positive : Negative;
                c.a = Mathf.Lerp(0.25f, 0.85f, near);
                Quad(vh, at, Vector2.one * size * Mathf.Lerp(0.8f, 1.5f, near), c * color);
            }
            Quad(vh, rect.center, Vector2.one * size * 1.8f, Color.white * color);   // the nucleus, not to scale

            float half = ScaleBarPm * scale * 0.5f;
            var bar = new Vector2(rect.xMin + 14f + half, rect.yMin + 12f);
            // The middle of the dot texture is opaque, so a quad that samples only it is a plain bar.
            Quad(vh, bar, new Vector2(half, 1.2f), new Color(0.88f, 0.92f, 0.97f, 0.9f) * color, 0.5f, 0.5f);
        }

        private static void Quad(VertexHelper vh, Vector2 centre, Vector2 half, Color c, float uv0 = 0f, float uv1 = 1f)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(centre.x - half.x, centre.y - half.y), c, new Vector2(uv0, uv0));
            vh.AddVert(new Vector3(centre.x - half.x, centre.y + half.y), c, new Vector2(uv0, uv1));
            vh.AddVert(new Vector3(centre.x + half.x, centre.y + half.y), c, new Vector2(uv1, uv1));
            vh.AddVert(new Vector3(centre.x + half.x, centre.y - half.y), c, new Vector2(uv1, uv0));
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        private static Texture2D Dot
        {
            get
            {
                if (dot != null) return dot;
                const int N = 32;
                dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "OrbitalDot" };
                var pixels = new Color32[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = new Vector2(x + 0.5f - N / 2f, y + 0.5f - N / 2f).magnitude / (N / 2f);
                    pixels[y * N + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((d - 0.25f) / 0.75f))));
                }
                dot.SetPixels32(pixels);
                dot.Apply(false, true);
                return dot;
            }
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public class SpectrumGraphic : MaskableGraphic
    {
        private const float StripHeight = 7f;
        private List<SpectralLine> lines = new List<SpectralLine>();

        public int LineCount => lines.Count;

        public void SetLines(List<SpectralLine> visible)
        {
            lines = visible ?? new List<SpectralLine>();
            SetVerticesDirty();
        }

        /// <summary>0–1 position of a wavelength along the drawing.</summary>
        public static float Position(float nm)
            => Mathf.InverseLerp(EmissionSpectrum.MinNm, EmissionSpectrum.MaxNm, nm);

        public static Color ScreenColour(float nm)
        {
            EmissionSpectrum.LinearRgb(nm, out double r, out double g, out double b);
            return new Color((float)r, (float)g, (float)b, 1f).gamma;   // vertex colours are sRGB
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;

            // Continuous spectrum underneath, for comparison.
            const int Steps = 74;
            for (int i = 0; i < Steps; i++)
            {
                float a = i / (float)Steps, b = (i + 1) / (float)Steps;
                var ca = Faded(ScreenColour(Mathf.Lerp(EmissionSpectrum.MinNm, EmissionSpectrum.MaxNm, a)), 0.75f);
                var cb = Faded(ScreenColour(Mathf.Lerp(EmissionSpectrum.MinNm, EmissionSpectrum.MaxNm, b)), 0.75f);
                Strip(vh, rect.xMin + a * rect.width, rect.xMin + b * rect.width, rect.yMin, rect.yMin + StripHeight, ca, cb);
            }

            float strongest = 0f;
            foreach (var l in lines) strongest = Mathf.Max(strongest, l.intensity);
            float bottom = rect.yMin + StripHeight + 3f;
            foreach (var l in lines)
            {
                float x = rect.xMin + Position(l.nm) * rect.width;
                float brightness = EmissionSpectrum.Brightness(l.intensity, strongest);
                var c = ScreenColour(l.nm);
                float halo = 7f * brightness;
                Strip(vh, x - halo, x, bottom, rect.yMax, Faded(c, 0f), Faded(c, 0.35f * brightness));
                Strip(vh, x, x + halo, bottom, rect.yMax, Faded(c, 0.35f * brightness), Faded(c, 0f));
                Strip(vh, x - 0.9f, x + 0.9f, bottom, rect.yMax, Faded(c, brightness), Faded(c, brightness));
            }
        }

        private Color Faded(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha) * color;

        private static void Strip(VertexHelper vh, float x0, float x1, float y0, float y1, Color left, Color right)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), left, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), left, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), right, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), right, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public class MiniTableGraphic : MaskableGraphic
    {
        private IReadOnlyList<ElementRecord> elements = new List<ElementRecord>();
        private IReadOnlyDictionary<string, Color> colours;
        private int lit;

        public void Set(IReadOnlyList<ElementRecord> all, IReadOnlyDictionary<string, Color> categoryColours, int z)
        {
            elements = all;
            colours = categoryColours;
            lit = z;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            float cell = Mathf.Min(rect.width / 18f, rect.height / 9.4f), gap = cell * 0.14f;
            float x0 = rect.center.x - 9f * cell, y0 = rect.center.y + 4.7f * cell;
            foreach (var e in elements)
            {
                // Same places as the large table: the f-block rows follow after a small gap.
                float row = e.row >= 9 ? e.row - 2 + 0.4f : e.row - 1;
                var c = colours != null && colours.TryGetValue(e.category, out var found) ? found : Color.gray;
                bool on = e.z == lit;
                c.a = on ? 1f : 0.42f;
                float grow = on ? cell * 0.22f : 0f;
                float x = x0 + (e.col - 1) * cell, y = y0 - row * cell;
                if (on) Box(vh, x - grow - gap, x + cell - gap + grow + gap, y - cell + gap - grow - gap, y + grow + gap, Color.white);
                Box(vh, x - grow, x + cell - gap + grow, y - cell + gap - grow, y + grow, c);
            }
        }

        private static void Box(VertexHelper vh, float x0, float x1, float y0, float y1, Color c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    /// <summary>Turns a picture with sideways drags; other drags go on to the scroll view it sits in.</summary>
    public class DragToTurn : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float RadiansPerPixel = 0.012f;
        private ScrollRect scroll;
        private bool turning;

        public bool Turning => turning;
        public System.Action<float> Turned;

        private void Awake() => scroll = GetComponentInParent<ScrollRect>();

        private void OnDisable() => turning = false;

        public void OnInitializePotentialDrag(PointerEventData e)
        {
            if (scroll != null) scroll.OnInitializePotentialDrag(e);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            turning = Mathf.Abs(e.delta.x) >= Mathf.Abs(e.delta.y);
            if (!turning && scroll != null) scroll.OnBeginDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (turning) Turned?.Invoke(-e.delta.x * RadiansPerPixel);
            else if (scroll != null) scroll.OnDrag(e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!turning && scroll != null) scroll.OnEndDrag(e);
            turning = false;
        }
    }
}
