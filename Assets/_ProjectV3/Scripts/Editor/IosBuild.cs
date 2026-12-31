// iOS export for the V3 lab: an Xcode project, which a Mac then signs and packs into the .ipa
// that App Store Connect accepts. .github/workflows/ios-app-store.yml runs both steps.
// Menu:  ChemLabSim V3 > Export Xcode Project (iOS)
// Batch: Unity -batchmode -quit -projectPath . -buildTarget iOS -executeMethod ChemLabSimV3.Editor.IosBuild.ExportXcodeProject -logFile -
// Output: Builds/iOS/ChemLabSim
// The build number is 1 here; it must grow with every upload of a version, so the workflow replaces it.
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;

namespace ChemLabSimV3.Editor
{
    public static class IosBuild
    {
        private const string ScenePath     = "Assets/_ProjectV3/Scenes/LabV3.unity";
        private const string OutputPath    = "Builds/iOS/ChemLabSim";
        private const string IconPath      = "Assets/_ProjectV3/Branding/AppIconIOS.png";   // drawn by tools/branding/make_icon.py
        private const string BundleId      = "com.chemlabsim.app";
        private const string MinimumIos    = "15.0";   // Apple's April 2027 minimum for iOS 27 SDK submissions

        [MenuItem("ChemLabSim V3/Export Xcode Project (iOS)")]
        public static void ExportXcodeProject()
        {
            ConfigurePlayer();
            AndroidBuild.EnsureRuntimeShaderMaterials();   // the same runtime shaders are needed on every device

            Directory.CreateDirectory(OutputPath);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            });
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[IosBuild] EXPORT SUCCEEDED — {OutputPath}");
                return;
            }
            Debug.LogError($"[IosBuild] EXPORT FAILED: {report.summary.result} — {report.summary.totalErrors} error(s)");
            if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(1);
        }

        private static void ConfigurePlayer()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);

            PlayerSettings.productName = "ChemLabSim";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetOSVersionString = MinimumIos;
            PlayerSettings.iOS.requiresFullScreen = true;   // an iPad app without portrait must ask for the full screen
            PlayerSettings.iOS.buildNumber = "1";

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            AndroidBuild.ApplyBranding();
            ApplyIcons();
        }

        /// <summary>Fills every iPhone, iPad and App Store icon slot with the opaque square icon.</summary>
        private static void ApplyIcons()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) throw new BuildFailedException($"{IconPath} not found; App Store Connect refuses an app without its icon.");
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.iOS))
            {
                PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.iOS, kind);
                foreach (PlatformIcon slot in slots) slot.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.iOS, kind, slots);
            }
        }

#if UNITY_IOS
        [PostProcessBuild]
        public static void CompleteInfoPlist(BuildTarget target, string projectPath)
        {
            if (target != BuildTarget.iOS) return;
            string path = Path.Combine(projectPath, "Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument();
            plist.ReadFromFile(path);
            // ITSAppUsesNonExemptEncryption is left out on purpose: SecureReactionLoader uses AES, and the
            // export declaration is for the app's owner to answer in App Store Connect.
            var languages = plist.root.CreateArray("CFBundleLocalizations");
            languages.AddString("en");
            languages.AddString("ar");
            plist.WriteToFile(path);
        }
#endif
    }
}
#endif
