using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Pressing Play always starts the game in the Lobby, whatever scene is open in the editor (you spawn
    /// at the lobby spawn point, like the real game). Also keeps the Lobby as scene 0 in Build Settings and,
    /// the first time the editor loads per session, swaps an old mode scene / sample scene for the Lobby.
    /// The automatic play test (Extinction/Play Test All Modes) still plays the map scenes directly.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromLobby
    {
        public const string LobbyPath = "Assets/Extinction/Scenes/Lobby.unity";
        const string OpenedKey = "Extinction.PlayFromLobby.Opened";
        static readonly string[] SwapOnOpen =
        {
            "Assets/Extinction/Scenes/Purge.unity",
            "Assets/Extinction/Scenes/EggSteal.unity",
            "Assets/Extinction/Scenes/EscapeTheIsland.unity",
            "Assets/Scenes/SampleScene.unity",
            "",
        };

        static PlayFromLobby()
        {
            Apply();
            EditorApplication.delayCall += FixBuildSettings;
            EditorApplication.delayCall += OpenLobbyOnce;
        }

        /// <summary>Sets the play-mode start scene to the Lobby (none while the play test runs a map).</summary>
        public static void Apply()
        {
            bool playTestRunning = !string.IsNullOrEmpty(SessionState.GetString("Extinction.PlayTest.Current", ""));
            var lobby = AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyPath);
            EditorSceneManager.playModeStartScene = playTestRunning ? null : lobby;
        }

        /// <summary>Lobby first, then the map/mode scenes; drops the template SampleScene.</summary>
        static void FixBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            bool changed = scenes.RemoveAll(s => s.path == "Assets/Scenes/SampleScene.unity" || string.IsNullOrEmpty(s.path)) > 0;
            int i = scenes.FindIndex(s => s.path == LobbyPath);
            if (i != 0)
            {
                if (i > 0) scenes.RemoveAt(i);
                scenes.Insert(0, new EditorBuildSettingsScene(LobbyPath, true));
                changed = true;
            }
            if (!scenes[0].enabled) { scenes[0] = new EditorBuildSettingsScene(LobbyPath, true); changed = true; }
            if (changed)
            {
                EditorBuildSettings.scenes = scenes.ToArray();
                Debug.Log("[Extinction] Build Settings: Lobby is scene 0.");
            }
        }

        /// <summary>Once per editor session: if an old mode scene or an empty scene is open (and unchanged), open the Lobby.</summary>
        static void OpenLobbyOnce()
        {
            if (SessionState.GetBool(OpenedKey, false) || Application.isBatchMode) return;
            SessionState.SetBool(OpenedKey, true);
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty || !SwapOnOpen.Contains(active.path)) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyPath) == null) return;
            EditorSceneManager.OpenScene(LobbyPath, OpenSceneMode.Single);
        }
    }
}
