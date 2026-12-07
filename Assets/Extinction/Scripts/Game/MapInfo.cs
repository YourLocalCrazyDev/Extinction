using System.Linq;
using Extinction.Lobby;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Sits on every map scene. The map holds one (switched-off) mode object per mode it supports, each
    /// with its own spawns, goals and props (nests, home burrow, the sea line...). When the scene loads,
    /// this switches on the one for the chosen mode (or the first, if you pressed Play on the map in the
    /// editor), so mode rules and maps stay independent.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MapInfo : MonoBehaviour
    {
        public const string EditorModeKey = "Extinction.EditorMode";

        public GameMap map;
        [Tooltip("One mode object per supported mode, all switched off in the scene.")]
        public GameModeManager[] modes = new GameModeManager[0];

        public bool Supports(GameMode mode) => modes.Any(m => m != null && m.Mode == mode);

        void Awake()
        {
            var wanted = GameSession.Mode;
#if UNITY_EDITOR
            // The play test (and editor tools) pick the mode through SessionState, which survives entering play mode.
            if (!GameSession.ModeChosen &&
                System.Enum.TryParse(UnityEditor.SessionState.GetString(EditorModeKey, ""), out GameMode forced))
                wanted = forced;
#endif
            var pick = modes.FirstOrDefault(m => m != null && m.Mode == wanted) ?? modes.FirstOrDefault(m => m != null);
            GameSession.Map = map;
            if (pick != null) GameSession.Mode = pick.Mode;
            foreach (var m in modes)
                if (m != null) m.gameObject.SetActive(m == pick);
            Debug.Log($"[Extinction] Map {GameSession.MapTitle(map)}: playing {(pick != null ? GameSession.Title(pick.Mode) : "nothing")}.");
        }
    }
}
