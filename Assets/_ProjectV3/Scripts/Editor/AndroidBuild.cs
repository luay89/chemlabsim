// Android player build for the V3 lab (LabV3 is the only scene; it has its own AppRoot).
// Menu:  ChemLabSim V3 > Build Android APK
// Batch: Unity -batchmode -quit -projectPath . -executeMethod ChemLabSimV3.Editor.AndroidBuild.BuildApk -logFile -
// Output: Builds/Android/ChemLabSim.apk (debug-signed, for a direct install).
//
// Google Play bundle:
// Menu:  ChemLabSim V3 > Build Google Play AAB
// Batch: ... -executeMethod ChemLabSimV3.Editor.AndroidBuild.BuildPlayBundle
// Output: Builds/Android/ChemLabSim.aab. Signed with the upload key named by the environment variables
//   CHEMLAB_KEYSTORE, CHEMLAB_KEYSTORE_PASS, CHEMLAB_KEY_ALIAS, CHEMLAB_KEY_PASS.
// Without them it is debug-signed, which Google Play refuses.
#if UNITY_EDITOR
using System.IO;
using ChemLabSimV3.Views.Bench3D;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChemLabSimV3.Editor
{
    public static class AndroidBuild
    {
        private const string ScenePath       = "Assets/_ProjectV3/Scenes/LabV3.unity";
        private const string OutputPath      = "Builds/Android/ChemLabSim.apk";
        private const string BundlePath      = "Builds/Android/ChemLabSim.aab";
        private const int    TargetApiLevel  = 36;   // Google Play's minimum for new apps since 2026-08-31
        private const string ApplicationId   = "com.chemlabsim.app";
        private const string ShaderMatFolder = "Assets/_ProjectV3/Resources/RuntimeShaders";

        [MenuItem("ChemLabSim V3/Build Android APK")]
        public static void BuildApk() => Build(OutputPath, appBundle: false);

        [MenuItem("ChemLabSim V3/Build Google Play AAB")]
        public static void BuildPlayBundle()
        {
            string keystore = System.Environment.GetEnvironmentVariable("CHEMLAB_KEYSTORE");
            bool hasKey = !string.IsNullOrEmpty(keystore);
            bool useCustom = PlayerSettings.Android.useCustomKeystore;
            string name = PlayerSettings.Android.keystoreName, alias = PlayerSettings.Android.keyaliasName;
            try
            {
                PlayerSettings.Android.useCustomKeystore = hasKey;
                if (hasKey)
                {
                    PlayerSettings.Android.keystoreName = keystore;
                    PlayerSettings.Android.keystorePass = System.Environment.GetEnvironmentVariable("CHEMLAB_KEYSTORE_PASS");
                    PlayerSettings.Android.keyaliasName = System.Environment.GetEnvironmentVariable("CHEMLAB_KEY_ALIAS");
                    PlayerSettings.Android.keyaliasPass = System.Environment.GetEnvironmentVariable("CHEMLAB_KEY_PASS");
                }
                else Debug.LogWarning("[AndroidBuild] CHEMLAB_KEYSTORE is not set: the bundle is debug-signed and Google Play will refuse it.");
                Build(BundlePath, appBundle: true);
            }
            finally
            {
                // The key's path must not end up in the committed project settings.
                PlayerSettings.Android.useCustomKeystore = useCustom;
                if (hasKey) PlayerSettings.Android.keystoreName = name;
                if (hasKey) PlayerSettings.Android.keyaliasName = alias;
                AssetDatabase.SaveAssets();
            }
        }

        private static void Build(string outputPath, bool appBundle)
        {
            ConfigurePlayer();
            EditorUserBuildSettings.buildAppBundle = appBundle;
            EnsureRuntimeShaderMaterials();

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[AndroidBuild] BUILD SUCCEEDED — {outputPath} ({report.summary.totalSize / (1024 * 1024)} MB)");
            }
            else
            {
                Debug.LogError($"[AndroidBuild] BUILD FAILED: {report.summary.result} — {report.summary.totalErrors} error(s)");
                if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>Android player settings for a landscape phone/tablet lab app.</summary>
        private static void ConfigurePlayer()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            PlayerSettings.productName = "ChemLabSim";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, ApplicationId);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetApiLevel;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.Android.renderOutsideSafeArea = true;   // LabScreenLayout keeps the UI inside the safe area
            ApplyBranding();
        }

        private const string IconPath = "Assets/_ProjectV3/Branding/AppIcon.png";   // drawn by tools/branding/make_icon.py

        /// <summary>App icon (all platforms) and a splash screen in the app's colours.</summary>
        internal static void ApplyBranding()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null)
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
            else
                Debug.LogWarning($"[AndroidBuild] {IconPath} not found; keeping the default icon.");

            PlayerSettings.SplashScreen.backgroundColor = new Color(0.03f, 0.06f, 0.12f);
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        }

        /// <summary>
        /// The 3D bench creates its materials in code (Shader.Find), which a player build strips.
        /// One material per shader + keyword set under Resources keeps those shaders and variants.
        /// </summary>
        internal static void EnsureRuntimeShaderMaterials()
        {
            Directory.CreateDirectory(ShaderMatFolder);
            var soft = Texture2D.whiteTexture;

            Save("BenchLit",              Bench3DMeshes.Lit(Color.white, 0.5f));
            Save("BenchGlass",            Bench3DMeshes.Glass(Color.white, 3000, CullMode.Back));
            Save("BenchParticleAlpha",    Bench3DMeshes.Particle(soft, false, 3005));
            Save("BenchParticleAdditive", Bench3DMeshes.Particle(soft, true, 3005));

            // Post-processing profile as an asset, so URP keeps the bloom/tonemapping variants.
            string profilePath = $"{ShaderMatFolder}/LabPostProcessing.asset";
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(profilePath) == null)
            {
                var profile = LabAtmosphere.CreateProfile();
                AssetDatabase.CreateAsset(profile, profilePath);
                foreach (var component in profile.components)
                {
                    component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                    AssetDatabase.AddObjectToAsset(component, profile);
                }
            }

            var liquid = Shader.Find("ChemLabSim/Liquid");
            if (liquid != null) Save("BenchLiquid", new Material(liquid));
            else Debug.LogWarning("[AndroidBuild] ChemLabSim/Liquid shader not found.");

            var flame = Shader.Find("ChemLabSim/Flame");
            if (flame != null) Save("BenchFlame", new Material(flame));
            else Debug.LogWarning("[AndroidBuild] ChemLabSim/Flame shader not found.");

            AssetDatabase.SaveAssets();
        }

        private static void Save(string name, Material material)
        {
            material.SetTexture("_BaseMap", null);   // keep the assets free of runtime textures
            material.SetTexture("_MainTex", null);
            // Create once only: URP re-validates the asset on import, so rewriting it on
            // every build would keep changing the committed file.
            string path = $"{ShaderMatFolder}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
                AssetDatabase.CreateAsset(material, path);
        }
    }

    /// <summary>Adds Google's Play In-App Updates library, which Assets/Plugins/Android/AppUpdate.java uses.</summary>
    internal sealed class AddPlayUpdateLibrary : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        private const string Library = "com.google.android.play:app-update:2.1.0";

        public int callbackOrder => 1;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string gradle = Path.Combine(unityLibraryPath, "build.gradle");
            if (!File.ReadAllText(gradle).Contains(Library))
                File.AppendAllText(gradle, $"\ndependencies {{\n    implementation '{Library}'\n}}\n");
            string properties = Path.Combine(unityLibraryPath, "..", "gradle.properties");
            if (!File.ReadAllText(properties).Contains("android.useAndroidX"))
                File.AppendAllText(properties, "\nandroid.useAndroidX=true\n");
        }
    }

    /// <summary>
    /// Apps that target Android 16 lose their orientation lock on tablets and foldables.
    /// The lab is laid out for landscape only, so ask Android to keep the lock.
    /// </summary>
    internal sealed class KeepLandscapeOnLargeScreens : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        private const string Android = "http://schemas.android.com/apk/res/android";
        private const string Property = "android.window.PROPERTY_COMPAT_ALLOW_RESTRICTED_RESIZABILITY";

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string path = Path.Combine(unityLibraryPath, "src/main/AndroidManifest.xml");
            var doc = new System.Xml.XmlDocument();
            doc.Load(path);
            var app = (System.Xml.XmlElement)doc.SelectSingleNode("/manifest/application");
            foreach (System.Xml.XmlElement old in app.GetElementsByTagName("property"))
                if (old.GetAttribute("name", Android) == Property) return;
            var property = doc.CreateElement("property");
            property.SetAttribute("name", Android, Property);
            property.SetAttribute("value", Android, "true");
            app.AppendChild(property);
            doc.Save(path);
        }
    }
}
#endif
