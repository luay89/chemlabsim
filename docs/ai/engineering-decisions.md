# Engineering Decisions

This file records durable architectural and process decisions that future AI sessions should preserve unless a later decision supersedes them.

## Decision Log

### 2026-08-20: Adopt ChemLabSim V3 scientific simulation constitution as a mandatory gate

Status: accepted

Reason:

- A stricter quality bar is needed to keep simulation scientifically grounded while scaling V3 visual and interaction depth.
- Prior guidance covered process quality but did not explicitly enforce simulation-truth boundaries and 3-level test evidence on every task.

Implications:

- `docs/ai/constitution-v3.md` is now mandatory reading for implementation tasks.
- Every task report must include compile/test/error-budget/runtime evidence, including simple, medium, and full-system checks.
- Architecture changes must preserve Single Source of Truth and avoid layer patching and blind type duplication.

### 2026-07-12: Use `docs/ai` as the canonical AI workspace

Status: accepted

Reason:

- The repository already had agent-facing guidance in `AGENTS.md` and Copilot instructions, but project knowledge was not centralized.
- A documentation workspace inside the repository allows future AI sessions to recover context without chat history.

Implications:

- `docs/ai` is the canonical persistent AI knowledge base.
- Agent entry points should direct future sessions to this workspace.

### 2026-07-12: Preserve both legacy `_Project` and V3 `_ProjectV3` as active architectural context

Status: accepted

Reason:

- Both codepaths are present, referenced, and materially relevant to future work.
- V3 still bridges into legacy runtime data/bootstrap paths.

Implications:

- Analysis and planning must consider both architectures.
- Future changes should not assume the legacy path is dead code without repository evidence.

### 2026-07-12: Treat generated Unity folders as non-canonical source

Status: accepted

Reason:

- `Library`, `Temp`, and build-output directories exist in the repository, but they are generated artifacts rather than authoritative authored source.

Implications:

- Source-of-truth analysis should prioritize authored assets, scripts, settings, and manifests.
- Generated artifacts can still provide evidence, such as prior build logs, but should not define architecture.

### 2026-07-12: Keep AI status reporting factual and separate from roadmap intent

Status: accepted

Reason:

- Future AI sessions need to distinguish what exists now from what is planned or inferred.

Implications:

- `project-status.md` records current observed state.
- `roadmap.md` records planned or likely next areas, not guaranteed implementation state.

### 2026-10-13: Android first; LabV3 is the shipped scene

Status: accepted

Reason:

- Most target students use Android phones; the 3D bench and particles run better as a native app than in mobile browsers.
- `LabV3.unity` carries its own `AppRoot`, so it can be the only scene in the mobile build.

Implications:

- Android build: `ChemLabSimV3.Editor.AndroidBuild` (IL2CPP, ARM64, landscape, application id `com.chemlabsim.app`). WebGL stays in CI as the secondary target; iOS later.
- UI must work on a ~6 inch landscape phone: the beaker stays in the centre, info goes in the right tab column (`LabScreenLayout`), and the UI respects the safe area.
- Shaders that are only reached through `Shader.Find` need a material under `Resources/RuntimeShaders`.
- The AI assistant (planned) talks to a backend proxy; no API keys in the app.

### 2026-10-14: Visual verification with a player build, and chemistry-derived colours

Status: accepted

Reason:

- Visual bugs (white disk, false heat glow, liquid in dry reactions, blocky foam) were invisible to EditMode tests.
- Hand-picked colours per reaction were often chemically wrong (precipitate colour painted on the whole liquid).

Implications:

- UI/visual changes are checked by building `LinuxPreviewBuild` and running `ScreenshotTour` (`-chemlab-tour <dir>`), then reviewing the screenshots. Build and run in a separate git worktree when the user has the project open in Unity.
- Colours in `reactions.json` follow the rules in `tools/reactions/curate_002.py`; new batches should go through it.
- Contact factor has one definition: `ContactModel`.

### 2026-10-14: Scientific data policy for quantities, pH and temperature (Stage 5)

Status: accepted

Reason:

- The app teaches chemistry; a plausible-looking invented number is worse than no number.

Implications:

- Missing data gives an explicit unavailable/unsupported result with the reason; values are never filled in.
- Bottle configuration (stock concentration, label) is stored apart from intrinsic material properties (density, molar mass) and cited.
- pH is only calculated for the models listed in `PhModel`; concentrated solutions (> 0.1 M) are marked approximate.
- Temperatures carry their basis (set point / estimated / calculated).
- 3D readings are screen-space cards pinned to world anchors (`PinnedCards`), not world-space text, so they stay readable on phones.

### 2026-10-15: Stage 6 scope — titration and flame test

Status: accepted (taken during an unattended session; open to review)

Reason:

- Both modes must use real models, not animations, and say clearly what they do not cover.

Implications:

- Titration covers only strong acid + strong base (either in the beaker), with the PhModel strong acids and bases. The concentrations come from the configured bench-stock bottles, and the beaker volume from reagent A's amount in mL. Weak acids, buffers and H2SO4 are refused with a reason.
- The flame test uses a fixed table (Li, Na, K, Ca, Sr, Ba, Cu; no colour for Mg, Al, Zn), with sources cited in `FlameTest`. Colours are illustrative sRGB and are never derived from the liquid colour. Pure metals, compounds with no metal, compounds with mixed colouring ions, and metals not in the table are unsupported.
- Both live in a fourth "Tests" tab (`LabTestsView`). The 3D burette and burner (`LabTestRigs`) only display events. The chemistry stays in `Engine/Chemistry`.
- Strong acid/base pH uses `PhModel.PhFromNetStrongAcid`, which solves for [OH⁻] on the basic side to avoid floating-point cancellation.
- A temperature is labelled "calculated" only when the energy balance is known from the student's amounts: strong acid + strong base, via `Calorimetry`, with the assumptions stated in the caption.

### 2026-10-16: Element data source and the heating-lab model

Status: accepted (open to review)

- **Element data:**
  - One generated file (`elements.json`) built from a stored PubChem Periodic Table snapshot (public domain).
  - Standard atomic weights come from the project's CIAAW table (`AtomicWeights`), so molar masses and the table cannot drift apart.
  - PubChem does not say whether a value was measured, so values are "listed". Values for elements never made in bulk are "estimated" or "predicted", and values not at 1 atm are "reference_dependent" with a note.
  - Nothing is filled in.
- **Elements vs materials:** elements are not materials. The explorer links to `materials.json` by formula; only materials and reactions can be used in experiments.
- **Heating lab:** a separate pure model (`PhaseHeatingModel`) for physical change. The reaction-side `HeatingService` has no latent heat and assumes 100 °C boiling, so it is not used for phase changes.
  - Thermal data is stored per material with its source; there is no generic default.
  - The heat-loss coefficient is an illustrative model value and is labelled as such.

### 2026-10-16: Element texts are quoted, never written

Status: accepted (open to review)

- Descriptive element texts (uses, occurrence) are quoted verbatim from the U.S. DOE labs' pages as PubChem lists them, each with its link. They are not summarised, so nothing is reworded into a claim the source did not make.
- Safety uses only the EU harmonised classification (CLP Annex VI), shown per classified form. Industry notifications are not used because they vary between notifiers. A missing entry is never shown as "safe".

### 2026-10-18: Reaction enthalpies from sourced formation enthalpies

Status: accepted (open to review)

- **One number per reaction, by Hess's law:** `enthalpyKJPerMol` is ΔH°rxn at 25 °C per mol of reaction as written, = Σν·ΔfH°(products) − Σν·ΔfH°(reactants), each species in the state the equation gives. It is written by `tools/reactions/enthalpy_005.py`, never typed by hand. `enthalpySource` names the tables; a reaction with any missing ΔfH° gets 0, an empty source and `enthalpyMissing` naming the species. Nothing is estimated.
- **Sources, first match wins:** CODATA Key Values 1989 → NBS Tables 1982 → NIST-JANAF 1998 (liquids at 25 °C) → NIST WebBook (organics above C2). The NBS PDF is a scan; every NBS value was read from its page image (page cited), OCR was only used to find the page. Snapshots live in `tools/thermo/`.
- **Aqueous species:** strong electrolytes are the sum of their ions (the NBS "ai" convention); weak acids, NH3 and molecular solutes are the undissociated species (`tools/thermo/aqueous_species.py`, one explicit line per species). H2SO4 is fully ionised by that convention. Two derived values are written out in the tool: Cr³⁺ from the hexaaqua ion, P2O5 as half of P4O10.
- **Two heats are kept apart:**
  - The live simulation's model vessel stays driven by the record's observed ΔT (`Thermometry.ModelVesselEnthalpyKJ`), so the 3D effects (glow, steam, boiling) are unchanged and remain "estimated".
  - The sourced ΔH° is used only for calculations from the student's amounts (`Calorimetry.TryReaction`) and for display (Result panel, assistant).
- **Calculated temperature for any reaction in water:** ΔT = −ΔH°·ξ / (V·ρ·c), with the neutralisation assumptions. Refused, with the reason shown, for heated reactions, electrolysis, a liquid other than water, H2SO4 (its heat of dilution at bench strength is ≈ 22 kJ/mol, NBS p. 2-58), and results that would boil or freeze the water. Strong acid + strong base keeps the existing `TryNeutralisation` path; both routes give the same −55.8 kJ/mol.
- **Data corrections found by the sign check:** 10 room-temperature reactions in solution stored a small warming although ΔH° is endothermic (e.g. vinegar + baking soda, +30.9 kJ/mol). Their observed ΔT sign was turned to a fall (`TEMPERATURE_SIGN_FIX` in the tool). Heated reactions, electrolysis and concentrated acids keep theirs.

### 2026-10-19: Guided experiments are checked against the live lab, not scored

Status: accepted (open to review)

- A step is done when the lab shows what it asks for (`GuidedExperimentRunner.Check` on a `LabSnapshot` built from `LabInputController.CurrentInput` and the last mix). There is no score: the goal is to see and understand, and the student moves on by doing.
- Mix steps compare the reaction id and status the engine returned, so a lesson can never claim a result the simulation did not produce. A test runs every shipped step against the engine.
- Guided content is English text in the JSON (English-first UI); there are no label keys for it.
- The 3D bench follows the calculated temperature when there is one, so the picture and the thermometer agree; the observed ΔT stays the fallback.
- "Predict" is optional and never blocks Mix; its answers come only from the engine's data.

### 2026-12-22: Element card: what is data, what is model, what is illustration

Status: accepted (open to review)

- **Spectrum = data.** Lines come from the NIST Handbook of Basic Atomic Spectroscopic Data (SRD 108), wavelengths in air, neutral atom only. The ion's intensities are often from other light sources and not on the same scale. Fine-structure components closer than 0.1 nm are drawn as one line.
- **Lamp colour = illustration.** It is a described colour, not computed: adding up the listed lines gives wrong lamps (neon came out pink), because the intensities do not come from one lamp. Molecular gases (N2, O2, F2, Cl2) get no lamp, since their tubes glow with molecular bands.
- **Orbitals = model.** Angular parts are exact; radial parts are hydrogenic, scaled to the mean radius of Slater's rules. The card says the size is approximate, except for hydrogen, where it is exact.
- **Samples = illustration of the listed state.** The state must agree with `elements.json` (tested). Elements never made in visible amounts are never drawn.

### 2026-12-23: The bench calculates liquid colours; stored colours are for texts and older views

Status: accepted (open to review)

- **Calculated where ions explain the colour.** One stored colour per reaction cannot show dilution, a reagent left over or an equilibrium that shifts with temperature. `color_change` is now the model's value at 0.05 M, kept for texts and the older views.
- **Authored where they do not**: milk, soap, indicators, carbon. The model says "unknown" instead of guessing colourless.
- **Colours beyond the screen's range** are darkened and mixed with grey of the same luminance, which keeps the hue. A solution too dark to see through is drawn as the thickest layer that still lets light through, as at the edge of the glass.
- **Pale is shown pale.** 0.1 M iron(II) and manganese(II) solutions look like water; the green and pink of textbooks are those of crystals and strong solutions.

### 2026-12-24: Air bench: standards where they exist, diffusion limits where no rate was found

Status: accepted (open to review)

- **Sheets (Fe, Cu, Zn, Al):** the dose-response functions of ISO 9223:2012 and the mean exponents of ISO 9224:2012, both read from published reproductions, not from the standards themselves. They are fitted to yearly averages outdoors; using them at a constant humidity and for days is an approximation, said on screen.
- **Below 70 % humidity** (Vernon's critical humidity) Fe, Zn and Al do not change. The ISO formula would still give a few µm a year there, because a yearly average of 50 % includes wet nights.
- **Copper indoors:** parabolic Cu2O growth from one measurement on thin films (arXiv:2512.24180).
- **Li:** the measured square-root law of the LiOH layer at 50 % humidity; proportional to the humidity by the authors' own equation. Beyond some minutes it is an extrapolation.
- **Na, K, NaOH, CuSO4:** no published rate for room air was found, so water vapour and CO2 arrive by diffusion through 1 cm of still air and all of it is taken up. Equilibrium (deliquescence, amount of water, hydrates) is thermodynamic. Not modelled: bicarbonate and mixed carbonates, peroxides, the heat given off, ignition.
- **Left out:** magnesium and calcium, because no usable rate at room temperature was found.

## Decision Update Rules

- Add a new dated entry when a meaningful architectural or process choice changes.
- Do not silently rewrite old decisions.
- If a decision becomes obsolete, mark it superseded and reference the newer entry.
