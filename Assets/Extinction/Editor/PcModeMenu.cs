using Extinction.Player;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Extinction.EditorTools
{
    /// <summary>Editor menu items to try the lobby with or without a headset.</summary>
    [InitializeOnLoad]
    public static class PcModeMenu
    {
        const string LobbyScene = "Assets/Extinction/Scenes/Lobby.unity";

        static PcModeMenu()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    SessionState.SetBool(DesktopRig.EditorPrefKey, false);
            };
        }

        [MenuItem("Extinction/Play In PC Mode (no headset) %#p")]
        public static void PlayPc() => Play(true);

        [MenuItem("Extinction/Play In VR")]
        public static void PlayVr() => Play(false);

        static void Play(bool pc)
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != LobbyScene)
                EditorSceneManager.OpenScene(LobbyScene);
            SessionState.SetBool(DesktopRig.EditorPrefKey, pc);
            EditorApplication.EnterPlaymode();
        }
    }
}
