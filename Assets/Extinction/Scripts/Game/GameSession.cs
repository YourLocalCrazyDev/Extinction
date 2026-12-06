using Extinction.Lobby;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Extinction.Game
{
    public enum Role { Turtle, Bird }

    public enum RoundState { Intro, Countdown, Playing, Ended }

    /// <summary>
    /// What carries over between scenes: which mode was picked, a forced role (PC keys B / T),
    /// and the last result. Static on purpose: it is per game client, not per player.
    /// </summary>
    public static class GameSession
    {
        public const string LobbyScene = "Lobby";

        public static GameMode Mode = GameMode.Purge;
        /// <summary>Null = random role. PC mode: B forces bird, T forces turtle, R back to random.</summary>
        public static Role? ForcedRole;
        public static string LastResult;

        public static string SceneFor(GameMode mode) => mode switch
        {
            GameMode.Purge => "Purge",
            GameMode.EggSteal => "EggSteal",
            GameMode.EscapeTheIsland => "EscapeTheIsland",
            _ => LobbyScene,
        };

        public static string Title(GameMode mode) => mode switch
        {
            GameMode.Purge => "PURGE",
            GameMode.EggSteal => "EGG STEAL",
            GameMode.EscapeTheIsland => "ESCAPE THE ISLAND",
            _ => mode.ToString().ToUpperInvariant(),
        };

        public static void StartMode(GameMode mode)
        {
            Mode = mode;
            Debug.Log($"[Extinction] Starting {Title(mode)}.");
            SceneManager.LoadScene(SceneFor(mode));
        }

        public static void ReturnToLobby()
        {
            SceneManager.LoadScene(LobbyScene);
        }

        public static string ForcedRoleLabel => ForcedRole.HasValue ? ForcedRole.Value.ToString().ToUpperInvariant() : "RANDOM";
    }
}
