# Project Status

Last reviewed: `2026-12-24`

## Mixtures of one to four substances (2026-12-24)

- `MixSequence` keeps a mixture as a pool of ions, molecules, solids and gases and runs the stored reactions one after the other on it, by the ions they use and not by the bottles they name. A step needs an ion product above Ksp; what an excess takes up again dissolves. Colour, precipitate, pH, temperature and the contents panel read the resulting `MixOutcome`.
- `NoReaction` explains a mixture in which nothing happens (ions stay dissolved, activity series, oxide layer, a floating liquid, dry solids ...). Where no rule and no data apply, the lab says that it has no data; it never says that such a mixture is harmless.
- `batch_010.py` added 381 reactions with their sources (817 now); `curate_011.py` corrects older entries, among them copper with dilute nitric acid (NO, not NO2). Entries marked `in_beaker` start from a solid that forms in the beaker and are not offered as reagents; `concentrated` ones run only as a pair of their own.
- Order of steps: a model. Real reactions overlap; the end is the same because each step goes to completion. Not modelled: equilibria that stop half-way, slow side reactions, the pH of a mixture with a weak base or metal ion that takes part. The panels say so.
- Of the 7260 pairs of the 121 reagents about a third has no data (rare gases with oxidisers, organic liquids with solids, and the like).
- `-chemlab-tour-mixtures` runs only the mixtures, in both languages. `MixSequenceTests` checks order, mass and charge balance, redissolving, the reasons and their Arabic texts.

## Readings of an acid-base mix, and an indicator (2026-12-24)

- `PhModel.AfterReaction` covers acetic acid with a strong base, with the titration's charge balance (buffer, equivalence, excess base). Weak bases, other weak acids and mixtures of a weak and a strong acid stay unsupported.
- `MixIndicatorView` (under the medium): phenolphthalein, bromothymol blue or methyl orange in an ordinary mix. `LabBench3D.TintWithIndicator` colours the liquid from the pH the meter shows; without a calculated pH nothing is coloured. Not modelled: phenolphthalein fading in strong base.
- The temperature and pH cards show the reading before mixing. `VisibleChange` decides from the data when a reaction has nothing to see, and `ReactionHeadline` says so on its status line.
- `-chemlab-tour-indicator` runs only these checks (about 5 minutes).

## Colours of substances and what heat does to them (2026-12-23)

- A weighed solid as reagent B lies in a weighing boat (`PourFlask`), not in the measuring cylinder.
- `SolutionColour`: colour of a liquid or gas from its absorption bands (Beer-Lambert, D65, CIE 1931) at the student's concentration and the width of the vessel. `Speciation` works out which absorbing ions are there, before and after the reaction, with their fast equilibria at the liquid's temperature. A liquid the model does not cover (`DissolvedMix.Known == false`) keeps its authored colour; so does a reaction with `color_from_indicator`.
- `HeatResponse`: melting, sublimation, decomposition, hot colours and red heat of 49 solids. Decomposition follows the highest temperature reached, the rest the temperature now.
- `PrecipitateModel` takes the temperature (van 't Hoff) for PbI2, PbCl2, PbBr2, AgCl, Ca(OH)2 and CaSO4.
- The bench side is `LabBench3D.Substances.cs`. The shader makes the liquid paler where the view ray through it is short.
- `tools/reactions/scientific_colours_009.py` brought `color_change` and the solids' `precipitate_color` in line; a test compares the stored liquid colours with the model.
- Approximate: band widths, the d-d bands of the chloro complexes, permanganate's red tail, and all colours of solids (chosen by eye). Not modelled: rates of decomposition, burning in air, Cr(VI) with pH.

## Full screen, typed numbers and Arabic (2026-12-22)

- `LabScreenLayout` / `LabScreenMetrics`: the bench fills the screen; controls and results are drawers sized in density-independent units for phone, tablet and desktop. `-chemlab-phone` and `-chemlab-tablet` preview those layouts on a desktop build.
- `NumberField`: temperature, electrolysis current (0-10 A) and amounts are typed; Arabic digits are accepted. The boxes have a border and show their unit; on a phone the temperature row stands at the top of the controls. `ElectrolysisModel` turns current and time into amounts with Faraday's law (bench time x60).
- Language: Arabic by default, switched with `LanguageButton`, stored in the save. Code and data stay in English; `UiLocalizer` translates each label just before it is drawn, using `ArabicUi` and `Resources/Data/ui_ar.txt`. A new English text needs a line there; the screenshot tour logs `[TourMissing]` for texts without one.
- Names, observations, conditions and explanations of the reactions are generated in Arabic from their data (`ReactionTextAr`, `ReactionWhyAr`), shorter than the authored English. Quoted source texts in the periodic table stay in English.
- `BenchFraming` moves and shrinks the bench so that the beaker (or the burette) and the reagent tags fit between the headline and the buttons; `PinnedCards` keeps its cards inside `LabScreenLayout.FreeLeft/FreeRight/FreeBottom/FreeTop`.
- Checked in Unity 2022.3.62f3 on Linux: 648 of 648 EditMode tests, player build, and the screenshot tour (209 checks) at phone (2400x1080), tablet (2048x1536) and desktop (1920x1080) sizes. Not run on a real phone or tablet; no Android or iOS build was made.
- Known, cosmetic: in English the category bar, picker and beaker-contents card stay Arabic; on a phone the pH card covers the top of the measuring cylinder.

## High-Level Summary

ChemLabSim is a Unity chemistry simulation project with:

- a legacy production path in `Assets/_Project`
- a newer V3 architecture in `Assets/_ProjectV3`
- secure reaction-data loading
- strong authored chemistry data coverage
- broad V3 gameplay/support systems with uneven implementation completeness

As of 2026-08-20, V3 execution is governed by a mandatory constitution at `docs/ai/constitution-v3.md` that enforces simulation-driven visuals, strict architecture boundaries, error-budget discipline, and 3-level testing evidence on every task.

## Repository Snapshot

- folders including root: `2166`
- files: `35105`
- authored gameplay/dev source files in primary authored areas: `182`
- C# files under `Assets`: `241`
- enabled build scenes: `4`
- custom gameplay prefabs detected: `0`
- TextMesh Pro example prefabs detected: `3`

## Current System Status

### Complete or largely present

- bootstrapping and startup flow
- secure reaction data pipeline
- legacy reaction evaluation
- V3 reaction engine
- save/load persistence
- progress, objective, challenge, achievement, and notebook systems
- editor/build automation presence

### Partial

- advanced chemistry simulation depth
- V3 UI composition maturity
- audio service implementation
- localization in current runtime behavior
- guided experiment delivery layer
- molecular and visual simulation polish

### Missing from current tree

- dedicated `Achievements` scene asset
- dedicated `Settings` scene asset

## Largest Code Areas

- legacy `LabController.cs` is the largest gameplay module at `4061` lines
- V3 has significant complexity in:
  - `UIController`
  - `ReactionVesselView`
  - `SimulationStepper`
  - molecular simulation classes
  - scene/editor setup scripts

## Stage 5 — quantities, stoichiometry, instruments (2026-10-14, branch `android/slice-5a-quantities`)

Stage 5 acceptance gate passed on 2026-10-15 (EditMode 312/312; LinuxPreview tour desktop and 20:9 phone, 0 exceptions, 23/23 UI checks each; Linux and Android builds). Done and verified:

- amounts per reagent (g / mg / mol / mmol / mL) with explicit "unsupported" results when the data is missing (`QuantityConverter`)
- molar mass from CIAAW 2021 atomic weights (`AtomicWeights`, `MolarMass`); ions/polymers rejected
- limiting reactant, excess left over, theoretical yield (`LimitingReactant` → `Stoichiometry.Solve`), shown in the Result tab (`StoichiometryPanelView`)
- material data: CRC densities (6 liquids) and bench-stock concentrations (42 solutions) are bottle configuration, kept apart from intrinsic properties (`tools/reactions/material_properties_003.py`)
- pH meter: strong acid/base, H2SO4 (Ka2), acetic acid (exact), strong acid + strong base neutralisation from amounts; everything else shows "not supported" with the reason (`PhModel`)
- thermometer labels each reading as set point / estimated / calculated (`Thermometry`)
- probe readings and reagent labels are UI cards pinned to the 3D bench (`PinnedCards`, `LabInstruments`)
- slice F (2026-10-15): end-to-end tests on the shipped data (`QuantityPathIntegrationTests`: materials.json → `LabInputController.AmountInputFor` → `ReactionEngine` → `ReactionController.StoichiometryEventFor` → panel / pH meter / label text), and `ScreenshotTour` checks that read the real UI after each amount experiment (`[TourCheck]` lines, 23 checks, desktop and phone)
- a reaction that did not proceed shows no pH and the panel says so; a partly proceeded one shows no pH
- temperature basis "calculated" renamed "simulated": the ΔH-driven reading runs in a model vessel, not the student's amounts
- 421 of 422 stored equations are balanced; rxn_122 (polyethene, `(C2H4)n`) is refused for amounts

Known limits:

- ~~reaction enthalpy exists for 1 of 422 reactions~~ — superseded 2026-10-18: 394 of 422 have a sourced ΔH° (see "Reaction enthalpies" below)
- the 3D animation runs in stoichiometric proportions, not the student's amounts (stated in the panel)
- gas volumes, salt hydrolysis, buffers and weak acid + base pH are not modelled
- not yet tested on a real Android device

## Stage 6 — titration and flame test (2026-10-15, branch `android/stage6-titration-flame`, stacked on Stage 5)

Verified (latest run): EditMode 314/314; LinuxPreview tour on desktop and 20:9 phone, 71 screenshots each, 0 exceptions, 55/55 UI checks each (titration at 0, 15, 20 and 25 mL, the weak-acid refusal, flame tests for NaCl, CuSO4, LiOH and KMnO4, and stale-state clearing); Linux and Android builds.

- Titration covers a strong acid with a strong base, in either order (`TitrationModel`, `LabTestsView`, `TitrationGraph`):
  - live pH-vs-volume plot, equivalence volume, and region text;
  - the pH probe reads the titration;
  - weak acids, H2SO4, acid + acid and base + base are refused with a reason.
- Flame test (`FlameTest`, `LabTestRigs`):
  - sourced table of 7 colouring metals, plus Mg, Al and Zn with no colour;
  - colours are illustrative and labelled as such;
  - pure metals, compounds with no metal, mixed colouring ions and metals not in the table are unsupported.
- Status: titration COMPLETE within the declared scope; flame test COMPLETE within the declared scope.

- Calculated temperature (`Calorimetry`): for a strong acid + strong base neutralisation, from a mix with volumes or during a titration. ΔH = −55.815 kJ/mol from CODATA ΔfH° values, assuming no heat loss and water-like density and specific heat; labelled "calculated". Other reactions stay "estimated" or "simulated".

- Indicators (`Indicators`, from the CRC table): phenolphthalein 8.2–10.0, bromothymol blue 6.0–7.6, methyl orange 3.1–4.4. They colour the beaker during a titration; colours inside a range are blended for illustration.

Known limits:

- No weak-acid curves.
- The burette is mostly hidden behind the headline with the current camera.
- Not tested on a real Android device.

## Lab environment and graduated glassware (2026-10-15, branch `android/lab-glassware`, stacked on Stage 6)

- The beaker is a 100 mL beaker. Its printed scale has marks every 10 mL and numbers every 20 mL, labelled "mL (approx.)".
- Reagent B stands in a 50 mL graduated cylinder: marks every 1 mL, longer every 5 mL, numbers every 10 mL.
- The burette is 50 mL and is read from 0 at the top.
- All scales are generated from `GraduatedScale`, as one mesh plus number labels per vessel (`GlasswareScale`).
- The liquid surface stands at the mark of the volume worked out from the amounts (`VesselVolume`):
  - mL directly; V = n/c with the bottle concentration; V = m/ρ with the density;
  - solids and gases add no liquid volume;
  - a mixture's volume is additive;
  - otherwise "unknown", shown with the reason and an illustrative level.
- A tag next to the beaker reads the volume out. A precipitate settles inside the liquid without lifting its surface.
- Changing reagents or amounts after a mix shows a fresh beaker, so no stale mixture remains.
- During a titration the camera pulls back to show the burette on a retort stand, and the headline steps aside.
- The back wall is now tiled and the bench top is a lighter epoxy surface.
- Verified: EditMode 321/321; tours on desktop and phone, 71 screenshots each, 0 exceptions, 62/62 UI checks each (including the volume read-outs and the reset after changing amounts); Linux and Android builds.

## Heating lab, periodic table and element explorer (2026-10-16, branch `android/heating-periodic`, stacked on the glassware branch; not committed yet)

- **Periodic Table & Element Explorer:** a full-screen panel opened by "Periodic Table" in Lab Controls.
  - All 118 elements in their places, with lanthanides and actinides in their own rows.
  - Search by name, symbol or atomic number; filter by category.
  - The detail panel shows every value with its status. "In this lab" shows the related materials, the reactions that use them, the flame test and the heating lab, plus "Use … as reagent A".
- **Element data:** `Resources/Data/elements.json` (`ElementTable`).
  - Generated by `tools/elements/build_elements.py` from a stored PubChem snapshot (2026-10-15) and the project's CIAAW weights.
  - Statuses: standard, listed, predicted, estimated, reference_dependent, unknown, not_applicable, not_sourced.
  - Occurrence, uses and safety texts are not sourced yet.
- **Heating lab (physical change):** a panel in the Tests tab (`PhaseHeatingModel`, `HeatingLabController`).
  - Energy balance with sensible heat, latent heat of melting and boiling, an illustrative heat loss, and cooling.
  - The temperature stays at the boiling point while boiling; the liquid level follows the remaining mass.
  - Evaporation below the boiling point is explained, but its rate is not modelled.
  - Thermal data (`materials.json` "thermal" blocks via `tools/reactions/material_properties_004.py`) exists only for H₂O and C₂H₅OH (NIST WebBook / CRC). Other materials are unsupported with a reason; materials that decompose on heating are sent to the reaction path.
  - pH reads "not supported" while a heated sample is away from 25 °C.
- **Fixes:**
  - Reaction-mode bubbles at 100 °C now only for aqueous beakers.
  - A default `FlameTestResult` no longer reads as a colour.
  - The Bunsen burner turns off after its test.
  - A flame-test result clears when reagent A changes.
  - Shelf liquids are dimmed and share materials.
- Scientific review fixes (2026-10-16):
  - The cooling step could overshoot and diverge for a few milligrams of liquid left after nearly boiling dry. The exchange with the room is now capped per step, with regression tests.
  - Water below room temperature with the heater off now keeps warming towards room temperature.
  - The assumptions now state that the volume is shown at its 25 °C density.
- Verified: EditMode suite, desktop and phone tours, Linux and Android builds (see PR #9).

## Element texts and lab polish (2026-10-16, branch `android/polish-element-data`, stacked on PR #9; not committed yet)

- **Element explorer texts,** quoted verbatim with the source and link (`tools/elements/extract_pubchem_texts.py` → `pubchem_element_texts_2026-10-16.json` → `build_elements.py`):
  - **Uses:** 116/118 elements, from Jefferson Lab or Los Alamos National Laboratory (U.S. DOE), via PubChem.
  - **Occurrence & production:** 69/118, from LANL (its "Sources" text covers both).
  - **Abundance in the crust:** 88 listed, 30 not applicable. **In seawater:** 81 listed, 37 not applicable. Both from Jefferson Lab.
  - **Safety:** the EU harmonised classification (CLP Annex VI) for 22 elements, per classified form. The other 96 say that no harmonised entry was found and that this does not mean the element is safe.
  - Review fix (2026-10-17): PubChem listed a CLP entry for an azo dye under chlorine. Only entries whose classified substance is a form of the element itself are kept now, with a regression test; Cl shows no classification.
  - **Licensing (read 2026-10-17) — release blockers:**
    - **LANL:** "The public may copy and use this information without charge, provided that this Notice and any statement of authorship are reproduced on all copies." Done: the notice is shown verbatim in the References of every element that quotes LANL.
    - **Jefferson Lab:** PubChem points to education.jlab.org/faq for "citation and linking", but that page states no reuse terms. **Unresolved:** permission or terms are needed before a commercial or store release.
    - **PubChem:** its licensing page could not be read (behind a browser check). The texts belong to their depositors (JLab, LANL), and PubChem's own terms are **still to be confirmed**.
    - **EU CLP:** EUR-Lex content is generally reusable with acknowledgement; **not verified in this session**.
- **Lab look:**
  - Mid-grey satin hot-plate casing; it had been the brightest object in view.
  - Lip highlight ring on the beaker.
  - Meniscus line that follows the liquid surface.

## Reaction enthalpies (2026-10-18, branch `android/reaction-enthalpy`, stacked on PR #10)

- **394 of 422 reactions** now carry a standard reaction enthalpy ΔH° (25 °C, per mol of reaction as written) by Hess's law; before, 1 had a hand-typed value.
  - Written by `tools/reactions/enthalpy_005.py` from source snapshots in `tools/thermo/`: CODATA Key Values 1989 (151 species), NBS Tables 1982 (137 values, each read from the scanned page and cited by page), NIST-JANAF 1998 (3 liquids), NIST WebBook (12 organics, selection rule stated in the file).
  - The other 28 say which ΔfH° is missing (CuCO3, complexes such as Fe(SCN)²⁺ and [Cu(NH3)4]²⁺, phosphates of Ag/Cu/Pb, NiCO3, CaSO3, soap, phenolphthalein, alkoxides, liquid CaSiO3, NH2Cl, (C2H4)n, sucrose in solution).
  - Checks against textbook values: neutralisation −55.8, NaOH dissolving −44.7, NH4NO3 dissolving +25.4, AgCl precipitation −65.7, 2 Mg + O2 −1203.2, ethanol combustion −1234.8 kJ/mol.
- **Thermometer:** any reaction in water with a sourced ΔH° now shows a temperature *calculated* from the student's amounts (ΔT = −ΔH°·ξ/(V·ρ·c), no heat loss), captioned "calculated from ΔH° and your amounts". Refused with the reason for heated reactions, electrolysis, liquids other than water, H2SO4 (heat of dilution) and results outside 0–100 °C. Neutralisation keeps its own path and caption.
  - Examples: 1 g Zn + 50 mL 0.1 M CuSO4 → +5.2 °C; 5 g NH4NO3 in 50 mL water → −7.6 °C; 0.5 g Mg + 10 mL 1 M HCl → +55.8 °C.
- **Result tab:** a "Reaction heat" section shows ΔH° (exo/endothermic), the heat for the student's amounts, the temperature change or why it is not calculated, and the sources. The assistant quotes ΔH° when it is sourced.
- **3D effects unchanged:** the model vessel still uses the observed ΔT (`Thermometry.ModelVesselEnthalpyKJ`); only rxn_106 (debug-only, hand-typed −300) changed from that path.
- **Data fix:** 10 room-temperature reactions stored a small warming although ΔH° is endothermic (vinegar + baking soda, NaHCO3 + acids, thiosulfate + HCl …); their observed ΔT now falls.
- Verified: EditMode 371/371; LinuxPreview tours on desktop and 20:9 phone, 82 screenshots each, 0 exceptions, 110/110 UI checks each (new: ΔH°, heat and calculated temperature for Mg + HCl and AgNO3 + NaCl); Linux and Android builds. The tour now waits for a steady thermometer before reading it (fixes the flaky boiling check). Not tested on a device.

Known limits:

- ΔH° is the standard value (ideal dilute solutions, 25 °C); heats of dilution and mixing at bench strength are not modelled (the reason H2SO4 is refused for temperatures).
- Reactions written with concentrated reagents (e.g. KMnO4 + conc. HCl) use the dilute standard states, so their ΔH° may differ in sign from what a concentrated mix does.
- The 3D effects still follow the observed ΔT, not the calculated temperature.

## Guided learning, bench heat, predict first (2026-10-19, branch `android/guided-learning`, stacked on PR #11)

- **Learn tab (first tab):** 9 guided experiments in teaching order (`Resources/Data/guided_experiments.json`): acid + base, a precipitate, metal + acid, the cold pack, displacement, a catalyst, activation energy (Mg), thermal decomposition, electrolysis of water.
  - Each step: what to do, a hint, a live status read from the real controls ("Waiting: choose NaOH"), then "Look:" and "Why:" once the lab shows it. Mix steps count only a mix made during the step and check the reaction id and result the engine actually gave.
  - Finished experiments are ticked (PlayerPrefs on the device); prerequisites are advice, not locks.
  - `GuidedExperimentRunner` was rewritten around `Check(step, LabSnapshot)`; the old scoring, localisation keys and unused labels were removed. The data model now uses serializable fields (JsonUtility), which is why the file had never been loaded before.
  - An EditMode test follows every experiment step by step against the real engine and `reactions.json`; it found that the cold pack needs grinding to dissolve completely (now a step).
- **Bench heat:** when the thermometer shows a temperature calculated from the amounts, the 3D beaker uses the same change and holds it (no heat loss, like the thermometer): steam from hot water (e.g. Mg + HCl at ≈ 81 °C), condensation on a cold beaker (full at −8 K), and no glow for liquid water. Other reactions keep the observed ΔT.
- **Predict (optional button beside Mix):** three questions (heat, new solid, gas) on a card over the controls; "Mix and check" presses Mix, and after 4 s the card compares each answer with the engine's data (`Engine/Assistant/Prediction`: calculated ΔT, else the sign of ΔH°, else the observed ΔT; solid/gas from the product states) and says why.
- UI builders shared by the Tests and Learn tabs moved to `Views/Layout/UiKit`.
- Verified: EditMode 364/364 (each guided experiment is followed against the engine); LinuxPreview tours on desktop and 20:9 phone, 91 screenshots each, 0 exceptions, 136/136 UI checks each (a full Learn experiment, Predict 3 of 3, beaker temperature held at 80.8 °C for Mg + HCl and 9.8 °C for the cold pack); Linux and Android builds. Not tested on a device.

## Real-device Android test — attempted, blocked (2026-11-30, on `main` after PR #12)

PR #12 (`android/guided-learning`) is merged; `main` now contains everything through guided learning. The task "test on a real Android device" was attempted in an agent session and could not be executed:

- the agent sandbox is limited to the repository folder; `adb` is not on PATH and probing
  `/home/luay/Unity/...`, `~/Android/Sdk` and other outside paths was denied
  (approval prompts could not be answered in the session);
- the old editor path `/home/luay/Unity/Hub/Editor/2022.3.62f3` from `Builds/Android/build.log`
  no longer resolves, so no fresh APK or EditMode run was possible either;
- `Builds/Android/ChemLabSim.apk` is from 2026-10-14 (slice 4) and predates stages 5–6,
  glassware, heating/periodic, element texts, enthalpies and guided learning —
  do not use it to judge the current state.

Done instead this session:

- `tools/android/device_test.sh`: one-command device smoke test — optional fresh batch build
  (`--build`, needs `UNITY_EDITOR_DIR`), `adb install -r`, launch, Unity-filtered logcat capture,
  screenshot, and a summary of crashes / uncaught exceptions / ANRs / shader errors.
  adb is found via PATH, `ANDROID_SDK_ROOT`/`ANDROID_HOME`, `~/Android/Sdk`, or the Unity-bundled SDK.
- Static Android-readiness check of all code merged after the 2026-10-14 APK:
  no raw mouse/touch APIs (all input is UGUI EventSystem, works with touch);
  runtime-created materials still only use shaders covered by
  `Resources/RuntimeShaders/*.mat` (BenchLit/Glass/Particle×2/Liquid + LabPostProcessing),
  so no new shader-stripping risk was introduced.

Next session (or the user) should run, with a device on USB debugging:
`UNITY_EDITOR_DIR=<editor dir> tools/android/device_test.sh --build --seconds 300`
then fix whatever the summary reports. Until then every "not tested on a device" note above stands.

## Weak acid titration and indicator choice (2026-12-01, branch `claude/project-thread-mqn3ms`)

- **Titration of a weak acid:** vinegar (CH3COOH, Ka 1.75 × 10⁻⁵, CRC) with a strong base (NaOH, KOH, LiOH, Ba(OH)2, Ca(OH)2), in either order. Before, it was refused.
  - pH from the exact charge balance [H+] + c(base) = Kw/[H+] + c(HA)·Ka/(Ka + [H+]) (`PhModel.PhWeakAcidWithStrongBase`, bisection on log[H+]). One equation gives the start (pH 2.88 for 0.1 M), the buffer region, the half-equivalence point (pH = pKa = 4.76) and the basic equivalence point (8.73 for 0.1 M, 9.23 for the 1.0 M bench stock).
  - The readout names the buffer region, the half-equivalence point and why the equivalence point is basic. The setup shows Ka, pKa and the half-equivalence volume.
  - Heat: CH3COOH(aq) + OH−(aq), ΔH° = −56.065 kJ/mol by Hess's law (NBS 1982 p. 2-93 for CH3COOH(aq) and CH3COO−(aq); CODATA 1989 for H2O(l) and OH−(aq)).
  - Points where either concentration is above 0.1 M are flagged approximate, so the bench stock always is.
- **Indicator choice:** each indicator is marked suitable or a poor choice (changes before / after the equivalence point). It is suitable when the middle of its range lies on the steep part of the curve, taken as the pH from 0.5 % before to 0.5 % after the equivalence volume. For vinegar + NaOH only phenolphthalein is suitable; for HCl + NaOH all three are.
- Still refused with a reason: weak bases (NH3 is a gas in the lab, with no stock solution), a weak acid with an acid, H2SO4.
- Verified in the cloud session (no Unity there): the changed engine files and the titration tests compile with the .NET 8 SDK against small Unity stubs; `TitrationAndFlameTests` and the new `WeakAcidTitrationTests` pass (56/56). The readout texts were checked by compiling `LabTestsView.Readout`/`FitText` on their own. **Not run in Unity yet:** the full EditMode suite, the screenshot tour (its titration part was updated for vinegar: half-equivalence 4.76, equivalence 9.23, acid + acid refused) and the Android build.

## LabV3 is the default scene (2026-12-02)

- Opening the legacy `Assets/_Project/Scenes/Menu.unity` in the editor looked like the project had lost the V3 lab; the V3 work was intact on `main`.
- `LabV3` is now the first scene in Build Settings, so desktop player builds start in the V3 lab. The Android build already used LabV3 only.
- `Editor/PlayFromLabV3.cs` sets `EditorSceneManager.playModeStartScene` so the editor's Play button always starts LabV3, whichever scene is open; the editor returns to the open scene after Play. Toggle: ChemLabSim V3 > Play Starts In LabV3 (on by default, per user).
- Verified: the script compiles against the Unity 2022.3.62f3 editor assemblies; no code loads scenes by build index. Not run in the editor yet.

## Editor fix and first in-Unity verification of PR #14 (2026-12-03, branch `android/canvasrenderer-verify`)

- **Fixed:** entering Play in LabV3 in the editor threw `MissingComponentException: There is no 'CanvasRenderer' attached to "TitrationGraph"` (twice) and `"HeatingGraph"`, from `MaskableGraphic.OnDisable` when `LabScreenLayout.ShowTab` hides the Tests tab (RectMask2D clipping).
  - Cause: `TitrationGraph` is a custom `MaskableGraphic` with no `[RequireComponent(typeof(CanvasRenderer))]`. ugui 1.0.0 adds the renderer lazily only when `GetComponent` returns a real null; in the editor it returns a "fake null", so nothing is added. Players get a real null, which is why the tours and APKs never showed it.
  - Fix: `TitrationGraph` now requires a CanvasRenderer (as Image/RawImage/TextMeshProUGUI do), and `LabTestsView` creates both graphs with `typeof(CanvasRenderer)`. `TitrationGraph` is the only custom Graphic in the project.
  - Regression test `Tests/EditMode/Views/TitrationGraphTests` (the test asmdef now references `UnityEngine.UI`): without the fix, 2/2 fail with the same exception; with the fix, 2/2 pass.
- **Tour fix:** the weak-acid part of `ScreenshotTour` (added in PR #14, never run in Unity until now) assumed 20 mL of vinegar, but selecting a new reagent resets its amount to the default 25 mL. The app was right (25 mL gives pH 4.58 at 10 mL and 5.36 at 20 mL); the tour now sets 20 mL after selecting vinegar.
- **Verified (2026-12-03):** EditMode 383/383 (381 before + 2 new; includes `WeakAcidTitrationTests` and `TitrationAndFlameTests`). LinuxPreview build OK. Tours on desktop and with `-chemlab-phone`: 93 screenshots each, 0 exceptions, 145/145 TourChecks each (vinegar + NaOH: pH 2.38 at 0 mL, 4.76 at 10 mL, 9.23 at 20 mL, curve drawn, phenolphthalein pink).
- **Play from a legacy scene:** batch check with `Menu.unity` open confirmed `PlayFromLabV3` sets `playModeStartScene` to LabV3. Batch mode cannot finish entering Play (stalls at ExitingEditMode), so pressing Play in the interactive editor is still to be confirmed.
- **Real device:** not done. No Android device was visible on USB (`adb devices` empty; `lsusb` shows no phone).
- Tooling note: batch Unity ignores SIGTERM. Use `timeout -k 20 <seconds>` so a hung run is killed (a plain `timeout` left one run hung for 10 hours).

## Molecule view, first slice: rxn_308 (2026-12-13, branch `feature/molecular-lab`, uncommitted)

- **What:** "View molecules" row in the Result tab, shown only for a reaction in `MolecularReactionCatalog` whose script matches the stored equation. Currently only rxn_308 (2 H2 + O2 → 2 H2O(g)). Opens `MoleculeView`, a full-screen panel with five stages (reactants, bonds break, atoms rearrange, bonds form, products), Play/Pause, Replay and Next stage, and the matching side of the equation highlighted.
  - `Domain/MolecularSimulation/MolecularReactionScript.cs` (pure C#): broken, formed and kept bonds are computed from the structures. It validates atom conservation and the match with `reactions.json`. Geometry comes from NIST CCCBDB (H2, O2: Huber & Herzberg 1979; H2O: Hoy & Bunker 1979), with the page URLs in the code. Atom sizes and timing are labelled "not to scale"; the panel says it is not the mechanism.
  - ΔH° shown at the Products stage is the stored value (−483.65 kJ, CODATA 1989). No reaction data was changed.
  - When the lab did not run the reaction, the panel explains that 570 °C is only the lab model's stored threshold (no spark or flame), and that in reality a spark or flame ignites the mixture at room temperature. rxn_308 still stores `activationTempC: 570` and "Requires heating to about 570°C." without a source; left unchanged pending a source and the user's decision.
- **Layout:** side by side (the app is landscape-only): molecules on the left, text and controls on the right. On dense screens, rows and text are raised to physical minimums (48 dp touch targets, 12 sp text) via `Screen.dpi` and the canvas scale. The molecule scale is refitted whenever the stage size changes.
- **Fixed during emulator testing:** "Next stage" sometimes stayed on the same stage. `time` is a float and `(float)0.45 < 0.45`, so `PhaseAt` returned the previous stage. It now steps just past the boundary, with one stop per stage (products stop at the end). Regression test `Tests/EditMode/Views/MoleculeViewTests`.
- **Verified (2026-12-13):**
  - EditMode 395/395 in the live editor via Unity MCP (11 `MolecularReactionScriptTests` + 1 `MoleculeViewTests`).
  - PlayMode: the project has no PlayMode tests (the run found none to start).
  - In-editor Play: on-screen geometry measured H–H 0.7414 Å, O=O 1.2075 Å, O–H 0.958 Å, H–O–H 104.478°.
  - Android emulator: API 34 google_apis x86_64 (Android 14), 1080×2340 at 440 dpi, ARM64 development APK running through the image's ARM translation. All five stages, Play/Pause/Replay/Next stage, Close, Home and resume, and the not-run case (374 °C) were tested by touch. The app stays landscape when the device is rotated to portrait (by design). No skipped frames were logged during a 10 s animation run. Screenshots are in `Logs/EmuShots/` (git-ignored).
- **Found, not fixed (pre-existing):** the Android build logs `Can't add component because class 'CapsuleCollider' doesn't exist!` 64 times at startup. `GameObject.CreatePrimitive` in `Bench3D` adds colliders, and the build strips the physics module (`stripEngineCode: 1`). There is no visible effect.
- **Emulator setup notes:** emulator 37.x and the API 34 image were installed by hand into Unity's embedded SDK (sdkmanager could not be used with a nearly full disk). The AVD is `chemlabsim_api34`, with a 2 GB ext4 `userdata-qemu.img` made with `mkfs.ext4`, because the emulator demanded 7.4 GB free otherwise. Run it with `-feature -Vulkan`: Vulkan on the host GPU crashed the emulator when Unity started.
- **Not done yet:** physical phone test (kept as the final QA stage).

## Arabic element card in the periodic table (2026-12-22, branch `claude/project-thread-xcmde4`)

- **What:** the detail panel of `PeriodicTableView` now opens with an Arabic card (`ElementCardView`). The sourced English texts stay below it, unchanged.
  - **Sample:** a turning glass cube with the element in its real state: lustrous nugget, dull solid, crystals, mercury, bromine with vapour, or gas (colourless gases show an empty-looking cube). At, Fr and Z >= 100 show an empty cube and the text says no visible sample was ever made. One ray-marched UI shader (`Shaders/ElementSample.shader`, kept in builds by `Resources/RuntimeShaders/ElementSample.mat`); no camera, light, layer or scene change.
  - **Lamp:** H, He, Ne, Ar, Kr, Xe and Hg can be lit as a discharge lamp.
  - **Orbitals:** a cloud of 2200 points sampled from |psi|^2 for the whole atom or any s, p, d or f orbital, with a scale bar in pm (`OrbitalModel`, `ElectronShells`). Sideways drags turn the picture; other drags scroll the card.
  - **Spectrum:** visible lines of the neutral atom for 92 elements (`EmissionSpectrum`), over a continuous strip from 380 to 750 nm.
  - **Facts in Arabic:** name, origin of the name, state, position with a miniature table, mass, density, melting and boiling points in K, °C and °F, electrons per shell. Estimated and predicted values say so.
- **Data:** `Resources/Data/element_card.json`, from `tools/elements/build_element_card.py` (`element_card_ar.py` + the NIST snapshot `nist_strong_lines.json`, made by `extract_nist_lines.py`).
- **Arabic text** uses `ArabicText` (commit f9374b04, shared with branch `claude/project-thread-pmxfoq`).
- **Verified in Unity 2022.3.62f3 (2026-12-22, commit e540c91f):** EditMode 445/445, Linux build OK without shader warnings, tour 156/156 checks with 0 exceptions (isolated save), screenshots read at 1920×1080. Not tested: 2400×1080, the phone layout, Android.
- **Arabic font:** `NotoSansArabic-Regular SDF`, the default TMP fallback, holds only some letter shapes and has a 2.1 em line height, so mixed lines doubled in height. Arabic labels set `SymbolFontFallback.Font` (DejaVu Sans) as their own font.
- **Warning:** `ScreenshotTour` plays the real game, so it writes points and notebook entries into the player's own PlayerPrefs. Run the player with `XDG_CONFIG_HOME` set to an empty folder. This run did not, and changed the developer's saved progress (385 to 885 points).
- **ScreenshotTour** has new steps (`element_card_*`) and checks (`eca`, `eco`, `ecl`, `ecg`).

## Data Status

Primary JSON content:

- `Assets/_Project/DataSrc/reactions.json`: `10013` lines
- `Assets/_Project/DataSrc/materials.json`: `2873` lines
- V3 content JSON total: `694` lines

V3 runtime resource packs include:

- `26` audio clips in `Assets/_ProjectV3/Resources/Audio`

## Build Confidence

Current-session build status: not revalidated by running a build in this session.

Observed evidence:

- repository contains prior Unity batch build logs showing success
- assembly definitions and package manifest are coherent
- historical logs indicate successful Linux V3 and batch builds

Assessment:

- the project appears likely to compile
- definitive compile confirmation still requires running a build or compile step

## 2026-09-27 Read-Only Review Findings

Full report: [reports/2026-09-27-v3-understanding-report.md](reports/2026-09-27-v3-understanding-report.md)

- `LabV3.unity` has an `AppRoot` (SecureReactionLoader + AppManager) wired to `reactions.bytes`; Play Mode verification still pending.
- Found: runtime loaded only 12 reactions because `reactions.bytes` (2026-04-04) predated the 147-record `reactions.json`, and `reactions.json` was a top-level array that `JsonUtility` → `ReactionDB` cannot parse.
- Fixed 2026-09-27: `reactions.json` wrapped as `{"reactions": [...]}` (records unchanged) and `reactions.bytes` + manifest regenerated with the project's own `CryptoUtil`/`KeyMaterial`; decrypt check = 147. Backups of the previous files: `Backups/reactions-data-2026-09-27/`. Play Mode confirmation pending.
- Known side effect: 20 single-reactant records make `AppManager.ValidateLoadedDatabase` log an error; the DB is still exposed because it is assigned before validation.
- CI data-validation step now requires the object format (2026-09-27).
- `AppManager.ValidateLoadedDatabase` now scans all entries; single-reactant reactions produce one warning instead of an error (2026-09-27).
- `TemperatureSliderView` max raised from 100°C to 1000°C (matches engine limits); 22 two-reactant reactions needed >100°C (2026-09-27).
- Unity batch compile (2022.3.62f3): 0 errors. EditMode: 160 tests, 156 pass, 4 fail, all unrelated to these changes: `ServiceLocatorTests.Get_UnregisteredService_ReturnsNull` (unexpected error log), `ConditionPipelineTests.Evaluate_WithLowTemperature_BelowActivation` and `ReactionEngineTests.Process_WithLowTemperature_ReturnsFail` (Partial vs Fail), `MolecularSimulatorTests.BuildFromFormula_ParsesH2O` (2 vs 3).
- Stage 2 data corrections applied: 16 equations fixed, 10 duplicate records removed (147 -> 137), `reactions.bytes` regenerated and verified; details and deferred items in [reports/2026-09-27-reaction-data-stage2.md](reports/2026-09-27-reaction-data-stage2.md). Compile 0 errors; EditMode unchanged (156/160).
- Decomposition-mode plan: (1) slider range, done; (2) data corrections + dedupe, done; (3) single-reactant thermal/catalytic mode; (4) electric-current condition for electrolysis.
- A second DB load exists in `V3Bootstrap` (for `ChemistryEngine`); `ProductionBootstrapper` has no callers.
- 2026-09-29 (PR #1): LabV3 reagent dropdowns looked truncated (NaOH unreachable). Cause: the dropdown template `ScrollRect` had scroll sensitivity 1, no scrollbar. `ReagentDropdownView` now sets vertical-only, clamped, sensitivity 30, 280px height and adds a scrollbar at runtime. `readyMix` hint no longer uses U+2713 (missing from LiberationSans SDF). Other labels still use ✓/✗/⚠ and may log the same warning. Verified in cloud: `reactions.bytes` decrypts to exactly `reactions.json` (137 reactions, 90 reactants incl. NaOH); changed C# compiles against API stubs. Play Mode check pending.
- 2026-09-30: User still could not find NaOH after PR #1. Editor.log shows data is fine (137 reactions, 90 reagents, 124 materials); the list is sorted by English name, so NaOH sits ~70 rows down as "Sodium Hydroxide  (NaOH)". `ReagentDropdownView` now builds a search box at runtime next to each reagent label (filters by name or formula, best match auto-selected) and wheel sensitivity is 60. Compiles with Unity's Roslyn; Play Mode check by the user pending.
- 2026-09-30: Added `rxn_139` NaOH + H2O dissolution (exothermic, modelled on `rxn_040`); database is now 138 reactions. `reactions.bytes` and manifest regenerated outside Unity with the same AES-CBC+HMAC scheme (old blob verified to decrypt to the old JSON first). Play Mode check pending.
- 2026-09-30: Batch 001 added 292 reactions (430 total, 114 reagents): acid-base, oxides, metals + acids, carbonates, precipitation, displacement, combustion/synthesis, high-temperature reductions, solution redox, organic, dissolution. Written with `tools/reactions/` (`reactions_tool.py add batch_001` checks atom balance, duplicates, known reagents and slider range, then re-encrypts `reactions.bytes`). New entries leave `requiredMedium` empty so no medium guessing is needed. Play Mode check pending.
- 2026-09-30: V0 3D bench slice: `Views/Bench3D/LabBench3D.cs` auto-creates (RuntimeInitializeOnLoad, LabV3 only) a dark bench, a procedural glass beaker, a `ChemLabSim/Liquid` liquid column and particle emitters (bubbles, steam, smoke, sparks) plus heat glow/frost, all driven by existing events (FxTriggered, EnvironmentChanged/FxChanged, MaterialPreviewChanged). It moves Main Camera and disables the legacy `ReactionFxView`. Materials are created at runtime, so player builds may need these shaders marked Always Included later. Play Mode check pending.
- 2026-09-29: CI Documentation Check no longer requires `AGENTS.md`; that file is local-only by design (`.gitignore`), so the check failed on every run.

- 2026-10-13: Product direction set by the user: the goal is to make chemistry simple by letting the student see the reaction happen. Platform order: Android first, then WebGL (teachers/desktop), then iOS. An AI explain/help assistant comes last and needs a backend proxy (no API key in the client).
- 2026-10-13 Android slice 1 (branch `android/slice-1-mobile-lab`):
  - `Views/Layout/LabScreenLayout.cs` (runtime, LabV3 only) keeps the beaker in the centre: Lab Controls on the left (scaled down when taller than the screen), one right column with tabs Result / Progress (scroll lists that hold the existing panels, text rows grow with their text), hint at the bottom centre, everything inside `Screen.safeArea`. Phones (<7 inch) use a 1280x720 reference and match height.
  - `Views/Shared/SymbolFontFallback.cs` registers `Resources/Fonts/DejaVuSans.ttf` as a global dynamic TMP fallback, so ✓ ✗ ⚠ ▶ ▸ ● ■ ⁺ ₂ no longer show as □. Emoji prefixes removed from guided-experiment labels.
  - `ChemLiquid.shader`: the solid band no longer draws at the bottom cap when there is no solid (it was the white noisy disk), and foam grain is scaled by a new `_FoamAmount` (it was the blocky surface).
  - Stirring/Grinding value labels show only "50%" (the row title already names them).
  - Tests: 160/160 EditMode pass. Fixed `MolecularSimulator.BuildFromFormula` (2-element formulas dropped atoms of the first element and reused an atom id; H2O now O + 2 H), `TemperatureCondition` (gap exactly at the 15 °C window edge is Fail, not a 0-factor Partial), `ServiceLocatorTests` expects the intentional error log.
  - `Editor/AndroidBuild.cs` (menu ChemLabSim V3 > Build Android APK, or batch `-buildTarget Android -executeMethod ChemLabSimV3.Editor.AndroidBuild.BuildApk`): LabV3 only, `com.chemlabsim.app`, IL2CPP ARM64, API 24-34, landscape. Writes `Resources/RuntimeShaders/*.mat` so the shaders the bench creates in code survive the player build. Output `Builds/Android/ChemLabSim.apk` (debug-signed, git-ignored).
  - Not changed (known): HCl + H2O dilution is Partial because of the generic contact factor; liquid-only mixes probably should not need stirring/grinding (engine/data decision, deferred).

- 2026-10-14 slice 2 (branch `android/slice-2-polish`), verified with screenshots of a real player build:
  - Chemistry data (`tools/reactions/curate_002.py`, re-runnable): precipitate colours come from the solid product (AgCl white, PbI2 yellow, Cu(OH)2 blue, Fe(OH)3 rust …); the liquid keeps the colour of the ion left in solution (Fe2+ pale green, Cu2+ blue) instead of the precipitate's; metals plating out of a salt solution are shown as a solid; 6 equations balanced (`solvent_water` marks water of an aqueous solution, `skip_balance` the polymer); 8 unreachable duplicates removed (rxn_121 now needs H2SO4, as rxn_042). `reactions_tool.py check`: 422 reactions, 0 errors, 0 warnings.
  - `Engine/ContactModel.cs`: grinding only matters with a solid reactant; solutions/gases are never "weak contact" (HCl + H2O is now a full reaction).
  - `LabBench3D`: contents follow the reaction phases (solution / dry / molten); dry reactions burn with a flame in the element's flame-test colour (Mg white, Na yellow, K lilac, Cu green …); glow only for ΔT ≥ 15 °C; round bubbles and foam in `ChemLiquid.shader`.
  - UI: `ChemText` (H₂SO₄-style formulas, balanced equations with coefficients), `ReactionHeadline` (name + equation above the beaker, status colour), `LabTheme` (rounded panels/controls from a generated sprite), tabs Result / Progress / Assistant, `SimulationSpeedBar` (Pause, 0.25×, 1×, 3×), empty required medium shown as "Any".
  - `Engine/Assistant/LabAssistant.cs` + `Views/Layout/LabAssistantView.cs`: offline lab assistant (What happened / Why / What to change / Is it safe / Try next) built from the evaluated reaction; `ILabAssistant` is the seam for an online model later.
  - App icon `Branding/AppIcon.png` (drawn by `tools/branding/make_icon.py`), dark splash background.
  - Verification tooling: `Editor/LinuxPreviewBuild.cs` and `Debug/ScreenshotTour.cs` (runs only with `-chemlab-tour <dir>`; drives the real UI through 11 experiments and saves screenshots).
  - EditMode 173/173.

- 2026-10-14 slice 3 (branch `android/slice-3-decomposition`):
  - One reactant alone is a valid experiment (reagent B is optional): thermal/catalytic decompositions (NaHCO3, KMnO4, KNO3, CuCO3, H2O2 + catalyst, cracking …) are now reachable.
  - Electrolysis: "Electric current (DC)" switch (runtime copy of the catalyst row in `LabInputController`), `MixRequest`/`ConditionInput.HasElectricCurrent`, `ElectricityCondition` (an `IApplicableCondition`: the pipeline skips it for other reactions, so their status and rate are unchanged). Without current, H2O / CuSO4 / molten NaCl do not react.
  - Bench: graphite electrodes while the current is on; gas leaves at the electrodes in the equation's ratio (H2 at the cathode, O2/Cl2 at the anode); a deposited metal plates the cathode instead of falling as a precipitate (curate_002 `electroplate` rule, no glow for room-temperature electrolysis). Picking a new reagent gives a clean beaker at once.
  - Assistant knows about current, required catalysts and single reagents.
  - `-chemlab-phone` forces the phone layout on desktop builds; the 20:9 phone layout was checked with the screenshot tour.
  - EditMode 176/176.
- Merging: PRs #2 and #3 were merged into `main` by the agent without the user's review (2026-10-14); later PRs are left open for the user to review and merge.

- 2026-10-14 slice 4 (branch `android/slice-4-realism`), aimed at matching/beating Unreal Chemist:
  - `Bench3D/LabAtmosphere.cs`: URP post-processing (bloom, ACES, colour, vignette, SMAA/FXAA) from the asset `Resources/RuntimeShaders/LabPostProcessing.asset` (written once by the build scripts; a profile made only in code made URP strip the bloom shaders → NullReferenceException in PostProcessPass), and a wall shelf of reagent bottles.
  - `Bench3D/HotPlate.cs`: the beaker stands on a hot plate whose ring glows like hot metal with the slider temperature (replaces the unexplained orange glow).
  - `Bench3D/PourFlask.cs`: reagent B sits in its own beaker in its real state/colour and is poured on Mix (liquid stream, falling powder or drifting gas); every Mix starts from a clean beaker with reagent A.
  - Fixed: `LabInputController.materialsJsonAsset` was unassigned in LabV3, so player builds (APK) had no reagent names, states or colours; now wired in the scene.
  - Data (curate_002): `requiredMedium` kept only where an extra acid/base catalyst is needed (3 reactions); 'Neutral' and self-supplied acid/base requirements removed. Material colours: realistic solution colours, white "colour" on solutions → colourless.
  - EditMode 176/176; tour 56 shots, 0 exceptions; APK builds.

## Burn bench (2026-12-22, branch `claude/project-thread-rrx6yn`)

- Tests tab > BURNING: opens a dark bench of its own (`BurnBench3D`, station at x = −30, built on first use) with a watch glass, a centimetre ruler and a cobalt-blue glass pane. It uses its own fuel list, not reagent A; `LabV3.unity`, `materials.json` and `LabBench3D` are unchanged.
- Liquids: ethanol, methanol, 2-propanol, acetone, hexane (`BurnModel`). Volume → pool width (spherical cap) → burning rate (Spalding B number, set to 0.015 kg/(m²·s) for ethanol) → heat rate (net ΔHc) → flame height (Heskestad). So the flame grows with the amount and shrinks as the fuel burns. Height, kW and time are shown as estimates.
- Elements: Mg, S, Fe, Na, Li, K, Ca. Equation and heat are calculated; burning time and flame size are only illustrated, and the panel says so.
- Colours (`FlameColourMixer`): salts reuse the `FlameTest` table (boric acid added here), mixed by moles × visibility, so sodium hides potassium until the cobalt-blue glass is used. Visibility and glass factors are illustrative.
- Adding fuel to a burning dish is refused with the reason (flashback); Cover puts the flame out and the rest can be lit again.
- `ChemLabSim/Flame` shader, kept in player builds by `Resources/RuntimeShaders/BenchFlame.mat`.
- Tests: `BurnModelTests` (30 cases). `ScreenshotTour` has a `BurnTour`.
- Verified in Unity 2022.3.62f3 at edeee997 (separate worktree): EditMode 425/425, Linux build OK, `ChemLabSim/Flame` compiles, tour 165 checks passed and 1 failed (the tour read the pool width after 14 simulated seconds of burning; it now reads it before lighting).
- Second Unity check at 0e9302e2: EditMode 425/425, tour 166 passed and 1 failed (expected pool width 3.8 cm, the model gives 3.9; tour corrected), no exceptions on desktop or phone layout. Afterwards: the camera steps back on narrow screens so the ruler stays clear of the panel, hexane's smoke is lighter, the ethanol tip is yellower. Third Unity check at c3d352c1: EditMode 425/425, tour 167/167 on desktop and on the 16:9 phone layout, no exceptions. **Android build not run.**
- Open cosmetic points: in the phone layout the HINT bar covers the feet of the stand and the burn text needs scrolling.
- The tour saves like a normal play. Run it with `XDG_CONFIG_HOME` set to an empty folder, or it changes the player's real progress.
- When a verification worktree starts from a copied `Library`, delete `Library/ilpp.pid` first: Unity stops the process it names, which belongs to the original editor.
- 2026-12-22 (branch `claude/project-thread-pmxfoq`): material picker, live contents and household shelf, in Arabic.
  - `Views/Shared/ArabicText.cs`: use it for every Arabic label (RTLTMPro shapes the letters; the ordering is our own, because RTLTMPro's breaks H₂O, −55.8, 25.0 °C). Set `SymbolFontFallback.Font` on the label too (`UiKit.SetArabic` does both); otherwise two fallback fonts mix and lines double in height.
  - `Engine/Materials/`: `MaterialCatalog` (shelves, colours, acid strength), `HouseholdCatalog` (17 products from `Resources/Data/household.json`, written by `tools/reactions/household_007.py`), `BottleChoice` (product + dilution). `LabInputController.SelectBottle` puts a bottle in a slot; `TryGetMaterial` then returns that bottle's data.
  - `Engine/Chemistry/NetIonicEquation`, `VesselContents` (amounts follow the simulation; partial and equilibrium reactions show no amounts), `Engine/Assistant/ReactionWhyAr`.
  - Views: `MaterialPickerView` (category bar above the hint), `ContentsPanelView` (first panel of the Result tab). Tour: `MaterialPickerTour`.
  - Data: `material_names_006.py` (Arabic names, 10 new records: 134 materials), `batch_006.py` (rxn_432–445: 436 reactions; the new ones have no sourced ΔH°), `solution_colours_008.py` (rxn_001, 012, 019, 105 give colourless solutions).
  - Checked outside Unity only: compiles against Unity reference assemblies, Domain tests run on .NET. Play Mode, the EditMode run in Unity and the layout on screen are pending.
## Beaker realism (2026-12-22, branch `claude/project-thread-cn4k38`)

Every effect reads one engine model; the bench only draws it.

- `MixingModel` → the poured colour spreads as a cloud (`ChemLiquid.shader`, short ray march while the liquid is uneven); speed from stirring and from the viscosity of water at the liquid's temperature.
- `BoilingModel` → boiling at the boiling point of the liquid in the beaker (methanol 64.7 °C, acetone 56.1 °C, solutions as water), small bubbles before it, vapour from Clausius–Clapeyron; the level drops on a plate hotter than the boiling point (latent heat, time ×20). No data → no boiling is shown. The boiling point of a mixture is estimated from the vapour pressures (Raoult; separate phases for benzene or bromine with water). The liquid and the thermometer stop at the boiling point; the plate setting only makes it boil harder.
- `PrecipitateModel` → solid = theoretical yield − what K_sp keeps dissolved (common-ion effect included; UW–Madison table); below K_sp no solid forms and the card says so. The liquid clears from the top while the layer grows; four habits (metal, crystalline, curdy, gelatinous) with illustrative settling times and layer densities.
- `PourStream` → continuous stream on a free-fall path with splash and ripples; the level follows the volume that has arrived.
- A solid reactant is used up gradually and its excess stays on the bottom.
- Tests: `VesselVisualModelTests` (31). New tour steps: `lead_chloride`, `methanol_75C`, `water_70C`, `water_120C`; new check keys `prec`, `precc`, `boil`.
- First run in Unity 2022.3 (commit bb1c8e3a): EditMode 415/415, Linux build OK, tour 148 passed / 3 failed (`predict_result`, probably timing: the speed had changed to 3× during the run), 0 exceptions. It showed that the stream was never visible, the layer looked hollow, steam drifted through the glass and boiling water read 119 °C. All of these were confirmed fixed in the second run.
- Second run (commit 401e000b): EditMode 418/418, build OK, tour 151 passed / 1 failed (`water_120C_ready` read the thermometer while it was still rising; the tour now waits). It showed: a white layer left after vinegar + baking soda, a red dot in the beaker (attributed to the hot plate's point light, not proven), foam as rows of dots, the previous experiment's volume after a mix without a reaction, a bubble left in a fresh beaker. All fixed in the third run except the bubble.
- Third run (commit fb7977ad): EditMode 426/426, build OK, tour 153/153, 0 exceptions. It showed bubbles or flakes outside the glass, faint straight lines near the bottom, and the bubble in a fresh beaker still there. All fixed in the fourth run.
- Fourth run (commit c279b3c3): EditMode 426/426, build OK without shader warnings, tour 153/153, 0 exceptions. It showed that the electrodes ended above the surface of 10 mL of water; they now reach almost to the bottom. Android and phone sizes: not tested.
- An excess of a sodium, potassium or ammonium salt or a nitrate is taken as dissolved (general rule, no solubility limit).
- The tour writes to the player's normal save (`~/.config/unity3d/ChemLabSim`). Run it with a temporary `HOME`/`XDG_CONFIG_HOME`.
- Known limits: the Result tab shows the theoretical yield, the precipitate card what is really solid; pour rate is not adjustable; no burner flame.

## Home screen, first-run guide and room light (2026-12-24, branch `claude/project-thread-uiilj1`)

- `Views/Layout/HomeView` + `HomeModes`: one card per mode, opened at start, by the house button (`HomeButton`) and by the back key. A new mode needs one entry in `HomeModes.All`, a picture `Resources/Modes/<id>.png` (drawn by `tools/branding/modes`) and its Arabic text. The modes use `LabScreenLayout.OpenBench/OpenTest/OpenLearn/OpenPeriodicTable`.
- `Views/Layout/FirstRunGuide` + `Data/GuideScript`: lights up the real buttons one by one (KI + Pb(NO3)2, then methanol with boric acid). Shown once per device (`PlayerPrefs` `chemlab.guide.done`), again with "Show me how". Neither the guide nor the home screen opens by itself during a tour.
- `Views/Bench3D/LabLook`: two looks, lab and classroom (`chemlab.look.bright`). `RoomLights` sets sun, ambient light and reflections, and dims them on the burn bench, for a flame test and for a fire in the beaker. Calculated liquid colours are not touched.
- `PinnedCards`: a card shows its number; a tap unfolds title and explanation, one at a time. `AlwaysOpen` for electrolysis and flame height. The pH card is hidden when no pH is calculated.
- `UiKit.Note`: long notes behind a button. Never use it for safety texts.
- Tests: `GuideScriptTests`. Tour: `HomeTour`, alone with `-chemlab-tour-home`.

## Air bench (2026-12-24, branch `claude/project-thread-5re0t0`)

- Home card "Leave in air" and the Tests tab: a sample stands in air without being lit, with sped-up time (real time to 1 year per second). `AirExposureModel` -> `ExposureController` -> `ExposureUpdatedEvent` -> `ExposureLabView` + `ExposureBench3D`.
- Samples: Fe, Cu, Zn, Al, Na, K, Li, NaOH, CuSO4 hydrate. Air: dry 5 %, room 50 %, humid 90 %, sea 85 % with salt. Magnesium and calcium are left out.
- Only one bench is open at a time (`StationOpeningEvent`). Camera and part helpers shared with the burn bench are in `StationKit`.
- Rates are estimates; colours are chosen by eye.
- Tests: `AirExposureModelTests`. Tour: `ExposureTour`, alone with `-chemlab-tour-air`.
- Verified in Unity 2022.3.62f3 at 7c92dd63: EditMode 717/717, Linux build OK, air tour 23/23 at 1920x1080 and at 2400x1080, home tour 44/44. Android device: not tested.

## Factual Constraints For Future Tasks

- the worktree may be dirty; unrelated edits already exist
- legacy and V3 systems are both relevant
- AI sessions should update this file when project state materially changes

## Release integration and iOS preparation (2026-12-31)

- The active release worktree is `/home/luay/Projects/projects/ChemLabSim-release`, branch `claude/release-1.1.0`. Existing local work was committed as `fab9b09d` and `origin/main` (including PR #30) was merged as `4db9cb72`. No second project copy was created.
- PR #30 is merged into `main`. It includes the air-exposure lab, home screen, first-run guide, and iOS export/signing workflows.
- Chemistry data: 817 reactions. The local data change makes the polymer repeat-unit exception (`rxn_122`) explicit with `skip_balance=true` and a reason. The encrypted blob and manifest were checked: 1,834,736 bytes and SHA-256 `07a083f9652ec5c0a887e2751adae7b2eb2c00ce595aec80cf98a9fd27fdd7fa` match.
- Sealed-vessel mode is an explicitly labelled simulation-only option. Normal vessels remain open and vented. Pressure uses the ideal-gas headspace calculation; overpressure triggers the simulated rupture effect. This must not be presented as guidance for real laboratory vessels.
- Physical audio assets are sourced from CC0 recordings; provenance and event mapping are in `docs/audio/`. Continuous audio loops are driven by the current simulated physical state. FreeFluidSim remains an isolated MIT-licensed experiment and is not connected to the production beaker renderer.
- The runtime UI palette was refreshed to a dark graphite/navy base with a teal accent and higher-contrast text. Home cards retain their existing mode artwork and layout contracts.
- Compilation checks after the local chemistry/audio and UI changes: `ChemLabSimV3.csproj`, `ChemLabSimV3.Editor.csproj`, `Assembly-CSharp.csproj`, and `ChemLabSimV3.EditModeTests.csproj` all built with 0 errors. The V3 runtime build reports one existing `CS0067` warning for the unused event on the intentionally English-only legacy `AppLanguageSettings` stub; the test assembly reports four `CS0649` warnings for JSON-serialized test fixture fields. These are compilation checks only; the Unity EditMode/PlayMode suites and full screenshot tour still need an actual Unity Test Runner run.
- iOS pipeline: `IosBuild.cs` exports the LabV3 scene, configures `com.chemlabsim.app`, IL2CPP, iOS 13.0 minimum, landscape orientation and the opaque 1024×1024 `AppIconIOS.png`. GitHub Actions uses a Linux Unity export followed by a macOS 26 Xcode archive/signing job. The workflow is now enabled for `claude/release-1.1.0` as well as the integration branch.
- The local Unity installation has no iOS Build Support module; use the configured GitHub-hosted macOS pipeline. Apple signing/API secret *names* are configured in the repository, but their values are never read or exposed here. A successful historical workflow exists for PR #30; a fresh run against this release branch is still required.
- Upload to App Store Connect is a separate, manual-only workflow. It now requires an explicit completed build-run ID; the stale `.github/ios-upload-run` trigger file was removed. A push briefly triggered the former upload workflow against its stale run ID; App Store Connect rejected that old IPA because bundle build `4` was already uploaded, and validation stopped before upload. No new IPA was uploaded by that attempt. The new release build remains a separate artifact.
