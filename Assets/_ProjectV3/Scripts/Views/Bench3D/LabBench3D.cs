// ChemLabSim v3 — 3D Lab Bench (vertical slice V0)
// A lab scene (its light: LabLook) with one glass beaker whose contents follow the chemistry:
//   • liquid colour, coloured gases, heated solids ← LabBench3D.Substances.cs (calculated)
//   • colour cloud      ← MixingModel: the new colour spreads from the pour, faster when warm or stirred
//   • precipitate       ← precipitate + precipitate_color; amount, K_sp and settling from
//                         PrecipitateModel: cloud and flakes first, then a layer on the bottom
//   • boiling, vapour   ← BoilingModel: the boiling point of the liquid that is in the beaker
//   • bubbles / foam    ← gas + effervescence level / foam
//   • steam             ← bench temperature (slider + reaction ΔT) and vapor
//   • heat glow / frost ← reaction temperature_delta; when the temperature change is calculated
//                         from the student's amounts (LabInstruments.RiseAfterMix) that value is
//                         used instead and held, as on the thermometer (no heat loss): steam from
//                         hot water, condensation on a cold beaker, and no glow (water < 100 °C)
//   • smoke / sparks    ← smoke / sparks flags
//   • flame             ← dry/molten reactions that burn; colour from the burning element
// The beaker's contents follow the phases of the reaction (ReactionEvaluatedEvent):
//   solution (aq / liquid present) → liquid column, precipitate, bubbles
//   dry (solids + gases only)      → solid layer that turns into the solid product, no liquid
//   molten (liquid product, ≥ 300 °C) → thin glowing melt (thermite)
// Volume: the beaker is a 100 mL beaker, or a larger one that holds the whole mix, with a printed scale (GraduatedScale, GlasswareScale);
// the liquid surface stands at the mark of the volume worked out from the student's amounts
// (VesselVolume) — reagent A before mixing, all reagents after — and a small tag reads it out.
// When the volume cannot be worked out the level is illustrative and the tag says why.
// It only listens to existing events (FxTriggeredEvent, ReactionEvaluatedEvent,
// EnvironmentChangedEvent, EnvironmentFxChangedEvent, MaterialPreviewChangedEvent),
// so no controller changes.
// Created automatically when LabV3 loads; the UI canvas keeps drawing on top.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ChemLabSimV3.Views.Layout;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Core;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using ChemLabSimV3.Services;
using System.Collections.Generic;

namespace ChemLabSimV3.Views.Bench3D
{
    public partial class LabBench3D : MonoBehaviour
    {
        private const string TargetScene = "LabV3";

        // ── Beaker geometry (scene units) ───────────────────────────────
        private const float OuterRadius = 0.45f;
        private const float Height      = 1.10f;
        private const float Wall        = 0.022f;
        private const float BaseThick   = 0.045f;
        private const int   Segments    = 72;
        private const float InnerRadius = OuterRadius - Wall;
        private const float LiquidBottom = BaseThick + 0.003f;
        private const float MaxFill     = Height - BaseThick - 0.08f;   // world height available for contents
        private const float BeakerMarkHeight = 0.80f;                   // height of the capacity mark above the inside bottom

        // ── Look ────────────────────────────────────────────────────────
        private static readonly Color WaterColor   = new Color(0.44f, 0.56f, 0.63f, 0.14f);   // clear: a pale film would look like milk
        private static readonly Color PowderColor  = new Color(0.93f, 0.93f, 0.90f, 1.00f);
        private static readonly Color GlassTint    = new Color(0.10f, 0.17f, 0.20f, 0.08f);   // glass takes a little light and scatters none
        private static readonly Color FrostTint    = new Color(0.50f, 0.60f, 0.68f, 0.18f);
        private static readonly Color HeatColor    = new Color(1.00f, 0.45f, 0.12f);
        private static readonly Color MoltenColor  = new Color(1.00f, 0.55f, 0.15f, 0.95f);
        private static readonly Color SteamWhite   = new Color(0.92f, 0.95f, 1f, 1f);
        private static readonly Color DefaultFlame = new Color(1.00f, 0.62f, 0.22f);
        private const float GlowStartC = 15f;    // reaction ΔT below this gives no visible glow
        private const float GlowFullC  = 80f;

        // ── Runtime objects ─────────────────────────────────────────────
        private Transform liquid, meniscus;
        private Material meniscusMat;
        private Material liquidMat, glassBackMat, glassFrontMat;
        private ParticleSystem bubbles, steam, smoke, sparks, flame;
        private Transform flakeFloor;
        private Light glowLight;
        private RoomLights room;
        private bool liquidShaderOk;

        // ── Contents state (fractions of MaxFill) ───────────────────────
        private float solidLevel, liquidLevel, foamLevel;
        private float solidTarget, liquidTarget, foamTarget;
        private Color liquidColor = WaterColor, liquidTargetColor = WaterColor;
        private Color solidColor = PowderColor, solidTargetColor = PowderColor;

        // ── Reaction / environment drivers ──────────────────────────────
        private bool  reacting;
        private float reactionTime;
        private float benchTemperatureC = 25f;
        private float reactionDeltaC;
        private float calculatedDeltaC = float.NaN;   // from the amounts, for the current mix
        private bool heatHeld;                        // reactionDeltaC is the calculated value

        // Mixing: the liquid's colour goes from mixFrom to liquidTargetColor as the pour evens out.
        private bool  mixing;
        private float mixRateTime;                    // ∫k dt (MixingModel)
        private float stirring;
        private Color mixFrom = WaterColor;
        private Vector3 mixPoint;
        private float rippleStrength;
        private float levelAtPour = -1f;              // level when the stream landed; −1 = not pouring

        // Precipitate of the current mix (null = none).
        private PrecipitateResult precipitate;
        private StoichiometryEvaluatedEvent? mixAmounts;
        private SettlingState settling;
        private float reactantLayer, excessLayer;     // solid reactant: level at the start and what is left over
        // Time constant of its disappearance: shorter the harder it fizzes (illustrative, no rate data).
        private float ConsumeS => effervescence >= 3 ? 0.5f : effervescence == 2 ? 0.8f : 2.5f;
        private Transform sediment;
        private Material sedimentMat;
        private ParticleSystem flakes;
        private PinnedCards.Card precipitateTag;
        private string precipitateTagKey;

        // Boiling of the liquid in the beaker.
        private BoilingPoint boilingPoint;
        private bool mixed;                           // the beaker holds the mix, not only reagent A
        private ParticleSystem vapourBubbles, simmerBubbles;
        private Color steamColor = SteamWhite;
        private BoilingLook boilLook;
        private double boiledOffMl, boilStartMl;
        private const string BoilingBasis = "liquid left while boiling (time ×20)";

        /// <summary>Temperature of the beaker's contents the effects are drawn for (screenshot checks).</summary>
        public float BeakerTemperatureC { get; private set; } = 25f;
        /// <summary>Current pressure read-out, empty while the vessel is open.</summary>
        public string PressureText => pressureTag == null || pressureTag.Hidden ? string.Empty : pressureTag.Value.text;
        /// <summary>Whether the transparent lid is currently visible.</summary>
        public bool SealedLidVisible => sealedLid != null && sealedLid.gameObject.activeSelf;
        /// <summary>True when that temperature is the one calculated from the student's amounts.</summary>
        public bool HeatFromAmounts => heatHeld;
        /// <summary>The liquid in the beaker and whether it boils now (screenshot checks).</summary>
        public string BoilingText => !boilingPoint.Known ? "unknown" : boilingPoint.Solvent + (boilLook.Boil > 0 ? " boiling" : " not boiling");
        private int   effervescence;
        private bool  vapor, smokeOn, glowOn, foamOn, precipitateOn;
        private float envSteamRate, stirSpin;
        private float frost;
        private bool  flameOn;

        // Electrolysis: two graphite rods while DC power is on; gas comes off at the rods
        // (water: H2 at the cathode twice as fast as O2 at the anode).
        private GameObject electrodes;
        private Material cathodeMat;
        private Color graphiteColor = new Color(0.12f, 0.12f, 0.13f), platingColor;
        private bool plating;
        private ParticleSystem cathodeBubbles, anodeBubbles;
        private bool currentOn, electrolysis;
        private double currentAmps, passedCoulombs, passedSeconds;   // of the current mix, on the lab's clock
        private ElectrolysisState electrolysisState;
        private PinnedCards.Card electrolysisCard;
        private double shownCoulombs = -1;

        /// <summary>Text of the electrolysis card, empty while it is hidden (screenshot checks).</summary>
        public string ElectrolysisText => electrolysisCard == null || electrolysisCard.Hidden
            ? string.Empty : electrolysisCard.Value.text + "\n" + electrolysisCard.Caption.text;
        /// <summary>Charge, time and products of the running electrolysis (screenshot checks).</summary>
        public ElectrolysisState Electrolysis => electrolysisState;
        private float cathodeShare, anodeShare;   // gas split between the electrodes, from the equation
        private LabInputController labInput;

        // Hot plate under the beaker, reagent B in its own flask, poured in on Mix.
        private HotPlate hotPlate;
        private PourFlask pourFlask;
        private LabInstruments instruments;
        private PinnedCards cards;
        private BenchFraming framing;
        private PinnedCards.Card labelA, labelB;
        private Transform beakerRoot;
        private Transform sealedLid;
        private PinnedCards.Card pressureTag;
        private bool sealedVessel, explosionShown;
        private string shownReagentB;
        private Color flameColor = DefaultFlame;

        // Volume in the beaker (from the amounts) and its read-out tag.
        private GraduatedScale beakerScale;
        private VolumeReading beakerVolume = VolumeReading.Unknown("no reagent yet");
        private VolumeReading mixVolume = VolumeReading.Unknown("no mix yet");
        private PinnedCards.Card volumeTag;
        private string experimentSignature;

        // FxTriggeredEvent and ReactionEvaluatedEvent arrive in the same frame in either
        // order; the effect is applied on the next Update when both are known.
        private enum Phase { Solution, Dry, Molten }
        private ReactionEntry lastReaction;
        private FxState pendingFx;
        private bool fxPending;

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
            if (scene.name != TargetScene || FindObjectOfType<LabBench3D>() != null) return;
            new GameObject("LabBench3D").AddComponent<LabBench3D>();
        }

        // ── Lifecycle ───────────────────────────────────────────────────

        private void Awake()
        {
            // The older generic particle view was invisible behind the overlay canvas; with a
            // real 3D camera view it would now show duplicate, unrelated effects.
            var legacyFx = FindObjectOfType<ReactionFxView>();
            if (legacyFx != null) legacyFx.gameObject.SetActive(false);

            SetUpCameraAndLighting();
            BuildTable();
            BuildBeaker();
            BuildParticles();
            BuildElectrodes();
            BuildEquipment();
            SetIdle("liquid", string.Empty);
            liquidLevel = liquidTarget;
            liquidColor = liquidTargetColor;
        }

        private void Start()
        {
            // Show the default reagent B as soon as the controllers have set up the inputs.
            labInput = FindObjectOfType<LabInputController>();
            UpdateVesselMode();
            RefreshBoilingPoint();
            if (labInput != null) ShowReagentB(labInput.CurrentInput.ReagentB);
            if (instruments != null) instruments.BeginExperiment(labInput != null ? labInput.CurrentInput.ReagentA : null);
            RefreshLabels();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FxTriggeredEvent>(OnFx);
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnReactionEvaluated);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnReactionNotFound);
            EventBus.Subscribe<MaterialPreviewChangedEvent>(OnMaterialPreview);
            EventBus.Subscribe<EnvironmentChangedEvent>(OnEnvironment);
            EventBus.Subscribe<EnvironmentFxChangedEvent>(OnEnvironmentFx);
            EventBus.Subscribe<InputChangedEvent>(OnInputChanged);
            EventBus.Subscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Subscribe<MixIndicatorChangedEvent>(OnMixIndicator);
            EventBus.Subscribe<HeatingUpdatedEvent>(OnHeating);
            EventBus.Subscribe<StoichiometryEvaluatedEvent>(OnStoichiometry);
            EventBus.Subscribe<ChemFxTriggeredEvent>(OnChemFx);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FxTriggeredEvent>(OnFx);
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnReactionEvaluated);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnReactionNotFound);
            EventBus.Unsubscribe<MaterialPreviewChangedEvent>(OnMaterialPreview);
            EventBus.Unsubscribe<EnvironmentChangedEvent>(OnEnvironment);
            EventBus.Unsubscribe<EnvironmentFxChangedEvent>(OnEnvironmentFx);
            EventBus.Unsubscribe<InputChangedEvent>(OnInputChanged);
            EventBus.Unsubscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Unsubscribe<MixIndicatorChangedEvent>(OnMixIndicator);
            EventBus.Unsubscribe<HeatingUpdatedEvent>(OnHeating);
            EventBus.Unsubscribe<StoichiometryEvaluatedEvent>(OnStoichiometry);
            EventBus.Unsubscribe<ChemFxTriggeredEvent>(OnChemFx);
            var audio = ServiceLocator.Has<AudioService>() ? ServiceLocator.Get<AudioService>() : null;
            audio?.StopLoop(AudioLibrary.LabBoilingLoop);
            audio?.StopLoop(AudioLibrary.LabSimmerLoop);
            audio?.StopLoop(AudioLibrary.LabFireLoop);
            audio?.StopLoop(AudioLibrary.LabRecordedFizz);
            audio?.StopLoop(AudioLibrary.LabStir);
            audio?.StopLoop(AudioLibrary.LabGasRelease);
        }

        // ── Scene construction ─────────────────────────────────────────

        // Camera framings: the beaker close up, and a wider view during a titration so the burette
        // above the beaker (up to y ≈ 2.1) is in the picture.
        private static readonly Vector3 CameraHome = new Vector3(0f, 1.30f, -3.6f), CameraHomeTarget = new Vector3(0f, 0.52f, 0f);
        private static readonly Vector3 CameraTitration = new Vector3(0f, 1.95f, -5.0f), CameraTitrationTarget = new Vector3(0f, 0.86f, 0f);
        private float titrationView;   // 0 = home framing, 1 = titration framing

        private void UpdateCameraFraming(float dt)
        {
            var cam = Camera.main;
            float target = titrationShown ? 1f : 0f;
            if (cam == null || Mathf.Approximately(titrationView, target)) return;
            titrationView = Mathf.MoveTowards(titrationView, target, dt / 0.7f);
            float k = Mathf.SmoothStep(0f, 1f, titrationView);
            cam.transform.position = Vector3.Lerp(CameraHome, CameraTitration, k);
            cam.transform.LookAt(Vector3.Lerp(CameraHomeTarget, CameraTitrationTarget, k));
        }

        private void SetUpCameraAndLighting()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.05f;
                cam.transform.position = CameraHome;
                cam.transform.LookAt(CameraHomeTarget);
                BenchFraming.Of(cam);
            }

            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            // Daylight-like main light from above the student's left shoulder; RoomLights sets how bright.
            Light sun = null;
            foreach (var existing in FindObjectsOfType<Light>())
            {
                if (existing.type == LightType.Directional)
                {
                    sun = existing;
                    existing.color = new Color(1.00f, 0.96f, 0.90f);
                    existing.transform.rotation = Quaternion.Euler(48f, 28f, 0f);
                    existing.shadows = LightShadows.Soft;
                    existing.shadowStrength = 0.55f;
                }
            }
            room = RoomLights.Create(transform, cam, sun);

            // Warm key light from the front-left, cool rim light from behind.
            var key = CreateLight("KeyLight", LightType.Spot, new Vector3(-1.6f, 2.8f, -1.8f), new Color(1f, 0.95f, 0.88f), 6f, 7f);
            key.spotAngle = 38f;
            key.innerSpotAngle = 20f;
            key.transform.LookAt(new Vector3(0f, 0.4f, 0f));
            key.shadows = LightShadows.Soft;

            var rim = CreateLight("RimLight", LightType.Point, new Vector3(0.9f, 1.4f, 1.3f), new Color(0.75f, 0.87f, 1f), 0.8f, 4f);
            rim.shadows = LightShadows.None;

            glowLight = CreateLight("HeatGlow", LightType.Point, new Vector3(0f, 0.40f, 0f), HeatColor, 0f, 1.6f);
            glowLight.cullingMask = ~(1 << HotPlate.NoPlateLightLayer);   // or the glass mirrors it as a ball hanging in the beaker
        }

        private Light CreateLight(string name, LightType type, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        private void BuildTable()
        {
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "BenchTop";
            table.transform.SetParent(transform, false);
            table.transform.localScale = new Vector3(12f, 0.1f, 10f);   // reaches behind the camera, so its front edge never shows
            table.transform.position = new Vector3(0f, -0.05f - HotPlate.Height, -2f);   // the beaker stands on the hot plate
            var benchMat = Bench3DMeshes.Lit(LabLook.Bench, 0.45f);   // warm satin bench top
            table.GetComponent<Renderer>().sharedMaterial = benchMat;
            Destroy(table.GetComponent<Collider>());

            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.name = "BackWall";
            wall.transform.SetParent(transform, false);
            wall.transform.localScale = new Vector3(14f, 6f, 1f);
            wall.transform.position = new Vector3(0f, 2.5f, 3f);
            // Tiled lab wall; its shade (LabLook) keeps steam and white solids visible in front of it.
            var wallMat = Bench3DMeshes.Lit(LabLook.Wall, 0.35f);
            var tiles = Bench3DMeshes.TileTexture(64, 3);
            wallMat.SetTexture("_BaseMap", tiles);
            wallMat.SetTexture("_MainTex", tiles);
            wallMat.SetTextureScale("_BaseMap", new Vector2(14f / 0.32f, 6f / 0.32f));
            wallMat.SetTextureScale("_MainTex", new Vector2(14f / 0.32f, 6f / 0.32f));
            wall.GetComponent<Renderer>().sharedMaterial = wallMat;
            Destroy(wall.GetComponent<Collider>());
            room.Paints(wallMat, benchMat);
        }

        private void BuildBeaker()
        {
            var beaker = new GameObject("Beaker").transform;
            beakerRoot = beaker;
            beaker.SetParent(transform, false);

            // Back half: inner wall + inside of the base, drawn before the liquid.
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Bench3DMeshes.AddWall(v, n, uv, t, InnerRadius, BaseThick, Height, Segments, inward: true);
            Bench3DMeshes.AddRing(v, n, uv, t, 0f, InnerRadius, BaseThick, Segments, up: true);
            glassBackMat = Bench3DMeshes.Glass(GlassTint, 2990, CullMode.Back);
            AddRenderer(beaker, "GlassInner", Bench3DMeshes.Build("GlassInner", v, n, uv, t), glassBackMat).layer = HotPlate.NoPlateLightLayer;

            // Front half: outer wall, rim and underside, drawn after the liquid.
            v.Clear(); n.Clear(); uv.Clear(); t.Clear();
            Bench3DMeshes.AddWall(v, n, uv, t, OuterRadius, 0f, Height, Segments, inward: false);
            Bench3DMeshes.AddRing(v, n, uv, t, InnerRadius, OuterRadius, Height, Segments, up: true);
            Bench3DMeshes.AddRing(v, n, uv, t, 0f, OuterRadius, 0f, Segments, up: false);
            glassFrontMat = Bench3DMeshes.Glass(GlassTint, 3010, CullMode.Back);
            AddRenderer(beaker, "GlassOuter", Bench3DMeshes.Build("GlassOuter", v, n, uv, t), glassFrontMat).layer = HotPlate.NoPlateLightLayer;

            // Optional transparent lid: only visible in the explicitly selected sealed-vessel simulation mode.
            var lid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lid.name = "SealedVesselLid";
            lid.transform.SetParent(beaker, false);
            lid.transform.localPosition = new Vector3(0f, Height + 0.012f, 0f);
            lid.transform.localScale = new Vector3(OuterRadius * 1.92f, 0.009f, OuterRadius * 1.92f);
            lid.GetComponent<Renderer>().sharedMaterial = glassFrontMat;
            Destroy(lid.GetComponent<Collider>());
            sealedLid = lid.transform;
            sealedLid.gameObject.SetActive(false);

            UseBeaker(GraduatedScale.Beaker100(BeakerMarkHeight));

            // Liquid column (height 1, scaled on Y to the current fill).
            var liquidShader = Shader.Find("ChemLabSim/Liquid");
            liquidShaderOk = liquidShader != null;
            if (liquidShaderOk)
            {
                liquidMat = new Material(liquidShader) { renderQueue = 3000 };
            }
            else
            {
                Debug.LogWarning("[LabBench3D] ChemLabSim/Liquid shader not found; using a plain transparent material.");
                liquidMat = Bench3DMeshes.Glass(WaterColor, 3000, CullMode.Back);
            }
            // The sides of a glass are dark, because there one looks along its wall: this outlines the empty part.
            v.Clear(); n.Clear(); uv.Clear(); t.Clear();
            Bench3DMeshes.AddWall(v, n, uv, t, OuterRadius + 0.001f, 0f, Height, Segments, inward: false);
            var sides = Bench3DMeshes.Build("GlassSides", v, n, uv, t);
            sides.SetColors(v.ConvertAll(p => new Color(0.08f, 0.16f, 0.20f, 0.6f * Mathf.Pow(Mathf.Abs(p.x) / OuterRadius, 10f))));
            AddRenderer(beaker, "GlassSides", sides, Bench3DMeshes.Particle(Texture2D.whiteTexture, false, 3011));
            // Lip highlight: a thin unlit ring on the rim keeps the glass silhouette readable.
            v.Clear(); n.Clear(); uv.Clear(); t.Clear();
            Bench3DMeshes.AddRing(v, n, uv, t, InnerRadius - 0.002f, OuterRadius + 0.002f, Height + 0.001f, Segments, up: true);
            var lipMat = Bench3DMeshes.Particle(Texture2D.whiteTexture, false, 3015);
            lipMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.35f));
            AddRenderer(beaker, "GlassLip", Bench3DMeshes.Build("GlassLip", v, n, uv, t), lipMat);

            // Meniscus line: a thin band where the liquid meets the glass, moved with the level, so
            // the surface can be read against the scale.
            v.Clear(); n.Clear(); uv.Clear(); t.Clear();
            Bench3DMeshes.AddWall(v, n, uv, t, InnerRadius - 0.003f, -0.004f, 0f, Segments, inward: false);
            meniscusMat = Bench3DMeshes.Particle(Texture2D.whiteTexture, false, 3005);
            meniscus = AddRenderer(beaker, "Meniscus", Bench3DMeshes.Build("Meniscus", v, n, uv, t), meniscusMat).transform;

            var liquidGo = AddRenderer(beaker, "Liquid", Bench3DMeshes.LiquidColumn(InnerRadius - 0.004f, Segments), liquidMat);
            liquidGo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            liquid = liquidGo.transform;
            liquid.localPosition = new Vector3(0f, LiquidBottom, 0f);

            // Solid on the bottom: an uneven surface seen through the liquid.
            sedimentMat = Bench3DMeshes.Particle(Texture2D.whiteTexture, false, 2998);   // after the glass behind it, before the liquid
            sedimentMat.SetInt("_Cull", (int)CullMode.Off);
            sediment = AddRenderer(beaker, "Sediment", Bench3DMeshes.SedimentTop(InnerRadius - 0.006f, Segments), sedimentMat).transform;
            sediment.localPosition = new Vector3(0f, LiquidBottom, 0f);
            sediment.gameObject.SetActive(false);
        }

        private static GameObject AddRenderer(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private void BuildParticles()
        {
            var soft = Bench3DMeshes.SoftCircle(64, 0.1f);
            var bead = Bench3DMeshes.SoftCircle(32, 0.75f);

            bubbles = CreateEmitter("Bubbles", new Vector3(0f, LiquidBottom + 0.02f, 0f), InnerRadius * 0.8f,
                                    Bench3DMeshes.Particle(bead, false, 3005));
            var main = bubbles.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.032f);
            main.startColor = new Color(0.92f, 0.97f, 1f, 0.42f);
            main.maxParticles = 600;
            ParticleSystem.ShapeModule shape;
            var noise = bubbles.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 1.5f;

            // Boiling: small bubbles that cling to the hot glass before the boiling point, then large
            // vapour bubbles that start on the bottom and grow as they rise.
            simmerBubbles = CreateEmitter("SimmerBubbles", new Vector3(0f, LiquidBottom + 0.01f, 0f), InnerRadius * 0.9f,
                                          Bench3DMeshes.Particle(bead, false, 3005));
            main = simmerBubbles.main;
            main.startSpeed = 0.16f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.012f);
            main.startColor = new Color(0.95f, 0.98f, 1f, 0.5f);
            main.maxParticles = 400;

            vapourBubbles = CreateEmitter("VapourBubbles", new Vector3(0f, LiquidBottom + 0.01f, 0f), InnerRadius * 0.7f,
                                          Bench3DMeshes.Particle(bead, false, 3005));
            main = vapourBubbles.main;
            main.startSpeed = 0.62f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.095f);
            main.startColor = new Color(0.95f, 0.98f, 1f, 0.34f);
            main.maxParticles = 300;
            var grow = vapourBubbles.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1f));
            noise = vapourBubbles.noise;
            noise.enabled = true;
            noise.strength = 0.10f;
            noise.frequency = 1.2f;

            // Flakes of precipitate sinking through the liquid; they vanish on the layer (plane below).
            flakes = CreateEmitter("PrecipitateFlakes", Vector3.zero, 0.1f, Bench3DMeshes.Particle(bead, false, 3004));
            shape = flakes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            main = flakes.main;
            main.startSpeed = 0f;
            main.maxParticles = 500;
            noise = flakes.noise;
            noise.enabled = true;
            noise.strength = 0.03f;
            noise.frequency = 1.5f;
            var floor = new GameObject("FlakeFloor").transform;
            floor.SetParent(transform, false);
            flakeFloor = floor;
            var collision = flakes.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.AddPlane(floor);
            collision.lifetimeLoss = 1f;

            steam = CreateEmitter("Steam", new Vector3(0f, Height - 0.05f, 0f), InnerRadius * 0.5f,
                                  Bench3DMeshes.Particle(soft, false, 3020));
            BuildColouredGas(soft);
            main = steam.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.24f);
            main.startColor = new Color(0.92f, 0.95f, 1f, 0.16f);
            main.maxParticles = 300;
            GrowAndFade(steam, 4.5f);
            shape = steam.shape;
            shape.angle = 0f;   // straight up between the walls
            noise = steam.noise;
            noise.enabled = true;
            // The air moves it only once it is out of the beaker.
            noise.strength = new ParticleSystem.MinMaxCurve(0.22f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.45f, 0f), new Keyframe(1f, 1f)));
            noise.frequency = 0.6f;

            smoke = CreateEmitter("Smoke", new Vector3(0f, Height - 0.05f, 0f), InnerRadius * 0.6f,
                                  Bench3DMeshes.Particle(soft, false, 3021));
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            main.startColor = new Color(0.55f, 0.56f, 0.58f, 0.35f);
            main.maxParticles = 300;
            GrowAndFade(smoke, 3f);
            noise = smoke.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.5f;

            sparks = CreateEmitter("Sparks", new Vector3(0f, Height * 0.75f, 0f), InnerRadius * 0.5f,
                                   Bench3DMeshes.Particle(bead, true, 3022));
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.5f, 0.1f));
            main.gravityModifier = 0.8f;
            main.maxParticles = 400;
            shape = sparks.shape;
            shape.angle = 40f;

            flame = CreateEmitter("Flame", new Vector3(0f, LiquidBottom + 0.06f, 0f), InnerRadius * 0.45f,
                                  Bench3DMeshes.Particle(soft, true, 3023));
            main = flame.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.3f);
            main.maxParticles = 500;
            shape = flame.shape;
            shape.angle = 10f;
            var flameSize = flame.sizeOverLifetime;
            flameSize.enabled = true;
            flameSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.25f));
            noise = flame.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 2.2f;
            SetFlameColor(DefaultFlame);
        }

        private void BuildElectrodes()
        {
            electrodes = new GameObject("Electrodes");
            electrodes.transform.SetParent(transform, false);
            var graphite = Bench3DMeshes.Lit(graphiteColor, 0.35f);
            cathodeMat = Bench3DMeshes.Lit(graphiteColor, 0.35f);
            var cathode = AddRod(electrodes.transform, "Cathode", -0.16f, cathodeMat);
            var anode   = AddRod(electrodes.transform, "Anode",    0.16f, graphite);

            cathodeBubbles = Instantiate(bubbles, cathode.position + Vector3.down * RodTipOffset, bubbles.transform.rotation, transform);
            anodeBubbles   = Instantiate(bubbles, anode.position + Vector3.down * RodTipOffset, bubbles.transform.rotation, transform);
            foreach (var ps in new[] { cathodeBubbles, anodeBubbles })
            {
                var shape = ps.shape;
                shape.radius = 0.02f;
                SetRate(ps, 0f);
                ps.Play();   // copies start stopped (playOnAwake is off)
            }
            electrodes.SetActive(false);
        }

        /// <summary>
        /// Which electrode gives off which gas: H2 at the cathode, O2 / Cl2 at the anode, in the
        /// ratio of their coefficients (water: 2 H2 : 1 O2). A metal deposit gives no gas.
        /// </summary>
        private void SplitElectrodeGas(ReactionEntry r)
        {
            float cathode = 0f, anode = 0f;
            if (r?.products != null)
                foreach (var p in r.products)
                {
                    if (p.state != "g") continue;
                    if (p.formula == "H2") cathode += p.stoich;
                    else if (p.formula == "O2" || p.formula == "Cl2") anode += p.stoich;
                }
            float total = cathode + anode;
            cathodeShare = total > 0f ? cathode / total : 0f;
            anodeShare = total > 0f ? anode / total : 0f;
        }

        /// <summary>Metal deposited on the cathode: 0 = clean graphite, 1 = fully plated.</summary>
        private void SetPlating(float amount)
        {
            if (cathodeMat == null) return;
            var c = Color.Lerp(graphiteColor, platingColor, Mathf.Clamp01(amount));
            cathodeMat.SetColor("_BaseColor", c);
            cathodeMat.SetColor("_Color", c);
            cathodeMat.SetFloat("_Metallic", Mathf.Lerp(0f, 0.8f, amount));
        }

        /// <summary>Charge, amounts formed (Faraday's law) and the coating on the cathode, while the current flows.</summary>
        private void RunElectrolysis(float dt)
        {
            bool known = electrolysis && reacting && lastReaction != null
                         && ElectrolysisModel.ElectronsPerReaction(lastReaction) > 0;
            if (electrolysisCard != null) electrolysisCard.Hidden = !known || !currentOn;
            if (!known) return;

            if (currentOn && !electrolysisState.Finished)
            {
                double seconds = dt * ElectrolysisModel.ClockFactor;
                passedSeconds += seconds;
                passedCoulombs += currentAmps * seconds;
            }
            double limit = mixAmounts.HasValue && mixAmounts.Value.Evaluation != null && mixAmounts.Value.Evaluation.Success
                ? mixAmounts.Value.Evaluation.Stoichiometry.Extent : double.NaN;
            if (!ElectrolysisModel.TryState(lastReaction, currentAmps, passedSeconds, passedCoulombs, limit, out electrolysisState)) return;

            // The coating is opaque after about 60 mg on these rods.
            if (plating)
                foreach (var p in electrolysisState.Products)
                    if (p.AtCathode && !p.IsGas) SetPlating((float)(p.Grams / 0.06));

            // The numbers change every frame; the text is rebuilt about four times a second.
            if (electrolysisCard == null || !currentOn) return;
            if (shownCoulombs >= 0 && !electrolysisState.Finished && passedCoulombs - shownCoulombs < currentAmps * ElectrolysisModel.ClockFactor * 0.25) return;
            shownCoulombs = passedCoulombs;
            ShowElectrolysis(electrolysisState);
        }

        private void ShowElectrolysis(ElectrolysisState s)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var lines = new List<string>();
            foreach (var p in s.Products)
            {
                string amount = p.IsGas
                    ? (p.MilliLitres < 100 ? p.MilliLitres.ToString("0.0", c) : p.MilliLitres.ToString("0", c)) + " mL"
                    : p.Grams < 1 ? (p.Grams * 1000).ToString("0", c) + " mg" : p.Grams.ToString("0.00", c) + " g";
                lines.Add($"{(p.AtCathode ? "(−)" : "(+)")} {ChemText.Formula(p.Formula)}  {amount}");
            }
            electrolysisCard.Value.text = string.Join("\n", lines);

            double volts = ElectrolysisModel.MinimumVolts(lastReaction);
            string caption = $"{s.Amps.ToString("0.##", c)} A · {(s.Seconds / 60).ToString("0.0", c)} min · {s.Coulombs.ToString("0", c)} C"
                           + "\nFaraday's law, time ×60, gas at 25 °C and 1 atm";
            if (!double.IsNaN(volts)) caption += $"\nneeds at least {volts.ToString("0.00", c)} V";
            if (s.Finished) caption += "\n<color=#FFBD47>the reagent is used up</color>";
            electrolysisCard.Caption.text = caption;
        }

        // The rods reach almost to the bottom, so that even 10 mL of water covers their ends.
        private const float RodTop = 1.17f, RodTip = LiquidBottom + 0.02f;
        private const float RodTipOffset = (RodTop - RodTip) * 0.5f - 0.02f;   // gas starts just above the tip

        private static Transform AddRod(Transform parent, string name, float x, Material mat)
        {
            var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rod.name = name;
            rod.transform.SetParent(parent, false);
            rod.transform.localScale = new Vector3(0.035f, (RodTop - RodTip) * 0.5f, 0.035f);   // a cylinder is 2 units tall
            rod.transform.localPosition = new Vector3(x, (RodTop + RodTip) * 0.5f, 0f);
            rod.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(rod.GetComponent<Collider>());
            return rod.transform;
        }

        private void OnInputChanged(InputChangedEvent e)
        {
            if (labInput == null) labInput = FindObjectOfType<LabInputController>();
            currentOn = labInput != null && labInput.CurrentInput.HasElectricCurrent;
            currentAmps = currentOn ? labInput.CurrentInput.CurrentAmps : 0;
            UpdateVesselMode();
            electrodes.SetActive(currentOn);
            ShowReagentB(labInput != null ? labInput.CurrentInput.ReagentB : null);
            RefreshLabels();

            // New reagents or amounts: the beaker shows the new reagent A (conditions alone do not reset it).
            string signature = ExperimentSignature();
            if (signature != experimentSignature && !titrationShown && (pourFlask == null || !pourFlask.Busy))
            {
                experimentSignature = signature;
                PrepareFreshBeaker();
                if (instruments != null) instruments.BeginExperiment(labInput != null ? labInput.CurrentInput.ReagentA : null);
            }
        }

        private void UpdateVesselMode()
        {
            if (labInput == null) labInput = FindObjectOfType<LabInputController>();
            sealedVessel = labInput != null && labInput.CurrentInput.IsClosedContainer;
            if (sealedLid != null) sealedLid.gameObject.SetActive(sealedVessel && !explosionShown);
            if (pressureTag != null)
            {
                pressureTag.Hidden = !sealedVessel;
                if (sealedVessel && !explosionShown)
                {
                    pressureTag.Value.text = "1.00 atm";
                    pressureTag.Caption.text = "sealed vessel · simulation only · limit 4 atm";
                }
            }
        }

        private void OnChemFx(ChemFxTriggeredEvent evt)
        {
            if (!sealedVessel) return;
            if (pressureTag != null)
            {
                pressureTag.Value.text = $"{Mathf.Max(0f, evt.State.PressureAtm):0.00} atm";
                pressureTag.Caption.text = evt.State.HasExploded
                    ? "Vessel ruptured · simulation"
                    : "sealed vessel · simulation only · limit 4 atm";
            }

            if (!evt.State.HasExploded || explosionShown) return;
            explosionShown = true;
            if (sealedLid != null) sealedLid.gameObject.SetActive(false);
            if (sparks != null) { sparks.Play(); sparks.Emit(100); }
            if (smoke != null) { smoke.Play(); smoke.Emit(70); }
        }

        private string ExperimentSignature()
        {
            if (labInput == null) labInput = FindObjectOfType<LabInputController>();
            if (labInput == null) return string.Empty;
            var sb = new System.Text.StringBuilder();
            var input = labInput.CurrentInput;
            var formulas = new[] { input.ReagentA, input.ReagentB, input.ReagentC, input.ReagentD };
            for (int i = 0; i < formulas.Length; i++)
            {
                labInput.TryGetAmount(i, out double v, out string unit);
                sb.Append(formulas[i]).Append(':').Append(v.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(unit).Append('|');
            }
            return sb.ToString();
        }

        private void BuildEquipment()
        {
            var bead = Bench3DMeshes.SoftCircle(32, 0.75f);
            var soft = Bench3DMeshes.SoftCircle(64, 0.1f);
            hotPlate = HotPlate.Create(transform, soft);
            hotPlate.transform.localPosition = new Vector3(0f, -HotPlate.Height, 0f);
            hotPlate.TargetC = benchTemperatureC;
            pourFlask = PourFlask.Create(transform, -HotPlate.Height, bead, soft);
            pourFlask.SurfaceY = () => liquid.position.y + Mathf.Max(liquidLevel, solidLevel) * MaxFill;
            cards = PinnedCards.Create(transform);
            instruments = LabInstruments.Create(transform, cards);
            LabTestRigs.Create(transform, soft);

            // Volume read-out next to the liquid surface (moved with the level in Update).
            volumeTag = cards.Add("VolumeTag", string.Empty, new Color(0.03f, 0.07f, 0.12f, 0.88f), beakerRoot,
                                  new Vector3(OuterRadius, LiquidBottom, 0f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), 150f, 17f);
            volumeTag.Hidden = true;

            // Absolute pressure read-out appears only when the student seals the simulated vessel.
            pressureTag = cards.Add("PressureTag", "PRESSURE", new Color(0.16f, 0.04f, 0.04f, 0.92f), beakerRoot,
                                   new Vector3(OuterRadius, Height * 0.82f, 0f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), 180f, 16f);
            pressureTag.Value.text = "1.00 atm";
            pressureTag.Caption.text = "sealed vessel · simulation only · limit 4 atm";
            pressureTag.AlwaysOpen = true;
            pressureTag.Hidden = true;

            // What settles on the bottom and how much of it (below the volume tag).
            precipitateTag = cards.Add("PrecipitateTag", string.Empty, new Color(0.03f, 0.07f, 0.12f, 0.88f), beakerRoot,
                                       new Vector3(OuterRadius, LiquidBottom, 0f), new Vector2(0f, 1f), new Vector2(10f, 6f), 190f, 15f);
            precipitateTag.Hidden = true;

            // What heat does to the solid in the beaker.
            heatTag = cards.Add("HeatTag", string.Empty, new Color(0.14f, 0.07f, 0.03f, 0.88f), beakerRoot,
                                new Vector3(OuterRadius, LiquidBottom, 0f), new Vector2(0f, 1f), new Vector2(26f, 6f), 190f, 15f);
            heatTag.Value.enableWordWrapping = true;
            heatTag.Hidden = true;

            // Charge passed and what it has formed, beside the anode.
            electrolysisCard = cards.Add("ElectrolysisCard", "ELECTROLYSIS", new Color(0.05f, 0.05f, 0.12f, 0.9f), electrodes.transform,
                                         new Vector3(0.18f, RodTop - 0.05f, 0f), new Vector2(0f, 0.5f), new Vector2(18f, -86f), 230f, 18f);
            electrolysisCard.Value.enableWordWrapping = true;
            electrolysisCard.AlwaysOpen = true;
            electrolysisCard.Hidden = true;
            electrolysisCard.Under = "TemperatureCard";

            // Labels of the selected reagents: A in the beaker, B in the pouring flask.
            var labelTint = new Color(0.07f, 0.1f, 0.16f, 0.9f);
            labelB = cards.Add("ReagentBLabel", string.Empty, labelTint, pourFlask.transform, new Vector3(0f, 0f, -0.17f),
                               new Vector2(0.5f, 1f), new Vector2(0f, -8f), 280f, 16f);
            labelA = cards.Add("ReagentALabel", string.Empty, labelTint, beakerRoot, new Vector3(0f, 0f, -OuterRadius),
                               new Vector2(0.5f, 1f), new Vector2(0f, -8f), 280f, 16f);
            labelA.Value.enableWordWrapping = labelB.Value.enableWordWrapping = true;   // long names stay inside
            labelA.Beside = "ReagentBLabel";   // the cylinder stands at the left, so its tag stays there
            volumeTag.Under = "TemperatureCard";
            precipitateTag.Under = "VolumeTag";
            heatTag.Under = "VolumeTag";
            framing = BenchFraming.Of(Camera.main);
            if (framing != null)
            {
                framing.Foot = beakerRoot;
                framing.FootPoint = new Vector3(0f, 0f, -OuterRadius);
            }
            LabAtmosphere.SetUp(Camera.main, transform, UnityEngine.Application.isMobilePlatform);
        }

        /// <summary>Bottle-style labels: formula and name, amount and the bottle's concentration.</summary>
        private void RefreshLabels()
        {
            if (labInput == null || labelA == null) return;
            Label(labelA, labInput.CurrentInput.ReagentA, 0);
            Label(labelB, labInput.CurrentInput.ReagentB, 1);
        }

        private void Label(PinnedCards.Card card, string formula, int slot)
        {
            bool has = !string.IsNullOrWhiteSpace(formula);
            card.Hidden = !has;
            if (!has) return;
            string f = formula.Trim();
            string name = labInput.TryGetMaterial(f, out var mat) ? mat.GetDisplayName(0) : string.Empty;
            card.Value.text = $"{ChemText.Formula(f)}  <size=70%><color=#B8C6D8>{name}</color></size>";
            bool hasAmount = labInput.TryGetAmount(slot, out double v, out string unit);
            card.Caption.text = LabelCaption(mat, hasAmount, v, unit);
            if (slot == 1 && pourFlask != null && pourFlask.Overfull)
                card.Caption.text += $"\n<color=#FFBD47>more than the {pourFlask.Scale.CapacityMl:0} mL cylinder holds</color>";
        }

        /// <summary>Second line of a reagent label: the amount and, for a solution, the bottle's concentration.</summary>
        public static string LabelCaption(ChemicalMaterial mat, bool hasAmount, double value, string unit)
        {
            string amount = hasAmount
                ? $"{value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} {unit}" : "no amount";
            return mat != null && mat.stockConcentrationM > 0f ? $"{amount}  ·  {mat.stockLabel}" : amount;
        }

        /// <summary>Puts reagent B in the graduated cylinder, in its real state, colour and measured volume.</summary>
        private void ShowReagentB(string formula)
        {
            if (pourFlask == null || pourFlask.Busy) return;
            VolumeReading volume = TryAmount(1, formula, out var amountB) ? VesselVolume.Of(amountB) : VolumeReading.Unknown("no reagent B");
            string shown = $"{formula}|{volume.Known}|{volume.Ml}";
            if (shown == shownReagentB) return;
            shownReagentB = shown;
            if (string.IsNullOrWhiteSpace(formula) || labInput == null)
            {
                pourFlask.Set(PourFlask.Content.Empty, Color.clear, volume);
                return;
            }

            labInput.TryGetMaterialLook(formula.Trim(), out string state, out string hex);
            bool hasColour = TryParseHex(hex, out var c);
            string s = (state ?? string.Empty).Trim().ToLowerInvariant();
            if (s == "solid" || s == "s")
                pourFlask.Set(PourFlask.Content.Powder, hasColour ? c : PowderColor, volume);
            else if (s == "gas" || s == "g")
                pourFlask.Set(PourFlask.Content.Gas, TryGasLook(formula.Trim(), out var gas) ? gas : new Color(0.9f, 0.92f, 0.95f, 0.06f), volume);
            else
                pourFlask.Set(PourFlask.Content.Liquid, TryCylinderLook(amountB, out var look) ? look
                              : hasColour ? Authored(c, 0.55f) : WaterColor, volume);
        }

        /// <summary>A liquid's colour from the data file; an almost white one stands for a colourless liquid.</summary>
        private static Color Authored(Color c, float alpha)
        {
            float least = Mathf.Min(c.r, Mathf.Min(c.g, c.b)), most = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float seen = Mathf.Max(Mathf.InverseLerp(0.2f, 0.4f, most - least), Mathf.InverseLerp(0.8f, 0.6f, least));
            return Color.Lerp(WaterColor, new Color(c.r, c.g, c.b, alpha), seen);
        }

        /// <summary>What the pour adds to the beaker before the reaction itself takes over.</summary>
        private void AddPouredReagent()
        {
            BeginMixing();
            switch (pourFlask.Holds)
            {
                case PourFlask.Content.Liquid:
                    beakerVolume = mixVolume;
                    liquidTarget = LevelFor(mixVolume, Mathf.Max(liquidLevel + 0.3f, 0.55f));
                    if (!SetContents(Speciation.Unreacted(AmountsInBeaker(true))))
                        liquidTargetColor = Color.Lerp(liquidColor, pourFlask.Colour, liquidLevel > 0.05f ? 0.5f : 1f);
                    break;
                case PourFlask.Content.Powder:
                    solidTarget = Mathf.Max(solidLevel, 0.06f);
                    SetSolid(labInput != null ? labInput.CurrentInput.ReagentB : null, pourFlask.Colour, liquidLevel > 0.02f ? 0f : solidTarget);
                    if (liquidLevel > 0.02f) SetContents(Speciation.Unreacted(AmountsInBeaker(true)));
                    break;
            }
        }

        /// <summary>The pour has reached the beaker: from here its colour spreads until the liquid is even.</summary>
        private void BeginMixing()
        {
            mixed = true;
            RefreshBoilingPoint();
            levelAtPour = liquidLevel;
            bool isLiquid = pourFlask.Holds == PourFlask.Content.Liquid;
            mixing = isLiquid || (pourFlask.Holds == PourFlask.Content.Powder && liquidLevel > 0.02f);
            if (!mixing) return;
            mixRateTime = 0f;
            mixPoint = isLiquid ? pourFlask.Impact : new Vector3(-0.08f, 0f, 0f);
            if (liquidLevel <= 0.02f) liquidColor = pourFlask.Colour;   // poured into an empty beaker
            mixFrom = liquidColor;
            layersFrom = liquidLayers;
        }

        /// <summary>Boiling point and vapour colour of what is in the beaker now.</summary>
        private void RefreshBoilingPoint()
        {
            boilingPoint = BoilingPoint.Unknown("no reagents");
            steamColor = SteamWhite;
            if (labInput == null) labInput = FindObjectOfType<LabInputController>();
            if (labInput == null) return;
            labInput.TryGetMaterial("H2O", out var water);
            var input = labInput.CurrentInput;
            var formulas = mixed ? new[] { input.ReagentA, input.ReagentB, input.ReagentC, input.ReagentD } : new[] { input.ReagentA };
            var liquids = new List<BoilingPoint>();
            for (int slot = 0; slot < formulas.Length; slot++)
            {
                string formula = formulas[slot];
                if (string.IsNullOrWhiteSpace(formula)) continue;
                labInput.TryGetMaterial(formula.Trim(), out var mat);
                var state = SubstanceSpec.ParseState(mat != null ? mat.GetState() : null);
                if (state == MatterState.Liquid || state == MatterState.Aqueous)
                {
                    var bp = BoilingModel.Of(formula, state, mat, water);
                    if (TryAmount(slot, formula, out var amount)) bp.Moles = BoilingModel.MolesIn(bp, VesselVolume.Of(amount).Ml);
                    liquids.Add(bp);
                }
            }
            // No liquid reagent, but the reaction gives a solution or water.
            if (liquids.Count == 0 && mixed && lastReaction != null && (HasProduct(lastReaction, "aq")
                || (lastReaction.products != null && lastReaction.products.Exists(c => c.formula == "H2O" && c.state == "l"))))
                liquids.Add(BoilingModel.Of("H2O", MatterState.Aqueous, water, water));
            boilingPoint = BoilingModel.OfMixture(liquids);
            if (instruments != null) instruments.BoilingPoint = boilingPoint;

            // Only water condenses to a white mist above a beaker; other vapours are nearly invisible
            // unless they are coloured (bromine).
            if (boilingPoint.Known && boilingPoint.Solvent != "H2O")
                steamColor = labInput.TryGetMaterialLook(boilingPoint.Solvent, out _, out string hex) && TryParseHex(hex, out var c)
                    ? new Color(c.r, c.g, c.b, 1.6f) : new Color(1f, 1f, 1f, 0.3f);
        }

        private void SetFlameColor(Color c)
        {
            flameColor = c;
            var col = flame.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.6f), 0f),
                              new GradientColorKey(c, 0.35f),
                              new GradientColorKey(Color.Lerp(c, new Color(0.6f, 0.15f, 0.05f), 0.5f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.1f),
                              new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        private ParticleSystem CreateEmitter(string name, Vector3 position, float radius, Material mat)
            => CreateEmitter(transform, name, position, radius, mat);

        /// <summary>An upward cone emitter (world space, nothing emitted until its rate is set).</summary>
        public static ParticleSystem CreateEmitter(Transform parent, string name, Vector3 position, float radius, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // cone +Z → world up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.5f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 4f;
            shape.radius = radius;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;

            ps.Play();
            return ps;
        }

        private static void GrowAndFade(ParticleSystem ps, float growTo)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, growTo));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
        }

        // ── Event handlers ─────────────────────────────────────────────

        // Picking a new reagent sets up a new experiment: the beaker shows the new reagent.
        private void OnMaterialPreview(MaterialPreviewChangedEvent e)
        {
            previewState = e.State;
            previewHex = e.ColorHex;
            experimentSignature = ExperimentSignature();
            PrepareFreshBeaker();
            if (instruments != null) instruments.BeginExperiment(e.Formula);   // new reagent A: new experiment
        }

        private string previewState = "liquid", previewHex = string.Empty;

        /// <summary>A clean beaker holding only reagent A, as at the start of every experiment.</summary>
        private void PrepareFreshBeaker()
        {
            explosionShown = false;
            UpdateVesselMode();
            reacting = false;
            precipitateOn = flameOn = glowOn = vapor = smokeOn = foamOn = false;
            effervescence = 0;
            reactionDeltaC = 0f;
            heatHeld = false;
            mixing = mixed = false;
            reactantLayer = excessLayer = 0f;
            levelAtPour = -1f;
            precipitate = null;
            settling = default;
            crystalRain = 0f;
            foreach (var ps in new[] { flakes, bubbles, simmerBubbles, vapourBubbles, colouredGas })
            {
                if (ps == null) continue;
                SetRate(ps, 0f);   // or this frame still emits a few at the old rate
                ps.Clear();
            }
            RefreshBoilingPoint();
            SetPlating(0f);
            FitBeakerToMix();
            beakerVolume = VolumeOfReagentA();
            SetIdle(previewState, previewHex);
            // The mix's results have already arrived; they are shown when the pour reaches the beaker.
            if (instruments != null) instruments.HideReaction();

            // A clean beaker right away: nothing from the previous experiment fades out slowly.
            solidLevel = solidTarget;
            liquidLevel = liquidTarget;
            foamLevel = foamTarget = 0f;
            solidColor = solidTargetColor;
            liquidColor = liquidTargetColor;
            liquidLayers = targetLayers;
        }

        /// <summary>Beaker before mixing: powder for solids, liquid for liquids/solutions, empty for gases.</summary>
        private void SetIdle(string state, string colorHex)
        {
            string s = (state ?? string.Empty).Trim().ToLowerInvariant();
            bool hasColor = TryParseHex(colorHex, out var c);
            foamTarget = 0f;
            string formula = labInput != null ? labInput.CurrentInput.ReagentA : null;
            idleGas = null;
            SetContents(null);
            SetSolid(null, PowderColor);

            if (s == "solid" || s == "s")
            {
                solidTarget = 0.05f;   // a thin layer of powder (its height is illustrative, not a volume)
                liquidTarget = 0f;
                SetSolid(formula, hasColor ? new Color(c.r, c.g, c.b, 1f) : PowderColor, solidTarget);
            }
            else if (s == "gas" || s == "g")
            {
                solidTarget = 0f;
                liquidTarget = 0f;
                idleGas = formula?.Trim();
            }
            else
            {
                solidTarget = 0f;
                liquidTarget = LevelFor(beakerVolume, 0.55f);
                if (!SetContents(Speciation.Unreacted(AmountsInBeaker(false))))
                    liquidTargetColor = hasColor ? Authored(c, 0.55f) : WaterColor;
            }
        }

        // ── Volume ─────────────────────────────────────────────────────

        // Text is rebuilt only when the volume (or whether there is liquid) changes.
        private VolumeReading tagVolume;
        private bool tagLiquid, tagValid;

        private void UpdateVolumeTag()
        {
            if (volumeTag == null) return;
            bool liquidShown = liquidLevel > 0.004f || liquidTarget > 0.004f;
            bool changed = !tagValid || liquidShown != tagLiquid || beakerVolume.Known != tagVolume.Known
                        || beakerVolume.Basis != tagVolume.Basis
                        || (beakerVolume.Known && beakerVolume.Ml != tagVolume.Ml);
            if (changed)
            {
                tagValid = true;
                tagLiquid = liquidShown;
                tagVolume = beakerVolume;
                var text = VolumeTagText(liquidShown);
                volumeTag.Hidden = text == null;
                if (text != null)
                {
                    volumeTag.Value.text = text[0];
                    volumeTag.Caption.text = text[1];
                }
            }
            if (!volumeTag.Hidden)
                volumeTag.LocalPoint = new Vector3(OuterRadius, LiquidBottom + liquidLevel * MaxFill, 0f);
        }

        /// <summary>The amount of reagent slot 0–3 as the engine receives it (same data, same helper).</summary>
        private bool TryAmount(int slot, string formula, out ReagentAmountInput amount)
        {
            amount = default;
            if (labInput == null || string.IsNullOrWhiteSpace(formula)) return false;
            labInput.TryGetMaterial(formula.Trim(), out var mat);
            labInput.TryGetAmount(slot, out double value, out string unit);
            amount = LabInputController.AmountInputFor(formula.Trim(), mat, value, unit);
            return true;
        }

        private GameObject printedScale;
        /// <summary>Capacity of the beaker in use (screenshot checks).</summary>
        public double BeakerMl => beakerScale != null ? beakerScale.CapacityMl : 0;

        // The printed volume scale, on the side facing the camera. Beaker marks are approximate.
        // Every size is drawn equally tall, so the bench around it stays the same.
        private void UseBeaker(GraduatedScale scale)
        {
            beakerScale = scale;
            if (printedScale != null)
            {
                printedScale.SetActive(false);   // Destroy waits for the end of the frame
                Destroy(printedScale);
            }
            printedScale = GlasswareScale.Build(beakerRoot, scale, new GlasswareScale.Style
            {
                Radius = OuterRadius, ZeroY = LiquidBottom, CentreDegrees = -22f,
                MinorLength = 0.07f, MajorLength = 0.12f, MinorThickness = 0.006f, MajorThickness = 0.009f,
                FontSize = 0.6f, UnitText = "mL (approx.)"
            });
        }

        /// <summary>Takes the smallest beaker for this volume, or only a larger one while an experiment runs.</summary>
        private void FitBeaker(double ml, bool onlyLarger = false)
        {
            var fitting = GraduatedScale.BeakerFor(ml, BeakerMarkHeight);
            if (beakerScale != null && (fitting.CapacityMl == beakerScale.CapacityMl || onlyLarger && fitting.CapacityMl < beakerScale.CapacityMl)) return;
            UseBeaker(fitting);
        }

        /// <summary>The beaker is chosen before mixing, so that everything the student has set out fits into it.</summary>
        private void FitBeakerToMix()
        {
            var all = VolumeOfMix();
            var first = VolumeOfReagentA();
            FitBeaker(all.Known ? all.Ml : first.Known ? first.Ml : 0);
        }

        /// <summary>Volume of reagent A alone (the beaker before mixing).</summary>
        private VolumeReading VolumeOfReagentA()
        {
            if (labInput == null) labInput = FindObjectOfType<LabInputController>();
            return labInput != null && TryAmount(0, labInput.CurrentInput.ReagentA, out var a)
                ? VesselVolume.Of(a) : VolumeReading.Unknown("no reagent A");
        }

        /// <summary>Volume of everything in the mix (volumes taken as additive).</summary>
        private VolumeReading VolumeOfMix()
        {
            if (labInput == null) labInput = FindObjectOfType<LabInputController>();
            if (labInput == null) return VolumeReading.Unknown("no reagents");
            var input = labInput.CurrentInput;
            var formulas = new[] { input.ReagentA, input.ReagentB, input.ReagentC, input.ReagentD };
            var amounts = new List<ReagentAmountInput>();
            for (int i = 0; i < formulas.Length; i++)
                if (TryAmount(i, formulas[i], out var a)) amounts.Add(a);
            return VesselVolume.Total(amounts);
        }

        /// <summary>Liquid height (fraction of MaxFill) for a volume; the fallback when it is not known.</summary>
        private float LevelFor(VolumeReading v, float fallback)
        {
            if (!v.Known || beakerScale == null) return fallback;
            return Mathf.Clamp01((float)(beakerScale.HeightOf(v.Ml) / MaxFill));
        }

        private double BrimMl => beakerScale != null ? beakerScale.CapacityMl * MaxFill / beakerScale.CapacityHeight : double.NaN;

        /// <summary>Text of the volume tag for the beaker's liquid, or null to hide it.</summary>
        private string[] VolumeTagText(bool liquidShown)
        {
            if (!liquidShown) return null;
            if (!beakerVolume.Known)
                return new[] { "? mL", "level not to scale: " + beakerVolume.Basis };
            if (beakerVolume.Ml <= 0) return null;
            string ml = beakerVolume.Ml.ToString(beakerVolume.Ml >= 10 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture);
            string caption = beakerVolume.Basis;
            if (beakerVolume.Ml > BrimMl) caption = $"more than the beaker holds (≈ {BrimMl:0} mL)";
            else if (beakerScale.Exceeds(beakerVolume.Ml)) caption += $" · above the {beakerScale.CapacityMl:0} mL mark";
            return new[] { $"{ml} mL", caption };
        }

        private void OnEnvironment(EnvironmentChangedEvent e)
        {
            benchTemperatureC = e.Temperature;
            stirring = e.Stirring;
            if (hotPlate != null) hotPlate.TargetC = e.Temperature;
        }

        private void OnEnvironmentFx(EnvironmentFxChangedEvent e)
        {
            envSteamRate = e.SteamEmissionRate;
            stirSpin = e.ShowVortex ? e.VortexSpinSpeed : 0f;
        }

        private void OnReactionEvaluated(ReactionEvaluatedEvent e)
        {
            lastReaction = e.Input.reaction;
            calculatedDeltaC = float.NaN;   // StoichiometryEvaluatedEvent follows with this mix's value
            mixAmounts = null;
            mixVolume = VolumeOfMix();
            if (mixVolume.Known) FitBeaker(mixVolume.Ml, onlyLarger: true);
            experimentSignature = ExperimentSignature();
        }

        // Heating lab: the bench shows the model's state — liquid left, ice, boiling, vapour.
        private bool heatingShown, heatingBoiling;
        private float heatingTempC;
        private static readonly Color IceColor = new Color(0.86f, 0.93f, 1f, 0.95f);

        private void OnHeating(HeatingUpdatedEvent e)
        {
            if (!e.Active || !e.Supported)
            {
                if (!heatingShown) return;
                ServiceLocator.Get<AudioService>()?.PlaySFX(AudioLibrary.LabHeatOff);
                heatingShown = heatingBoiling = false;
                if (hotPlate != null) hotPlate.TargetC = benchTemperatureC;
                if (!reacting && (pourFlask == null || !pourFlask.Busy))
                {
                    FitBeakerToMix();
                    beakerVolume = VolumeOfReagentA();
                    foamTarget = 0f;
                    SetIdle(previewState, previewHex);
                }
                return;
            }
            if (!heatingShown && !reacting && (pourFlask == null || !pourFlask.Busy))
                PrepareFreshBeaker();   // heating starts from reagent A alone, not from an earlier mixture
            if (!heatingShown)
                ServiceLocator.Get<AudioService>()?.PlaySFX(AudioLibrary.LabHeatOn);
            heatingShown = true;
            heatingTempC = (float)e.TemperatureC;
            heatingBoiling = e.Phase == SamplePhase.Boiling;
            // Boiling audio is driven by the current physical phase in UpdateStateAudio().
            // The plate's ring shows only that the heater is on (its surface temperature is not modelled).
            if (hotPlate != null) hotPlate.TargetC = e.HeaterOn ? 150f : benchTemperatureC;

            if (!double.IsNaN(e.LiquidMl)) FitBeaker(e.LiquidMl + System.Math.Max(0, e.SolidMl), onlyLarger: true);
            beakerVolume = double.IsNaN(e.LiquidMl)
                ? VolumeReading.Unknown("no density")
                : VolumeReading.Of(e.LiquidMl, e.Phase == SamplePhase.Empty ? "all boiled away" : "liquid left (heating model)");
            liquidTarget = e.LiquidMl > 0 ? LevelFor(beakerVolume, 0f) : 0f;
            // Ice floats on its melt water; on its own it sits on the bottom. Its height follows its volume.
            float ice = e.SolidMl > 0 && beakerScale != null ? Mathf.Clamp01((float)(beakerScale.HeightOf(e.SolidMl) / MaxFill)) : 0f;
            bool floating = e.LiquidMl > 0.5;
            solidTarget = floating ? 0f : ice;
            foamTarget = floating ? ice : 0f;
            if (ice > 0f) SetSolid(null, IceColor);
        }

        // Titration: the beaker fills with the added titrant and takes the indicator's colour.
        private bool titrationShown;

        private void OnTitration(TitrationUpdatedEvent e)
        {
            if (!e.Active || !e.Supported)
            {
                if (!titrationShown) return;
                titrationShown = false;
                if (!reacting && (pourFlask == null || !pourFlask.Busy))
                {
                    FitBeakerToMix();
                    beakerVolume = VolumeOfReagentA();
                    SetIdle(previewState, previewHex);
                }
                return;
            }
            titrationShown = true;
            SetIdle(previewState, previewHex);
            // Room for twice the volume at the equivalence point, as in the glass a chemist would take.
            double room = e.EquivalenceMl > 0 && e.EquivalenceMl < 2500 ? 2 * e.EquivalenceMl : 0;
            FitBeaker(e.AnalyteMl + System.Math.Max(room, e.Point.AddedMl), onlyLarger: true);
            beakerVolume = VolumeReading.Of(e.AnalyteMl + e.Point.AddedMl,
                $"{e.AnalyteMl:0.##} mL + {e.Point.AddedMl:0.##} mL added (additive)");
            liquidTarget = LevelFor(beakerVolume, 0.55f);
            if (e.Indicator >= 0 && e.Indicator < ChemLabSimV3.Engine.Chemistry.Indicators.All.Length)
            {
                var c = ChemLabSimV3.Engine.Chemistry.Indicators.ColourAt(ChemLabSimV3.Engine.Chemistry.Indicators.All[e.Indicator], e.Point.Ph);
                if (c != null)
                {
                    SetContents(null);   // the indicator's colour, not that of the ions
                    liquidTargetColor = Authored(new Color(c[0], c[1], c[2]), c[3]);
                }
            }
        }
        private void OnReactionNotFound(ReactionNotFoundEvent e)
        {
            lastReaction = null;
            calculatedDeltaC = float.NaN;
            mixAmounts = null;
            mixVolume = VolumeOfMix();
            if (mixVolume.Known) FitBeaker(mixVolume.Ml, onlyLarger: true);   // the liquids still mix; without this the last experiment's volume stayed
        }

        private void OnStoichiometry(StoichiometryEvaluatedEvent e)
        {
            calculatedDeltaC = (float)LabInstruments.RiseAfterMix(e, benchTemperatureC, out _);
            mixAmounts = e;
        }

        private void OnFx(FxTriggeredEvent e)
        {
            pendingFx = e.State;
            fxPending = true;
        }

        private void ApplyFx(FxState fx, ReactionEntry reaction)
        {
            if (instruments != null) instruments.RevealReaction();
            if (fx.StopAll)
            {
                effervescence = 0;
                vapor = smokeOn = glowOn = foamOn = precipitateOn = flameOn = false;
                reactionDeltaC = 0f;
                foamTarget = 0f;
            }
            if (!fx.PlaySuccess)
            {
                reacting = false;
                return;
            }

            AddMixtureFx(ref fx);
            reacting = true;
            reactionTime = 0f;
            passedCoulombs = passedSeconds = 0;
            shownCoulombs = -1;
            electrolysisState = default;

            Phase phase = PhaseOf(reaction);
            electrolysis = ElectricityCondition.IsElectrolysis(reaction);
            plating = electrolysis && fx.PlaySuccess && TryParseHex(fx.PrecipitateColorHex, out platingColor);
            if (!plating) SetPlating(0f);
            SplitElectrodeGas(reaction);
            precipitate = null;
            settling = default;
            Color target = Color.clear;
            bool hasColour = fx.PlayColorChange && TryParseHex(fx.ColorChangeHex, out target);

            if (phase == Phase.Solution)
            {
                // The products end up as a solution in the beaker; its volume is the mix's.
                beakerVolume = mixVolume;
                liquidTarget = LevelFor(mixVolume, Mathf.Max(liquidLevel, 0.6f));
                // A solid reactant is used up gradually; what is in excess stays on the bottom.
                reactantLayer = Mathf.Max(solidLevel, solidTarget);
                excessLayer = reactantLayer * LeftOverSolidShare();
                solidTarget = reactantLayer;
                solidFull = 0f;
                if (!SetContentsAfter(reaction))
                    liquidTargetColor = hasColour ? Authored(target, 0.6f) : WaterColor;
            }
            else
            {
                // Solids and gases only: no liquid. A solid product replaces the solid reactant
                // (grey Mg → white MgO); with gaseous products only, the solid is used up.
                // A dry reaction starts in a clean, dry vessel.
                reactantLayer = excessLayer = 0f;
                SetContents(null);
                liquidTarget = phase == Phase.Molten ? 0.16f : 0f;
                beakerVolume = VolumeReading.Of(0, "no liquid");   // a melt is not a measured volume
                foamLevel = 0f;
                mixing = false;
                if (phase == Phase.Molten) liquidTargetColor = liquidColor = MoltenColor;
                else liquidLevel = 0f;
                bool solidProduct = HasProduct(reaction, "s");
                solidTarget = solidProduct ? Mathf.Max(solidLevel, 0.08f) : 0f;
                if (solidProduct)
                    SetSolid(FirstSolid(reaction), TryParseHex(fx.PrecipitateColorHex, out var p0) ? new Color(p0.r, p0.g, p0.b, 1f)
                                     : hasColour ? new Color(target.r, target.g, target.b, 1f)
                                     : PowderColor, solidTarget);
                else SetSolid(null, solidTargetColor);
            }

            bool wasFlameOn = flameOn;
            flameOn = phase != Phase.Solution && Burns(reaction, fx);
            if (flameOn && !wasFlameOn)
                ServiceLocator.Get<AudioService>()?.PlaySFX(AudioLibrary.LabFireIgnite, 0.65f);
            if (flameOn) SetFlameColor(FlameColour(reaction));

            precipitateOn = fx.PlayPrecipitate && phase == Phase.Solution;
            if (precipitateOn)
            {
                precipitate = PrecipitateAt(reaction, BeakerTemperatureC);
                SetSolid(precipitate.Formula, TryParseHex(fx.PrecipitateColorHex, out var p) ? new Color(p.r, p.g, p.b, 1f) : PowderColor);
                solidColor = solidTargetColor;
                SetUpFlakes(precipitate.Habit);
            }
            mixed = true;
            RefreshBoilingPoint();

            effervescence = fx.EffervescenceLevel > 0 ? fx.EffervescenceLevel : (fx.PlayGas ? 1 : 0);
            foamOn = fx.PlayFoam;
            foamTarget = foamOn ? 0.25f : 0f;
            vapor = fx.PlayVapor;
            smokeOn = fx.PlaySmoke;
            glowOn = fx.PlayGlow || phase == Phase.Molten;
            reactionDeltaC = fx.TemperatureDelta;
            if (reactionDeltaC <= -8f) frost = 1f;

            // A change calculated from the student's amounts replaces the record's estimate.
            heatHeld = fx.PlaySuccess && !float.IsNaN(calculatedDeltaC);
            if (heatHeld)
            {
                reactionDeltaC = calculatedDeltaC;
                glowOn = false;
            }

            if (fx.PlaySparks)
                sparks.Emit(90);

            // Continuous flame / effervescence sounds are synchronized to the live state below.
            // Precipitation itself is effectively silent at this scale; do not invent a sound for it.
        }

        // ── Per-frame update ───────────────────────────────────────────

        private void Update()
        {
            if (fxPending)
            {
                fxPending = false;
                var fx = pendingFx;
                var reaction = lastReaction;
                // Every Mix starts from a clean beaker with reagent A; reagent B is poured in and
                // the reaction starts as the stream reaches the beaker.
                if (pourFlask != null && pourFlask.Holds != PourFlask.Content.Empty && !pourFlask.Busy)
                {
                    ServiceLocator.Get<AudioService>()?.PlaySFX(AudioLibrary.LabPour);
                    PrepareFreshBeaker();
                    pourFlask.Pour(() => { AddPouredReagent(); ApplyFx(fx, reaction); }, null);
                }
                else
                    ApplyFx(fx, reaction);
            }

            // Room for the taller of the two reagent tags under the glassware, with the gaps around it.
            if (framing != null && cards != null)
            {
                float tag = Mathf.Max(cards.ShareOfHeight(labelA), cards.ShareOfHeight(labelB));
                framing.FootRoom = tag > 0f ? tag + 0.03f : 0f;
                framing.HeadPoint = titrationShown ? LabTestRigs.BuretteTop : new Vector3(0f, Height, OuterRadius);
                cards.Shown = !framing.FixedZoom;   // the burn bench has cards of its own
                labelB.Covered = pourFlask != null && pourFlask.Busy;   // its tag would cross the readings
            }

            float dt = Time.deltaTime;
            if (reacting) reactionTime += dt;

            // Reaction heat fades back toward the bench temperature over ~20 s; a calculated change
            // is held, as the thermometer holds it (its model has no heat loss).
            float heatFade = reacting ? (heatHeld ? 1f : Mathf.Exp(-reactionTime / 20f)) : 0f;
            float temperatureC = heatingShown ? heatingTempC : benchTemperatureC + reactionDeltaC * heatFade;
            bool inLiquid = liquidLevel > 0.02f;
            if (instruments != null) instruments.InLiquid = inLiquid;
            // The plate's setting still decides how hard it boils (boilLook), not how hot the liquid gets.
            float plateDrivenC = temperatureC;
            if (inLiquid && !heatingShown) temperatureC = (float)BoilingModel.LiquidTemperatureC(boilingPoint, temperatureC);
            BeakerTemperatureC = temperatureC;

            boilLook = BoilingModel.Look(boilingPoint, plateDrivenC);
            if (heatingShown) boilLook.Boil = heatingBoiling ? 0.8 : 0;   // the heating model knows its own phase
            UpdateStateAudio();
            BoilAway(dt);
            RefreshLiquidColour(temperatureC);
            TintWithIndicator(temperatureC);
            RefreshPrecipitate(temperatureC, dt);
            UpdateHeatedSolid(temperatureC, dt);

            // Precipitate: the liquid clouds up first, then clears from the top as the solid settles.
            if (precipitateOn && precipitate != null)
            {
                settling = PrecipitateModel.Settling(precipitate.Habit, reactionTime);
                solidTarget = LayerLevel(precipitate) * (float)settling.Settled;
            }
            else if (reactantLayer > 0f) solidTarget = 0f;
            if (reacting && reactantLayer > 0f)
                solidTarget += excessLayer + (reactantLayer - excessLayer) * Mathf.Exp(-reactionTime / ConsumeS);
            if (foamOn && reactionTime > 7f) foamTarget = 0.06f;

            // A solid that is being used up has its own time curve: follow it without a second delay.
            solidLevel  = Approach(solidLevel, solidTarget, reacting && reactantLayer > 0f ? 5f : 0.6f, dt);
            // While the stream runs, the level follows the volume that has arrived.
            bool filling = levelAtPour >= 0f && pourFlask != null && pourFlask.Holds == PourFlask.Content.Liquid && pourFlask.PouredFraction < 1f;
            if (filling) liquidLevel = Mathf.Lerp(levelAtPour, liquidTarget, pourFlask.PouredFraction);
            else
            {
                levelAtPour = -1f;
                liquidLevel = Approach(liquidLevel, liquidTarget, 1.2f, dt);
            }
            foamLevel   = Approach(foamLevel, foamTarget, 1.5f, dt);
            UpdateMixing(temperatureC, dt);
            solidColor  = Color.Lerp(solidColor, solidTargetColor, 1f - Mathf.Exp(-dt * 2f));
            // Condensation on a cold beaker: held with a calculated cooling (full at −8 K), else it clears.
            frost       = heatHeld && reactionDeltaC < 0f ? Mathf.Clamp01(-reactionDeltaC / 8f) : Mathf.Max(0f, frost - dt / 25f);

            UpdateLiquid(temperatureC);
            UpdateSediment();
            UpdateVolumeTag();
            UpdatePrecipitateTag();
            UpdateCameraFraming(Time.unscaledDeltaTime);
            UpdateParticles(temperatureC);
            UpdateGlassAndGlow(temperatureC, heatFade);
        }

        // ── Audio follows physical state, never a generic success/fail cue ─────────

        private void UpdateStateAudio()
        {
            var audio = ServiceLocator.Get<AudioService>();
            if (audio == null) return;

            bool boiling = boilLook.Boil > 0.08 && liquidLevel > 0.02f;
            bool simmering = !boiling && boilLook.Simmer > 0.08 && liquidLevel > 0.02f;
            if (boiling)
            {
                audio.PlayLoop(AudioLibrary.LabBoilingLoop, Mathf.Lerp(0.12f, 0.34f, (float)boilLook.Boil));
                audio.StopLoop(AudioLibrary.LabSimmerLoop);
            }
            else if (simmering)
            {
                audio.PlayLoop(AudioLibrary.LabSimmerLoop, Mathf.Lerp(0.06f, 0.18f, (float)boilLook.Simmer));
                audio.StopLoop(AudioLibrary.LabBoilingLoop);
            }
            else
            {
                audio.StopLoop(AudioLibrary.LabBoilingLoop);
                audio.StopLoop(AudioLibrary.LabSimmerLoop);
            }

            bool burning = flameOn && reacting && reactionTime < 8f;
            if (burning) audio.PlayLoop(AudioLibrary.LabFireLoop, 0.24f);
            else audio.StopLoop(AudioLibrary.LabFireLoop);

            bool fizzing = reacting && reactionTime < 10f && effervescence > 0;
            bool electrolysing = electrolysis && currentOn && reacting && !electrolysisState.Finished;
            if (fizzing || electrolysing)
            {
                float intensity = fizzing ? effervescence / 3f : 0.35f;
                audio.PlayLoop(AudioLibrary.LabRecordedFizz, Mathf.Lerp(0.07f, 0.22f, intensity));
            }
            else audio.StopLoop(AudioLibrary.LabRecordedFizz);

            bool stirringNow = reacting && reactionTime < 10f && stirring > 0.15f;
            if (stirringNow) audio.PlayLoop(AudioLibrary.LabStir, Mathf.Lerp(0.04f, 0.14f, stirring));
            else audio.StopLoop(AudioLibrary.LabStir);

            bool releasingVapour = reacting && vapor && reactionTime < 10f;
            if (releasingVapour) audio.PlayLoop(AudioLibrary.LabGasRelease, 0.09f);
            else audio.StopLoop(AudioLibrary.LabGasRelease);
        }

        // ── Mixing, precipitate, boiling away ──────────────────────────

        private void UpdateMixing(float temperatureC, float dt)
        {
            bool landing = pourFlask != null && pourFlask.StreamLanding;
            rippleStrength = landing ? 1f : Mathf.MoveTowards(rippleStrength, 0f, dt / 0.9f);
            if (landing) mixPoint = pourFlask.Impact;

            if (!mixing)
            {
                liquidColor = Color.Lerp(liquidColor, liquidTargetColor, 1f - Mathf.Exp(-dt * 1.4f));
                liquidLayers = Mathf.Lerp(liquidLayers, targetLayers, 1f - Mathf.Exp(-dt * 1.4f));
                return;
            }
            mixRateTime += dt * (float)MixingModel.RatePerS(stirring, temperatureC);
            liquidColor = Color.Lerp(mixFrom, liquidTargetColor, (float)MixingModel.Uniformity(mixRateTime));
            liquidLayers = Mathf.Lerp(layersFrom, targetLayers, (float)MixingModel.Uniformity(mixRateTime));
            if (mixRateTime > 5.3f) mixing = false;   // 99.5 % even
        }

        /// <summary>Share of the solid reactants (by amount) that the reaction leaves over, 0..1.</summary>
        private float LeftOverSolidShare()
        {
            if (!mixAmounts.HasValue || !mixAmounts.Value.Complete) return 0f;
            if (Mixture != null) return (float)Mixture.SolidShareLeft;
            var stoichiometry = mixAmounts.Value.Evaluation?.Stoichiometry;
            if (stoichiometry == null || !stoichiometry.Success || lastReaction == null) return 0f;
            double available = 0, left = 0;
            for (int i = 0; i < stoichiometry.Reactants.Count && i < lastReaction.reactants.Count; i++)
            {
                if (lastReaction.reactants[i].state != "s") continue;
                available += stoichiometry.Reactants[i].AvailableMol;
                // An excess of a soluble salt (baking soda) dissolves; metals and the like stay on the bottom.
                if (!PrecipitateModel.SolubleByRule(lastReaction.reactants[i].formula))
                    left += stoichiometry.Reactants[i].LeftOverMol;
            }
            return available > 0 ? Mathf.Clamp01((float)(left / available)) : 0f;
        }

        /// <summary>Settled layer as a fraction of MaxFill: its volume on the beaker's scale, thick enough to see.</summary>
        private float LayerLevel(PrecipitateResult p)
        {
            if (p.NothingForms) return 0f;
            float level = p.Known && beakerScale != null ? (float)(beakerScale.HeightOf(p.LayerMl) / MaxFill) : 0.05f;
            return Mathf.Clamp(level, 0.012f, Mathf.Max(0.012f, liquidTarget * 0.6f));
        }

        /// <summary>How cloudy the whole precipitate makes the liquid, 0..1 (light lost grows with g/mL).</summary>
        private float CloudStrength()
        {
            if (!precipitateOn || precipitate == null) return 0f;
            if (precipitate.DissolvedAgain)     // comes down where the liquids meet, and is gone once they are mixed
                return beakerVolume.HasLiquid ? (1f - Mathf.Exp(-(float)(precipitate.FormedG / beakerVolume.Ml) / 0.0015f)) * Mathf.Exp(-Mathf.Max(0f, reactionTime - 1.5f) / 1.2f) : 0f;
            if (precipitate.NothingForms) return 0f;
            if (!precipitate.Known || !beakerVolume.HasLiquid) return 0.85f;
            return 1f - Mathf.Exp(-(float)(precipitate.SolidG / beakerVolume.Ml) / 0.0015f);
        }

        private void SetUpFlakes(PrecipitateHabit habit)
        {
            var main = flakes.main;
            var c = solidTargetColor;
            bool gel = habit == PrecipitateHabit.Gelatinous, curd = habit == PrecipitateHabit.Curdy;
            main.startSize = gel ? new ParticleSystem.MinMaxCurve(0.010f, 0.024f)
                           : curd ? new ParticleSystem.MinMaxCurve(0.014f, 0.03f)
                           : new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            main.startColor = new Color(c.r, c.g, c.b, gel ? 0.55f : curd ? 0.7f : 0.95f);
        }

        private void UpdateSediment()
        {
            float strength = CloudStrength();
            float liquidHeight = liquidLevel * MaxFill, layer = solidLevel * MaxFill;
            bool layerShown = liquidHeight > 0.02f && layer > 0.002f;
            sediment.gameObject.SetActive(layerShown);
            if (layerShown)
            {
                sediment.localScale = new Vector3(1f, layer, 1f);
                sedimentMat.SetColor("_BaseColor", solidColor);
                sedimentMat.SetColor("_Color", solidColor);
            }

            bool raining = crystalRain > 0f;   // crystals coming back out of a cooling solution
            float cloudHeight = (liquidHeight - layer) * (raining ? 1f : (float)settling.CloudTop);
            if (strength <= 0f || (settling.Suspended < 0.03 && !raining) || cloudHeight < 0.02f || reactionTime < 0.3f)
            {
                SetRate(flakes, 0f);
                return;
            }
            flakeFloor.position = liquid.position + Vector3.up * layer;
            flakes.transform.position = liquid.position + Vector3.up * (layer + cloudHeight * 0.5f);
            var shape = flakes.shape;
            shape.scale = new Vector3(InnerRadius * 1.3f, InnerRadius * 1.3f, cloudHeight);
            float settle = (float)PrecipitateModel.SettlingS(precipitate.Habit);
            float speed = liquidHeight / settle;
            var velocity = flakes.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0f;
            velocity.y = -speed;
            velocity.z = 0f;
            var main = flakes.main;
            main.startLifetime = cloudHeight / speed + 0.2f;
            SetRate(flakes, 450f * strength / Mathf.Max(1f, cloudHeight / speed));
        }

        private void UpdatePrecipitateTag()
        {
            if (precipitateTag == null) return;
            bool show = precipitateOn && precipitate != null && precipitate.Known && reactionTime > PrecipitateModel.FormationS;
            precipitateTag.Hidden = !show;
            if (!show) { precipitateTagKey = null; return; }
            precipitateTag.LocalPoint = new Vector3(OuterRadius, LiquidBottom + solidLevel * MaxFill, 0f);
            bool settled = settling.Settled > 0.98;
            string key = $"{precipitate.Formula}|{precipitate.SolidG}|{settled}";
            if (key == precipitateTagKey) return;
            precipitateTagKey = key;
            PrecipitateTagText(precipitate, settled, out string value, out string caption);
            precipitateTag.Value.text = value;
            precipitateTag.Caption.text = caption;
        }

        /// <summary>What the card next to the layer says.</summary>
        public static void PrecipitateTagText(PrecipitateResult p, bool settled, out string value, out string caption)
        {
            string formula = ChemText.Formula(p.Formula);
            if (p.DissolvedAgain)
            {
                value = $"{formula} dissolved again";
                caption = $"{Mass(p.FormedG)} came down first; the excess took it up again";
                return;
            }
            if (p.NothingForms)
            {
                value = $"no {formula} solid";
                caption = $"too dilute: below its solubility product, all {Mass(p.DissolvedG)} stays dissolved";
                return;
            }
            value = $"{Mass(p.SolidG)} {(p.Names == null ? formula : string.Join(" + ", System.Array.ConvertAll(p.Names.Split(new[] { " + " }, System.StringSplitOptions.None), ChemText.Formula)))}";
            caption = settled ? "precipitate, settled" : "precipitate, settling";
            if (p.DissolvedG > 0.01 * p.FormedG) caption += $"\n{Mass(p.DissolvedG)} stays dissolved (from Ksp)";
        }

        private static string Mass(double grams)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            return grams >= 0.1 ? grams.ToString("0.00", c) + " g" : (grams * 1000).ToString(grams >= 0.01 ? "0" : "0.#", c) + " mg";
        }

        /// <summary>A hot plate above the boiling point boils the liquid away (its latent heat sets the rate).</summary>
        private void BoilAway(float dt)
        {
            bool still = pourFlask == null || !pourFlask.Busy;
            if (heatingShown || titrationShown || !still || !beakerVolume.HasLiquid || boilLook.Boil <= 0)
            {
                boiledOffMl = 0;
                return;
            }
            boiledOffMl += BoilingModel.BoiledOffMl(boilingPoint, benchTemperatureC, dt);
            if (boiledOffMl < 0.25) return;   // the tag is rebuilt in steps, not every frame
            if (beakerVolume.Basis != BoilingBasis) boilStartMl = beakerVolume.Ml;
            // The dry residue is not modelled, so boiling is shown down to a fifth of the volume.
            double left = System.Math.Max(0.2 * boilStartMl, beakerVolume.Ml - boiledOffMl);
            boiledOffMl = 0;
            beakerVolume = VolumeReading.Of(left, BoilingBasis);
            ConcentrateContents(left);
            liquidTarget = LevelFor(beakerVolume, liquidTarget);
        }

        private void UpdateLiquid(float temperatureC)
        {
            // With liquid present its surface is the volume line: a precipitate settles inside the
            // liquid (its own volume is not modelled), it does not lift the surface.
            bool hasLiquid = liquidLevel > 0.004f;
            float liquidBand = hasLiquid ? Mathf.Max(0f, liquidLevel - solidLevel) : 0f;
            float body = hasLiquid ? Mathf.Max(liquidLevel, solidLevel) : solidLevel;
            float total = Mathf.Clamp(body + foamLevel, 0f, 1f);
            float meshHeight = Mathf.Max(0.0005f, total * MaxFill);
            liquid.localScale = new Vector3(1f, meshHeight, 1f);
            liquid.gameObject.SetActive(total > 0.004f);

            var shownLiquid = Color.Lerp(liquidColor, new Color(solidColor.r, solidColor.g, solidColor.b, 0.85f),
                                         CloudStrength() * (float)settling.Suspended * 0.8f);
            if (meniscus != null)
            {
                meniscus.gameObject.SetActive(hasLiquid);
                if (hasLiquid)
                {
                    meniscus.localPosition = new Vector3(0f, LiquidBottom + body * MaxFill, 0f);
                    meniscusMat.SetColor("_BaseColor", new Color(Mathf.Lerp(shownLiquid.r, 1f, 0.55f), Mathf.Lerp(shownLiquid.g, 1f, 0.55f),
                                                                 Mathf.Lerp(shownLiquid.b, 1f, 0.55f), 0.55f * (1f - 0.8f * (float)boilLook.Boil)));
                }
            }

            if (!liquidShaderOk)
            {
                liquidMat.SetColor("_BaseColor", total > 0f ? shownLiquid : Color.clear);
                return;
            }

            // Band heights are fractions of the column; foam gets a small margin above the top
            // so the cap is never cut by the shader's soft top edge.
            float inv = total > 0f ? 1f / total : 0f;
            liquidMat.SetFloat("_RoomLight", Mathf.Lerp(0.3f, 0.82f, room.Level));   // light from the room behind it, so it never outshines the room
            liquidMat.SetFloat("_ContainerBottomY", liquid.position.y);
            liquidMat.SetFloat("_ContainerHeight", meshHeight * transform.lossyScale.y);
            liquidMat.SetFloat("_SolidHeight", solidLevel * inv);
            liquidMat.SetFloat("_LiquidHeight", liquidBand * inv);
            liquidMat.SetFloat("_FoamHeight", foamLevel * inv + 0.03f);
            liquidMat.SetColor("_LiquidColor", mixing ? mixFrom : liquidColor);
            liquidMat.SetColor("_MixColor", liquidTargetColor);
            liquidMat.SetFloat("_MixUniformity", mixing ? (float)MixingModel.Uniformity(mixRateTime) : 1f);
            liquidMat.SetFloat("_Layers", mixing ? layersFrom : liquidLayers);
            liquidMat.SetFloat("_MixLayers", targetLayers);
            liquidMat.SetFloat("_MixTime", mixRateTime);
            liquidMat.SetFloat("_MixStir", mixing ? Mathf.Clamp01(stirring) : 0f);
            liquidMat.SetVector("_MixPoint", new Vector4(mixPoint.x, mixPoint.z, rippleStrength, 0f));
            liquidMat.SetVector("_Container", new Vector4(liquid.position.x, liquid.position.z, InnerRadius - 0.004f, 0f));
            liquidMat.SetColor("_CloudColor", solidColor);
            liquidMat.SetFloat("_CloudAmount", CloudStrength() * (float)settling.Formed * (settling.CloudTop > 0.01 ? 1f : 0f));
            liquidMat.SetFloat("_CloudTop", (float)settling.CloudTop);
            liquidMat.SetColor("_SolidColor", solidColor);
            liquidMat.SetColor("_FoamColor", foamLevel > 0.01f ? new Color(0.86f, 0.9f, 0.95f, 0.7f) : shownLiquid);
            liquidMat.SetFloat("_FoamAmount", Mathf.Clamp01(foamLevel / 0.05f));   // no foam grain on a calm surface
            liquidMat.SetFloat("_FoamGrain", heatingShown ? 0f : 1f);   // floating ice uses this band and is no foam
            liquidMat.SetFloat("_SolidSettle", precipitateOn && settling.Settled < 0.9 ? 0.2f : 0.9f);

            float agitation = effervescence * 0.004f + Mathf.Clamp01(stirSpin / 360f) * 0.02f;
            float boil = hasLiquid ? (float)boilLook.Boil : 0f;
            float fizz = reacting ? effervescence * 0.004f * Mathf.Clamp01(1f - reactionTime / 10f) : 0f;
            liquidMat.SetFloat("_WobbleX", agitation);
            liquidMat.SetFloat("_WobbleZ", agitation);
            liquidMat.SetFloat("_Roil", hasLiquid ? boil * 0.035f + fizz : 0f);
            liquidMat.SetFloat("_BubbleIntensity", Mathf.Clamp01(effervescence / 3f + boil * 0.5f));
            liquidMat.SetFloat("_LiquidAnimSpeed", 1f + stirSpin / 90f);
        }

        private void UpdateParticles(float temperatureC)
        {
            float fade = reacting ? Mathf.Clamp01(1f - reactionTime / 10f) : 0f;
            float liquidHeight = liquidLevel * MaxFill;

            // Bubbles rise only through the liquid.
            float bubbleRate = 0f;
            if (liquidHeight > 0.05f)
            {
                bubbleRate = new[] { 0f, 60f, 130f, 260f }[Mathf.Clamp(effervescence, 0, 3)] * fade;
                if (heatingShown) bubbleRate = 0f;
                var main = bubbles.main;
                main.startLifetime = liquidHeight / 0.4f;
                bubbles.transform.position = liquid.position + Vector3.up * (solidLevel * MaxFill + 0.02f);
            }

            // Boiling at the boiling point of the liquid itself; every bubble bursts at the surface.
            bool deep = liquidHeight > 0.03f;
            float layerTop = solidLevel * MaxFill + 0.01f, rise = Mathf.Max(0.02f, liquidHeight - layerTop);
            var simmerMain = simmerBubbles.main;
            simmerMain.startLifetime = new ParticleSystem.MinMaxCurve(0.3f * rise / 0.16f, rise / 0.16f);
            var vapourMain = vapourBubbles.main;
            vapourMain.startLifetime = rise / 0.62f;
            simmerBubbles.transform.position = vapourBubbles.transform.position = liquid.position + Vector3.up * layerTop;
            SetRate(simmerBubbles, deep ? 130f * (float)boilLook.Simmer : 0f);
            SetRate(vapourBubbles, deep ? 95f * (float)boilLook.Boil : 0f);

            RunElectrolysis(Time.deltaTime);

            // Electrolysis: gas forms only at the electrodes, only while current flows, and in
            // proportion to it (0.5 A gives the 60 bubbles per second of the drawing).
            if (electrolysis && currentOn && reacting && !electrolysisState.Finished && liquidHeight > 0.05f)
            {
                float rate = Mathf.Clamp(120f * (float)currentAmps, 6f, 500f);
                float surfaceY = liquid.position.y + liquidHeight;
                foreach (var ps in new[] { cathodeBubbles, anodeBubbles })
                {
                    var m = ps.main;
                    m.startLifetime = Mathf.Max(0.1f, (surfaceY - ps.transform.position.y) / 0.55f);   // pop at the surface
                }
                SetRate(cathodeBubbles, rate * cathodeShare);
                SetRate(anodeBubbles, rate * anodeShare);
                bubbleRate = 0f;
            }
            else
            {
                SetRate(cathodeBubbles, 0f);
                SetRate(anodeBubbles, 0f);
            }
            SetRate(bubbles, bubbleRate);

            // Steam follows the vapour pressure of the liquid; at the boiling point it rolls over the rim.
            float boil = (float)boilLook.Boil, vapour = (float)boilLook.Vapour;
            float steamRate = boilingPoint.Known ? 16f * vapour * vapour + 45f * boil : envSteamRate;
            if (vapor) steamRate = Mathf.Max(steamRate, 25f * Mathf.Max(fade, 0.2f));
            var steamMain = steam.main;
            // Fast enough to be at the rim before the air starts to move it (45 % of its life, ≥ 1 s).
            float toRim = Mathf.Max(0f, Height - (liquid.position.y + liquidHeight));
            steamMain.startSpeed = new ParticleSystem.MinMaxCurve(Mathf.Max(0.18f + 0.30f * boil, toRim), Mathf.Max(0.35f + 0.35f * boil, toRim * 1.25f));
            steamMain.startColor = new Color(steamColor.r, steamColor.g, steamColor.b, (0.16f + 0.08f * boil) * steamColor.a);
            steam.transform.position = liquid.position + Vector3.up * (liquidHeight > 0.02f ? liquidHeight : Height - 0.05f);
            if (liquidHeight < 0.02f && !vapor) steamRate = 0f;
            if (heat != null && liquidHeight < 0.02f) steamRate = Mathf.Max(steamRate, 34f * (float)heat.Fumes);
            UpdateColouredGas(temperatureC, liquidHeight);
            SetRate(steam, steamRate);

            SetRate(smoke, smokeOn ? 30f * Mathf.Clamp01(1f - reactionTime / 6f) : 0f);

            // A burning solid flares up, then dies down over ~8 s.
            float burn = flameOn ? Mathf.Clamp01(reactionTime / 0.4f) * Mathf.Clamp01(1f - (reactionTime - 4f) / 4f) : 0f;
            flame.transform.position = liquid.position + Vector3.up * ((solidLevel + liquidLevel) * MaxFill + 0.03f);
            SetRate(flame, 160f * burn);
        }

        private ParticleSystem.Particle[] particleBuffer;

        private void LateUpdate()
        {
            KeepInLiquid(bubbles);
            KeepInLiquid(simmerBubbles);
            KeepInLiquid(vapourBubbles);
            KeepInLiquid(flakes);
            KeepInLiquid(cathodeBubbles);
            KeepInLiquid(anodeBubbles);
        }

        /// <summary>The drift that makes bubbles and flakes wander must not carry them through the glass
        /// or out of the liquid.</summary>
        private void KeepInLiquid(ParticleSystem ps)
        {
            if (ps == null || ps.particleCount == 0) return;
            float height = liquidLevel * MaxFill;
            if (height < 0.004f) { ps.Clear(); return; }
            if (particleBuffer == null) particleBuffer = new ParticleSystem.Particle[600];   // the largest maxParticles
            int count = ps.GetParticles(particleBuffer);
            Vector3 centre = liquid.position;
            bool changed = false;
            for (int i = 0; i < count; i++)
            {
                var p = particleBuffer[i];
                float half = p.GetCurrentSize(ps) * 0.5f, limit = InnerRadius - 0.006f - half;
                Vector3 at = p.position;
                float x = at.x - centre.x, z = at.z - centre.z, r = Mathf.Sqrt(x * x + z * z);
                bool outside = r > limit, above = at.y > centre.y + height;
                if (!outside && !above) continue;
                if (outside) p.position = new Vector3(centre.x + x * limit / r, at.y, centre.z + z * limit / r);
                if (above) p.remainingLifetime = 0f;   // bursts at the surface
                particleBuffer[i] = p;
                changed = true;
            }
            if (changed) ps.SetParticles(particleBuffer, count);
        }

        private void UpdateGlassAndGlow(float temperatureC, float heatFade)
        {
            var tint = Color.Lerp(GlassTint, FrostTint, frost);
            glassFrontMat.SetColor("_BaseColor", tint);
            glassBackMat.SetColor("_BaseColor", tint);

            // Only a clearly hot reaction glows; a few degrees of warming is felt, not seen.
            float reactionGlow = heatHeld ? 0f : Mathf.InverseLerp(GlowStartC, GlowFullC, reactionDeltaC) * heatFade;
            if (glowOn) reactionGlow = Mathf.Max(reactionGlow, Mathf.Clamp01(1f - reactionTime / 6f));
            float glow = reactionGlow;   // heating from below is shown by the hot plate

            float burn = flameOn ? Mathf.Clamp01(1f - (reactionTime - 4f) / 4f) : 0f;
            room.BeakerFlame = burn > 0f;
            glowLight.color = burn > 0f ? flameColor : HeatColor;
            glowLight.intensity = Mathf.Max(glow * 4f, burn * (flameColor.b > 0.85f && flameColor.r > 0.95f ? 9f : 5f));
            if (liquidShaderOk)
            {
                liquidMat.SetFloat("_GlowIntensity", glow);
                liquidMat.SetColor("_GlowColor", HeatColor);
            }
        }

        // ── Chemistry → look ────────────────────────────────────────────

        private const float MoltenMinC = 300f;

        private static Phase PhaseOf(ReactionEntry r)
        {
            if (r == null) return Phase.Solution;
            bool any(List<ReactionChemical> list, string state) => list != null && list.Exists(c => c.state == state);
            if (any(r.reactants, "aq") || any(r.products, "aq") || any(r.reactants, "l")) return Phase.Solution;
            if (any(r.products, "l") && r.activationTempC >= MoltenMinC) return Phase.Molten;
            if (any(r.products, "l")) return Phase.Solution;
            return Phase.Dry;
        }

        private static bool HasProduct(ReactionEntry r, string state)
            => r?.products != null && r.products.Exists(c => c.state == state);

        private static bool Burns(ReactionEntry r, FxState fx)
            => fx.PlayGlow || fx.PlaySparks || (r != null && r.reactionType == "Combustion");

        private static bool HasReactant(ReactionEntry r, params string[] formulas)
            => r?.reactants != null && r.reactants.Exists(c => System.Array.IndexOf(formulas, c.formula) >= 0);

        /// <summary>Flame colour of the burning element (flame-test colours).</summary>
        private static Color FlameColour(ReactionEntry r)
        {
            if (HasReactant(r, "Mg", "Al"))  return new Color(1.00f, 1.00f, 0.96f);   // blinding white
            if (HasReactant(r, "Na"))        return new Color(1.00f, 0.80f, 0.20f);   // yellow-orange
            if (HasReactant(r, "K"))         return new Color(0.78f, 0.55f, 1.00f);   // lilac
            if (HasReactant(r, "Li"))        return new Color(1.00f, 0.18f, 0.30f);   // crimson
            if (HasReactant(r, "Ca"))        return new Color(1.00f, 0.42f, 0.18f);   // orange-red
            if (HasReactant(r, "Cu"))        return new Color(0.30f, 1.00f, 0.50f);   // green
            if (HasReactant(r, "Ba"))        return new Color(0.70f, 1.00f, 0.40f);   // pale green
            if (HasReactant(r, "Sr"))        return new Color(1.00f, 0.10f, 0.10f);   // red
            if (HasReactant(r, "S", "H2", "CH4", "C2H6", "C3H8", "C4H10", "CO"))
                                             return new Color(0.40f, 0.58f, 1.00f);   // blue
            return DefaultFlame;
        }

        // ── Helpers ────────────────────────────────────────────────────

        private static void SetRate(ParticleSystem ps, float rate)
        {
            var emission = ps.emission;
            emission.rateOverTime = rate;
        }

        private static float Approach(float current, float target, float speed, float dt)
            => Mathf.Lerp(current, target, 1f - Mathf.Exp(-dt * speed * 2f));

        private static bool TryParseHex(string hex, out Color color)
        {
            color = Color.clear;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string s = hex.Trim();
            if (!s.StartsWith("#")) s = "#" + s;
            return ColorUtility.TryParseHtmlString(s, out color);
        }
    }
}
