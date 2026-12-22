// ChemLabSim v3 — burn bench: a watch glass in a dark corner of the lab, away from the beaker
// Shows a BurnUpdatedEvent; it decides no chemistry. Scale: 1 scene unit = 10 cm.
//   pool     disc in the watch glass, as wide and as deep as BurnState says
//   flame    ChemLabSim/Flame billboard, as wide as the pool and as high as the estimated flame;
//            it puffs at about 1.5/√D times a second (D in metres), like a real pool fire
//   light    a flickering point light in the flame's colour on the glass and the bench
//   ruler    centimetre marks behind the flame, to read its height
//   element  a small heap on a ceramic tile instead of the watch glass, with sparks and white smoke
//   glass    a cobalt-blue pane in front of the flame (the colour change comes from FlameLook)
// While the bench is open it owns the camera. LabBench3D may still move the camera meanwhile, so
// its last pose is remembered and given back on closing.

using System.Collections.Generic;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChemLabSimV3.Views.Bench3D
{
    public class BurnBench3D : MonoBehaviour
    {
        private const string TargetScene = "LabV3";
        private const float UnitsPerMetre = 10f;
        private const float GlassY = 0.10f;          // bottom of the watch glass above the bench
        private const float TileTop = 0.08f;
        private const float QuadPoolShare = 0.62f;   // pool width / quad width in the flame shader
        private const float QuadHeadroom = 1.15f;    // the shader's flame ends below the quad's top
        private const float RulerCm = 35f;
        private const float RulerRightEdge = 1.02f;   // with its numbers
        private const float MinViewHeight = 2.3f;    // smallest height in the picture; keeps the ruler clear of the panels
        private static readonly Vector3 StationPosition = new Vector3(-30f, 0f, 0f);

        private GameObject station, watchGlass, tile, pane;
        private Transform pool, heap, flameQuad;
        private Material flameMat, heapMat, poolMat;
        private ParticleSystem sparks, whiteSmoke, soot;
        private Light fireLight;
        private PinnedCards.Card heightCard;

        private BurnUpdatedEvent shown;
        private float flameHeight, flameWidth, strength;   // eased towards the state, scene units
        private float clock, viewHeight = MinViewHeight;
        private bool open;
        private RectTransform infoColumn;
        private readonly Vector3[] corners = new Vector3[4];
        private Vector3 returnPosition, lastSetPosition;
        private Quaternion returnRotation, lastSetRotation;

        // ── Bootstrap (same pattern as LabBench3D) ─────────────────────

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
            if (scene.name != TargetScene || FindObjectOfType<BurnBench3D>() != null) return;
            new GameObject("BurnBench3D").AddComponent<BurnBench3D>();
        }

        private void OnEnable() => EventBus.Subscribe<BurnUpdatedEvent>(OnBurn);
        private void OnDisable() => EventBus.Unsubscribe<BurnUpdatedEvent>(OnBurn);

        private void OnBurn(BurnUpdatedEvent e)
        {
            if (e.Open && station == null) Build();   // nothing is built until the bench is first used
            shown = e;
            if (e.Open != open) SetOpen(e.Open);
            if (open) Apply();
        }

        // ── Construction ───────────────────────────────────────────────

        private void Build()
        {
            station = new GameObject("Station");
            station.transform.SetParent(transform, false);
            station.transform.localPosition = StationPosition;
            var root = station.transform;

            Box(root, "BurnTop", new Vector3(0f, -0.05f, 1f), new Vector3(12f, 0.1f, 6f), Bench3DMeshes.Lit(new Color(0.045f, 0.047f, 0.052f), 0.72f));
            Box(root, "BackWall", new Vector3(0f, 3f, 3.5f), new Vector3(16f, 8f, 0.1f), Bench3DMeshes.Lit(new Color(0.022f, 0.024f, 0.030f), 0.15f));

            var fill = PointLight(root, "DimFill", new Vector3(-1.4f, 2.6f, -2.2f), new Color(0.75f, 0.85f, 1f), 1.6f, 7f);
            fill.shadows = LightShadows.None;
            fireLight = PointLight(root, "FireLight", new Vector3(0f, 0.8f, 0f), Color.white, 0f, 7f);

            BuildWatchGlass(root);
            BuildTile(root);
            BuildFlame(root);
            BuildRuler(root);

            var paneMat = Bench3DMeshes.Glass(new Color(0.02f, 0.05f, 0.55f, 0.32f), 3040, CullMode.Off);
            pane = Quad(root, "CobaltGlass", paneMat);
            pane.SetActive(false);

            var cards = PinnedCards.Create(root);
            heightCard = cards.Add("FlameHeightCard", "FLAME HEIGHT (ESTIMATE)", new Color(0.03f, 0.07f, 0.12f, 0.88f), root,
                                   Vector3.zero, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), 210f, 20f);
            heightCard.Hidden = true;
            station.SetActive(false);
        }

        private void BuildWatchGlass(Transform root)
        {
            watchGlass = new GameObject("WatchGlass");
            watchGlass.transform.SetParent(root, false);
            watchGlass.transform.localPosition = new Vector3(0f, GlassY, 0f);
            // Three small feet of a ceramic ring hold the round-bottomed glass.
            var ceramic = Bench3DMeshes.Lit(new Color(0.55f, 0.54f, 0.51f), 0.25f);
            for (int i = 0; i < 3; i++)
            {
                float a = (90f + i * 120f) * Mathf.Deg2Rad;
                Cylinder(watchGlass.transform, "Foot", new Vector3(Mathf.Cos(a) * 0.3f, -GlassY * 0.5f + 0.015f, Mathf.Sin(a) * 0.3f),
                         0.035f, GlassY + 0.03f, ceramic);
            }
            var tint = new Color(0.10f, 0.13f, 0.16f, 0.16f);
            Renderer(watchGlass.transform, "GlassInside", Cap(true), Bench3DMeshes.Glass(tint, 2990, CullMode.Back));
            Renderer(watchGlass.transform, "GlassOutside", Cap(false), Bench3DMeshes.Glass(tint, 3010, CullMode.Back));

            poolMat = Bench3DMeshes.Glass(new Color(0.20f, 0.26f, 0.32f, 0.30f), 3000, CullMode.Back);
            pool = Renderer(watchGlass.transform, "Pool", Bench3DMeshes.LiquidColumn(1f, 64), poolMat).transform;
        }

        private void BuildTile(Transform root)
        {
            tile = new GameObject("CeramicTile");
            tile.transform.SetParent(root, false);
            Box(tile.transform, "Tile", new Vector3(0f, TileTop * 0.5f, 0f), new Vector3(1.1f, TileTop, 1.1f), Bench3DMeshes.Lit(new Color(0.46f, 0.45f, 0.42f), 0.2f));
            heapMat = Bench3DMeshes.Lit(Color.grey, 0.45f, 0.4f);
            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Strip(h, "Sample", tile.transform, heapMat);
            h.transform.localPosition = new Vector3(0f, TileTop, 0f);
            heap = h.transform;
        }

        private void BuildFlame(Transform root)
        {
            var shader = Shader.Find("ChemLabSim/Flame");
            if (shader != null) flameMat = new Material(shader) { renderQueue = 3022 };
            else
            {
                Debug.LogWarning("[BurnBench3D] ChemLabSim/Flame shader not found; using a soft glow.");
                flameMat = Bench3DMeshes.Particle(Bench3DMeshes.SoftCircle(64, 0.1f), true, 3022);
            }
            flameQuad = Quad(root, "Flame", flameMat).transform;

            var soft = Bench3DMeshes.SoftCircle(64, 0.1f);
            sparks = LabBench3D.CreateEmitter(root, "Sparks", Vector3.up * 0.15f, 0.03f, Bench3DMeshes.Particle(soft, true, 3026));
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.gravityModifier = 0.35f;
            main.maxParticles = 400;
            var shape = sparks.shape;
            shape.angle = 55f;

            whiteSmoke = Smoke(root, "WhiteSmoke", soft, new Color(0.88f, 0.89f, 0.92f, 0.20f));
            soot = Smoke(root, "SootSmoke", soft, new Color(0.46f, 0.43f, 0.40f, 0.42f));
        }

        private static ParticleSystem Smoke(Transform root, string name, Texture2D soft, Color colour)
        {
            var ps = LabBench3D.CreateEmitter(root, name, Vector3.up * 0.3f, 0.06f, Bench3DMeshes.Particle(soft, false, 3021));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
            main.startColor = colour;
            main.maxParticles = 200;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 3f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            return ps;
        }

        private static void BuildRuler(Transform root)
        {
            var ruler = new GameObject("Ruler").transform;
            ruler.SetParent(root, false);
            ruler.localPosition = new Vector3(0.62f, GlassY, 0.25f);   // close to the glass: the panels cover the sides   // 0 cm = the bottom of the glass
            Box(ruler, "Blade", new Vector3(0f, RulerCm * 0.05f, 0.012f), new Vector3(0.16f, RulerCm * 0.1f + 0.1f, 0.012f),
                Bench3DMeshes.Lit(new Color(0.30f, 0.31f, 0.33f), 0.5f, 0.5f));
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int cm = 0; cm <= (int)RulerCm; cm++)
            {
                bool major = cm % 5 == 0;
                float y = cm * 0.1f, half = major ? 0.006f : 0.003f, length = major ? 0.09f : 0.05f;
                int k = v.Count;
                v.Add(new Vector3(-0.08f, y - half, 0f)); v.Add(new Vector3(-0.08f, y + half, 0f));
                v.Add(new Vector3(-0.08f + length, y + half, 0f)); v.Add(new Vector3(-0.08f + length, y - half, 0f));
                for (int i = 0; i < 4; i++) { n.Add(Vector3.back); uv.Add(Vector2.zero); }
                t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                if (!major) continue;
                var label = new GameObject("Label" + cm);
                label.transform.SetParent(ruler, false);
                label.transform.localPosition = new Vector3(0.11f, y, 0f);
                var tmp = label.AddComponent<TextMeshPro>();
                tmp.text = cm == 0 ? "0 cm" : cm.ToString();
                tmp.fontSize = 0.9f;
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.enableWordWrapping = false;
                tmp.color = new Color(0.80f, 0.85f, 0.92f, 0.9f);
                tmp.rectTransform.pivot = new Vector2(0f, 0.5f);
                tmp.rectTransform.sizeDelta = new Vector2(0.5f, 0.12f);
            }
            var marks = Bench3DMeshes.Particle(Texture2D.whiteTexture, false, 3018);
            marks.SetColor("_BaseColor", new Color(0.9f, 0.93f, 1f, 0.9f));
            Renderer(ruler, "Marks", Bench3DMeshes.Build("RulerMarks", v, n, uv, t), marks);
        }

        // ── State → view ───────────────────────────────────────────────

        private void SetOpen(bool value)
        {
            open = value;
            var cam = Camera.main;
            if (open)
            {
                flameHeight = flameWidth = strength = 0f;
                viewHeight = MinViewHeight;
                station.SetActive(true);
                foreach (var ps in new[] { sparks, whiteSmoke, soot }) ps.Play();   // stopped while inactive
                if (cam == null) return;
                returnPosition = cam.transform.position;
                returnRotation = cam.transform.rotation;
                lastSetPosition = returnPosition;
                lastSetRotation = returnRotation;
            }
            else
            {
                station.SetActive(false);
                if (cam != null) cam.transform.SetPositionAndRotation(returnPosition, returnRotation);
            }
        }

        private void Apply()
        {
            var s = shown.State;
            bool liquid = s.Fuel.IsLiquid;
            watchGlass.SetActive(liquid);
            tile.SetActive(!liquid);

            float depth = (float)s.LiquidDepthM * UnitsPerMetre, radius = (float)s.PoolDiameterM * UnitsPerMetre * 0.5f;
            pool.gameObject.SetActive(liquid && s.Amount > 0);
            // A thin disc whose top is the liquid surface.
            pool.localScale = new Vector3(radius * 0.99f, Mathf.Max(0.002f, depth * 0.35f), radius * 0.99f);
            pool.localPosition = new Vector3(0f, depth - pool.localScale.y + 0.003f, 0f);

            if (!liquid)
            {
                bool burnt = s.Phase == BurnPhase.BurntOut;
                float left = (float)s.Amount;
                float size = burnt ? 0.14f : 0.34f * Mathf.Pow(Mathf.Max(0f, left), 1f / 3f);
                heap.gameObject.SetActive(burnt || left > 0f);
                heap.localScale = new Vector3(size, size * 0.45f, size);
                bool yellow = s.Fuel.Formula == "S";
                var c = burnt ? Residue(s.Fuel.Formula) : yellow ? new Color(0.90f, 0.80f, 0.15f) : s.Fuel.Formula == "Fe" ? new Color(0.28f, 0.28f, 0.30f) : new Color(0.70f, 0.71f, 0.73f);
                if (burnt && yellow) heap.gameObject.SetActive(false);   // SO2 is a gas: nothing stays
                heapMat.SetColor("_BaseColor", c);
                heapMat.SetFloat("_Metallic", burnt || yellow ? 0f : 0.6f);
            }
            pane.SetActive(shown.CobaltGlass);
        }

        private static Color Residue(string formula)
            => formula == "Fe" ? new Color(0.10f, 0.09f, 0.10f)
             : formula == "K" || formula == "Na" ? new Color(0.90f, 0.85f, 0.60f)   // superoxide / peroxide: yellowish
             : new Color(0.92f, 0.92f, 0.90f);

        private void Update()
        {
            if (!open) return;
            float dt = Time.deltaTime;
            var s = shown.State;
            var fuel = s.Fuel;
            bool lit = s.Phase == BurnPhase.Burning;

            float targetHeight = 0f, targetWidth = 0f;
            if (lit && fuel.IsLiquid)
            {
                targetHeight = (float)s.FlameHeightM * UnitsPerMetre;
                targetWidth = (float)s.PoolDiameterM * UnitsPerMetre;
            }
            else if (lit)
            {
                float size = Mathf.Pow(Mathf.Max(0.01f, (float)s.Amount), 1f / 3f);   // illustrative
                targetHeight = (fuel.Formula == "Fe" ? 0.35f : fuel.Formula == "S" ? 0.75f : 1.1f) * size;
                targetWidth = 0.42f * size;
            }
            float ease = 1f - Mathf.Exp(-dt * 6f);
            flameHeight = Mathf.Lerp(flameHeight, targetHeight, ease);
            flameWidth = Mathf.Lerp(flameWidth, targetWidth, ease);
            strength = Mathf.MoveTowards(strength, lit ? 1f : 0f, dt * (lit ? 2.5f : 5f));

            float metres = Mathf.Max(0.008f, flameWidth / UnitsPerMetre);
            clock += dt * 1.5f / Mathf.Sqrt(metres) * 0.25f;   // one puff ≈ four steps of the shader's noise
            float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(clock * 1.3f, 0.5f);

            DrawFlame(fuel, flicker);
            Emit(sparks, lit && fuel.Sparks ? (fuel.Formula == "Fe" ? 160f : 50f) : 0f);
            Emit(whiteSmoke, lit && fuel.WhiteSmoke ? 14f : 0f);
            Emit(soot, lit && fuel.IsLiquid && fuel.Soot > 0.8 ? 20f : 0f);
        }

        private void DrawFlame(BurnFuel fuel, float flicker)
        {
            var look = shown.Look;
            bool visible = strength > 0.001f && flameHeight > 0.01f;
            if (flameQuad.gameObject.activeSelf != visible) flameQuad.gameObject.SetActive(visible);
            float baseY = fuel.IsLiquid ? GlassY + (float)shown.State.LiquidDepthM * UnitsPerMetre : TileTop + 0.03f;
            var salt = new Color(look.R, look.G, look.B);
            var own = Color.Lerp(new Color(0.25f, 0.42f, 1f), new Color(1f, 0.66f, 0.28f), look.Soot);
            var glow = Color.Lerp(own, salt, look.Tint);
            float filter = shown.CobaltGlass ? 0.55f : 1f;

            if (visible)
            {
                float w = flameWidth / QuadPoolShare, h = flameHeight * QuadHeadroom;
                flameQuad.localScale = new Vector3(w, h, 1f);
                flameQuad.localPosition = new Vector3(0f, baseY + h * 0.5f, 0f);
                flameMat.SetColor("_TintColor", salt);
                flameMat.SetFloat("_Tint", look.Tint);
                flameMat.SetFloat("_Soot", look.Soot);
                flameMat.SetFloat("_BaseWidth", QuadPoolShare);
                flameMat.SetFloat("_Aspect", h / Mathf.Max(0.01f, w));
                flameMat.SetFloat("_Clock", clock);
                flameMat.SetFloat("_Brightness", 1.3f * strength * filter * Mathf.Min((float)fuel.Glare, 3f));
            }

            var sparkMain = sparks.main;
            sparkMain.startColor = fuel.Formula == "Fe" ? new Color(1f, 0.62f, 0.2f) : Color.white;
            whiteSmoke.transform.localPosition = soot.transform.localPosition = Vector3.up * (baseY + flameHeight * 0.85f);

            // Soot and salts make a flame bright; a clean alcohol flame gives little light.
            // The glare is capped here so that the sample and the tile stay visible.
            float bright = Mathf.Lerp(0.3f + 0.9f * look.Soot, 0.7f, look.Tint) * Mathf.Min((float)fuel.Glare, 1.6f);
            fireLight.color = glow;
            fireLight.intensity = bright * strength * filter * flicker * Mathf.Clamp(flameHeight, 0.3f, 2.5f);
            fireLight.transform.localPosition = new Vector3(0f, baseY + Mathf.Max(0.6f, flameHeight * 0.45f), -0.05f);

            bool showHeight = fuel.IsLiquid && shown.State.Phase == BurnPhase.Burning;
            heightCard.Hidden = !showHeight;
            if (showHeight)
            {
                heightCard.LocalPoint = new Vector3(-flameWidth * 0.5f, baseY + flameHeight * 0.75f, 0f);
                heightCard.Value.text = ((float)shown.State.FlameHeightM * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " cm";
                heightCard.Caption.text = ((float)shown.State.HeatRateKw).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " kW";
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (!open || cam == null) return;
            var ct = cam.transform;
            if (ct.position != lastSetPosition || ct.rotation != lastSetRotation)
            {
                returnPosition = ct.position;   // LabBench3D moved it: that is the pose to go back to
                returnRotation = ct.rotation;
            }

            // Keep the whole flame in the picture; move slowly so that growing and shrinking still show.
            float wanted = Mathf.Max(MinHeightInView(cam), flameHeight + 0.9f);
            viewHeight = Mathf.Lerp(viewHeight, wanted, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.5f));
            float distance = viewHeight * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var target = station.transform.position + Vector3.up * (viewHeight * 0.5f - 0.25f);
            ct.position = target + new Vector3(0f, distance * 0.16f, -distance);
            ct.LookAt(target);
            lastSetPosition = ct.position;
            lastSetRotation = ct.rotation;

            // The flame faces the camera around the vertical axis only.
            var facing = ct.position - flameQuad.position;
            facing.y = 0f;
            if (facing.sqrMagnitude > 1e-4f) flameQuad.rotation = Quaternion.LookRotation(-facing);
            pane.transform.localPosition = new Vector3(0f, viewHeight * 0.45f, -0.75f);
            pane.transform.localScale = new Vector3(1.15f, viewHeight * 0.78f, 1f);
        }

        /// <summary>Smallest view height that keeps the ruler's numbers left of the info column (narrow screens).</summary>
        private float MinHeightInView(Camera cam)
        {
            if (infoColumn == null)
            {
                var go = GameObject.Find("InfoColumn");
                if (go == null) return MinViewHeight;
                infoColumn = (RectTransform)go.transform;
            }
            infoColumn.GetWorldCorners(corners);   // overlay canvas: screen pixels
            float freeShare = corners[0].x / Mathf.Max(1, Screen.width) * 2f - 1f;   // of the right half of the picture
            if (freeShare < 0.1f) return MinViewHeight;
            return Mathf.Clamp(2f * RulerRightEdge / (cam.aspect * freeShare), MinViewHeight, 4f);
        }

        // ── Helpers ────────────────────────────────────────────────────

        private static void Emit(ParticleSystem ps, float rate)
        {
            var e = ps.emission;
            e.rateOverTime = rate;
        }

        /// <summary>The watch glass as a mesh: the same spherical cap the volume is calculated with.</summary>
        private static Mesh Cap(bool inside)
        {
            const int rings = 14, segments = 64;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float sphere = (float)WatchGlass.SphereRadius * UnitsPerMetre;
            float drop = inside ? 0f : 0.018f;   // thickness of the glass
            for (int i = 0; i <= rings; i++)
            {
                float r = (float)WatchGlass.RimRadius * UnitsPerMetre * i / rings;
                float y = sphere - Mathf.Sqrt(sphere * sphere - r * r) - drop;
                for (int k = 0; k <= segments; k++)
                {
                    float a = k / (float)segments * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    var up = (new Vector3(0f, sphere - drop, 0f) - p).normalized;
                    v.Add(p);
                    n.Add(inside ? up : -up);
                    uv.Add(new Vector2(k / (float)segments, i / (float)rings));
                }
            }
            for (int i = 0; i < rings; i++)
            for (int k = 0; k < segments; k++)
            {
                int a = i * (segments + 1) + k, b = a + 1, c = a + segments + 1, d = c + 1;
                if (inside) t.AddRange(new[] { a, b, c, b, d, c });   // clockwise seen from above
                else        t.AddRange(new[] { a, c, b, b, c, d });
            }
            return Bench3DMeshes.Build(inside ? "WatchGlassInside" : "WatchGlassOutside", v, n, uv, t);
        }

        private static Light PointLight(Transform parent, string name, Vector3 position, Color colour, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        private static GameObject Renderer(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Quad(Transform parent, string name, Material mat)
            => Strip(GameObject.CreatePrimitive(PrimitiveType.Quad), name, parent, mat);

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material mat)
        {
            var go = Strip(GameObject.CreatePrimitive(PrimitiveType.Cube), name, parent, mat);
            go.transform.localPosition = position;
            go.transform.localScale = size;
        }

        private static void Cylinder(Transform parent, string name, Vector3 position, float radius, float length, Material mat)
        {
            var go = Strip(GameObject.CreatePrimitive(PrimitiveType.Cylinder), name, parent, mat);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
        }

        private static GameObject Strip(GameObject go, string name, Transform parent, Material mat)
        {
            go.name = name;
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(go.GetComponent<Collider>());
            return go;
        }
    }
}
