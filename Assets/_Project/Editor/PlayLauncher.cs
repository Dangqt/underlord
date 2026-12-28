// PlayLauncher.cs — opens City_Ashford and enters Play mode (Editor GUI convenience).
// Menu:  Underlord/Play Ashford             (opens the scene and starts Play mode)
// CLI :  Unity -projectPath game -executeMethod Underlord.EditorTools.PlayLauncher.PlayAshford
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Underlord.EditorTools
{
    public static class PlayLauncher
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";

        [MenuItem("Underlord/Play Ashford", false, 1)]
        public static void PlayAshford()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.Log("[PlayLauncher] already in Play mode.");
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.Log("[PlayLauncher] Play mode is already starting.");
                return;
            }

            if (System.IO.File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                Debug.LogWarning("[PlayLauncher] " + ScenePath + " not found; playing the currently open scene.");
            }

            // Enter Play mode on the next editor tick (after the scene is fully loaded).
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlaying)
                {
                    EditorApplication.isPlaying = true;
                    Debug.Log("[PlayLauncher] Play mode requested.");
                }
            };
        }
    }
}
