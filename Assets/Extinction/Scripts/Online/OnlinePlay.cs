using System.Collections.Generic;
using Extinction.Game;
using Extinction.Lobby;
using UnityEngine;

namespace Extinction.Online
{
    /// <summary>What the room is doing (synced by the room's host).</summary>
    public enum RoomPhase { Lobby = 0, Vote = 1, Match = 2, Result = 3 }

    /// <summary>
    /// The game's door to multiplayer. Game code only talks to this class, so everything still compiles
    /// and plays offline when Normcore isn't in the project or no app key is set. The Normcore side
    /// (NetService, compiled only with the NORMCORE define) plugs itself in as <see cref="Service"/>.
    /// </summary>
    public static class OnlinePlay
    {
        public static IOnlineService Service;

        /// <summary>The Normcore app key, read from Resources/NormcoreAppKey.txt (kept out of git). Null if missing.</summary>
        public static string AppKey
        {
            get
            {
                if (_keyLoaded) return _key;
                _keyLoaded = true;
                var asset = Resources.Load<TextAsset>("NormcoreAppKey");
                _key = asset != null ? asset.text.Trim() : null;
                if (string.IsNullOrEmpty(_key)) _key = null;
                return _key;
            }
        }
        static string _key;
        static bool _keyLoaded;

        /// <summary>
        /// Online play is for VR. On PC (no headset) the game is in BOT MODE: always offline, against bots.
        /// The <c>-onlinetest</c> command-line flag lets a PC build go online anyway (for testing with two copies).
        /// </summary>
        public static bool PcBlocked => Player.DesktopRig.PcModeActive && !OnlineTestFlag;
        static bool? _onlineTest;
        static bool OnlineTestFlag => _onlineTest ??= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-onlinetest") >= 0;

        public static bool Available => Service != null && AppKey != null && !PcBlocked;
        public static bool InRoom => Service != null && Service.InRoom;
        /// <summary>In an online match with other people (no AI, roles from the host).</summary>
        public static bool InMatch => Service != null && Service.InMatch;
        /// <summary>A short line for the lobby computer.</summary>
        public static string StatusLine
        {
            get
            {
                if (PcBlocked) return "BOT MODE: online is VR only";
                if (Service == null) return "online not set up (no Normcore)";
                if (AppKey == null) return "online not set up (no app key)";
                return Service.Status;
            }
        }

        public static void JoinPrivate(string code, string playerName)
        {
            if (Available) Service.JoinPrivate(code, playerName);
        }

        public static void Leave() { if (Service != null) Service.Leave(); }

        /// <summary>A lobby mode hole: returns true if multiplayer took it (vote with the room / quick play).</summary>
        public static bool HandleModeHole(GameMode mode) => Available && Service.HandleModeHole(mode);

        public static bool Muted
        {
            get => Service != null && Service.Muted;
            set { if (Service != null) Service.Muted = value; }
        }
    }

    public interface IOnlineService
    {
        bool InRoom { get; }
        bool InMatch { get; }
        string Status { get; }
        bool Muted { get; set; }
        void JoinPrivate(string code, string playerName);
        void Leave();
        bool HandleModeHole(GameMode mode);

        // ---- match hooks (called by GameModeManager when InMatch)
        /// <summary>The local player's role for this match.</summary>
        Role LocalRole { get; }
        /// <summary>0-based spawn slot for the local turtle.</summary>
        int LocalSpawnSlot { get; }
        /// <summary>Seconds (room clock) until the match intro starts; 0 once everyone should begin.</summary>
        float SecondsUntilStart { get; }
        /// <summary>The other people in the match, as participants with visible avatars.</summary>
        IEnumerable<Participant> RemoteParticipants { get; }
        /// <summary>The local bird caught a remote turtle.</summary>
        void ReportCatch(Participant remote);
        /// <summary>The local player was caught (so everyone pops them).</summary>
        void ReportLocalCaught();
        /// <summary>The local player's round is over (the host moves the room on).</summary>
        void MatchEnded();
        /// <summary>The local player used their special move (turtle tuck / bird dive), so others see or hear it.</summary>
        void ReportAbility();

        // ---- grab, carry, throw, rip (each player only ever moves their own rig; these ask the owner)
        /// <summary>I grabbed this remote player with that hand (0 left, 1 right). They hang from my synced hand.</summary>
        void ReportGrab(Participant target, int hand);
        /// <summary>I let go of the player I was holding, with this velocity (zero = just dropped).</summary>
        void ReportThrow(Participant target, Vector3 velocity);
        /// <summary>Who is holding me right now, and the hand I hang from. Default = nobody.</summary>
        NetPlayerRef HeldBy(out Transform hand);
        /// <summary>True once when the person holding me throws me; gives the throw velocity.</summary>
        bool TryTakeThrow(out Vector3 velocity);
        /// <summary>I ripped a flipper (0 left, 1 right) off this remote turtle.</summary>
        void ReportRip(Participant target, int side);

        // ---- severed parts (props that stay for the round) and eating them
        /// <summary>
        /// Spawns a severed part of <paramref name="victim"/> (the local player or a remote one) for everyone,
        /// as a network object at <paramref name="at"/> flying at <paramref name="velocity"/>. Every machine
        /// builds its mesh from its own copy of the victim (kind = PartKind, cut = where along the arm).
        /// </summary>
        void SpawnPart(Participant victim, int kind, float cut, Vector3 at, Vector3 velocity);
        /// <summary>The participant for a client id (the local player for my own id), or null.</summary>
        Participant ParticipantFor(int clientId);
        /// <summary>I just ate a part (everyone sees my head chomp).</summary>
        void ReportChomp();
    }
}
