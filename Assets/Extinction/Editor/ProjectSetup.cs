using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Keeps the project set up, automatically, whenever Unity opens or recompiles it:
    /// <list type="bullet">
    /// <item>The game's one scene, <c>Scenes/Main.unity</c>, exists (it's empty: the game builds everything in
    /// code when it starts) and is the only scene in Build Settings.</item>
    /// <item>Menu <b>Extinction &gt; Play In PC Mode</b>: tick it to play without a headset (BOT MODE) even when
    /// one is plugged in.</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string MainScene = "Assets/Extinction/Scenes/Main.unity";
        const string PcMenu = "Extinction/Play In PC Mode";

        static ProjectSetup()
        {
            // After the editor has finished loading (creating scenes during a reload isn't allowed).
            EditorApplication.delayCall += EnsureMainScene;
        }

        static void EnsureMainScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(MainScene))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MainScene));
                // Save the open scene first if it has changes the user might want (never throw work away).
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, MainScene);
                Debug.Log("[Extinction] Created " + MainScene + " (empty: the game builds itself in code).");
            }
#if NORMCORE
            if (!NetPrefabs.Present) NetPrefabs.Build(); // the network prefabs Normcore spawns by name
#endif
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length != 1 || scenes[0].path != MainScene)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
        }

        [MenuItem(PcMenu)]
        static void TogglePc() => SessionState.SetBool("Extinction.ForcePc", !SessionState.GetBool("Extinction.ForcePc", false));

        [MenuItem(PcMenu, true)]
        static bool TogglePcCheck()
        {
            Menu.SetChecked(PcMenu, SessionState.GetBool("Extinction.ForcePc", false));
            return true;
        }
    }
}
