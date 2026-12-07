using Extinction.Lobby;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Extinction.Game
{
    public enum Role { Turtle, Bird }

    public enum RoundState { Intro, Countdown, Playing, Ended }

    /// <summary>The maps. Each map is its own scene and can host several modes (see <see cref="GameSession.MapsFor"/>).</summary>
    public enum GameMap { Jungle, Dunes, Beach, Tunnels }

    /// <summary>
    /// What carries over between scenes: which mode and map were picked, a forced role (PC keys B / T),
    /// and the last result. Static on purpose: it is per game client, not per player.
    /// Modes and maps are independent: dropping into a mode hole starts a map vote among the maps that
    /// support that mode (<see cref="MapVote"/>), then the winning map's scene loads and its
    /// <see cref="MapInfo"/> switches on that mode's rules and markers.
    /// </summary>
    public static class GameSession
    {
        public const string LobbyScene = "Lobby";

        public static GameMode Mode = GameMode.Purge;
        public static GameMap Map = GameMap.Jungle;
        /// <summary>True once a mode was picked this session (false when you press Play on a map scene in the editor).</summary>
        public static bool ModeChosen;
        /// <summary>Null = random role. PC mode: B forces bird, T forces turtle, R back to random.</summary>
        public static Role? ForcedRole;
        public static string LastResult;

        /// <summary>The scene file name of a map.</summary>
        public static string SceneFor(GameMap map) => map.ToString();

        /// <summary>Which maps each mode can be played on (the first is the default).</summary>
        public static GameMap[] MapsFor(GameMode mode) => mode switch
        {
            GameMode.Purge => new[] { GameMap.Jungle, GameMap.Dunes, GameMap.Beach, GameMap.Tunnels },
            GameMode.EggSteal => new[] { GameMap.Dunes, GameMap.Jungle, GameMap.Tunnels },
            GameMode.EscapeTheIsland => new[] { GameMap.Beach, GameMap.Tunnels },
            _ => new[] { GameMap.Jungle },
        };

        public static string MapTitle(GameMap map) => map switch
        {
            GameMap.Jungle => "JUNGLE",
            GameMap.Dunes => "DUNES",
            GameMap.Beach => "BEACH",
            GameMap.Tunnels => "TUNNELS",
            _ => map.ToString().ToUpperInvariant(),
        };

        public static string MapBlurb(GameMap map) => map switch
        {
            GameMap.Jungle => "ruins, logs and tall grass",
            GameMap.Dunes => "dune ridges by the sea",
            GameMap.Beach => "the long run to the ocean",
            GameMap.Tunnels => "dark burrows under the nest",
            _ => "",
        };

        public static string Title(GameMode mode) => mode switch
        {
            GameMode.Purge => "PURGE",
            GameMode.EggSteal => "EGG STEAL",
            GameMode.EscapeTheIsland => "ESCAPE THE ISLAND",
            _ => mode.ToString().ToUpperInvariant(),
        };

        /// <summary>From a lobby hole: vote for a map (if the mode has more than one), then play.</summary>
        public static void StartMode(GameMode mode)
        {
            // Online (in a room, or quick play when an app key is set): the room votes and starts together.
            if (Online.OnlinePlay.HandleModeHole(mode)) return;
            StartModeOffline(mode);
        }

        /// <summary>Solo with AI: vote on your own (or go straight in if there's only one map).</summary>
        public static void StartModeOffline(GameMode mode)
        {
            Mode = mode;
            ModeChosen = true;
            var maps = PlayableMaps(mode);
            if (maps.Length == 0) { StartFallback(mode); return; }
            if (maps.Length == 1) { StartMatch(mode, maps[0]); return; }
            MapVote.Begin(mode, maps);
        }

        /// <summary>The maps for a mode whose scenes are in the build.</summary>
        public static GameMap[] PlayableMaps(GameMode mode) =>
            System.Array.FindAll(MapsFor(mode), m => Application.CanStreamedLevelBeLoaded(SceneFor(m)));

        /// <summary>The map scenes haven't been built yet: play the mode's own older scene instead of failing.</summary>
        public static void StartFallback(GameMode mode)
        {
            Mode = mode;
            ModeChosen = true;
            Debug.LogWarning($"[Extinction] No map scenes built for {Title(mode)} yet; loading {LegacyScene(mode)}.");
            SceneManager.LoadScene(LegacyScene(mode));
        }

        /// <summary>Loads the map and plays the mode on it.</summary>
        public static void StartMatch(GameMode mode, GameMap map)
        {
            Mode = mode;
            Map = map;
            ModeChosen = true;
            Debug.Log($"[Extinction] Starting {Title(mode)} on {MapTitle(map)}.");
            SceneManager.LoadScene(SceneFor(map));
        }

        /// <summary>The one-scene-per-mode scenes from before maps and modes were split (used until the maps are built).</summary>
        static string LegacyScene(GameMode mode) => mode == GameMode.EscapeTheIsland ? "EscapeTheIsland" : mode.ToString();

        public static void ReturnToLobby()
        {
            SceneManager.LoadScene(LobbyScene);
        }

        /// <summary>
        /// Set at the end of an offline round: when the lobby loads, the map vote for the same mode opens
        /// straight away, so you're back in a match within seconds. Walking into another mode hole
        /// during the vote is ignored; PC mode Backspace or simply leaving the vote to finish both work.
        /// </summary>
        public static bool RevotePending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void HookRevote()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!RevotePending || scene.name != LobbyScene) return;
            RevotePending = false;
            new GameObject("Revote").AddComponent<RevoteStarter>();
        }

        /// <summary>Waits a moment for the rig and camera to settle in the lobby, then opens the vote.</summary>
        class RevoteStarter : MonoBehaviour
        {
            System.Collections.IEnumerator Start()
            {
                yield return new WaitForSeconds(0.75f);
                if (MapVote.Current == null && !Online.OnlinePlay.InRoom) StartModeOffline(Mode);
                Destroy(gameObject);
            }
        }

        public static string ForcedRoleLabel => ForcedRole.HasValue ? ForcedRole.Value.ToString().ToUpperInvariant() : "RANDOM";
    }
}
