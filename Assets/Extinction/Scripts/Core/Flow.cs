using Extinction.Player;
using Extinction.World;
using UnityEngine;

namespace Extinction.Core
{
    /// <summary>
    /// The game's running order. The whole game lives in one scene (Main): this object builds the world
    /// in code (the lobby, later the island) and spawns the player. Nothing is pre-built or saved: every
    /// model and place is generated when it's needed, from fixed seeds, so it's the same every time.
    /// </summary>
    public class Flow : MonoBehaviour
    {
        public static Flow Instance { get; private set; }

        /// <summary>What's built right now (the lobby or the island).</summary>
        public GameObject CurrentWorld { get; private set; }

        /// <summary>Starts the game in any scene that doesn't already have a Flow (so Play works from anywhere).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<Flow>() != null) return;
            new GameObject("Game").AddComponent<Flow>();
        }

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            Atmosphere.Dark();
            EnterLobby();
        }

        /// <summary>Builds the lobby and puts the player at its launch hole.</summary>
        public void EnterLobby()
        {
            if (CurrentWorld != null) Destroy(CurrentWorld);
            var lobby = LobbyWorld.Build();
            CurrentWorld = lobby.gameObject;
            var rig = PlayerRig.Local != null ? PlayerRig.Local : PlayerRig.Create(lobby.Spawn.position, lobby.Spawn.rotation);
            rig.Teleport(lobby.Spawn.position, lobby.Spawn.eulerAngles.y);
        }
    }
}
