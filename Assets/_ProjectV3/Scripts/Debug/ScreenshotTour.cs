// ChemLabSim v3 — Screenshot tour (verification tool, inactive by default)
// Drives the real LabV3 UI like a student would (dropdowns, sliders, Mix button) through a
// list of showcase experiments and saves a screenshot after each step, then quits.
// The run is saved like any other play: start it with XDG_CONFIG_HOME set to an empty folder, or it
// changes the player's real progress and notebook.
// It only runs when the player is started with:   -chemlab-tour <output folder>
// e.g.  ChemLabSim.x86_64 -screen-width 2400 -screen-height 1080 -chemlab-tour /tmp/shots
// Adding   -chemlab-tour-substances   runs only the part on colours and heated solids (about 3 minutes).
// Adding   -chemlab-tour-air   runs only the air bench (about 3 minutes).
// Adding   -chemlab-tour-home         runs only the home screen, its modes and the first-run guide.
// Adding   -chemlab-tour-mixtures     runs only the mixtures of up to four substances, in both languages.
// Without -chemlab-tour it does nothing, so it is safe in every build.

using System;
using System.Collections;
using System.IO;
using System.Linq;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Core;
using ChemLabSimV3.Data;
using ChemLabSimV3.Services;
using ChemLabSimV3.Views;
using ChemLabSimV3.Views.Bench3D;
using ChemLabSimV3.Views.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChemLabSimV3.DebugTools
{
    public class ScreenshotTour : MonoBehaviour
    {
        private const string Arg = "-chemlab-tour";

        // name | reagent A | reagent B (empty = one reactant) | medium | °C | stirring | grinding | catalyst | DC current
        //      | amount A | amount B   (optional, in the row's default unit; empty = keep the default)
        //      | checks   (optional, ';'-separated, read from the real UI after the reaction:
        //                  panel~text  Result-tab amounts panel contains text
        //                  phv=text    pH card value is exactly text      phc~text  pH caption contains text
        //                  tc~text     temperature caption contains text   tv=text  temperature value
        //                  labelA~text / labelB~text  reagent label caption contains text)
        //                  prec~text / precc~text  precipitate card: amount / caption
        //                  boil=text   liquid in the beaker and whether it boils
        //                  vol=text    volume tag next to the beaker
        //      | ready checks (optional, same syntax, read before Mix is pressed)
        //        Each check logs "[TourCheck] PASS|FAIL step: check"; the totals are logged at the end.
        private static readonly string[] Steps =
        {
            "neutralization|HCl|NaOH|Neutral|25|0.6|0.5|0",
            "neutralization_amounts|HCl|NaOH|Neutral|25|0.6|0.5|0|0|20|30|" +
                "panel~Limiting reactant: <b>HCl</b>;panel~excess, 10 mmol left;panel~= 1.169 g;phv=13.30;" +
                "phc~approx.;tc~calculated from ΔH_neut;tv=30.3 °C;labelA~20 mL  ·  1.0 M bench stock;labelB~30 mL  ·  1.0 M bench stock;" +
                "vol=50 mL;volc~volumes taken as additive|" +
                // Before mixing (right after the previous experiment's 25 + 25 mL): only reagent A, 20 mL.
                "vol=20 mL;labelA~20 mL",
            // Larger amounts take a larger beaker and cylinder.
            "volume_300|HCl|NaOH|Neutral|25|0.6|0.5|0|0|100|200|vol=300 mL;beakerml=500;cylinderml=250",
            "volume_1000|H2O|HCl|Neutral|25|0.6|0.5|0|0|500|500|vol=1000 mL;beakerml=1000;cylinderml=500",
            "magnesium_acid_amounts|Mg|HCl|Neutral|25|0.6|0.6|0|0|0.5|10|" +
                "panel~Limiting reactant: <b>HCl</b>;panel~10.08 mg;phv=hidden;labelA~0.5 g;labelB~10 mL;vol=10 mL;" +
                // ΔH° = −467.0 kJ/mol; ξ = 5 mmol in 10 mL → 0.005 × 467 000 / (10 × 4.184) = 55.8 K.
                "panel~ΔH° = −467 kJ per mol of reaction;panel~2.335 kJ given out;tc~calculated from ΔH° and your amounts;tv=80.8 °C;beaker=80.8 held",
            "silver_chloride|AgNO3|NaCl|Neutral|25|0.6|0.5|0|0|25|25|" +
                "prec~0.36 g;prec~AgCl;" +
                "panel~Exact proportions;panel~= 0.358 g;phv=hidden;labelA~0.1 M bench stock;vol=50 mL;" +
                // ΔH° = −65.72 kJ/mol; 2.5 mmol in 50 mL → +0.79 K.
                "panel~ΔH° = −65.72 kJ per mol of reaction;panel~Sources: CODATA Key Values 1989;tc~calculated from ΔH° and your amounts;tv=25.8 °C",
            // Endothermic: the calculated cooling drives the condensation on the beaker.
            "cold_pack|NH4NO3|H2O|Neutral|25|0.5|0.6|0|0|||tc~calculated from ΔH° and your amounts;panel~endothermic: takes in heat;beaker=9.8 held",
            "copper_hydroxide|CuSO4|NaOH|Basic|25|0.6|0.5|0",
            "lead_iodide|KI|Pb(NO3)2|Neutral|25|0.6|0.5|0",
            // Lead chloride is slightly soluble: Ksp keeps part of it in solution (common ion: exact amounts, 50 mL).
            "lead_chloride|Pb(NO3)2|NaCl|Neutral|25|0.6|0.5|0|0|25|25|precc~stays dissolved (from Ksp)",
            // Same hot plate setting, different liquids: methanol (64.7 °C) boils, water does not.
            "methanol_75C|CH3OH|H2O|Neutral|75|0.2|0|0|0|40|5|vol=45 mL|boil=CH3OH boiling",
            "water_70C|H2O|NaCl|Neutral|70|0.2|0|0|0|40|||boil=H2O not boiling",
            "water_120C|H2O|NaCl|Neutral|120|0.2|0|0|0|60|||boil=H2O boiling;tv=100.0 °C",
            "zinc_acid|Zn|HCl|Acidic|25|0.6|0.6|0",
            // Weak acid + strong base: nothing to see, so the readings carry it. 50 mmol in 100 mL → 56.07·0.05/(0.4184) = 6.7 K; 0.5 M acetate → pH 9.23.
            "vinegar_base|CH3COOH|NaOH|Neutral|25|0.6|0|0|0|50|50|" +
                "tv=31.7 °C;tc~before mixing: 25.0 °C;phv=9.23;phc~before mixing: 2.38;note~No visible change in reality",
            "vinegar_soda|CH3COOH|NaHCO3|Acidic|25|0.6|0.5|0",
            "iron_copper|Fe|CuSO4|Neutral|25|0.6|0.6|0",
            "iron_copper_acidic_hot|Fe|CuSO4|Acidic|52|0.6|0|0|0",
            "magnesium_burn|Mg|O2|Neutral|600|0.6|0.6|0",
            "dilution|HCl|H2O|Neutral|25|0.5|0|0",
            "sodium_chlorine|Na|Cl2|Neutral|300|0.6|0.6|0",
            "baking_soda_heat|NaHCO3||Neutral|300|0.5|0.5|0|0",
            "peroxide_catalyst|H2O2||Neutral|25|0.5|0|1|0",
            "water_no_current|H2O||Neutral|25|0.3|0|0|0",
            "water_electrolysis|H2O||Neutral|25|0.3|0|0|1",
            "copper_electrolysis|CuSO4||Acidic|25|0.3|0|0|1",
            "magnesium_cold|Mg|O2|Neutral|25|0.6|0.6|0|0|||panel~did not proceed;phv=hidden;tc~set on the hot plate",
        };

        private string outDir;
        private int shot;
        private int checksPassed, checksFailed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string dir = ReadArg();
            if (string.IsNullOrEmpty(dir) || SceneManager.GetActiveScene().name != "LabV3") return;
            // Unattended runs: keep rendering when the window is hidden or the screen is off
            // (with vsync the player can wait minutes for the compositor between frames).
            UnityEngine.Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            UnityEngine.Application.targetFrameRate = 30;
            var go = new GameObject("ScreenshotTour");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenshotTour>().outDir = dir;
        }

        private static string ReadArg()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, Arg);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(outDir);
            yield return new WaitForSeconds(2.5f);
            SetArabic(false);   // the checks below read the English texts
            yield return new WaitForSeconds(0.5f);
            yield return Capture("idle");

            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg + "-air") >= 0)
            {
                yield return ExposureTour();
                Finish();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg + "-substances") >= 0)
            {
                yield return SubstancesTour();
                Finish();
                yield break;
            }

            yield return HomeTour(string.Empty);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg + "-home") >= 0)
            {
                SetArabic(true);
                yield return HomeTour("ar_");
                Finish();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg + "-mixtures") >= 0)
            {
                yield return MixtureTour();
                Finish();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg + "-sealed") >= 0)
            {
                yield return SealedVesselTour();
                Finish();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg + "-sections") >= 0)
            {
                yield return TitrationTour();
                yield return FlameTour();
                yield return HeatingTour();
                Finish();
                yield break;
            }

            yield return IndicatorTour();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg + "-indicator") >= 0)
            {
                Finish();
                yield break;
            }

            foreach (var step in Steps)
            {
                var p = step.Split('|');
                Select("ReagentA", p[1]);
                Select("ReagentB", p[2]);
                Select("ReagentC", null);
                Select("ReagentD", null);
                SetMedium(p[3]);
                SetSlider<TemperatureSliderView>(float.Parse(p[4], System.Globalization.CultureInfo.InvariantCulture));
                SetSlider<StirringSliderView>(float.Parse(p[5], System.Globalization.CultureInfo.InvariantCulture));
                SetSlider<GrindingSliderView>(float.Parse(p[6], System.Globalization.CultureInfo.InvariantCulture));
                SetCatalyst(p[7] == "1");
                SetCurrent(p.Length > 8 && p[8] == "1");
                if (p.Length > 10)
                {
                    SetAmount("ReagentAAmountRow", p[9]);
                    SetAmount("ReagentBAmountRow", p[10]);
                }
                yield return new WaitForSeconds(1f);
                yield return Capture(p[0] + "_a_ready");
                if (p.Length > 12)
                {
                    if (p[12].Contains("tv=")) yield return ThermometerSteady();
                    Verify(p[0] + "_ready", p[12]);
                }

                Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
                yield return new WaitForSeconds(1.9f);   // the stream is landing and the colour spreads
                yield return Capture(p[0] + "_b_early");
                yield return new WaitForSeconds(4f);
                yield return Capture(p[0] + "_c_late");
                if (p.Length > 11)
                {
                    // Like a student, read the instruments once they have settled: the probes ease
                    // towards their value, and a slow frame during the pour can delay the reveal.
                    yield return new WaitForSeconds(2f);
                    yield return ThermometerSteady();
                    Verify(p[0], p[11]);
                }
            }

            yield return SubstancesTour();
            yield return MixtureTour();
            yield return TitrationTour();
            yield return FlameTour();
            yield return BurnTour();
            yield return ExposureTour();
            yield return HeatingTour();
            yield return PeriodicTableTour();
            yield return LearnTour();
            yield return PredictTour();
            yield return MaterialPickerTour();

            Click(GameObject.Find("AssistantTab")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("assistant_what_happened");
            Click(GameObject.Find("WhatToChangeChip")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("assistant_what_to_change");
            Click(GameObject.Find("TryNextChip")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("assistant_try_next");

            Click(GameObject.Find("ProgressTab")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("progress_tab");

            yield return ScreenTour();
            yield return TypedNumbersTour();
            yield return ArabicTour();
            yield return SealedVesselTour();

            Finish();
        }

        private IEnumerator SealedVesselTour()
        {
            var input = FindObjectOfType<LabInputController>();
            if (input == null)
            {
                Debug.Log("[TourCheck] FAIL sealed_vessel_setup: LabInputController missing");
                checksFailed++;
                yield break;
            }

            input.SetReagent(0, "Zn");
            input.SetReagent(1, "HCl");
            yield return new WaitForSeconds(0.6f);
            input.SetAmount(0, 1.0);   // 1 g zinc
            input.SetAmount(1, 50.0);  // 50 mL of the lab's 1 M hydrochloric acid
            input.SetStirring(0.8f);
            input.SetClosedContainer(true);
            yield return new WaitForSeconds(0.8f);
            var bench = FindObjectOfType<LabBench3D>();
            Verify("sealed_vessel_setup", "ra=Zn;pressure~atm;lid=yes;closed=yes");
            yield return Capture("sealed_vessel_before_mix");

            Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
            var bridge = FindObjectOfType<SimulationBridge>();
            float elapsed = 0f;
            while (elapsed < 10f && (bridge == null || !bridge.CurrentState.HasExploded))
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.4f);
            Verify("sealed_vessel_overpressure", "exploded=yes;pressure~atm");
            Verify("sealed_vessel_rupture_visual", "lid=no");
            yield return Capture("sealed_vessel_after_explosion");

            input.SetClosedContainer(false);
            input.SetStirring(0f);
            yield return new WaitForSeconds(0.4f);
        }

        // Vinegar + sodium hydroxide with each indicator, and a mixture whose pH is not modelled.
        private IEnumerator IndicatorTour()
        {
            var indicator = FindObjectOfType<MixIndicatorView>(true);
            foreach (string mix in new[] { "CH3COOH|NaOH|50|50", "CH3COOH|NaOH|100|25", "NaHCO3|NaOH|20|20" })
            {
                var p = mix.Split('|');
                do
                {
                    string name = indicator.Value < 0 ? "none" : ChemLabSimV3.Engine.Chemistry.Indicators.All[indicator.Value].Name.Replace(' ', '_');
                    Select("ReagentA", "H2O");   // the same reagent again would keep the last mix in the beaker
                    yield return null;
                    SetUp(p[0], p[1], 25f, p[2], p[3]);
                    yield return new WaitForSeconds(2.5f);
                    yield return Capture($"indicator_{p[0]}_{p[2]}_{name}_a_before");
                    string before = ShownText("liq")?.Split(' ')[0];
                    Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
                    yield return new WaitForSeconds(7f);
                    yield return Capture($"indicator_{p[0]}_{p[2]}_{name}_b_after");
                    string after = ShownText("liq")?.Split(' ')[0];
                    bool changes = p[0] == "CH3COOH" && (p[3] == "50" ? indicator.Value >= 0 : name == "methyl_orange");
                    Expect($"{mix} with {name}: colour {(changes ? "changes" : "stays")}", before != after == changes, before + " → " + after);
                    Verify($"{mix} with {name}", p[0] == "NaHCO3"
                        ? indicator.Value < 0 ? "note~follow the thermometer." : "note~not modelled"
                        : p[3] == "50" ? "phv=9.23;phc~before mixing: 2.38" : "phv=4.28");
                    indicator.Next();
                } while (indicator.Value >= 0);
            }
            SetArabic(true);
            indicator.Next();
            SetUp("CH3COOH", "NaOH", 25f, "50", "50");
            yield return new WaitForSeconds(2f);
            yield return Capture("indicator_arabic_a_before");
            Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
            yield return new WaitForSeconds(7f);
            yield return Capture("indicator_arabic_b_after");
            while (indicator.Value >= 0) indicator.Next();
            yield return new WaitForSeconds(1.5f);
            yield return Capture("indicator_arabic_c_none");
            SetArabic(false);
            yield return new WaitForSeconds(0.5f);
        }

        // name | formulas and amounts of the four bottles | checks after mixing
        private static readonly string[] Mixtures =
        {
            "base_and_copper|HCl 25,NaOH 50,CuSO4 25|note~Also happens;prec~Cu(OH)",
            "two_silver_salts|AgNO3 25,NaCl 25,KBr 25|note~Takes no part;prec~AgBr",
            "sulfate_and_chloride|BaCl2 25,Na2SO4 25,AgNO3 25|note~Also happens;prec~ + ",
            "three_metals|CuSO4 50,Mg 0.05,Zn 0.5,Fe 0.5|note~Zinc",
            "ammonia_takes_it_up|CuSO4 25,NaOH 1,NH3 0.05|prec~dissolved again",
            "aluminium_redissolves|AlCl3 0.3,NaOH 60,HCl 10|prec~dissolved again",
            "acid_base_only|HCl 25,NaOH 25,NaCl 25|note~No visible change in reality;phv=7.00",
            "four_salts|NaCl 25,KBr 25,MgSO4 25,NaBr 25|note~NO REACTION",
            "bleach_and_acid|NaClO 25,HCl 25,NaCl 25|",
            "copper_in_acid|Cu 1,HCl 50|note~NO REACTION",
            "not_known|Ag 1,NaClO 50|note~NO DATA",
        };

        private IEnumerator MixtureTour()
        {
            foreach (bool arabic in new[] { false, true })
            {
                SetArabic(arabic);
                foreach (string mixture in Mixtures)
                {
                    var p = mixture.Split('|');
                    var bottles = p[1].Split(',').Select(b => b.Split(' ')).ToList();
                    SetUp("H2O", null, 25f);     // the same reagents again would keep the last mix in the beaker
                    yield return null;
                    for (int i = 0; i < 4; i++) Select("Reagent" + "ABCD"[i], i < bottles.Count ? bottles[i][0] : null);
                    for (int i = 0; i < bottles.Count; i++) SetAmount($"Reagent{"ABCD"[i]}AmountRow", bottles[i][1]);
                    yield return new WaitForSeconds(2.5f);
                    Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
                    yield return new WaitForSeconds(p[0] == "aluminium_redissolves" ? 16f : 9f);
                    yield return Capture($"mixture_{(arabic ? "ar" : "en")}_{p[0]}");
                    if (!arabic) Verify(p[0], p[2]);
                    Debug.Log($"[TourMixture] {p[0]}: {ShownText("cont")} || {ShownText("why")}");
                }
            }
            SetArabic(false);
            yield return new WaitForSeconds(0.5f);
        }

        private void Finish()
        {
            Debug.Log($"[TourCheck] TOTAL passed={checksPassed} failed={checksFailed}");
            Debug.Log($"[ScreenshotTour] Done — {shot} screenshots in {outDir}");
            UnityEngine.Application.Quit(0);
        }

        private void SetUp(string a, string b, float celsius, string amountA = null, string amountB = null)
        {
            Select("ReagentA", a);
            Select("ReagentB", b);
            Select("ReagentC", null);
            Select("ReagentD", null);
            SetMedium("Neutral");
            SetCatalyst(false);
            SetCurrent(false);
            SetSlider<StirringSliderView>(0.6f);
            SetSlider<GrindingSliderView>(0.6f);
            SetSlider<TemperatureSliderView>(celsius);
            if (amountA != null) SetAmount("ReagentAAmountRow", amountA);
            if (amountB != null) SetAmount("ReagentBAmountRow", amountB);
        }

        // Home screen, each mode it opens, both looks of the room, and the first-run guide played by
        // pressing exactly the buttons it lights up.
        private IEnumerator HomeTour(string tag)
        {
            var screen = FindObjectOfType<LabScreenLayout>();
            screen.OpenHome();
            yield return new WaitForSeconds(0.6f);
            yield return Capture(tag + "home");
            foreach (var mode in HomeModes.All)
            {
                screen.OpenHome();
                yield return new WaitForSeconds(0.3f);
                Click(GameObject.Find("Mode_" + mode.Id)?.GetComponent<Button>());
                yield return new WaitForSeconds(1.5f);
                yield return Capture(tag + "mode_" + mode.Id);
                Expect("home opens " + mode.Id, screen.HomeOpen == mode.KeepsHome, screen.HomeOpen ? "home" : "lab");
                FindObjectOfType<PeriodicTableView>(true)?.Close();
            }

            screen.StartGuide();
            var guide = FindObjectOfType<FirstRunGuide>();
            yield return new WaitForSeconds(0.8f);
            yield return Capture(tag + "guide_welcome");
            Click(GameObject.Find("GuideNext")?.GetComponent<Button>());
            for (int i = 0; i < GuideScript.Steps.Count; i++)
            {
                yield return new WaitForSeconds(1.2f + GuideScript.Steps[i].Delay);
                yield return Capture($"{tag}guide_{i + 1:00}");
                var press = GuideScript.Steps[i].Goal == GuideGoal.Read ? GameObject.Find("GuideNext") : guide.Target != null ? guide.Target.gameObject : null;
                Expect($"guide step {i + 1} has its button", press != null && guide.StepIndex == i, guide.StepIndex + " " + GuideScript.Steps[i].Target);
                if (press != null) Click(press.GetComponentInChildren<Button>());
            }
            yield return new WaitForSeconds(0.5f);
            yield return Capture(tag + "guide_done");
            Expect("guide finished", !guide.Running, guide.ShownText);

            foreach (bool bright in new[] { true, false })
            {
                LabLook.SetBright(bright);
                screen.OpenBench();
                SetUp("CuSO4", "NaOH", 25f);
                yield return new WaitForSeconds(1f);
                Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
                yield return new WaitForSeconds(6f);
                yield return Capture(tag + (bright ? "look_classroom" : "look_lab"));
            }
            screen.SetOpen(true, false);
        }

        // Calculated colours of solutions and gases, solids while they are heated, a precipitate that dissolves when hot.
        private IEnumerator SubstancesTour()
        {
            foreach (string f in new[] { "CuSO4", "CuCl2", "FeCl3", "KMnO4", "Br2", "NO2", "Cl2" })
            {
                SetUp(f, f == "CuSO4" ? "FeCl3" : f == "CuCl2" ? "KMnO4" : null, 25f);
                yield return new WaitForSeconds(f == "NO2" || f == "Cl2" ? 4f : 1.2f);
                yield return Capture("look_" + f);
            }

            // Reagent in excess keeps its colour; used up, the liquid clears.
            foreach (var (a, b, va, vb, look, name) in new[]
            {
                ("CuSO4", "NaOH", "40", "2", "liq~calculated", "copper_in_excess"), ("CuSO4", "NaOH", "20", "20", "liq~calculated", "copper_used_up"),
                ("FeCl3", "KSCN", "20", "20", "liq~calculated", "iron_thiocyanate"), ("CuSO4", "NH3", "20", null, "liq~calculated", "copper_ammine"),
            })
            {
                SetUp(a, b, 25f, va, vb);
                yield return new WaitForSeconds(0.8f);
                Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
                yield return new WaitForSeconds(2f);
                yield return Capture(name + "_a_early");
                yield return new WaitForSeconds(9f);
                yield return Capture(name + "_b_late");
                Verify(name, look);
            }

            // A weighed solid lies in a weighing boat and is tipped into the beaker.
            SetUp("CuSO4", "Zn", 25f, "40", "1");
            yield return new WaitForSeconds(1f);
            yield return Capture("weighing_boat_a_ready");
            Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
            yield return new WaitForSeconds(1.3f);
            yield return Capture("weighing_boat_b_tipping");
            yield return new WaitForSeconds(6f);
            yield return Capture("weighing_boat_c_after");

            // Lead iodide: dissolves in hot water and comes back as golden crystals.
            SetUp("KI", "Pb(NO3)2", 25f, "20", "10");
            yield return new WaitForSeconds(0.8f);
            Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
            yield return new WaitForSeconds(9f);
            yield return Capture("golden_rain_a_cold");
            string cold = ShownText("prec");
            SetSlider<TemperatureSliderView>(95f);
            yield return new WaitForSeconds(3f);
            yield return Capture("golden_rain_b_hot");
            Verify("golden_rain_hot", "precc~stays dissolved");
            Expect("golden_rain: less solid when hot", ShownText("prec") != cold, cold + " → " + ShownText("prec"));
            SetSlider<TemperatureSliderView>(25f);
            yield return new WaitForSeconds(1.2f);
            yield return Capture("golden_rain_c_cooling");
            yield return new WaitForSeconds(2f);
            Expect("golden_rain: the solid comes back", ShownText("prec") == cold, ShownText("prec"));

            foreach (var (f, celsius, expected) in new[]
            {
                ("I2", 130f, "violet vapour"), ("S", 125f, "amber"), ("S", 210f, "viscous"), ("CuCO3", 320f, "green turns black"),
                ("NiCl2", 140f, "yellow anhydrous"), ("Cu(NO3)2", 215f, "brown gas"), ("ZnO", 700f, "yellow when hot"),
                ("Pb", 350f, "melts at"), ("K2Cr2O7", 650f, "Cr2O3"), ("Al", 900f, "melts at"),
                ("C12H22O11", 195f, "caramelises"),
            })
            {
                SetUp(f, null, 25f);
                yield return new WaitForSeconds(1f);
                SetSlider<TemperatureSliderView>(celsius);
                yield return new WaitForSeconds(5f);
                yield return Capture($"heated_{f.Replace("(", "").Replace(")", "")}_{celsius:0}");
                Verify("heated_" + f, "solid~" + expected);
                if (f != "CuCO3" && f != "ZnO") continue;
                SetSlider<TemperatureSliderView>(25f);
                yield return new WaitForSeconds(5f);
                yield return Capture("cooled_" + f);
                Expect("cooled " + f, (ShownText("solid") ?? "").Length > 0 == (f == "CuCO3"), ShownText("solid"));
            }
            SetUp("Fe", null, 1000f);
            yield return new WaitForSeconds(5f);
            yield return Capture("red_hot_iron");
            SetUp("I2", null, 130f);
            SetArabic(true);
            yield return new WaitForSeconds(5f);
            yield return Capture("heated_iodine_arabic");
            SetArabic(false);
            SetSlider<TemperatureSliderView>(25f);
            yield return new WaitForSeconds(0.5f);
        }

        private void Expect(string what, bool ok, string shown)
        {
            if (ok) checksPassed++; else checksFailed++;
            Debug.Log($"[TourCheck] {(ok ? "PASS" : "FAIL")} {what}  (shown: '{shown}')");
        }

        private IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outDir, $"{shot++:00}_{name}.png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            Debug.Log($"[ScreenshotTour] {path}");
        }

        private static void Select(string slot, string formula)
        {
            var view = FindObjectsOfType<ReagentDropdownView>(true).FirstOrDefault(v => v.name.StartsWith(slot));
            if (view == null) { Debug.LogWarning($"[ScreenshotTour] {slot} dropdown not found"); return; }
            if (string.IsNullOrEmpty(formula))
            {
                var dd = view.GetComponentInChildren<TMP_Dropdown>(true);
                if (dd != null) dd.value = 0;
                return;
            }
            view.SelectFormula(formula);
            if (view.GetSelectedValue() != formula)
                Debug.LogWarning($"[ScreenshotTour] {slot}: '{formula}' not available");
        }

        private static void SetMedium(string medium)
        {
            var dd = FindObjectOfType<MediumDropdownView>()?.GetComponentInChildren<TMP_Dropdown>(true);
            if (dd == null) return;
            int i = dd.options.FindIndex(o => o.text.IndexOf(medium, StringComparison.OrdinalIgnoreCase) >= 0);
            if (i >= 0) dd.value = i;
        }

        private static void SetSlider<T>(float value) where T : Component
        {
            var slider = FindObjectOfType<T>()?.GetComponentInChildren<Slider>(true);
            if (slider != null) slider.value = value;
        }

        private static void SetCatalyst(bool on)
        {
            // The DC switch is a copy of the catalyst row, so pick the catalyst row by name.
            var view = FindObjectsOfType<CatalystToggleView>(true).FirstOrDefault(v => v.name != "ElectricCurrentRow");
            var toggle = view != null ? view.GetComponentInChildren<Toggle>(true) : null;
            if (toggle != null) toggle.isOn = on;
        }

        private static void SetAmount(string row, string value)
        {
            var view = GameObject.Find(row)?.GetComponent<ReagentAmountView>();
            if (view != null && !string.IsNullOrEmpty(value) && double.TryParse(value, System.Globalization.NumberStyles.Float,
                                                System.Globalization.CultureInfo.InvariantCulture, out double v))
                view.SetValue(v);
        }

        private static void SetArabic(bool arabic) => ServiceLocator.Get<LanguageService>()?.SetArabic(arabic);

        private static void Type(string fieldName, string text)
        {
            var field = GameObject.Find(fieldName)?.GetComponent<TMP_InputField>();
            if (field == null) return;
            field.text = text;
            field.onEndEdit.Invoke(field.text);
        }

        // The panels open, close and clear the whole screen for the bench.
        private IEnumerator ScreenTour()
        {
            var screen = FindObjectOfType<LabScreenLayout>();
            screen.SetOpen(true, false);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("screen_controls");
            Verify("screen_controls", "drawers=controls");
            for (int i = 0; i < TextSize.Steps.Length; i++) Click(GameObject.Find("TextLarger")?.GetComponent<Button>());
            screen.SetOpen(true, true);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("text_largest");
            Expect("text largest", !TextSize.CanGrow, TextSize.Scale.ToString());
            SetArabic(true);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("text_largest_arabic");
            for (int i = 0; i < TextSize.Steps.Length; i++) Click(GameObject.Find("TextSmaller")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("text_smallest_arabic");
            Expect("text smallest", !TextSize.CanShrink, TextSize.Scale.ToString());
            SetArabic(false);
            TextSize.Change(TextSize.DefaultStep - TextSize.Step);
            var update = FindObjectOfType<UpdateNotice>();
            update.OnUpdateAvailable("99");
            yield return new WaitForSeconds(0.5f);
            yield return Capture("update_notice");
            SetArabic(true);
            yield return new WaitForSeconds(0.5f);
            yield return Capture("update_notice_arabic");
            SetArabic(false);
            Click(GameObject.Find("UpdateLater")?.GetComponent<Button>());
            yield return null;
            Expect("update notice closes", !update.Visible, "still there");
            screen.SetOpen(false, true);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("screen_results");
            Verify("screen_results", "drawers=results");
            Click(GameObject.Find("FullViewHandle")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("screen_full_view");
            Verify("screen_full_view", "drawers=none");
            Click(GameObject.Find("FullViewHandle")?.GetComponent<Button>());
            screen.SetOpen(true, false);
            yield return new WaitForSeconds(0.8f);
        }

        // Temperature and electrolysis current typed as numbers, also with Arabic digits.
        private IEnumerator TypedNumbersTour()
        {
            ResetConditions();
            Select("ReagentA", "H2O");
            Select("ReagentB", null);
            Type("TemperatureField", "87.5");
            yield return new WaitForSeconds(0.3f);
            Verify("typed_temperature", "input=87.5 °C, 0 A");
            Type("TemperatureField", "٣٠");
            Type("CurrentField", "٢٫٥");
            yield return new WaitForSeconds(0.3f);
            Verify("typed_current", "input=30 °C, 2.5 A");
            var controls = GameObject.Find("ControlsDrawer")?.GetComponent<ScrollRect>();
            if (controls != null) controls.verticalNormalizedPosition = 0f;   // the current is the last row
            yield return new WaitForSeconds(0.3f);
            yield return Capture("typed_numbers");
            if (controls != null) controls.verticalNormalizedPosition = 1f;
            Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
            yield return new WaitForSeconds(9f);
            yield return Capture("typed_electrolysis");
            Verify("typed_electrolysis", "elec~2.5 A;elec~H<sub>2</sub>;elec~O<sub>2</sub>");
        }

        // The same lab in Arabic; every text that has no translation is logged.
        private IEnumerator ArabicTour()
        {
            SetArabic(true);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("ar_electrolysis");
            var screen = FindObjectOfType<LabScreenLayout>();
            screen.SetOpen(true, false);
            ResetConditions();
            Select("ReagentA", "AgNO3");
            Select("ReagentB", "NaCl");
            yield return new WaitForSeconds(1f);
            yield return Capture("ar_controls");
            Click(GameObject.Find("Shelf_Household")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("ar_picker");
            Click(GameObject.Find("ClosePicker")?.GetComponent<Button>());
            Verify("ar_controls", "arabic=yes");

            Click(GameObject.Find("PredictButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("ar_predict");
            Click(GameObject.Find("PredictClose")?.GetComponent<Button>());

            foreach (var pair in new[] { "AgNO3|NaCl", "Zn|HCl", "Mg|O2", "NH4NO3|H2O", "HCl|NaOH" })
            {
                var p = pair.Split('|');
                Select("ReagentA", p[0]);
                Select("ReagentB", p[1]);
                yield return new WaitForSeconds(0.3f);
                Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
                yield return new WaitForSeconds(7f);
                yield return Capture("ar_bench_" + p[0]);
                foreach (string tab in new[] { "Result", "Assistant", "Progress" })
                {
                    Click(GameObject.Find(tab + "Tab")?.GetComponent<Button>());
                    yield return new WaitForSeconds(0.6f);
                    yield return CaptureScrolled("ar_" + tab.ToLowerInvariant() + "_" + p[0]);
                }
            }
            Click(GameObject.Find("AssistantTab")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.4f);
            foreach (string chip in new[] { "WhyThisResultChip", "WhatToChangeChip", "SafetyChip", "TryNextChip" })
            {
                Click(GameObject.Find(chip)?.GetComponent<Button>());
                yield return new WaitForSeconds(0.8f);
                yield return Capture("ar_assistant_" + chip.Replace("Chip", string.Empty));
            }
            yield return CaptureScrolled("ar_assistant");
            Click(GameObject.Find("LearnTab")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return CaptureScrolled("ar_learn");
            Click(GameObject.Find("TestsTab")?.GetComponent<Button>());
            Click(GameObject.Find("TitrationSetup")?.GetComponent<Button>());
            Click(GameObject.Find("Add5")?.GetComponent<Button>());
            yield return new WaitForSeconds(1f);
            yield return CaptureScrolled("ar_tests");
            Click(GameObject.Find("PeriodicTableButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("ar_periodic_table");
            FindObjectOfType<PeriodicTableView>(true)?.Close();

            var missing = UiLocalizer.Instance != null ? UiLocalizer.Instance.Missing.OrderBy(t => t).ToList() : new System.Collections.Generic.List<string>();
            foreach (string text in missing) Debug.Log("[TourMissing] " + text.Replace("\n", "\\n"));
            Debug.Log($"[TourMissing] TOTAL {missing.Count}");

            SetArabic(false);
            yield return new WaitForSeconds(0.6f);
            Verify("english_again", "arabic=no");
        }

        /// <summary>One screenshot per page of the open column (at most four).</summary>
        private IEnumerator CaptureScrolled(string name)
        {
            var scroll = FindObjectsOfType<ScrollRect>().FirstOrDefault(s => s.name.EndsWith("Scroll") && s.isActiveAndEnabled);
            if (scroll == null) { yield return Capture(name); yield break; }
            Canvas.ForceUpdateCanvases();
            float page = scroll.viewport.rect.height, length = scroll.content.rect.height;
            int pages = Mathf.Clamp(Mathf.CeilToInt(length / Mathf.Max(1f, page)), 1, 4);
            for (int i = 0; i < pages; i++)
            {
                scroll.verticalNormalizedPosition = pages == 1 ? 1f : 1f - i / (pages - 1f);
                yield return new WaitForSeconds(0.3f);
                yield return Capture(pages == 1 ? name : name + "_" + (i + 1));
            }
            scroll.verticalNormalizedPosition = 1f;
        }

        // ── Stage 6: titration and flame test, driven through the Tests tab ──

        private IEnumerator TitrationTour()
        {
            // 20 mL of 1.0 M HCl titrated with 1.0 M NaOH: equivalence at 20.00 mL.
            Select("ReagentA", "HCl");
            Select("ReagentB", "NaOH");
            SetAmount("ReagentAAmountRow", "20");
            yield return new WaitForSeconds(0.8f);
            Click(GameObject.Find("TestsTab")?.GetComponent<Button>());
            Click(GameObject.Find("TitrationSetup")?.GetComponent<Button>());
            for (int i = 0; i < 4 && !(ShownText("titr") ?? "").Contains("Phenolphthalein"); i++)
            {
                Click(GameObject.Find("IndicatorButton")?.GetComponent<Button>());
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);
            yield return Capture("titration_a_setup");
            Verify("titration_setup", "tsetup~Equivalence point at <b>20.00 mL</b>;phv=0.00;phc~titration;titr~no titrant added yet");

            for (int i = 0; i < 3; i++) Click(GameObject.Find("Add5")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.5f);
            yield return Capture("titration_b_15ml");
            Verify("titration_15ml", "titr~Added <b>15.00 mL</b>;titr~pH <b>0.85</b>;titr~before the equivalence point;phv=0.85;titr~Phenolphthalein: <b>colourless</b>");

            for (int i = 0; i < 5; i++) Click(GameObject.Find("Add1")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.5f);
            yield return Capture("titration_c_equivalence");
            Verify("titration_20ml", "titr~pH <b>7.00</b>;titr~equivalence point;phv=7.00;tc~calculated from ΔH_neut");

            for (int i = 0; i < 5; i++) Click(GameObject.Find("Add1")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.5f);
            yield return Capture("titration_d_25ml");
            Verify("titration_25ml", "titr~pH <b>13.05</b>;titr~after the equivalence point;phv=13.05;titr~Phenolphthalein: <b>pink</b>;vol=45 mL");

            // Weak acid: 20 mL of 1.0 M vinegar (CH3COOH) with 1.0 M NaOH — buffer, pH = pKa at
            // 10 mL, a basic equivalence point at 20 mL; phenolphthalein suits it.
            Select("ReagentA", "CH3COOH");
            SetAmount("ReagentAAmountRow", "20");   // a new reagent starts at its default 25 mL
            yield return new WaitForSeconds(0.8f);
            Click(GameObject.Find("TitrationSetup")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.2f);
            yield return Capture("titration_e_weak_acid");
            Verify("titration_weak_acid", "tsetup~Half-equivalence at <b>10.00 mL</b>;tsetup~Equivalence point at <b>20.00 mL</b>;titr~pH <b>2.38</b>;titr~Suitable");

            for (int i = 0; i < 2; i++) Click(GameObject.Find("Add5")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.5f);
            yield return Capture("titration_f_weak_half");
            Verify("titration_weak_half", "titr~pH <b>4.76</b>;titr~half-equivalence point;phv=4.76");

            for (int i = 0; i < 2; i++) Click(GameObject.Find("Add5")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.5f);
            yield return Capture("titration_g_weak_equivalence");
            Verify("titration_weak_equivalence", "titr~pH <b>9.23</b>;titr~basic (pH above 7);phv=9.23");

            // Vinegar with an acid is refused with the reason.
            Select("ReagentB", "HCl");
            yield return new WaitForSeconds(0.8f);
            Click(GameObject.Find("TitrationSetup")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.2f);
            Verify("titration_acid_acid", "tsetup~Not supported;tsetup~both solutions are acids;phv=hidden");
        }

        private IEnumerator FlameTour()
        {
            foreach (var test in new[]
            {
                "NaCl|flame~yellow-orange;flame~(Na⁺);salt=yes",
                "CuSO4|flame~blue-green;flame~(Cu²⁺);salt=yes",
                "LiOH|flame~crimson;flame~(Li⁺);salt=yes",
                "KMnO4|flame~Not supported;flame~Mn is not in this flame-test table;salt=no",
            })
            {
                var p = test.Split('|');
                Select("ReagentA", p[0]);
                yield return new WaitForSeconds(0.6f);
                Click(GameObject.Find("FlameButton")?.GetComponent<Button>());
                yield return new WaitForSeconds(1.5f);
                yield return Capture("flame_" + p[0]);
                Verify("flame_" + p[0], p[1]);
            }
        }

        // ── Burn bench (combustion on a watch glass) ──────────────────

        private IEnumerator BurnTour()
        {
            Click(GameObject.Find("TestsTab")?.GetComponent<Button>());
            Click(GameObject.Find("BurnOpen")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);

            // fuel button | add button × times | salts | checks while burning | checks before lighting (optional)
            foreach (var test in new[]
            {
                "Fuel_Ethanol|BurnAdd0*2||burn~Flame about;burn~<b>blue</b>",
                "Fuel_Ethanol|BurnAdd1*1||burn~Flame about;burn~1366.8 kJ;burn~C<sub>2</sub>H<sub>5</sub>OH + 3O<sub>2</sub>|burn~pool 3.9 cm wide",
                "Fuel_Ethanol|BurnAdd2*2||burn~Flame about",
                "Fuel_Methanol|BurnAdd1*2|H3BO3|burn~bright green",
                "Fuel_Methanol|BurnAdd1*2|KCl|burn~lilac",
                "Fuel_Methanol|BurnAdd1*2|KCl,NaCl|burn~yellow-orange;burn~hides the other colours",
                "Fuel_Methanol|BurnAdd1*2|CuCl2|burn~blue-green",
                "Fuel_Hexane|BurnAdd2*1||burn~hot soot",
                "Fuel_Magnesium|BurnAdd2*1||burn~2Mg + O<sub>2</sub>;burn~dazzling white",
                "Fuel_Sulfur|BurnAdd2*1||burn~<b>blue</b>",
                "Fuel_Iron_wool|BurnAdd2*1||burn~orange sparks",
            })
            {
                var p = test.Split('|');
                Click(GameObject.Find(p[0])?.GetComponent<Button>());
                var add = p[1].Split('*');
                for (int i = 0; i < int.Parse(add[1]); i++) Click(GameObject.Find(add[0])?.GetComponent<Button>());
                foreach (var salt in p[2].Split(',').Where(s => s.Length > 0)) Click(GameObject.Find("Salt_" + salt)?.GetComponent<Button>());
                if (p.Length > 4) Verify("burn_ready", p[4]);
                Click(GameObject.Find("BurnLight")?.GetComponent<Button>());
                yield return new WaitForSeconds(2.5f);
                string name = "burn_" + p[0].Substring(5) + "_" + p[1].Replace("*", "x") + (p[2].Length > 0 ? "_" + p[2].Replace(',', '_') : string.Empty);
                yield return Capture(name);
                Verify(name, p[3]);

                if (p[2] == "KCl,NaCl")
                {
                    Click(GameObject.Find("BurnCobalt")?.GetComponent<Button>());
                    yield return new WaitForSeconds(0.6f);
                    yield return Capture("burn_cobalt_glass");
                    Verify("burn_cobalt_glass", "burn~lilac;burn~absorbs sodium's yellow");
                    Click(GameObject.Find("BurnCobalt")?.GetComponent<Button>());
                    Click(GameObject.Find("BurnAdd1")?.GetComponent<Button>());
                    Verify("burn_refuses_refuelling", "burn~Never add fuel to a burning dish");
                    Click(GameObject.Find("BurnCover")?.GetComponent<Button>());
                    yield return new WaitForSeconds(0.6f);
                    Verify("burn_cover", "burn~no oxygen reaches the fuel");
                }
            }
            Click(GameObject.Find("BurnOpen")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("burn_closed");
            Verify("burn_closed", "burn=closed");
        }

        // ── Air bench (rust, tarnish, water from the air) ──────────────

        private IEnumerator ExposureTour()
        {
            Click(GameObject.Find("TestsTab")?.GetComponent<Button>());
            Click(GameObject.Find("ExposureOpen")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("air_closed_jar");
            Verify("air_closed_jar", "air~Fresh from the closed jar");

            // sample | air (empty = the suggested one) | clicks on Faster | seconds to wait, one picture each | checks at the end
            foreach (var test in new[]
            {
                "Fe||0|2,8,12|air~rust;air~FeO(OH) formed",
                "Fe|Sea|1|3,8|air~crust of rust",
                "Fe|Room|1|4|air~No rust",
                "Cu||0|2,14|air~green patina",
                "Zn||0|6|air~dull grey layer",
                "Al|Room|0|1|air~no change",
                "Al||0|8|air~the metal below is sound",
                "Li||1|2,8|air~hydroxide",
                "Na||0|1,8|air~Hydrogen given off",
                "Na||1|3,8|air~No metal is left",
                "Na||2|4,6|air~dry white crust",
                "K||0|1,6|air~Hydrogen given off",
                "K||2|3,6|air~still dissolved in water",
                "NaOH||0|1,4,12|air~puddle",
                "CuSO4||0|2,5,14|air~Fully blue",
                "CuSO4|Dry|1|5|air~too dry for the blue salt",
            })
            {
                var p = test.Split('|');
                Click(GameObject.Find("Expose_" + p[0])?.GetComponent<Button>());
                if (p[1].Length > 0) Click(GameObject.Find("Air_" + p[1])?.GetComponent<Button>());
                for (int i = 0; i < int.Parse(p[2]); i++) Click(GameObject.Find("ExposureFaster")?.GetComponent<Button>());
                Click(GameObject.Find("ExposureStart")?.GetComponent<Button>());
                string name = $"air_{p[0]}_{(p[1].Length > 0 ? p[1] : "usual")}_x{p[2]}";
                int shotNo = 0;
                foreach (string wait in p[3].Split(','))
                {
                    yield return new WaitForSeconds(float.Parse(wait, System.Globalization.CultureInfo.InvariantCulture));
                    yield return Capture(name + "_" + (char)('a' + shotNo++));
                }
                Verify(name, p[4]);
            }

            SetArabic(true);
            yield return new WaitForSeconds(0.6f);
            yield return Capture("air_arabic");
            Click(GameObject.Find("Expose_Fe")?.GetComponent<Button>());
            Click(GameObject.Find("ExposureStart")?.GetComponent<Button>());
            yield return new WaitForSeconds(3f);
            yield return Capture("air_arabic_sheet");
            Click(GameObject.Find("Expose_NaOH")?.GetComponent<Button>());
            yield return new WaitForSeconds(2.5f);
            yield return Capture("air_arabic_closed_dish");
            SetArabic(false);

            // Only one bench has the camera.
            Click(GameObject.Find("BurnOpen")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            Verify("air_gives_way_to_burning", "air=closed");
            Expect("burning is open", (ShownText("burn") ?? "closed") != "closed", ShownText("burn"));   // with the fuel chosen last
            Click(GameObject.Find("ExposureOpen")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            Verify("burning_gives_way_to_air", "burn=closed;air~Time in air");
            Click(GameObject.Find("ExposureOpen")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("air_bench_left");
            Verify("air_bench_left", "air=closed");
        }

        // ── Heating lab (physical change) ─────────────────────────────

        private IEnumerator HeatingTour()
        {
            Select("ReagentA", "H2O");
            Select("ReagentB", null);
            SetAmount("ReagentAAmountRow", "50");
            SetSlider<TemperatureSliderView>(25f);
            yield return new WaitForSeconds(0.8f);
            Click(GameObject.Find("TestsTab")?.GetComponent<Button>());
            Click(GameObject.Find("HeatButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(1.0f);
            yield return Capture("heating_a_warming");
            Verify("heating_warming", "heat~liquid;heat~heater on;heat~evaporation;tc~heating model");

            // 50 mL of water reaches 99.97 °C after ~52 simulated seconds at 300 W (≈ 2.6 s here at
            // normal frame rates). Wait for the model to say "boiling" (slow frames slow the simulated
            // clock), then let the thermometer settle, as a student would, before reading it.
            var tests = FindObjectOfType<LabTestsView>(true);
            for (float t = 0f; t < 20f && (tests == null || !tests.HeatingText.Contains("boiling")); t += 0.25f)
                yield return new WaitForSeconds(0.25f);
            yield return new WaitForSeconds(2.5f);
            yield return ThermometerSteady();
            yield return Capture("heating_b_boiling");
            Verify("heating_boiling", "heat~boiling;heat~100.0 °C;heat~latent;tv=100.0 °C;phv=hidden;volc~liquid left");

            Click(GameObject.Find("HeaterOffButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(2f);
            yield return Capture("heating_c_heater_off");
            Verify("heating_off", "heat~liquid;heat~heater off;heat~cools towards room temperature");

            Click(GameObject.Find("HeatResetButton")?.GetComponent<Button>());
            Click(GameObject.Find("FrozenButton")?.GetComponent<Button>());
            Click(GameObject.Find("HeatButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(1f);
            yield return Capture("heating_d_ice_melting");
            Verify("heating_ice", "heat~melting;heat~0.0 °C;heat~mL solid");
            Click(GameObject.Find("HeatResetButton")?.GetComponent<Button>());
            Click(GameObject.Find("FrozenButton")?.GetComponent<Button>());

            // Substances without sourced data, and one that reacts when heated.
            Select("ReagentA", "CH3OH");
            yield return new WaitForSeconds(0.6f);
            Click(GameObject.Find("HeatButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("heating_e_no_data");
            Verify("heating_no_data", "heat~Not supported;heat~no sourced heat-capacity");
            Select("ReagentA", "NaHCO3");
            yield return new WaitForSeconds(0.6f);
            Click(GameObject.Find("HeatButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            Verify("heating_decomposes", "heat~decomposes when heated;heat~chemical change");
            Click(GameObject.Find("HeatResetButton")?.GetComponent<Button>());
        }

        // ── Periodic table ─────────────────────────────────────────────

        // Learn tab: the first guided experiment from start to finish, checked against the live controls.
        private IEnumerator LearnTour()
        {
            ResetConditions();
            Select("ReagentA", "Mg");
            Select("ReagentB", "O2");
            Click(GameObject.Find("LearnTab")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("learn_list");
            Verify("learn_list", "learnlist~learn_neutralisation: Acid-Base;learnlist~learn_electrolysis: Electrochemistry");

            var learn = FindObjectOfType<LearnView>(true);
            learn.Begin("learn_neutralisation");
            yield return new WaitForSeconds(0.6f);
            Verify("learn_step1_waiting", "learn~Acid meets base;learn~Step 1 of 3;learn~Waiting: choose HCl and NaOH");
            Select("ReagentA", "HCl");
            Select("ReagentB", "NaOH");
            yield return new WaitForSeconds(0.8f);
            yield return Capture("learn_step1_done");
            Verify("learn_step1_done", "learn~✓ Done;learn~Look:;learn~about pH 0");

            Click(GameObject.Find("LearnNext")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.4f);
            Verify("learn_step2_waiting", "learn~Step 2 of 3;learn~Waiting: press Mix");
            Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
            yield return new WaitForSeconds(6f);
            yield return Capture("learn_step2_done");
            Verify("learn_step2_done", "learn~✓ Done;learn~55.8 kJ for every mole of water;tc~calculated from ΔH_neut");

            Click(GameObject.Find("LearnNext")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.4f);
            Verify("learn_step3", "learn~Step 3 of 3;learn~Look and read");
            Click(GameObject.Find("LearnNext")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("learn_complete");
            Verify("learn_complete", "learn~Experiment complete;learn~Acid + base → salt + water");
            Click(GameObject.Find("LearnNext")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            Verify("learn_list_done", "learnlist~learn_neutralisation: Acid-Base  ·  ●○○○○  ·  about 3 min  ·  <color=#4DD980>✓ done");
        }

        // Predict: answer for HCl + NaOH (25 + 25 mL), mix, and read the comparison.
        private IEnumerator PredictTour()
        {
            ResetConditions();
            Select("ReagentA", "HCl");
            Select("ReagentB", "NaOH");
            SetAmount("ReagentAAmountRow", "25");
            SetAmount("ReagentBAmountRow", "25");
            yield return new WaitForSeconds(0.6f);
            Click(GameObject.Find("PredictButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            var predict = FindObjectOfType<PredictView>(true);
            predict.Answer(0, false, false);
            yield return new WaitForSeconds(0.4f);
            yield return Capture("predict_questions");
            Verify("predict_open", "predict~what do you think will happen");
            Click(GameObject.Find("PredictMix")?.GetComponent<Button>());
            yield return new WaitForSeconds(5.5f);
            yield return Capture("predict_result");
            Verify("predict_result", "predict~3 of 3 right;predict~calculated from your amounts: +6.7 °C;predict~no product is a gas");
            Click(GameObject.Find("PredictClose")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.4f);
        }

        private static void ResetConditions()
        {
            Select("ReagentC", null);
            Select("ReagentD", null);
            SetSlider<TemperatureSliderView>(25f);
            SetSlider<StirringSliderView>(0.5f);
            SetSlider<GrindingSliderView>(0.5f);
            SetCatalyst(false);
            SetCurrent(false);
        }

        // Category bar, household products, dilution and the live contents panel.
        private IEnumerator MaterialPickerTour()
        {
            ResetConditions();
            Click(GameObject.Find("ResultTab")?.GetComponent<Button>());
            Click(GameObject.Find("Shelf_Household")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("picker_a_household");
            Verify("picker_household", "cards=17");

            Click(GameObject.Find("Card_vinegar")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            Verify("picker_vinegar", "ra=CH3COOH;pick~0.833 M;cont~0.833 M;phv=2.42");
            Click(GameObject.Find("Card_baking_soda")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("picker_b_vinegar_soda");

            Click(FindObjectOfType<MixButtonView>()?.GetComponentInChildren<Button>(true));
            yield return new WaitForSeconds(8f);
            yield return Capture("picker_c_fizz");
            // 25 mL of 0.833 M = 20.8 mmol acid; 2 g NaHCO3 = 23.8 mmol, so 2.98 mmol of it is left.
            Verify("contents_fizz", "cont~NaHCO3 2.98;cont~CO2 20.8;ionic~CH<sub>3</sub>COOH;why~CO₂");

            Click(GameObject.Find("Shelf_Indicators")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("picker_d_indicators");
            Verify("picker_indicators", "cards=3");
            Click(GameObject.Find("Shelf_Acids")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.4f);
            Click(GameObject.Find("Dilution_100")?.GetComponent<Button>());
            Click(GameObject.Find("Card_HCl")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.6f);
            yield return Capture("picker_e_dilute_acid");
            Verify("picker_dilute_acid", "ra=HCl;pick~0.01 M;phv=2.00");
            Click(GameObject.Find("ClosePicker")?.GetComponent<Button>());
        }

        private IEnumerator PeriodicTableTour()
        {
            Click(GameObject.Find("PeriodicTableButton")?.GetComponent<Button>());
            yield return new WaitForSeconds(1f);
            yield return Capture("periodic_a_table");
            Verify("periodic_open", "ptn=118");
            var view = FindObjectOfType<PeriodicTableView>(true);
            if (view == null) yield break;

            view.SetSearch("26");
            yield return new WaitForSeconds(0.6f);
            yield return Capture("periodic_b_iron");
            Verify("periodic_iron_card", "eca~Iron;eca~transition metal;eca~1811 K | 1538 °C | 2800 °F;eco=3dz²;ecl=yes");
            Verify("periodic_iron", "ptn=1;ptd~Iron;ptd~55.845;ptd~1811 K;ptd~IN THIS LAB;ptd~Reactions in the lab");

            view.SetSearch("118");
            yield return new WaitForSeconds(0.5f);
            yield return Capture("periodic_c_oganesson");
            Verify("periodic_og", "ptd~Oganesson;ptd~predicted;ptd~Standard atomic weight: <b>none</b>");

            view.SetSearch("2");
            yield return new WaitForSeconds(0.4f);
            Verify("periodic_he", "ptd~Helium;ptd~not at 1 atm;ptd~does not solidify");

            yield return ElementCardTour(view);

            view.SetSearch("");
            view.SetCategory("halogen");
            yield return new WaitForSeconds(0.5f);
            yield return Capture("periodic_d_halogens");
            Verify("periodic_halogens", "ptn=6");
            view.SetCategory(null);

            view.SetSearch("11");
            yield return new WaitForSeconds(0.5f);
            yield return Capture("periodic_e_sodium");
            Verify("periodic_na", "ptd~Sodium;ptd~Flame test: <b>intense yellow-orange</b>;ptd~As the element");
            Click(GameObject.Find("UseAsReagentA_Na")?.GetComponent<Button>());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("periodic_f_back_in_lab");
            Verify("periodic_use", "ra=Na;ptopen=no");
        }

        /// <summary>One element of each kind of sample, the lamp, and the lower half of the card.</summary>
        private IEnumerator ElementCardTour(PeriodicTableView view)
        {
            foreach (int z in new[] { 80, 35, 17, 16, 79, 87 })
            {
                view.SetSearch(z.ToString());
                yield return new WaitForSeconds(0.6f);
                yield return Capture("element_card_" + view.Selected.symbol);
            }
            Verify("card_francium", "eca~no visible sample has ever been made");

            view.SetSearch("10");
            yield return new WaitForSeconds(0.4f);
            Click(GameObject.Find("DischargeLamp")?.GetComponent<Button>());
            yield return new WaitForSeconds(1f);
            yield return Capture("element_card_Ne_lamp");
            Verify("card_neon", "eca~Neon;eca~noble gas;ecg=yes;ecl=yes");

            view.SetSearch("29");
            yield return new WaitForSeconds(0.4f);
            Click(GameObject.Find("NextOrbital")?.GetComponent<Button>());
            Verify("card_copper", "eco=3dxz");
            var scroll = view.Card.GetComponentInParent<ScrollRect>();
            foreach (float at in new[] { 340f, 720f })
            {
                scroll.content.anchoredPosition = new Vector2(0f, at);
                yield return new WaitForSeconds(0.5f);
                yield return Capture("element_card_Cu_" + (int)at);
            }
        }

        // ── Checks on what the UI actually shows ───────────────────────

        private void Verify(string step, string spec)
        {
            foreach (var check in spec.Split(';'))
            {
                if (string.IsNullOrEmpty(check)) continue;
                bool exact = check.Contains("=") && (check.IndexOf('=') < check.IndexOf('~') || !check.Contains("~"));
                int at = exact ? check.IndexOf('=') : check.IndexOf('~');
                string key = check.Substring(0, at), expected = check.Substring(at + 1);
                string actual = ShownText(key);
                bool ok = actual != null && (exact ? actual == expected : actual.Contains(expected));
                if (ok) checksPassed++; else checksFailed++;
                Debug.Log($"[TourCheck] {(ok ? "PASS" : "FAIL")} {step}: {check}" + (ok ? "" : $"  (shown: '{actual}')"));
            }
        }

        private static string ShownText(string key)
        {
            switch (key)
            {
                case "panel":  return Texts("StoichiometryPanel", "Body");
                case "phv":    return CardLine("PhCard", 1) ?? "hidden";   // no card without a calculated pH
                case "phc":    return CardLine("PhCard", 2);
                case "tc":     return CardLine("TemperatureCard", 2);
                case "tv":     return CardLine("TemperatureCard", 1);
                case "labelA": return CardLine("ReagentALabel", 2);
                case "labelB": return CardLine("ReagentBLabel", 2);
                case "note":   return Texts("ReactionHeadline", "Status");
                case "titr":   return FindObjectOfType<LabTestsView>(true)?.TitrationText;
                case "tsetup": return Texts("TitrationPanel", "Setup");
                case "air":    return FindObjectOfType<ExposureLabView>(true)?.ShownText;
                case "burn":   return FindObjectOfType<BurnLabView>(true)?.ShownText;
                case "flame":  return FindObjectOfType<LabTestsView>(true)?.FlameText;
                case "vol":    return CardLine("VolumeTag", 1);
                case "heat":   return FindObjectOfType<LabTestsView>(true)?.HeatingText;
                case "ptn":    return FindObjectOfType<PeriodicTableView>(true)?.VisibleCount.ToString();
                case "ptd":    return FindObjectOfType<PeriodicTableView>(true)?.DetailText;
                case "eca":    return FindObjectOfType<PeriodicTableView>(true)?.Card.CardText;
                case "eco":    return FindObjectOfType<PeriodicTableView>(true)?.Card.OrbitalShown;
                case "ecl":    var lines = FindObjectOfType<PeriodicTableView>(true); return lines == null ? null : lines.Card.LineCount > 0 ? "yes" : "no";
                case "ecg":    var lampCard = FindObjectOfType<PeriodicTableView>(true); return lampCard == null ? null : lampCard.Card.LampOn ? "yes" : "no";
                case "ptopen": var pt = FindObjectOfType<PeriodicTableView>(true); return pt == null ? null : pt.IsOpen ? "yes" : "no";
                case "ra":     return FindObjectsOfType<ReagentDropdownView>(true).FirstOrDefault(v => v.name.StartsWith("ReagentA"))?.GetSelectedValue();
                case "volc":   return CardLine("VolumeTag", 2);
                case "prec":   return CardLine("PrecipitateTag", 1);
                case "precc":  return CardLine("PrecipitateTag", 2);
                case "boil":   return FindObjectOfType<LabBench3D>()?.BoilingText;
                case "solid":  return FindObjectOfType<LabBench3D>()?.HeatText;
                case "liq":    return FindObjectOfType<LabBench3D>()?.LiquidColourText;
                case "learn":  return FindObjectOfType<LearnView>(true)?.StepText;
                case "cont":   return FindObjectOfType<ContentsPanelView>(true)?.ContentsText;
                case "why":    return FindObjectOfType<ContentsPanelView>(true)?.WhyText;
                case "ionic":  return FindObjectOfType<ContentsPanelView>(true)?.IonicText;
                case "beakerml":   return FindObjectOfType<LabBench3D>()?.BeakerMl.ToString("0");
                case "cylinderml": return FindObjectOfType<PourFlask>()?.Scale.CapacityMl.ToString("0");
                case "pick":   return FindObjectOfType<MaterialPickerView>(true)?.InfoText;
                case "cards":  return FindObjectOfType<MaterialPickerView>(true)?.CardCount.ToString();
                case "learnlist": return FindObjectOfType<LearnView>(true)?.ListText;
                case "predict": return FindObjectOfType<PredictView>(true)?.CardText;
                case "beaker": var bench = FindObjectOfType<LabBench3D>(); return bench == null ? null
                    : bench.BeakerTemperatureC.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + (bench.HeatFromAmounts ? " held" : "");
                case "pressure": return FindObjectOfType<LabBench3D>()?.PressureText;
                case "lid": return FindObjectOfType<LabBench3D>()?.SealedLidVisible == true ? "yes" : "no";
                case "salt": return FindObjectOfType<LabTestRigs>()?.SampleOnLoopVisible == true ? "yes" : "no";
                case "exploded": var bridge = FindObjectOfType<SimulationBridge>(); return bridge != null && bridge.CurrentState.HasExploded ? "yes" : "no";
                case "closed": var input = FindObjectOfType<LabInputController>(); return input != null && input.CurrentInput.IsClosedContainer ? "yes" : "no";
                case "elec":   return FindObjectOfType<LabBench3D>()?.ElectrolysisText;
                case "input":  var typed = FindObjectOfType<LabInputController>(); return typed == null ? null
                    : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.##} °C, {1:0.###} A", typed.CurrentInput.Temperature,
                                    typed.CurrentInput.HasElectricCurrent ? typed.CurrentInput.CurrentAmps : 0f);
                case "drawers": var layout = FindObjectOfType<LabScreenLayout>(); return layout == null ? null
                    : layout.ControlsOpen ? layout.ResultsOpen ? "both" : "controls" : layout.ResultsOpen ? "results" : "none";
                case "arabic": var handle = GameObject.Find("FullViewHandle")?.GetComponentInChildren<TMP_Text>(); return handle == null ? null
                    : handle.isRightToLeftText ? "yes" : "no";
                default:       return null;
            }
        }

        private static Transform Named(string name)
            => FindObjectsOfType<RectTransform>(true).FirstOrDefault(t => t.name == name && t.gameObject.activeInHierarchy);

        private static string Texts(string parent, string child)
        {
            var root = Named(parent);
            var t = root != null ? root.Find(child)?.GetComponent<TMP_Text>() : null;
            return t != null ? t.text : null;
        }

        /// <summary>Line of a pinned card: 0 title, 1 value, 2 caption.</summary>
        /// <summary>
        /// Waits (at most 15 s) until the thermometer has shown the same value for 2 s: the probe eases
        /// towards its value (time constant 0.4 s), and slow frames (phone layout) can leave a large
        /// jump unfinished. One unchanged second can still leave ~0.05 K to go; two leave < 0.005 K.
        /// </summary>
        private static IEnumerator ThermometerSteady()
        {
            string last = CardLine("TemperatureCard", 1);
            int unchanged = 0;
            for (float t = 0f; t < 15f && unchanged < 2; t += 1f)
            {
                yield return new WaitForSeconds(1f);
                string now = CardLine("TemperatureCard", 1);
                unchanged = now == last ? unchanged + 1 : 0;
                last = now;
            }
        }

        private static string CardLine(string card, int line)
        {
            var root = Named(card);
            if (root == null) return null;
            var texts = root.GetComponentsInChildren<TMP_Text>(true);
            return line < texts.Length ? texts[line].text : null;
        }

        private static void SetCurrent(bool on)
        {
            var toggle = GameObject.Find("ElectricCurrentRow")?.GetComponentInChildren<Toggle>(true);
            if (toggle != null) toggle.isOn = on;
        }

        private static void Click(Button button)
        {
            if (button != null && button.interactable) button.onClick.Invoke();
        }
    }
}
