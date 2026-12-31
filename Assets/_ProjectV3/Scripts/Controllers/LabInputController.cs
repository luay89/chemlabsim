// ChemLabSim v3 — Lab Input Controller
// Collects values from input views, builds MixRequest, sends to ReactionController.
// No score/progress/challenge logic. No TMP formatting. No PlayerPrefs.
//
// Flow: Input Views → LabInputController.UpdateField() → OnMix() → ReactionController.RequestMix()
// Reagent options are populated from ReactionDB at init.
// Display names come from materials.json via MaterialDB.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ChemLabSimV3.Core;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Materials;
using ChemLabSimV3.Events;
using ChemLabSimV3.Services;
using ChemLabSimV3.Views;

namespace ChemLabSimV3.Controllers
{
    public class LabInputController : V3ControllerBase
    {
        // ──────────────────────────────────────────────────────────────
        // UI Layout Notes (the actual hierarchy is built in LabV3SceneSetup):
        //   • Root Canvas       → CanvasScaler: ScaleWithScreenSize, reference
        //                          resolution 1920×1080, MatchWidthOrHeight = 0.5
        //                          (handles 16:9 → 4:3 without clipping).
        //   • Left input column → VerticalLayoutGroup + ContentSizeFitter
        //                          (vertical = PreferredSize) so the title
        //                          "Interactive Simulation Deck" can never
        //                          overlap the reagent dropdowns below it.
        //   • Each dropdown row → LayoutElement with minHeight ≥ 48 so TMP
        //                          dropdowns don't get clipped on tall aspects.
        //                          DO NOT nest TMP_Dropdown under another
        //                          VerticalLayoutGroup — it manages its own
        //                          template (see LabController.cs line ~1259).
        //   • Vessel viewport   → anchored to the right half on its own panel
        //                          so the dropdowns and the flask never share
        //                          screen space, regardless of aspect ratio.
        // ──────────────────────────────────────────────────────────────

        // -- View References (wired in Inspector or scene setup) ---
        [Header("Reagent Dropdowns")]
        [SerializeField] private ReagentDropdownView reagentADropdown;
        [SerializeField] private ReagentDropdownView reagentBDropdown;
        [SerializeField] private ReagentDropdownView reagentCDropdown;
        [SerializeField] private ReagentDropdownView reagentDDropdown;

        [Header("Condition Controls")]
        [SerializeField] private MediumDropdownView mediumDropdown;
        [SerializeField] private TemperatureSliderView temperatureSlider;
        [SerializeField] private StirringSliderView stirringSlider;
        [SerializeField] private GrindingSliderView grindingSlider;
        private float lastGrindingSoundTime = -10f;
        [SerializeField] private CatalystToggleView catalystToggle;

        // Built at runtime as a copy of the catalyst row (no scene change needed).
        private CatalystToggleView currentToggle;
        private CatalystToggleView sealedVesselToggle;
        private ElectricCurrentView currentField;
        private MixIndicatorView indicatorView;

        // Amount rows under reagents A–D (built at runtime) and what the student typed.
        private readonly ReagentAmountView[] amountViews = new ReagentAmountView[4];
        private readonly double[] amountValues = { double.NaN, double.NaN, double.NaN, double.NaN };
        private readonly string[] amountUnits = { "", "", "", "" };

        [Header("Actions")]
        [SerializeField] private MixButtonView mixButton;

        [Header("Controller")]
        [SerializeField] private ReactionController reactionController;

        [Header("Materials Database")]
        [SerializeField] private TextAsset materialsJsonAsset;  // Drag materials.json here in Inspector

        [Header("Vessel Integration (optional)")]
        [Tooltip("Drag a MonoBehaviour that implements IVesselContainer (e.g. ConicalFlaskContainer " +
                 "or ReactionVesselView). Leave unassigned to rely on MaterialPreviewChangedEvent only.")]
        [SerializeField] private MonoBehaviour vesselContainer;

        // Resolved interface reference (cached in OnInitialize). Reference type — safe to null-check.
        private IVesselContainer vessel;

        // -- Internal State ------------------------------------
        private LabInputViewModel inputState;
        private List<string> availableReagents = new List<string>();
        private Dictionary<string, ChemicalMaterial> materialLookup = new Dictionary<string, ChemicalMaterial>();
        // Bottles chosen in the material picker (a household product, a dilution): formula → choice and
        // the material record with that bottle's data. A reagent without an entry is the lab's own bottle.
        private readonly Dictionary<string, BottleChoice> bottles = new Dictionary<string, BottleChoice>();
        private readonly Dictionary<string, ChemicalMaterial> bottledMaterials = new Dictionary<string, ChemicalMaterial>();
        private bool keepBottles;   // true while the reagent lists are set by code, not by the student

        // -- Read-only -----------------------------------------
        public LabInputViewModel CurrentInput => inputState;
        public IReadOnlyList<string> AvailableReagents => availableReagents;
        public bool IsClosedContainer => inputState.IsClosedContainer;

        /// <summary>The loaded materials (read-only view of this controller's materials.json data).</summary>
        public IEnumerable<ChemicalMaterial> AllMaterials => materialLookup.Values;

        // -- Lifecycle -----------------------------------------

        protected override void OnInitialize()
        {
            if (reactionController == null)
                reactionController = FindObjectOfType<ReactionController>();

            // Resolve the optional vessel hook. Unity can't serialize interface fields
            // directly, so we accept a MonoBehaviour in the Inspector and cast here.
            vessel = vesselContainer as IVesselContainer;
            if (vesselContainer != null && vessel == null)
            {
                Debug.LogWarning($"[LabInputController] '{vesselContainer.GetType().Name}' is assigned " +
                                 "to the Vessel Integration slot but does not implement IVesselContainer.");
            }

            LoadMaterialLookup();

            // Force the SecureReactionLoader to finish decrypting reactions.bytes
            // before we bind dropdowns. Without this guarantee, controllers wired
            // in by LabV3SceneSetup can race AppManager.Awake on first scene load
            // and end up with an empty reagent list ("No valid reaction matches").
            if (AppManager.Instance != null && !AppManager.Instance.EnsureDatabaseLoaded())
            {
                Debug.LogWarning("[LabInputController] AppManager.EnsureDatabaseLoaded() failed; " +
                                 "dropdowns will fall back to materials.json formulas.");
            }

            currentToggle = CreateElectricCurrentToggle();
            if (currentToggle != null) currentField = ElectricCurrentView.Attach(currentToggle);
            sealedVesselToggle = CreateSealedVesselToggle();
            if (mediumDropdown != null) indicatorView = MixIndicatorView.Attach(mediumDropdown.transform);
            CreateAmountRows();
            PopulateReagentOptions();
            SetDefaults();
            BindViews();
            ConfigureAllAmounts();

            // Emit an initial idle preview so the vessel view renders the
            // default Reagent A's physical state immediately after the scene loads.
            PublishMaterialPreview();

            // Seed the environmental VFX pipeline with the default slider values
            // so FXController has a baseline before the user touches anything.
            PublishEnvironment();

            Debug.Log($"[LabInputController] Initialized with {availableReagents.Count} reagents.");
        }

        protected override void OnTeardown()
        {
            UnbindViews();
        }

        // -- Material Lookup -----------------------------------

#if UNITY_EDITOR
        private const string EditorMaterialsJsonPath = "Assets/_Project/DataSrc/materials.json";
#endif

        private void LoadMaterialLookup()
        {
            materialLookup.Clear();

            string jsonText = materialsJsonAsset != null ? materialsJsonAsset.text : null;

#if UNITY_EDITOR
            // Editor-only safety net: if the TextAsset is unassigned (e.g. when
            // opening LabV3 directly without prior bake), read the source file
            // straight off disk so the UI never starts with an empty material list.
            if (string.IsNullOrEmpty(jsonText) && System.IO.File.Exists(EditorMaterialsJsonPath))
            {
                try
                {
                    jsonText = System.IO.File.ReadAllText(EditorMaterialsJsonPath);
                    Debug.Log("[LabInputController] materialsJsonAsset was unassigned; loaded materials.json directly from disk (Editor only).");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LabInputController] Editor fallback failed to read materials.json: {ex.Message}");
                }
            }
#endif

            if (string.IsNullOrEmpty(jsonText))
                return;

            try
            {
                List<ChemicalMaterial> materials = ParseMaterialsJson(jsonText);
                if (materials == null || materials.Count == 0)
                {
                    Debug.LogWarning("[LabInputController] materials.json parsed to zero entries. Check JSON shape.");
                    return;
                }

                foreach (var mat in materials)
                {
                    if (mat == null || string.IsNullOrEmpty(mat.formula)) continue;
                    if (!materialLookup.ContainsKey(mat.formula))
                        materialLookup[mat.formula] = mat;
                }

                Debug.Log($"[LabInputController] Loaded {materialLookup.Count} materials from JSON.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LabInputController] Failed to parse materials JSON: {ex.Message}");
            }
        }

        // materials.json is a bare top-level JSON array ("[ { ... }, ... ]").
        // JsonUtility cannot deserialise root-level arrays, so we try the object
        // shape first and fall back to wrapping the array under a known field.
        [Serializable]
        private class MaterialListWrapper
        {
            public List<ChemicalMaterial> items = new List<ChemicalMaterial>();
        }

        private static List<ChemicalMaterial> ParseMaterialsJson(string jsonText)
        {
            if (string.IsNullOrWhiteSpace(jsonText))
                return null;

            // Case 1: object shape { "materials": [...] }
            try
            {
                var db = JsonUtility.FromJson<MaterialDB>(jsonText);
                if (db != null && db.materials != null && db.materials.Count > 0)
                    return db.materials;
            }
            catch { /* fall through to array handling */ }

            // Case 2: bare array shape "[ ... ]" — wrap so JsonUtility accepts it.
            string trimmed = jsonText.TrimStart();
            if (trimmed.StartsWith("["))
            {
                string wrapped = "{\"items\":" + jsonText + "}";
                var wrapper = JsonUtility.FromJson<MaterialListWrapper>(wrapped);
                if (wrapper != null && wrapper.items != null)
                    return wrapper.items;
            }

            return null;
        }

        private string GetDisplayLabel(string formula)
        {
            if (materialLookup.TryGetValue(formula, out var mat))
            {
                string name = mat.GetDisplayName(0);   // English; UiLocalizer shows the Arabic name
                if (!string.IsNullOrEmpty(name) && name != formula)
                    return $"{formula}  -  {name}";   // formula first: the list sorts by formula (NaOH under N)
            }
            return formula;
        }

        // -- Populate from ReactionDB --------------------------

        private void PopulateReagentOptions()
        {
            var db = AppManager.Instance != null ? AppManager.Instance.ReactionDatabase : null;
            bool dbAvailable = db != null && db.reactions != null && db.reactions.Count > 0;

            if (dbAvailable)
            {
                availableReagents = db.reactions
                    .Where(r => r != null && !r.in_beaker)
                    .SelectMany(r => r != null ? r.GetReactantFormulas() : new List<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct()
                    .ToList();
            }
            else
            {
                // Fallback: SecureReactionLoader couldn't decrypt/parse reactions.bytes
                // (or the blob is stale and validation rejected it). Surface every
                // formula declared in materials.json so the UI is never blank — the
                // user can still browse the chemical catalog, and the mix action will
                // surface a clear "no reaction" message until the DB is regenerated.
                Debug.LogWarning("[LabInputController] ReactionDB unavailable — falling back to materials.json formulas for the reagent dropdowns.");
                availableReagents = materialLookup.Keys
                    .Where(f => !string.IsNullOrWhiteSpace(f))
                    .Distinct()
                    .ToList();
            }

            // Sort by display label (formula first)
            availableReagents.Sort((a, b) =>
                string.Compare(GetDisplayLabel(a), GetDisplayLabel(b), StringComparison.CurrentCultureIgnoreCase));

            // Build parallel label list
            var labels = availableReagents.Select(f => GetDisplayLabel(f)).ToList();

            // The search box also finds the Arabic names.
            var arabicNames = availableReagents
                .Select(f => materialLookup.TryGetValue(f, out var mat) ? mat.GetDisplayName(1) : string.Empty).ToList();

            // Populate dropdowns with labels + formulas
            if (reagentADropdown != null) reagentADropdown.SetOptions(labels, availableReagents, allowEmpty: false, arabicNames);
            if (reagentBDropdown != null) reagentBDropdown.SetOptions(labels, availableReagents, allowEmpty: true, arabicNames);
            if (reagentCDropdown != null) reagentCDropdown.SetOptions(labels, availableReagents, allowEmpty: true, arabicNames);
            if (reagentDDropdown != null) reagentDDropdown.SetOptions(labels, availableReagents, allowEmpty: true, arabicNames);

            // Medium always has 3 fixed options
            if (mediumDropdown != null)
                mediumDropdown.SetOptions(new List<string> { "Neutral", "Acidic", "Basic" });
        }

        private void SetDefaults()
        {
            inputState = new LabInputViewModel
            {
                ReagentA = availableReagents.Count > 0 ? availableReagents[0] : string.Empty,
                ReagentB = availableReagents.Count > 1 ? availableReagents[1] : string.Empty,
                ReagentC = string.Empty,
                ReagentD = string.Empty,
                MediumIndex = 0,
                Temperature = 25f,
                Stirring = 0.5f,
                Grinding = 0f,
                HasCatalyst = false,
                CurrentAmps = (float)Engine.Chemistry.ElectrolysisModel.DefaultAmps
            };

            // Push defaults to views
            if (reagentBDropdown != null) reagentBDropdown.SelectFormula(inputState.ReagentB);   // its list starts with "-"
            if (temperatureSlider != null) temperatureSlider.SetValue(inputState.Temperature);
            if (stirringSlider != null) stirringSlider.SetValue(inputState.Stirring);
            if (grindingSlider != null) grindingSlider.SetValue(inputState.Grinding);
            if (catalystToggle != null) catalystToggle.SetValue(inputState.HasCatalyst);
            if (currentToggle != null) currentToggle.SetValue(inputState.HasElectricCurrent);
            if (sealedVesselToggle != null) sealedVesselToggle.SetValue(inputState.IsClosedContainer);
            if (currentField != null) currentField.SetValue(inputState.CurrentAmps);
        }

        // -- View Binding --------------------------------------

        private void BindViews()
        {
            if (reagentADropdown != null) reagentADropdown.OnValueChanged += OnReagentAChanged;
            if (reagentBDropdown != null) reagentBDropdown.OnValueChanged += OnReagentBChanged;
            if (reagentCDropdown != null) reagentCDropdown.OnValueChanged += OnReagentCChanged;
            if (reagentDDropdown != null) reagentDDropdown.OnValueChanged += OnReagentDChanged;
            if (mediumDropdown != null) mediumDropdown.OnValueChanged += OnMediumChanged;
            if (temperatureSlider != null) temperatureSlider.OnValueChanged += OnTemperatureChanged;
            if (stirringSlider != null) stirringSlider.OnValueChanged += OnStirringChanged;
            if (grindingSlider != null) grindingSlider.OnValueChanged += OnGrindingChanged;
            if (catalystToggle != null) catalystToggle.OnValueChanged += OnCatalystChanged;
            if (currentToggle != null) currentToggle.OnValueChanged += OnCurrentChanged;
            if (sealedVesselToggle != null) sealedVesselToggle.OnValueChanged += OnClosedVesselChanged;
            if (currentField != null) currentField.OnValueChanged += OnAmpsChanged;
            if (indicatorView != null) indicatorView.OnValueChanged += OnIndicatorChanged;
            if (mixButton != null) mixButton.OnMixClicked += OnMix;
        }

        private void UnbindViews()
        {
            if (reagentADropdown != null) reagentADropdown.OnValueChanged -= OnReagentAChanged;
            if (reagentBDropdown != null) reagentBDropdown.OnValueChanged -= OnReagentBChanged;
            if (reagentCDropdown != null) reagentCDropdown.OnValueChanged -= OnReagentCChanged;
            if (reagentDDropdown != null) reagentDDropdown.OnValueChanged -= OnReagentDChanged;
            if (mediumDropdown != null) mediumDropdown.OnValueChanged -= OnMediumChanged;
            if (temperatureSlider != null) temperatureSlider.OnValueChanged -= OnTemperatureChanged;
            if (stirringSlider != null) stirringSlider.OnValueChanged -= OnStirringChanged;
            if (grindingSlider != null) grindingSlider.OnValueChanged -= OnGrindingChanged;
            if (catalystToggle != null) catalystToggle.OnValueChanged -= OnCatalystChanged;
            if (currentToggle != null) currentToggle.OnValueChanged -= OnCurrentChanged;
            if (sealedVesselToggle != null) sealedVesselToggle.OnValueChanged -= OnClosedVesselChanged;
            if (currentField != null) currentField.OnValueChanged -= OnAmpsChanged;
            if (indicatorView != null) indicatorView.OnValueChanged -= OnIndicatorChanged;
            if (mixButton != null) mixButton.OnMixClicked -= OnMix;
        }

        // -- Callbacks from Views ------------------------------

        private void OnReagentAChanged(string value)
        {
            inputState.ReagentA = value;
            UseLabBottle(0, value);
            ConfigureAmount(0, value);
            NotifyInputChanged();
            PublishMaterialPreview();
        }
        private void OnReagentBChanged(string value) { inputState.ReagentB = value; UseLabBottle(1, value); ConfigureAmount(1, value); NotifyInputChanged(); }
        private void OnReagentCChanged(string value) { inputState.ReagentC = value; UseLabBottle(2, value); ConfigureAmount(2, value); NotifyInputChanged(); }
        private void OnReagentDChanged(string value) { inputState.ReagentD = value; UseLabBottle(3, value); ConfigureAmount(3, value); NotifyInputChanged(); }

        // -- Bottles (material picker) --------------------------

        /// <summary>Puts a bottle in reagent slot 0–3 (A–D) and starts a new experiment with it.</summary>
        public bool SelectBottle(int slot, BottleChoice bottle)
        {
            var rows = new[] { reagentADropdown, reagentBDropdown, reagentCDropdown, reagentDDropdown };
            if (bottle == null || slot < 0 || slot >= rows.Length || rows[slot] == null
                || !availableReagents.Contains(bottle.Formula) || !materialLookup.TryGetValue(bottle.Formula, out var lab))
                return false;

            bottles[bottle.Formula] = bottle;
            bottledMaterials[bottle.Formula] = bottle.AsMaterial(lab);

            keepBottles = true;
            rows[slot].SelectFormula(bottle.Formula);
            keepBottles = false;

            // The list only reports a change of formula; the same formula from another bottle is new too.
            ConfigureAmount(slot, bottle.Formula);
            NotifyInputChanged();
            PublishMaterialPreview();
            return true;
        }

        /// <summary>Empties reagent slot B, C or D (reagent A is always filled).</summary>
        public void ClearReagent(int slot)
        {
            var rows = new[] { reagentADropdown, reagentBDropdown, reagentCDropdown, reagentDDropdown };
            if (slot > 0 && slot < rows.Length && rows[slot] != null) rows[slot].SelectNone();
        }

        /// <summary>The bottle chosen in the picker for a reagent, or null for the lab's own bottle.</summary>
        public BottleChoice BottleOf(string formula)
            => !string.IsNullOrEmpty(formula) && bottles.TryGetValue(formula.Trim(), out var bottle) ? bottle : null;

        /// <summary>The lab's own record of a reagent, whatever bottle is chosen for it.</summary>
        public bool TryGetLabMaterial(string formula, out ChemicalMaterial material)
        {
            material = null;
            return !string.IsNullOrEmpty(formula) && materialLookup.TryGetValue(formula.Trim(), out material) && material != null;
        }

        /// <summary>A reagent picked in the list comes from the lab's bottle, unless another slot uses the chosen one.</summary>
        private void UseLabBottle(int slot, string formula)
        {
            if (keepBottles || string.IsNullOrEmpty(formula)) return;
            var formulas = new[] { inputState.ReagentA, inputState.ReagentB, inputState.ReagentC, inputState.ReagentD };
            for (int i = 0; i < formulas.Length; i++)
                if (i != slot && formulas[i] == formula) return;
            bottles.Remove(formula);
            bottledMaterials.Remove(formula);
        }

        // -- Amounts (Stage 5) ----------------------------------

        private void CreateAmountRows()
        {
            var rows = new[] { reagentADropdown, reagentBDropdown, reagentCDropdown, reagentDDropdown };
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                int slot = i;
                amountViews[i] = ReagentAmountView.Attach(rows[i]);
                amountViews[i].OnAmountChanged += (value, unit) =>
                {
                    amountValues[slot] = value;
                    amountUnits[slot] = unit;
                    NotifyInputChanged();
                };
            }
        }

        private void ConfigureAllAmounts()
        {
            ConfigureAmount(0, inputState.ReagentA);
            ConfigureAmount(1, inputState.ReagentB);
            ConfigureAmount(2, inputState.ReagentC);
            ConfigureAmount(3, inputState.ReagentD);
        }

        /// <summary>Units that make sense for the reagent's state, a starting amount and a note on its data.</summary>
        private void ConfigureAmount(int slot, string formula)
        {
            var view = amountViews[slot];
            if (string.IsNullOrWhiteSpace(formula) || !TryGetMaterial(formula, out var mat))
            {
                amountValues[slot] = double.NaN;
                amountUnits[slot] = string.Empty;
                if (view != null) view.Configure(null, double.NaN, string.Empty);
                return;
            }

            var state = Engine.Chemistry.SubstanceSpec.ParseState(mat.GetState());
            var units = Engine.Chemistry.QuantityConverter.UnitsFor(state).Select(Engine.Chemistry.Quantity.Symbol).ToArray();

            // Prefer a unit that can be converted with the data actually available for this bottle.
            // Never default to mL when the required concentration or density is unknown.
            string preferredUnit = units.Length > 0 ? units[0] : string.Empty;
            if (state == Engine.Chemistry.MatterState.Aqueous && mat.stockConcentrationM <= 0f)
                preferredUnit = "mol";
            else if (state == Engine.Chemistry.MatterState.Liquid && mat.densityGPerMl <= 0f)
                preferredUnit = "g";

            if (units.Contains(preferredUnit))
                units = new[] { preferredUnit }.Concat(units.Where(u => u != preferredUnit)).ToArray();

            double start = preferredUnit == "mol" ? 0.05
                         : preferredUnit == "g" ? 2.0
                         : state == Engine.Chemistry.MatterState.Aqueous ? 25.0
                         : state == Engine.Chemistry.MatterState.Liquid ? 10.0
                         : state == Engine.Chemistry.MatterState.Gas ? 0.05
                         : 2.0;
            amountValues[slot] = start;
            amountUnits[slot] = units.Length > 0 ? units[0] : string.Empty;
            if (view != null) view.Configure(units, start, AmountNote(mat, state));
        }

        private static string AmountNote(ChemicalMaterial mat, Engine.Chemistry.MatterState state)
        {
            switch (state)
            {
                case Engine.Chemistry.MatterState.Aqueous:
                    return mat.stockConcentrationM > 0f ? mat.stockLabel : "no bottle concentration";
                case Engine.Chemistry.MatterState.Liquid:
                    return mat.densityGPerMl > 0f ? $"ρ {mat.densityGPerMl:0.###} g/mL" : "density unknown";
                case Engine.Chemistry.MatterState.Gas:
                    return "amount in mol";
                default:
                    var mm = Engine.Chemistry.MolarMass.Of(mat.formula);
                    return mm.Success ? $"M {mm.GramsPerMole:0.##} g/mol" : "no molar mass";
            }
        }

        /// <summary>The amounts of the selected reagents with the material data needed to convert them.</summary>
        private List<ReagentAmountInput> BuildAmounts()
        {
            var formulas = new[] { inputState.ReagentA, inputState.ReagentB, inputState.ReagentC, inputState.ReagentD };
            var list = new List<ReagentAmountInput>();
            for (int i = 0; i < formulas.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(formulas[i])) continue;
                string f = formulas[i].Trim();
                TryGetMaterial(f, out var mat);
                list.Add(AmountInputFor(f, mat, amountValues[i], amountUnits[i]));
            }
            return list;
        }

        /// <summary>One reagent's amount with its material data (unknown material → no data, never defaults).</summary>
        public static ReagentAmountInput AmountInputFor(string formula, ChemicalMaterial mat, double value, string unit)
        {
            return new ReagentAmountInput
            {
                Formula = formula,
                Value = value,
                Unit = unit,
                State = mat != null ? mat.GetState() : string.Empty,
                DensityGPerMl = mat != null ? mat.densityGPerMl : 0f,
                StockConcentrationM = mat != null ? mat.stockConcentrationM : 0f,
                StockLabel = mat != null ? mat.stockLabel : string.Empty
            };
        }
        private static void OnIndicatorChanged(int index) => EventBus.Publish(new MixIndicatorChangedEvent { Indicator = index });
        private void OnMediumChanged(int index)      { inputState.MediumIndex = index; NotifyInputChanged(); }
        private void OnTemperatureChanged(float val)  { inputState.Temperature = val; NotifyInputChanged(); PublishEnvironment(); }
        private void OnStirringChanged(float val)     { inputState.Stirring = val; NotifyInputChanged(); PublishEnvironment(); }
        private void OnGrindingChanged(float val)
        {
            bool meaningfulGrindingChange = val > 0.15f && Mathf.Abs(val - inputState.Grinding) >= 0.08f;
            inputState.Grinding = val;
            if (meaningfulGrindingChange && Time.unscaledTime - lastGrindingSoundTime >= 1.5f
                && ServiceLocator.Has<AudioService>())
            {
                ServiceLocator.Get<AudioService>()?.PlaySFX(AudioLibrary.LabGrind, 0.28f);
                lastGrindingSoundTime = Time.unscaledTime;
            }
            NotifyInputChanged();
        }
        private void OnCatalystChanged(bool val)      { inputState.HasCatalyst = val; NotifyInputChanged(); }
        private void OnCurrentChanged(bool val)
        {
            inputState.HasElectricCurrent = val;
            if (val && inputState.CurrentAmps <= 0f)   // on with 0 A would be off
            {
                inputState.CurrentAmps = (float)Engine.Chemistry.ElectrolysisModel.DefaultAmps;
                if (currentField != null) currentField.SetValue(inputState.CurrentAmps);
            }
            NotifyInputChanged();
        }

        private void OnClosedVesselChanged(bool val)
        {
            inputState.IsClosedContainer = val;
            NotifyInputChanged();
        }

        /// <summary>Typing a current switches the supply on; 0 A switches it off.</summary>
        private void OnAmpsChanged(float amps)
        {
            inputState.CurrentAmps = amps;
            inputState.HasElectricCurrent = amps > 0f;
            if (currentToggle != null) currentToggle.SetValue(inputState.HasElectricCurrent);
            NotifyInputChanged();
        }

        /// <summary>"Electric current (DC)" switch: a copy of the catalyst row placed right below it.</summary>
        private CatalystToggleView CreateElectricCurrentToggle()
        {
            if (catalystToggle == null) return null;
            var row = catalystToggle.gameObject;
            var copy = Instantiate(row, row.transform.parent);
            copy.name = "ElectricCurrentRow";
            copy.transform.SetSiblingIndex(row.transform.GetSiblingIndex() + 1);
            foreach (var text in copy.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                if (text.text.IndexOf("Catalyst", StringComparison.OrdinalIgnoreCase) >= 0)
                    text.text = "Electric current (DC)";
            var view = copy.GetComponent<CatalystToggleView>();
            if (view != null) view.SetValue(false);
            return view;
        }

        /// <summary>Sealed-vessel simulation switch, placed below the DC current row.</summary>
        private CatalystToggleView CreateSealedVesselToggle()
        {
            if (catalystToggle == null || currentToggle == null) return null;
            var copy = Instantiate(catalystToggle.gameObject, catalystToggle.transform.parent);
            copy.name = "SealedVesselRow";
            copy.transform.SetSiblingIndex(currentToggle.transform.GetSiblingIndex() + 1);
            foreach (var text in copy.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                if (text.text.IndexOf("Catalyst", StringComparison.OrdinalIgnoreCase) >= 0)
                    text.text = "Sealed vessel (simulation only)";
            var view = copy.GetComponent<CatalystToggleView>();
            if (view != null) view.SetValue(false);
            return view;
        }

        private static void NotifyInputChanged()
        {
            EventBus.Publish(new InputChangedEvent());
        }

        /// <summary>
        /// Publishes the current temperature and stirring values so
        /// <see cref="FXController"/> can drive continuous environmental VFX
        /// (steam emission, screen distortion, liquid vortex) in real time.
        /// </summary>
        private void PublishEnvironment()
        {
            // LabInputViewModel is a struct, so it is always a valid value.
            EventBus.Publish(new EnvironmentChangedEvent
            {
                Temperature = inputState.Temperature,
                Stirring    = inputState.Stirring
            });
        }

        /// <summary>
        /// Publishes a <see cref="MaterialPreviewChangedEvent"/> describing the
        /// currently selected Reagent A so that vessel/3D views can show an idle
        /// physical-state preview (powder pile, tinted liquid, transparent gas)
        /// without coupling the view layer to <see cref="AppManager"/> or the JSON DB.
        /// </summary>
        /// <summary>Physical state ("solid", "liquid", "aqueous", "gas") and colour of a reagent, for 3D previews.</summary>
        public bool TryGetMaterialLook(string formula, out string state, out string colorHex)
        {
            state = "solid";
            colorHex = string.Empty;
            if (!TryGetMaterial(formula, out var mat))
                return false;
            state = mat.GetState();
            colorHex = mat.color ?? string.Empty;
            return true;
        }

        /// <summary>The material record of a reagent, with the data of the bottle chosen for it (read-only use).</summary>
        public bool TryGetMaterial(string formula, out ChemicalMaterial material)
        {
            material = null;
            if (string.IsNullOrEmpty(formula)) return false;
            string f = formula.Trim();
            return (bottledMaterials.TryGetValue(f, out material) || materialLookup.TryGetValue(f, out material)) && material != null;
        }

        /// <summary>The selected reagents with their amounts, as the Mix button would send them.</summary>
        public List<ReagentAmountInput> CurrentAmounts() => BuildAmounts();

        /// <summary>Sets a reagent slot through the same dropdown path used by the student.</summary>
        public bool SetReagent(int slot, string formula)
        {
            var rows = new[] { reagentADropdown, reagentBDropdown, reagentCDropdown, reagentDDropdown };
            if (slot < 0 || slot >= rows.Length || rows[slot] == null || string.IsNullOrWhiteSpace(formula)) return false;
            rows[slot].SelectFormula(formula.Trim());
            return true;
        }

        /// <summary>Sets the optional sealed-vessel simulation mode through its visible toggle.</summary>
        public void SetClosedContainer(bool closed)
        {
            inputState.IsClosedContainer = closed;
            if (sealedVesselToggle != null) sealedVesselToggle.SetValue(closed);
            NotifyInputChanged();
        }

        /// <summary>Sets stirring through the same value path used by the slider.</summary>
        public void SetStirring(float value)
        {
            inputState.Stirring = Mathf.Clamp01(value);
            if (stirringSlider != null) stirringSlider.SetValue(inputState.Stirring);
            PublishEnvironment();
            NotifyInputChanged();
        }

        /// <summary>Sets the amount of reagent slot 0–3 as if typed, in the unit shown.</summary>
        public void SetAmount(int slot, double value)
        {
            if (slot >= 0 && slot < amountViews.Length && amountViews[slot] != null) amountViews[slot].SetValue(value);
        }

        /// <summary>Amount typed for reagent slot 0–3 (A–D).</summary>
        public bool TryGetAmount(int slot, out double value, out string unit)
        {
            value = slot >= 0 && slot < amountValues.Length ? amountValues[slot] : double.NaN;
            unit = slot >= 0 && slot < amountUnits.Length ? amountUnits[slot] : string.Empty;
            return !double.IsNaN(value) && !string.IsNullOrEmpty(unit);
        }

        /// <summary>Concentration of the reagent's bottle (mol/L), when it is a solution with a configured stock.</summary>
        public bool TryGetStockConcentration(string formula, out double molar)
        {
            molar = double.NaN;
            if (!TryGetMaterial(formula, out var mat) || mat.stockConcentrationM <= 0f)
                return false;
            molar = mat.stockConcentrationM;
            return true;
        }

        private void PublishMaterialPreview()
        {
            // LabInputViewModel is a struct, so ReagentA is read directly.
            string formula = inputState.ReagentA;
            string state = "solid";
            string colorHex = string.Empty;

            if (TryGetMaterial(formula, out var mat))
            {
                state = mat.GetState();
                colorHex = mat.color ?? string.Empty;
            }

            EventBus.Publish(new MaterialPreviewChangedEvent
            {
                Formula = formula ?? string.Empty,
                State = state,
                ColorHex = colorHex
            });

            // Drive the optional vessel hook (3D flask, future presenters). No-op when unwired.
            UpdateVesselVisuals(state, ParseHexColor(colorHex));
        }

        // ── Vessel Integration ──────────────────────────────────────

        /// <summary>
        /// Forwards an idle-preview update to any wired <see cref="IVesselContainer"/>
        /// implementation (e.g. <c>ConicalFlaskContainer</c>). Safe to call when no
        /// vessel is wired — the call becomes a no-op. Public so external systems
        /// (e.g. scripted tutorials) can also drive the visual flask directly.
        /// </summary>
        /// <param name="physicalState">"solid", "liquid", "gas", or anything else (treated as Unknown).</param>
        /// <param name="substanceColor">RGBA tint; alpha 0 signals "no colour info".</param>
        public void UpdateVesselVisuals(string physicalState, Color substanceColor)
        {
            if (vessel == null) return;
            vessel.UpdateVesselVisuals(ParsePhysicalState(physicalState), substanceColor);
        }

        private static PhysicalState ParsePhysicalState(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return PhysicalState.Unknown;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "solid":  return PhysicalState.Solid;
                case "liquid": return PhysicalState.Liquid;
                case "gas":    return PhysicalState.Gas;
                default:       return PhysicalState.Unknown;
            }
        }

        private static Color ParseHexColor(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.clear;
            var s = hex.StartsWith("#") ? hex : "#" + hex;
            return ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.clear;
        }

        // -- Mix Action ----------------------------------------

        /// <summary>Runs the current reagent selection through the same pipeline as the Mix button.</summary>
        public void RunCurrentMix() => OnMix();

        private void OnMix()
        {
            if (reactionController == null)
            {
                reactionController = FindObjectOfType<ReactionController>();
                if (reactionController == null)
                {
                    Debug.LogError("[LabInputController] ReactionController not found.");
                    return;
                }
            }

            var audio = ServiceLocator.Get<AudioService>();
            audio?.PlayUI(AudioLibrary.UiClick);
            audio?.PlaySFX(AudioLibrary.LabMix);

            var request = inputState.ToMixRequest();
            request.Amounts = BuildAmounts();
            Debug.Log($"[LabInputController] Mix → {string.Join(" + ", request.ReagentNames)} | Med={request.Medium} | T={request.Temperature}°C");
            reactionController.RequestMix(request);
        }
    }
}
