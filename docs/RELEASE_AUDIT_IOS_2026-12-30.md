# ChemLabSim — iOS Release Audit
Date: 2026-12-30
Project: /home/luay/Projects/projects/ChemLabSim-release
Branch: claude/release-1.1.0
HEAD at audit: b5982ad7

## Scope and preservation
This is a read-only audit of application source/configuration, except for this report file.
No existing source, scene, asset, build output, or local modification was overwritten.
No reset, checkout, commit, push, deletion, or cleanup was performed.
Unity Editor was already open on the main project and was left running.

## Baseline state
- Unity Editor version: 2022.3.62f3 (96770f904ca7).
- URP package: 14.0.12.
- Product name: ChemLabSim.
- Product version: 1.1.0.
- Application identifier configured for iPhone: com.chemlabsim.app (same value as Android).
- iOS build number: 0.
- Android version code: 4.
- Build settings currently enable, in order: Assets/_ProjectV3/Scenes/LabV3.unity, Assets/Boot.unity, Assets/_Project/Scenes/Menu.unity, Assets/Lab Scene.unity.
- Existing Android AAB: Builds/Android/ChemLabSim.aab (29,846,803 bytes).
- Main app icon asset: Assets/_ProjectV3/Branding/AppIcon.png, 1024x1024 RGBA.
- Disk at audit: 16 GB free of 328 GB (95% used).

## Preservation-sensitive working tree
There are numerous pre-existing modified and untracked files. They include reaction database/source data, chemistry engine, controllers, V3 bootstrap, bench rendering, audio services/assets, UI views, tests, shader changes, documentation, and the isolated FreeFluidSim experiment. These must be preserved.
The current branch is ahead of origin by three commits (previously recorded); this audit did not change Git history.

## Checks executed
- dotnet build ChemLabSimV3.csproj --no-restore: PASS, 0 warnings, 0 errors.
- dotnet restore ChemLabSimV3.EditModeTests.csproj: PASS.
- dotnet build ChemLabSimV3.EditModeTests.csproj --no-restore: PASS, 0 errors, 4 CS0649 warnings in test fixture fields.
- These .NET builds are compilation checks only. Unity EditMode/PlayMode tests were not executed in this audit.
- No current Editor.log test-result artifact was found in the project tree.

## iOS release blockers / items to verify
1. Unity iOS Build Support module is not installed in the current Unity 2022.3.62f3 installation. A Mac/Xcode build environment is still required for the final iOS build and signing.
2. appleDeveloperTeamID is empty; automatic signing is disabled; no provisioning profile is configured.
3. iPhone build number is 0 and needs a release value.
4. iOS target OS is configured as 12.0; validate/update against the App Store and Xcode requirements at submission time.
5. iOS icon slots in PlayerSettings show empty texture arrays, including App Store icon slot. The 1024x1024 icon asset exists but is not wired into those slots.
6. Launch screen image/storyboard references are empty; a deliberate launch screen should be configured.
7. Confirm that com.chemlabsim.app is registered/available under the intended Apple Developer team before changing it.
8. Review current Apple privacy disclosures and any SDK privacy manifests in the final Xcode archive. Source scan found PlayerPrefs/local persistence; no direct camera, microphone, location, Bluetooth, analytics, or in-app-purchase calls were found in the searched V3 and legacy script directories. This source scan is not a complete privacy certification.

## UI redesign baseline
- V3 home screen and lab layout are generated at runtime in code.
- Primary files include HomeView.cs, LabScreenLayout.cs, LabTheme.cs, LabScreenMetrics.cs, UiKit.cs, and mode-specific panel views.
- Current design uses dark blue panels/controls with bright blue accent, and a pale home screen.
- LabScreenLayout already has safe-area handling and phone/tablet/desktop responsive logic; preserve and improve it rather than replacing the responsive architecture.
- Redesign should be implemented incrementally, with current behavior and UI identifiers retained where automated tours/tests depend on them.

## Next steps
1. Capture and inspect current app UI at representative desktop/mobile aspect ratios.
2. Run Unity EditMode tests in the existing Editor/Test Runner and record exact totals.
3. Inspect runtime logs and exercise core workflows (reagent selection, mixing, results, tests, safety, learning, language switching).
4. Establish a visual design system and update one screen/panel at a time, keeping stable GameObject names and event wiring.
5. Re-run tests and compare screenshots after each UI milestone.
6. Prepare iOS build/signing only after Mac/Xcode and Apple Developer team details are available.


## Additional compilation checks
- dotnet build ChemLabSimV3.Editor.csproj --no-restore: PASS, 0 warnings, 0 errors.
- dotnet build Assembly-CSharp.csproj --no-restore: PASS, 0 warnings, 0 errors.
- Unity Editor log tail after the compilation cycle shows a successful Tundra compile and no recent C# compiler or shader errors in the inspected tail.
- Unity EditMode/PlayMode test execution remains pending; compilation of the test assembly is not a substitute for running the tests.

## Follow-up — 2026-12-31

- PR #30 was merged into `main` (merge commit `b8b427d1`) and integrated into `claude/release-1.1.0` (merge commit `4db9cb72`).
- Pre-existing local improvements were committed as `fab9b09d`; they include pressure-boundary modelling and tests, chemistry conservation fixes, physical audio and its CC0 provenance, stirring shader feedback, and an isolated MIT Fluid-Sim experiment.
- All four generated .NET compilation projects passed after those changes: V3 runtime, V3 editor, legacy `Assembly-CSharp`, and V3 EditMode test assembly; 0 warnings / 0 errors. Unity test execution and full runtime tours remain unverified in this follow-up.
- `reactions.json` parses to 817 entries. Only `rxn_122` differs semantically from the preceding committed JSON: `skip_balance` is now a boolean and `skip_balance_reason` explains the polymer exception. The encrypted blob's byte length and SHA-256 match its manifest.
- PR #30's historical iOS workflow run passed export, Xcode compile/sign, and its upload job. This does not certify the new local release commit; a new iOS workflow run against `claude/release-1.1.0` is still pending.
- The iOS build workflow includes the release branch and produces a signed IPA artifact. The upload workflow is now manual-only and requires an explicit build run ID. A stale trigger file briefly attempted to validate an old build with bundle version 4; App Store Connect rejected it as a duplicate before upload, and the stale trigger file was removed. No new IPA was uploaded by that attempt.
