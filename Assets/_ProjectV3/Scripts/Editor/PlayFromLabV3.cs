// Makes the editor's Play button always start the V3 lab (LabV3), whichever scene is open.
// After Play stops, the editor returns to the scene that was open before.
// Toggle: ChemLabSim V3 > Play Starts In LabV3 (on by default, stored per user in EditorPrefs).
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChemLabSimV3.Editor
{
    [InitializeOnLoad]
    public static class PlayFromLabV3
    {
        private const string ScenePath = "Assets/_ProjectV3/Scenes/LabV3.unity";
        private const string MenuPath  = "ChemLabSim V3/Play Starts In LabV3";
        private const string PrefKey   = "ChemLabSimV3.PlayFromLabV3";

        static PlayFromLabV3()
        {
            // Asset loading is not safe inside the static constructor during a domain reload.
            EditorApplication.delayCall += Apply;
        }

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        private static void Apply()
        {
            if (!Enabled)
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (scene == null)
                Debug.LogWarning($"[PlayFromLabV3] {ScenePath} not found; Play starts in the open scene.");
            EditorSceneManager.playModeStartScene = scene;
        }

        [MenuItem(MenuPath, priority = 0)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }
    }
}
#endif
