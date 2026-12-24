// ChemLabSim v3 — how the room looks: colours of the lab and its light
// Two looks: the lab (warm light, mid-grey tiles, so that steam, white solids and glass stand out)
// and the classroom (white tiles, stronger light, for a projector in a bright room). The choice is
// kept on this device. RoomLights applies it and dims the room while something burns, as a teacher
// turns the lights down for a flame.
//
// Glass is seen by what it mirrors: Reflections() paints a small room with windows, and URP mirrors
// it more strongly towards the edges of a vessel. Before a white wall a dark room gives dark edges.

using ChemLabSimV3.Events;
using ChemLabSimV3.Engine.Chemistry;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChemLabSimV3.Views.Bench3D
{
    public static class LabLook
    {
        private const string Key = "chemlab.look.bright";

        public static event System.Action Changed;
        public static bool Bright { get; private set; } = Load();

        public static Color Wall => Bright ? new Color(0.90f, 0.90f, 0.87f) : new Color(0.60f, 0.62f, 0.62f);
        public static Color Bench => Bright ? new Color(0.70f, 0.64f, 0.56f) : new Color(0.50f, 0.43f, 0.36f);
        public static Color Marks => Bright ? new Color(0.10f, 0.17f, 0.25f) : Color.white;
        public static Color MarkOutline => Bright ? new Color(1f, 1f, 1f, 0.75f) : new Color(0.04f, 0.08f, 0.14f, 0.8f);
        public static float Sun => Bright ? 1.15f : 0.95f;
        public static float Sky => Bright ? 1.15f : 1f;

        public static void SetBright(bool bright)
        {
            if (Bright == bright) return;
            Bright = bright;
            try { PlayerPrefs.SetInt(Key, bright ? 1 : 0); PlayerPrefs.Save(); }
            catch (System.Exception) { /* only a preference */ }
            Changed?.Invoke();
        }

        private static bool Load()
        {
            try { return PlayerPrefs.GetInt(Key, 0) == 1; }
            catch (System.Exception) { return false; }
        }

        /// <summary>The room the glassware mirrors: walls, a lighter ceiling, a tall window at each side.</summary>
        public static Cubemap Reflections(bool bright)
        {
            const int size = 64;
            var cube = new Cubemap(size, TextureFormat.RGBA32, true) { name = "LabReflections", wrapMode = TextureWrapMode.Clamp };
            float wall = bright ? 0.22f : 0.38f, ceiling = bright ? 0.5f : 0.62f, floor = bright ? 0.2f : 0.24f;
            var pixels = new Color[size * size];
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY,
                                                 CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = 1f - (y + 0.5f) / size;   // v = 1 at the top
                    float level = face == CubemapFace.PositiveY ? ceiling : face == CubemapFace.NegativeY ? floor : Mathf.Lerp(floor, ceiling, v);
                    if (face != CubemapFace.PositiveY && face != CubemapFace.NegativeY) level = Mathf.Lerp(level, wall, 0.6f);
                    bool side = face == CubemapFace.NegativeX || face == CubemapFace.PositiveX || face == CubemapFace.NegativeZ;
                    if (side)
                    {
                        // Window with a cross bar, soft at its edges.
                        float left = face == CubemapFace.NegativeZ ? 0.12f : 0.3f, right = face == CubemapFace.NegativeZ ? 0.3f : 0.62f;
                        float inside = Mathf.Min(Mathf.Min(u - left, right - u), Mathf.Min(v - 0.38f, 0.92f - v)) / 0.03f;
                        float bar = Mathf.Abs(v - 0.66f) < 0.018f ? 0.4f : 1f;
                        level = Mathf.Lerp(level, bar, Mathf.Clamp01(inside));
                    }
                    pixels[y * size + x] = new Color(level, level * 0.985f, level * 0.95f, 1f);
                }
                cube.SetPixels(pixels, face);
            }
            cube.Apply(true, false);
            return cube;
        }
    }

    /// <summary>Applies the look to the scene's lights and turns them down while something burns.</summary>
    public class RoomLights : MonoBehaviour
    {
        private const float BurnBenchLevel = 0.16f, FlameTestLevel = 0.30f, BeakerFlameLevel = 0.45f;
        private const float FlameTestSeconds = 8f;
        private static readonly Color Sky = new Color(0.62f, 0.66f, 0.70f), Horizon = new Color(0.52f, 0.52f, 0.51f), Ground = new Color(0.36f, 0.32f, 0.28f);

        private Light sun;
        private Camera cam;
        private Material wall, bench;
        private Cubemap mirrored;
        private float level = 1f, flameUntil;
        private bool burnBench, dirty = true;

        /// <summary>A solid burns in the beaker.</summary>
        public bool BeakerFlame { get; set; }
        /// <summary>1 = the lights are on, less while they are turned down.</summary>
        public float Level => level;

        public static RoomLights Create(Transform parent, Camera cam, Light sun)
        {
            var go = new GameObject("RoomLights");
            go.transform.SetParent(parent, false);
            var room = go.AddComponent<RoomLights>();
            room.cam = cam;
            room.sun = sun;
            return room;
        }

        public void Paints(Material wallMaterial, Material benchMaterial)
        {
            wall = wallMaterial;
            bench = benchMaterial;
            dirty = true;
        }

        private void OnEnable()
        {
            LabLook.Changed += OnLook;
            EventBus.Subscribe<BurnUpdatedEvent>(OnBurn);
            EventBus.Subscribe<FlameTestEvent>(OnFlameTest);
        }

        private void OnDisable()
        {
            LabLook.Changed -= OnLook;
            EventBus.Unsubscribe<BurnUpdatedEvent>(OnBurn);
            EventBus.Unsubscribe<FlameTestEvent>(OnFlameTest);
        }

        private void OnDestroy() { if (mirrored != null) Destroy(mirrored); }

        private void OnLook() => dirty = true;
        private void OnBurn(BurnUpdatedEvent e) => burnBench = e.Open;
        private void OnFlameTest(FlameTestEvent e)
        {
            if (e.Result.Status != FlameTestStatus.Unsupported) flameUntil = Time.unscaledTime + FlameTestSeconds;
        }

        private void Update()
        {
            float target = burnBench ? BurnBenchLevel : Time.unscaledTime < flameUntil ? FlameTestLevel : BeakerFlame ? BeakerFlameLevel : 1f;
            // The camera jumps to the burn bench, so its light is there at once.
            float next = burnBench ? target : Mathf.MoveTowards(level, target, Time.unscaledDeltaTime * 1.6f);
            if (!dirty && Mathf.Approximately(next, level)) return;
            level = next;
            if (dirty) Repaint();
            ApplyLight();
        }

        private void Repaint()
        {
            dirty = false;
            Paint(wall, LabLook.Wall);
            Paint(bench, LabLook.Bench);
            GlasswareScale.Recolour();
            if (mirrored != null) Destroy(mirrored);
            mirrored = LabLook.Reflections(LabLook.Bright);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = mirrored;
        }

        private static void Paint(Material material, Color colour)
        {
            if (material == null) return;
            material.SetColor("_BaseColor", colour);
            material.SetColor("_Color", colour);
        }

        private void ApplyLight()
        {
            float sky = LabLook.Sky * level;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Scaled(Sky, sky);
            RenderSettings.ambientEquatorColor = Scaled(Horizon, sky);
            RenderSettings.ambientGroundColor = Scaled(Ground, sky);
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.15f, 1f, level);
            if (sun != null) sun.intensity = LabLook.Sun * level;
            if (cam != null) cam.backgroundColor = Scaled(LabLook.Wall, 0.6f * level);
        }

        /// <summary>Scales the light, not the sRGB number that stands for it.</summary>
        private static Color Scaled(Color c, float k)
        {
            var linear = c.linear * k;
            linear.a = 1f;
            return linear.gamma;
        }
    }
}
