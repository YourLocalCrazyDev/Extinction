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
#if NORMCORE
            Net.NetService.StartIfPossible(); // online rooms, when there's a headset and an app key
#endif
            EnterLobby();
        }

        /// <summary>
        /// At the bottom of a drop shaft. In an online room this asks the host to start that mode for everyone
        /// (you're back in the lobby until it does); offline it starts a match with bots straight away.
        /// </summary>
        public void Drop(GameMode mode)
        {
#if NORMCORE
            if (Net.NetService.Instance != null && Net.NetService.Instance.RequestMode(mode))
            {
                EnterLobby();
                UI.Hud.Show("STARTING " + GameModes.Title(mode), "for the whole room", World.Look.Ember, 2.5f);
                return;
            }
#endif
            Game.Match.Online = null;
            StartMode(mode);
        }

        /// <summary>True during a drop or a scene change: nothing else should start one.</summary>
        public bool Busy { get; set; }

        /// <summary>Builds the lobby, puts the player in the launch hole and throws them out in an arc to the floor.</summary>
        public void EnterLobby()
        {
            if (CurrentWorld != null) Destroy(CurrentWorld);
            Atmosphere.Dark();
            var lobby = LobbyWorld.Build();
            CurrentWorld = lobby.gameObject;
            Audio.Places.Lobby(lobby.transform);
            Lobby.Terminal.Build(lobby.ComputerSpot);
            Lobby.Mannequin.Build(lobby.MannequinSpot);
            Lobby.ShopBoard.Build(lobby.transform, new Vector3(1.8f, 0f, -4.6f), 180f); // on the back wall between the shafts and the eggs, facing the nest
            Lobby.Cosmetics.Changed -= DressMe;
            Lobby.Cosmetics.Changed += DressMe;
            for (int i = 0; i < lobby.Shafts.Count; i++)
                lobby.Shafts[i].gameObject.AddComponent<Lobby.DropShaft>().mode = (GameMode)i;

            var rig = PlayerRig.Local != null ? PlayerRig.Local : PlayerRig.Create(lobby.Spawn.position, lobby.Spawn.rotation);
            rig.SetCreature(false, Settings.ShellColor);
            rig.Teleport(lobby.Spawn.position, lobby.Spawn.eulerAngles.y);
            rig.SetControl(true);
            StartCoroutine(Launch(rig, lobby.Spawn.rotation * Vector3.forward));
        }

        /// <summary>Your own turtle shows what you just put on.</summary>
        static void DressMe()
        {
            var rig = PlayerRig.Local;
            if (rig != null && !rig.IsBird) Lobby.Cosmetics.Dress(rig.Avatar, Lobby.Cosmetics.Outfit);
        }

        /// <summary>A moment in the dark hole, then out you fly: an arc down onto the nest floor.</summary>
        System.Collections.IEnumerator Launch(PlayerRig rig, Vector3 forward)
        {
            StartCoroutine(UI.ScreenFade.To(0f, 0.8f));
            yield return new WaitForSeconds(0.6f);
            Audio.Sfx.Play(Audio.Sfx.Whoosh, rig.Head.position, 0.8f);
            rig.Body.linearVelocity = forward * 4.2f + Vector3.up * 2.4f;
        }

        /// <summary>
        /// Starts a match of a mode on the island (called at the bottom of a drop shaft, while the view is black).
        /// The lobby is taken down; the match builds the island and brings you back here when the round ends.
        /// </summary>
        public void StartMode(GameMode mode)
        {
            if (CurrentWorld != null) Destroy(CurrentWorld);
            CurrentWorld = null;
            Game.Match.Begin(mode);
        }
    }
}
