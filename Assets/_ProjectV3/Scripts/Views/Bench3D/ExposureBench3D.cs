// ChemLabSim v3 — air bench: a sample taken out of its closed jar and left in air
// Shows an ExposureUpdatedEvent; it decides no chemistry. Scale: 1 scene unit = 2 cm.
//   sheet    50 × 50 mm of metal leaning on a block
//   cube     10 mm of Li, Na or K in a glass dish; it shrinks as the metal is used up
//   pellets  NaOH in the dish; powder: a heap of CuSO4 in the dish
//   puddle   as much solution as the state says; crust: the solid hydroxide and carbonate
//   surface  a texture painted from ExposureLook: metal, an even film, patches whose share of the
//            surface is exactly Look.Spots. The same mesh gets rougher with Look.Crust.
//   jar      stands over the sample until it is exposed

using System;
using System.Collections.Generic;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using ChemLabSimV3.Views.Layout;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static ChemLabSimV3.Views.Bench3D.StationKit;

namespace ChemLabSimV3.Views.Bench3D
{
    public class ExposureBench3D : MonoBehaviour
    {
        private const string TargetScene = "LabV3";
        private const float UnitsPerCm = 0.5f, MlToUnits = UnitsPerCm * UnitsPerCm * UnitsPerCm;
        private const float DishRadius = 1.25f, DishHeight = 0.22f, DishFloor = 0.05f;
        private const int TextureSize = 160, FaceCells = 28;
        private static readonly Color LiquidOnGlass = new Color(0.50f, 0.66f, 0.76f, 0.22f), LiquidOnCrust = new Color(0.30f, 0.38f, 0.43f, 0.45f);
        private static readonly Vector3 StationPosition = new Vector3(-60f, 0f, 0f);

        private readonly StationCamera view = new StationCamera();
        private GameObject station, dish, stand;
        private Transform sheet, cube, heap, crust, puddle, jar, pellets;
        private Mesh drop, fullDish;             // the puddle before and after it meets the wall
        private Material surface, crustMat, pelletMat, liquidMat, dropLight;
        private PinnedCards cards;
        private PinnedCards.Card timeCard;

        private Texture2D texture;
        private Color32[] pixels;
        private float[] rank, grain, brushed;    // patch order 0…1 (evenly spread), fine noise, fine lines along the metal
        private ExposureLook painted;
        private string paintedSample;
        private readonly Dictionary<Transform, Vector3[]> smooth = new Dictionary<Transform, Vector3[]>();
        private readonly Dictionary<Transform, float> roughness = new Dictionary<Transform, float>();

        private ExposureUpdatedEvent shown;
        private bool open;
        private float viewHeight, viewShift, jarLift;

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
            if (scene.name != TargetScene || FindObjectOfType<ExposureBench3D>() != null) return;
            new GameObject("ExposureBench3D").AddComponent<ExposureBench3D>();
        }

        private void OnEnable() => EventBus.Subscribe<ExposureUpdatedEvent>(OnExposure);
        private void OnDisable()
        {
            EventBus.Unsubscribe<ExposureUpdatedEvent>(OnExposure);
            if (open) LabScreenLayout.HintOff = false;
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }

        private void OnExposure(ExposureUpdatedEvent e)
        {
            if (!e.Open && station == null) return;   // nothing is built until the bench is first used
            if (station == null) Build();
            shown = e;
            if (e.Open != open) SetOpen(e.Open);
            if (open) Apply();
        }

        private void SetOpen(bool value)
        {
            open = value;
            LabScreenLayout.HintOff = open;
            station.SetActive(open);
            if (!open) { view.GiveBack(); return; }
            viewHeight = 0f;   // starts at the right distance
            view.Take();
        }

        // ── Construction ───────────────────────────────────────────────

        private void Build()
        {
            station = new GameObject("Station");
            station.transform.SetParent(transform, false);
            station.transform.localPosition = StationPosition;
            var root = station.transform;

            Box(root, "Bench", new Vector3(0f, -0.05f, -1.5f), new Vector3(16f, 0.1f, 14f), Bench3DMeshes.Lit(new Color(0.34f, 0.37f, 0.41f), 0.45f));
            Box(root, "BackWall", new Vector3(0f, 4f, 5f), new Vector3(24f, 10f, 0.1f), Bench3DMeshes.Lit(new Color(0.50f, 0.57f, 0.64f), 0.1f));
            // The room light does the rest (RoomLights).
            PointLight(root, "Key", new Vector3(-2.6f, 4.2f, -3.4f), new Color(1f, 0.97f, 0.92f), 5f, 14f).shadows = LightShadows.None;

            MakeNoise();
            texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true) { name = "ExposedSurface", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            pixels = new Color32[TextureSize * TextureSize];
            surface = Bench3DMeshes.Lit(Color.white, 0.6f, 0.6f);
            surface.SetTexture("_BaseMap", texture);
            surface.SetTexture("_MainTex", texture);
            crustMat = Bench3DMeshes.Lit(new Color(0.93f, 0.93f, 0.91f), 0.12f);
            pelletMat = Bench3DMeshes.Lit(new Color(0.95f, 0.95f, 0.94f), 0.55f);

            stand = new GameObject("Stand");
            stand.transform.SetParent(root, false);
            Shadow(stand.transform, 1.7f, 0.003f);
            Box(stand.transform, "Block", new Vector3(0f, 0.42f, 0.72f), new Vector3(1.1f, 0.84f, 0.42f), Bench3DMeshes.Lit(new Color(0.45f, 0.31f, 0.20f), 0.25f));
            var wood = Bench3DMeshes.Lit(new Color(0.55f, 0.38f, 0.24f), 0.3f);
            Box(stand.transform, "Foot", new Vector3(0f, 0.05f, 0.20f), new Vector3(3.0f, 0.10f, 1.5f), wood);
            Box(stand.transform, "Lip", new Vector3(0f, 0.16f, -0.38f), new Vector3(3.0f, 0.14f, 0.12f), wood);   // the sheet stands behind it
            sheet = Shape(stand.transform, "Sheet", BlockMesh("Sheet", new Vector3(2.5f, 2.5f, 0.05f)), surface);
            sheet.localRotation = Quaternion.Euler(16f, 0f, 0f);
            sheet.localPosition = new Vector3(0f, 1.25f * Mathf.Cos(16f * Mathf.Deg2Rad) + 0.12f, 0.10f);

            BuildDish(root);
            BuildJar(root);

            cards = PinnedCards.Create(root);
            timeCard = cards.Add("ExposureTimeCard", "TIME IN AIR", new Color(0.03f, 0.07f, 0.12f, 0.88f), root,
                                 Vector3.zero, new Vector2(0.5f, 0f), new Vector2(0f, 8f), 170f, 20f);   // above the sample
            timeCard.AlwaysOpen = true;
            station.SetActive(false);
        }

        private void BuildDish(Transform root)
        {
            dish = new GameObject("Dish");
            dish.transform.SetParent(root, false);
            Shadow(dish.transform, 1.75f, 0.003f);
            var tile = Renderer(dish.transform, "Tile", Bench3DMeshes.LiquidColumn(DishRadius + 0.22f, 96), Bench3DMeshes.Lit(new Color(0.12f, 0.14f, 0.17f), 0.25f)).transform;
            tile.localScale = new Vector3(1f, 0.024f, 1f);

            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Bench3DMeshes.AddWall(v, n, uv, t, DishRadius, 0.025f, DishHeight, 72, false);
            Bench3DMeshes.AddWall(v, n, uv, t, DishRadius - 0.04f, DishFloor, DishHeight, 72, true);
            Bench3DMeshes.AddRing(v, n, uv, t, DishRadius - 0.04f, DishRadius, DishHeight, 72, true);
            Bench3DMeshes.AddRing(v, n, uv, t, 0f, DishRadius - 0.04f, DishFloor, 72, true);
            Renderer(dish.transform, "Glass", Bench3DMeshes.Build("Dish", v, n, uv, t), Bench3DMeshes.Glass(new Color(0.45f, 0.55f, 0.62f, 0.16f), 2990, CullMode.Back));

            cube = Shape(dish.transform, "Cube", BlockMesh("Cube", Vector3.one * UnitsPerCm), surface);
            heap = Shape(dish.transform, "Heap", HeapMesh("Heap", 1f, 0.24f), surface);
            heap.localPosition = Vector3.up * DishFloor;
            crust = Shape(dish.transform, "Crust", HeapMesh("Crust", 0.75f, 0.28f), crustMat);
            crust.localPosition = Vector3.up * DishFloor;

            pellets = new GameObject("Pellets").transform;
            pellets.SetParent(dish.transform, false);
            pellets.localPosition = Vector3.up * DishFloor;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 2.4f, r = 0.11f + 0.19f * Mathf.Sqrt(i);
                var p = Strip(GameObject.CreatePrimitive(PrimitiveType.Sphere), "Pellet", pellets, pelletMat).transform;
                p.localPosition = new Vector3(Mathf.Cos(a) * r, 0.07f, Mathf.Sin(a) * r);
            }
            // One flat drop under everything, as wide as the volume makes it. The lit liquid alone looks like
            // a disc of paper from above, so its shine and its darker rim are painted on (DropLight).
            drop = DropMesh(0.05f);
            fullDish = DropMesh(0f);
            liquidMat = Bench3DMeshes.Glass(LiquidOnGlass, 3000, CullMode.Back);
            dropLight = Bench3DMeshes.Particle(DropLight(256), false, 3001);
            puddle = Renderer(dish.transform, "Puddle", drop, liquidMat).transform;
            Renderer(puddle, "PuddleLight", drop, dropLight);
        }

        private void BuildJar(Transform root)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Bench3DMeshes.AddWall(v, n, uv, t, 1f, 0f, 1f, 72, false);
            Bench3DMeshes.AddRing(v, n, uv, t, 0f, 1f, 1f, 72, true);
            jar = Renderer(root, "Jar", Bench3DMeshes.Build("Jar", v, n, uv, t), Bench3DMeshes.Glass(new Color(0.30f, 0.40f, 0.48f, 0.14f), 3030, CullMode.Off)).transform;
        }

        private static void Shadow(Transform parent, float radius, float y)
        {
            var mat = Bench3DMeshes.Particle(Bench3DMeshes.SoftCircle(64, 0.35f), false, 2950);
            mat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.55f));
            var q = Quad(parent, "ContactShadow", mat).transform;
            q.localPosition = new Vector3(0f, y, 0.05f);
            q.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.localScale = new Vector3(radius * 2.2f, radius * 2f, 1f);
        }

        private Transform Shape(Transform parent, string name, Mesh mesh, Material mat)
        {
            var t = Renderer(parent, name, mesh, mat).transform;
            smooth[t] = mesh.vertices;
            roughness[t] = 0f;
            return t;
        }

        /// <summary>A box whose faces are fine grids, so that its surface can become rough. Centred, each face has the whole texture.</summary>
        private static Mesh BlockMesh(string name, Vector3 size)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            foreach (var normal in new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
            {
                var up = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(normal, up);   // to the right for somebody looking at the face
                int start = v.Count;
                for (int j = 0; j <= FaceCells; j++)
                for (int i = 0; i <= FaceCells; i++)
                {
                    float a = i / (float)FaceCells, b = j / (float)FaceCells;
                    v.Add(Vector3.Scale(normal * 0.5f + right * (a - 0.5f) + up * (b - 0.5f), size));
                    n.Add(normal);
                    uv.Add(new Vector2(a, b));
                }
                for (int j = 0; j < FaceCells; j++)
                for (int i = 0; i < FaceCells; i++)
                {
                    int k = start + j * (FaceCells + 1) + i, above = k + FaceCells + 1;
                    t.AddRange(new[] { k, above, k + 1, k + 1, above, above + 1 });
                }
            }
            return Bench3DMeshes.Build(name, v, n, uv, t);
        }

        /// <summary>A drop lying on glass, radius and height 1: flat in the middle, round at the edge, so that the light plays on its rim.</summary>
        /// <param name="wobble">How far the edge leaves the circle.</param>
        private static Mesh DropMesh(float wobble)
        {
            const int rings = 24, segments = 72;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int r = 0; r <= rings; r++)
            for (int i = 0; i <= segments; i++)
            {
                float a = i % segments / (float)segments * Mathf.PI * 2f, k = Mathf.Sin(r / (float)rings * Mathf.PI * 0.5f);   // more rings at the edge
                float k4 = k * k * k * k;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float edge = 1f - wobble * (1f + 0.6f * Mathf.Sin(2f * a + 0.7f) + 0.4f * Mathf.Sin(3f * a + 2.1f));
                v.Add(dir * (k * edge) + Vector3.up * Mathf.Sqrt(Mathf.Max(0f, 1f - k4)));
                // Normal of the drop at its usual shape (about ten times as wide as high), softened for a wide highlight.
                n.Add((Vector3.up + dir * (1.6f * k4)).normalized);
                uv.Add(new Vector2(0.5f + dir.x * k * 0.5f, 0.5f + dir.z * k * 0.5f));
            }
            for (int r = 0; r < rings; r++)
            for (int i = 0; i < segments; i++)
            {
                int a = r * (segments + 1) + i, b = a + segments + 1;
                t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
            return Bench3DMeshes.Build("Drop", v, n, uv, t);
        }

        /// <summary>
        /// Light on a drop seen from the front and above, with the lamp at the front left: a dark rim, a sharp
        /// highlight on the rim towards the lamp, the light gathered at the far side, the pale wall mirrored in the flat part.
        /// </summary>
        private static Texture2D DropLight(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "DropLight", anisoLevel = 4 };
            var px = new Color32[size * size];
            float lamp = Mathf.Atan2(-0.80f, -0.60f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, w = (y + 0.5f) / size * 2f - 1f, r = Mathf.Sqrt(u * u + w * w);
                float turn = Mathf.DeltaAngle(lamp * Mathf.Rad2Deg, Mathf.Atan2(w, u) * Mathf.Rad2Deg);
                var c = new Color(0.08f, 0.14f, 0.18f, 0.55f * Bell(r, 0.965f, 0.045f));
                c = Over(c, new Color(0.86f, 0.93f, 0.97f, 0.42f * Mathf.SmoothStep(0f, 1f, (w + 0.35f) / 1.1f) * Mathf.SmoothStep(0f, 1f, (0.86f - r) / 0.12f)));
                c = Over(c, new Color(0.90f, 0.97f, 1f, 0.45f * Bell(r, 0.87f, 0.05f) * Bell(Mathf.Abs(turn), 180f, 60f)));
                c = Over(c, new Color(0.92f, 1f, 1f, 0.95f * Bell(r, 0.86f, 0.035f) * Bell(turn, 0f, 24f)));
                c = Over(c, new Color(0.92f, 1f, 1f, 0.80f * Bell(r, 0.84f, 0.03f) * Bell(turn, 52f, 7f)));
                px[y * size + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        private static float Bell(float v, float centre, float width) => Mathf.Exp(-(v - centre) * (v - centre) / (width * width));

        private static Color Over(Color below, Color above)
        {
            float a = above.a + below.a * (1f - above.a);
            if (a < 0.001f) return new Color(above.r, above.g, above.b, 0f);
            var c = (above * above.a + below * (below.a * (1f - above.a))) / a;
            c.a = a;
            return c;
        }

        /// <summary>A low heap of grains standing on y = 0.</summary>
        private static Mesh HeapMesh(string name, float radius, float height)
        {
            const int rings = 26, segments = 72;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int r = 0; r <= rings; r++)
            for (int i = 0; i <= segments; i++)
            {
                float a = i % segments / (float)segments * Mathf.PI * 2f, k = r / (float)rings;
                float edge = 1f + 0.10f * (Mathf.PerlinNoise(Mathf.Cos(a) * 1.6f + 5f, Mathf.Sin(a) * 1.6f + 5f) - 0.5f) * 2f;
                float x = Mathf.Cos(a) * k * edge, z = Mathf.Sin(a) * k * edge;
                float y = (1f - k * k) * (0.8f + 0.4f * Mathf.PerlinNoise(x * 3f + 9f, z * 3f + 9f)) + 0.10f * (1f - k) * Mathf.PerlinNoise(x * 14f + 30f, z * 14f + 30f);
                v.Add(new Vector3(x * radius, y * height, z * radius));
                n.Add(Vector3.up);
                uv.Add(new Vector2(0.5f + x * 0.42f, 0.5f + z * 0.42f));
            }
            for (int r = 0; r < rings; r++)
            for (int i = 0; i < segments; i++)
            {
                int a = r * (segments + 1) + i, b = a + segments + 1;
                t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
            var mesh = Bench3DMeshes.Build(name, v, n, uv, t);
            mesh.RecalculateNormals();
            return mesh;
        }

        // ── State → view ───────────────────────────────────────────────

        private void Apply()
        {
            var s = shown.State;
            var kind = s.Sample.Kind;
            bool isSheet = kind == ExposureKind.Sheet, isPowder = kind == ExposureKind.Hydrate;
            bool isCube = kind == ExposureKind.AlkaliMetal || kind == ExposureKind.Lithium;
            stand.SetActive(isSheet);
            dish.SetActive(!isSheet);

            Paint(s);
            if (isSheet) Roughen(sheet, s.Look.Crust * 0.035f);
            cube.gameObject.SetActive(isCube && s.LeftFraction > 0.001);
            if (isCube)
            {
                float side = Mathf.Pow((float)s.LeftFraction, 1f / 3f);
                cube.localScale = Vector3.one * Mathf.Max(0.02f, side);
                cube.localPosition = new Vector3(0f, DishFloor + UnitsPerCm * 0.5f * side + 0.002f, 0f);
                cube.localRotation = Quaternion.Euler(0f, 28f, 0f);
                Roughen(cube, s.Look.Crust * 0.05f);
            }
            heap.gameObject.SetActive(isPowder);
            // Water makes the crystals larger: 3.60 → 2.29 g/cm³ for the whole salt.
            if (isPowder) heap.localScale = Vector3.one * Mathf.Pow(1f + 1.45f * (float)s.WaterPerFormula / 5f, 1f / 3f) * 0.68f;

            bool isPellets = kind == ExposureKind.Hydroxide;
            float solid = isPellets ? Mathf.Pow(Mathf.Clamp01((float)(s.SolidHydroxideG / (s.Sample.StartMoles * s.Sample.MolarMass))), 1f / 3f) : 0f;
            pellets.gameObject.SetActive(solid > 0.02f);
            if (solid > 0.02f)
                foreach (Transform p in pellets)
                {
                    p.localScale = new Vector3(0.30f, 0.15f, 0.30f) * solid;
                    p.localPosition = new Vector3(p.localPosition.x, 0.075f * solid, p.localPosition.z);
                }

            float crustMl = (float)(s.SolidCarbonateG + (isPellets ? 0 : s.SolidHydroxideG)) / 0.9f;   // loose powder, about 0.9 g/mL
            crust.gameObject.SetActive(crustMl > 0.01f);
            crust.localScale = Vector3.one * Mathf.Pow(crustMl / 2.5f, 1f / 3f);

            float volume = (float)s.SolutionMl * MlToUnits;
            puddle.gameObject.SetActive(volume > 0.0005f);
            if (volume > 0.0005f)
            {
                float radius = Mathf.Min(DishRadius - 0.05f, Mathf.Sqrt(volume / (Mathf.PI * 0.07f)));   // 1.4 mm deep until it meets the wall
                puddle.localScale = new Vector3(radius, volume / (Mathf.PI * radius * radius), radius);
                puddle.localPosition = Vector3.up * (DishFloor + 0.002f);
                var shape = radius < DishRadius - 0.051f ? drop : fullDish;
                // A white crust that fills the puddle is seen through a thin film: wet is darker, without the light of a free drop.
                float free = crust.gameObject.activeSelf ? Mathf.SmoothStep(0f, 1f, (1f - 0.75f * crust.localScale.x / radius) / 0.45f) : 1f;
                dropLight.SetColor("_BaseColor", new Color(1f, 1f, 1f, free));
                liquidMat.SetColor("_BaseColor", Color.Lerp(LiquidOnCrust, LiquidOnGlass, free));
                foreach (var part in puddle.GetComponentsInChildren<MeshFilter>()) part.sharedMesh = shape;
            }

            timeCard.LocalPoint = Outline()[0];
            timeCard.Value.text = ExposureLabView.Span(s.TimeS);
            timeCard.Caption.text = s.Exposed || s.TimeS > 0 ? s.Air.Name : "closed jar";
        }

        private void Paint(ExposureState s)
        {
            var l = s.Look;
            bool same = paintedSample == s.Sample.Formula && Near(l.Film, painted.Film) && Near(l.Spots, painted.Spots)
                     && Near(l.FilmR, painted.FilmR) && Near(l.FilmG, painted.FilmG) && Near(l.SpotR, painted.SpotR) && Near(l.Shine, painted.Shine);
            if (same) return;
            painted = l;
            paintedSample = s.Sample.Formula;

            var metal = new Color(s.Sample.R, s.Sample.G, s.Sample.B);
            var film = new Color(l.FilmR, l.FilmG, l.FilmB);
            var spot = new Color(l.SpotR, l.SpotG, l.SpotB);
            bool bare = s.Sample.Kind != ExposureKind.Hydrate;
            for (int i = 0; i < pixels.Length; i++)
            {
                float g = grain[i];
                var c = Color.LerpUnclamped(metal * (bare ? 0.92f + 0.16f * brushed[i] : 0.94f + 0.12f * g), film * (0.88f + 0.24f * g), Mathf.Clamp01(l.Film * (0.8f + 0.4f * rank[i])));
                float patch = l.Spots <= 0f ? 0f : Mathf.Clamp01((l.Spots * 1.06f - rank[i]) * 16f);
                if (patch > 0f) c = Color.LerpUnclamped(c, spot * (0.72f + 0.56f * g), patch);
                c.a = 1f;
                pixels[i] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            surface.SetFloat("_Metallic", 0.4f * l.Shine);
            surface.SetFloat("_Smoothness", Mathf.Lerp(0.12f, 0.80f, l.Shine));
        }

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.006f && (a > 0f) == (b > 0f);

        /// <summary>Moves the vertices out by up to <paramref name="amount"/>; the same place on two faces moves alike, so edges stay closed.</summary>
        private void Roughen(Transform shape, float amount)
        {
            if (Mathf.Abs(amount - roughness[shape]) < 0.0008f) return;
            roughness[shape] = amount;
            var from = smooth[shape];
            var to = new Vector3[from.Length];
            for (int i = 0; i < from.Length; i++)
            {
                var p = from[i];
                float k = Mathf.PerlinNoise(p.x * 5f + p.z * 3.1f + 20f, p.y * 5f + p.z * 4.3f + 20f) * 0.6f
                        + Mathf.PerlinNoise(p.x * 15f + p.z * 11f + 60f, p.y * 15f + p.z * 13f + 60f) * 0.4f;
                var outwards = new Vector3(p.x * 0.25f, p.y * 0.25f, Mathf.Abs(p.z) < 0.03f ? Mathf.Sign(p.z) : p.z).normalized;
                to[i] = p + outwards * (amount * 2f * k);
            }
            var mesh = shape.GetComponent<MeshFilter>().sharedMesh;
            mesh.vertices = to;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        /// <summary>Patches grow in the order of <see cref="rank"/>: sorting makes every share of the surface exact.</summary>
        private void MakeNoise()
        {
            int count = TextureSize * TextureSize;
            rank = new float[count];
            grain = new float[count];
            brushed = new float[count];
            var height = new float[count];
            var order = new int[count];
            for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                int i = y * TextureSize + x;
                float u = x / (float)TextureSize, w = y / (float)TextureSize;
                height[i] = 0.45f * Mathf.PerlinNoise(u * 5f + 3f, w * 5f + 7f) + 0.33f * Mathf.PerlinNoise(u * 13f + 31f, w * 13f + 17f)
                          + 0.22f * Mathf.PerlinNoise(u * 34f + 71f, w * 34f + 53f);
                grain[i] = 0.5f * Mathf.PerlinNoise(u * 60f + 11f, w * 60f + 13f) + 0.5f * Mathf.PerlinNoise(u * 22f + 41f, w * 22f + 43f);
                brushed[i] = 0.6f * Mathf.PerlinNoise(u * 2.5f + 5f, w * 95f + 3f) + 0.4f * Mathf.PerlinNoise(u * 5f + 25f, w * 47f + 9f);
                order[i] = i;
            }
            Array.Sort(height, order);
            for (int k = 0; k < count; k++) rank[order[k]] = 1f - k / (float)count;
        }

        // ── Camera and jar ─────────────────────────────────────────────

        private bool IsSheet => shown.State.Sample.Kind == ExposureKind.Sheet;
        private float JarRadius => IsSheet ? 1.72f : 1.52f;
        private float JarHeight => IsSheet ? 2.75f : 1.0f;

        /// <summary>The points that must stay in view: the jar while it is closed, then the sample. The first is the highest on the screen.</summary>
        private Vector3[] Outline()
        {
            if (!shown.State.Exposed && shown.State.TimeS <= 0)
                return new[]
                {
                    new Vector3(0f, JarHeight, JarRadius), new Vector3(0f, JarHeight, -JarRadius), new Vector3(0f, 0f, -JarRadius),
                    new Vector3(-JarRadius, 0f, 0f), new Vector3(JarRadius, 0f, 0f), new Vector3(-JarRadius, JarHeight, 0f), new Vector3(JarRadius, JarHeight, 0f)
                };
            if (IsSheet)
                return new[]
                {
                    new Vector3(0f, 2.55f, 0.45f), new Vector3(-1.5f, 0f, -0.55f), new Vector3(1.5f, 0f, -0.55f)
                };
            return new[]
            {
                new Vector3(0f, DishHeight, DishRadius), new Vector3(0f, 0f, -1.47f), new Vector3(-1.47f, 0f, 0f), new Vector3(1.47f, 0f, 0f)
            };
        }

        /// <summary>
        /// The smallest view (its height at the station) that keeps the outline between the buttons below and the time
        /// card above, and how far the camera goes up for it. Both in scene units.
        /// </summary>
        private void Fit(Camera cam, Quaternion turn, out float height, out float up)
        {
            var points = Outline();
            float low = LabScreenLayout.FreeBottom + 0.02f;
            float high = Mathf.Max(low + 0.2f, LabScreenLayout.FreeTop - cards.ShareOfHeight(timeCard) - 0.03f);
            float half = Mathf.Max(0.1f, (LabScreenLayout.FreeRight - LabScreenLayout.FreeLeft) * 0.48f) * cam.aspect;
            float perHeight = 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);   // distance for each unit of height
            height = up = 0f;
            for (float h = 2f; h < 16f; h *= 1.02f)
            {
                float most = float.MaxValue, least = float.MinValue;
                bool wide = true;
                foreach (var point in points)
                {
                    var p = Quaternion.Inverse(turn) * point;
                    float size = h + p.z / perHeight;   // height of the view at the depth of this point
                    if (size <= 0.1f) { wide = false; break; }
                    most = Mathf.Min(most, p.y - (low - 0.5f) * size);
                    least = Mathf.Max(least, p.y - (high - 0.5f) * size);
                    wide &= Mathf.Abs(p.x) <= half * size;
                }
                height = h;
                up = Mathf.Min(most, (most + least) * 0.5f);
                if (wide && least <= most) return;
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (!open || cam == null) return;
            float dt = Time.unscaledDeltaTime;

            var back = new Vector3(0f, IsSheet ? 0.16f : 0.62f, -1f).normalized;   // the dish is seen from above
            var turn = Quaternion.LookRotation(-back);
            Fit(cam, turn, out float wanted, out float up);
            float share = viewHeight <= 0f ? 1f : 1f - Mathf.Exp(-dt * 4f);
            viewHeight = Mathf.Lerp(viewHeight, wanted, share);
            viewShift = Mathf.Lerp(viewShift, up, share);
            var target = station.transform.position + turn * Vector3.up * viewShift;
            view.Place(target + back * (viewHeight * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)), target);

            // The jar is lifted off, and put back over the sample.
            jarLift = Mathf.MoveTowards(jarLift, shown.State.Exposed ? 1f : 0f, dt * 1.6f);
            if (jar.gameObject.activeSelf != jarLift < 1f) jar.gameObject.SetActive(jarLift < 1f);
            jar.localScale = new Vector3(JarRadius, JarHeight, JarRadius);
            jar.localPosition = Vector3.up * (jarLift * jarLift * viewHeight * 1.3f);
        }
    }
}
