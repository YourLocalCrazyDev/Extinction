using UnityEngine;
using UnityEngine.SceneManagement;

namespace Extinction.Game
{
    /// <summary>
    /// How each place sounds. Set up by itself whenever a scene loads (no scene changes needed):
    /// <list type="bullet">
    /// <item><b>Enclosed places</b> (the lobby nest, and the Jungle, Dunes and Tunnels caverns): a cave
    /// reverb zone covering the whole level, plus a short echo on the listener, so every footstep, crunch
    /// and screech rings off the rock.</item>
    /// <item><b>Open places</b> (the Beach, under the storm): dry, no reverb.</item>
    /// <item><b>Ambience:</b> a quiet loop if a recording is in Resources/Audio (amb_cave underground,
    /// amb_storm on the beach); silence otherwise.</item>
    /// </list>
    /// Cheap enough for Quest: one reverb zone and one echo filter per scene.
    /// </summary>
    public static class AudioAmbience
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Setup(SceneManager.GetActiveScene());
            SceneManager.sceneLoaded += (scene, _) => Setup(scene);
        }

        /// <summary>Is this scene under a roof (reverb and echo)? Everything but the open Beach.</summary>
        public static bool Enclosed(Scene scene)
        {
            if (scene.name == GameSession.LobbyScene) return true;
            var info = Object.FindFirstObjectByType<MapInfo>();
            if (info != null) return info.map != GameMap.Beach;
            return scene.name != "EscapeTheIsland"; // the old per-mode scenes
        }

        static void Setup(Scene scene)
        {
            bool cave = Enclosed(scene);
            var root = new GameObject("Audio Ambience");
            SceneManager.MoveGameObjectToScene(root, scene);

            if (cave)
            {
                // One big zone: full effect everywhere in the level.
                var zone = root.AddComponent<AudioReverbZone>();
                zone.reverbPreset = scene.name == GameSession.LobbyScene ? AudioReverbPreset.StoneCorridor : AudioReverbPreset.Cave;
                zone.minDistance = 200f;
                zone.maxDistance = 260f;
                AddEcho();
            }

            var loop = Resources.Load<AudioClip>(cave ? "Audio/amb_cave" : "Audio/amb_storm");
            if (loop != null)
            {
                var src = root.AddComponent<AudioSource>();
                src.clip = loop;
                src.loop = true;
                src.volume = 0.25f;
                src.spatialBlend = 0f;
                src.Play();
            }
        }

        /// <summary>A short slap-back echo on the listener (the main camera's), like a rock chamber.</summary>
        static void AddEcho()
        {
            var listener = Object.FindFirstObjectByType<AudioListener>();
            if (listener == null || listener.GetComponent<AudioEchoFilter>() != null) return;
            var echo = listener.gameObject.AddComponent<AudioEchoFilter>();
            echo.delay = 190f;      // ms
            echo.decayRatio = 0.28f;
            echo.wetMix = 0.22f;
            echo.dryMix = 1f;
        }
    }
}
