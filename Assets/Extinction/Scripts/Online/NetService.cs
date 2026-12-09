#if NORMCORE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Extinction.Game;
using Extinction.Lobby;
using Extinction.Player;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Extinction.Online
{
    /// <summary>
    /// Multiplayer with Normcore. One of these lives for the whole game (it survives scene loads).
    /// Private rooms: the lobby computer's CREATE / JOIN put you in room "ext-CODE"; LEAVE goes offline.
    /// Quick play: dropping into a mode hole while not in a room finds a public room for that mode
    /// (up to 15 people); if that fails you play offline with AI as before.
    /// In a room, a mode hole starts a map vote for everyone; the host (lowest client id) counts the votes,
    /// picks the bird at random, and everyone loads the map and starts on the same room clock.
    /// Voice chat is Normcore's RealtimeAvatarVoice on each player's head (proximity), M (PC) or the
    /// computer's MUTE key mutes you.
    /// </summary>
    public class NetService : MonoBehaviour, IOnlineService
    {
        public const int MaxPlayers = 15;
        public const string PlayerPrefab = "ExtNetPlayer";
        public const string RoomPrefab = "ExtNetRoom";
        /// <summary>A severed body part lying around for the round (NetPart).</summary>
        public const string PartPrefab = "ExtNetPart";
        const string MutedKey = "Extinction.Muted";
        const float VoteSeconds = 10f;
        const float LoadBuffer = 6f;

        public static NetService Instance { get; private set; }

        Realtime _realtime;
        NetPlayer _me;
        string _roomLabel;
        bool _quick;
        GameMode? _pendingMode;
        bool _connecting;
        string _problem;
        int _shownVoteRound = -1, _loadedRound = -1, _skipRound = -1;
        RoomPhase _lastPhase = RoomPhase.Lobby;
        readonly Dictionary<int, int> _seenRequest = new Dictionary<int, int>();
        readonly Dictionary<int, int> _fedVotes = new Dictionary<int, int>();
        readonly List<int> _roster = new List<int>();
        string _rosterSource;
        bool _muted;

        // ------------------------------------------------------------------ start-up

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Online (Normcore)");
            go.SetActive(false); // so the Realtime settings below are in place before it wakes up
            DontDestroyOnLoad(go);
            var realtime = go.AddComponent<Realtime>();
            JsonUtility.FromJsonOverwrite("{\"_joinRoomOnStart\":false}", realtime);
            var service = go.AddComponent<NetService>();
            service._realtime = realtime;
            go.SetActive(true);
        }

        void Awake()
        {
            Instance = this;
            OnlinePlay.Service = this;
            _muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            if (_realtime == null) _realtime = GetComponent<Realtime>();
            _realtime.didConnectToRoom += DidConnect;
            _realtime.didDisconnectFromRoom += DidDisconnect;
            if (Resources.Load<GameObject>(PlayerPrefab) == null || Resources.Load<GameObject>(RoomPrefab) == null)
                _problem = "online prefabs missing (Extinction > Build Network Prefabs)";
        }

        void OnDestroy()
        {
            if (OnlinePlay.Service == (IOnlineService)this) OnlinePlay.Service = null;
            if (Instance == this) Instance = null;
            MapVote.VoteCast -= OnLocalVote;
        }

        // ------------------------------------------------------------------ IOnlineService: rooms

        public bool InRoom => _realtime != null && _realtime.connected;
        public int LocalClientId => InRoom ? _realtime.clientID : -1;
        double Now => InRoom && _realtime.room != null ? _realtime.room.time : 0d;
        NetRoomModel Room => NetRoom.Current != null ? NetRoom.Current.State : null;
        int PlayerCount => NetPlayer.All.Count(p => p != null && p.ClientId >= 0);

        public string Status
        {
            get
            {
                if (_problem != null) return _problem;
                if (_connecting) return "connecting...";
                if (!InRoom) return "offline · CREATE or JOIN to play online";
                string who = $"{PlayerCount}/{MaxPlayers}";
                return _quick ? $"QUICK PLAY {_roomLabel} · {who} players" : $"ROOM {_roomLabel} · {who} players";
            }
        }

        public void JoinPrivate(string code, string playerName)
        {
            if (_problem != null || OnlinePlay.AppKey == null) return;
            if (!string.IsNullOrEmpty(playerName)) PlayerPrefs.SetString("Extinction.PlayerName", playerName);
            Leave();
            _quick = false;
            _roomLabel = code;
            _connecting = true;
            _realtime.Connect("ext-" + code, new Room.ConnectOptions { appKey = OnlinePlay.AppKey });
            StartCoroutine(Timeout(null));
        }

        public void Leave()
        {
            _pendingMode = null;
            _connecting = false;
            if (_realtime != null && (_realtime.connected || _realtime.connecting)) _realtime.Disconnect();
        }

        void ConnectQuick(GameMode mode)
        {
            _quick = true;
            _roomLabel = GameSession.Title(mode);
            _connecting = true;
            _pendingMode = mode;
            _realtime.ConnectToNextAvailableQuickmatchRoom("ext-quick-" + mode, MaxPlayers, new Room.ConnectOptions { appKey = OnlinePlay.AppKey });
            StartCoroutine(Timeout(mode));
        }

        /// <summary>Couldn't get online in time: give up (and play the mode offline if that's what you asked for).</summary>
        IEnumerator Timeout(GameMode? offlineMode)
        {
            float until = Time.unscaledTime + 12f;
            while (_connecting && Time.unscaledTime < until) yield return null;
            if (!_connecting) yield break;
            Leave();
            if (offlineMode.HasValue)
            {
                Hud.Show("Couldn't go online", "Playing with AI turtles", UI.UiTheme.Ember, 2.5f);
                GameSession.StartModeOffline(offlineMode.Value);
            }
        }

        void DidConnect(Realtime realtime)
        {
            _connecting = false;
            _seenRequest.Clear();
            _fedVotes.Clear();
            var go = Realtime.Instantiate(PlayerPrefab, new Realtime.InstantiateOptions
            {
                ownedByClient = true,
                preventOwnershipTakeover = true,
                destroyWhenOwnerLeaves = true,
                destroyWhenLastClientLeaves = true,
                useInstance = _realtime,
            });
            _me = go != null ? go.GetComponent<NetPlayer>() : null;
            if (_me != null) _me.SetMuted(_muted);
            StartCoroutine(AfterConnect());
        }

        IEnumerator AfterConnect()
        {
            // Give the room a moment to send us everyone else and its state.
            yield return new WaitForSecondsRealtime(1.5f);
            if (!InRoom) yield break;

            if (PlayerCount > MaxPlayers && NetPlayer.All.Max(p => p.ClientId) == LocalClientId)
            {
                Leave();
                _problem = null;
                Hud.Show("Room full", $"{MaxPlayers} players max", UI.UiTheme.Blood, 2.5f);
                yield break;
            }

            if (NetRoom.Current == null && IsHost)
            {
                Realtime.Instantiate(RoomPrefab, new Realtime.InstantiateOptions
                {
                    ownedByClient = false,
                    destroyWhenOwnerLeaves = false,
                    destroyWhenLastClientLeaves = true,
                    useInstance = _realtime,
                });
                yield return null;
                if (Room != null) Room.quick = _quick;
            }

            // Joined while a round is on: wait in the lobby for the next one.
            if (Room != null && (RoomPhase)Room.phase == RoomPhase.Match)
            {
                _skipRound = Room.round;
                Hud.Show("Match in progress", "You'll join the next round", UI.UiTheme.Bone, 3f);
            }

            if (_pendingMode.HasValue)
            {
                var mode = _pendingMode.Value;
                _pendingMode = null;
                RequestMode(mode);
            }
        }

        void DidDisconnect(Realtime realtime)
        {
            _connecting = false;
            _me = null;
            _roster.Clear();
            _rosterSource = null;
            if (MapVote.Current != null && MapVote.Current.networked) Destroy(MapVote.Current.gameObject);
        }

        /// <summary>The host is the player with the lowest client id (so a new one takes over if they leave).</summary>
        bool IsHost
        {
            get
            {
                if (!InRoom) return false;
                int lowest = int.MaxValue;
                foreach (var p in NetPlayer.All) if (p != null && p.ClientId >= 0) lowest = Mathf.Min(lowest, p.ClientId);
                return lowest == int.MaxValue || lowest == LocalClientId;
            }
        }

        // ------------------------------------------------------------------ mode holes and voting

        public bool HandleModeHole(GameMode mode)
        {
            if (_problem != null || OnlinePlay.AppKey == null) return false;
            if (!InRoom)
            {
                if (_connecting) return true;
                Hud.Show("Finding players...", GameSession.Title(mode), UI.UiTheme.Bone, 3f);
                ConnectQuick(mode);
                return true;
            }
            RequestMode(mode);
            return true;
        }

        void RequestMode(GameMode mode)
        {
            var room = Room;
            var phase = room != null ? (RoomPhase)room.phase : RoomPhase.Lobby;
            if (phase == RoomPhase.Vote) { Hud.Show("Vote going on", "Pick a map!", UI.UiTheme.Bone, 2f); return; }
            if (phase != RoomPhase.Lobby) { Hud.Show("Match in progress", "You'll join the next round", UI.UiTheme.Bone, 2.5f); return; }
            if (IsHost && room != null) StartVote(mode);
            else if (_me != null) _me.RequestModeHole((int)mode);
            Hud.Show(GameSession.Title(mode), "Starting for the whole room...", UI.UiTheme.Bone, 2f);
        }

        void StartVote(GameMode mode)
        {
            var room = Room;
            if (room == null) return;
            room.round = room.round + 1;
            room.mode = (int)mode;
            room.birdId = -1;
            room.roster = "";
            var maps = GameSession.PlayableMaps(mode);
            if (maps.Length <= 1)
            {
                // Nothing to vote on: straight to the match.
                StartMatch(maps.Length == 1 ? (int)maps[0] : -1);
                return;
            }
            room.phaseEnds = Now + VoteSeconds;
            room.phase = (int)RoomPhase.Vote;
        }

        void StartMatch(int map)
        {
            var room = Room;
            if (room == null) return;
            var ids = NetPlayer.All.Where(p => p != null && p.ClientId >= 0).Select(p => p.ClientId).OrderBy(i => i).ToList();
            room.map = map;
            room.birdId = ids.Count > 0 ? ids[UnityEngine.Random.Range(0, ids.Count)] : -1;
            room.roster = string.Join(",", ids);
            room.matchStart = Now + LoadBuffer;
            room.phase = (int)RoomPhase.Match;
        }

        void OnLocalVote(string voter, GameMap map)
        {
            var room = Room;
            if (voter != MapVote.LocalVoter || _me == null || room == null) return;
            _me.CastVote((int)map, room.round);
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (DesktopRig.PcModeActive && Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
            {
                Muted = !Muted;
                Hud.Show(Muted ? "MIC MUTED" : "MIC ON", null, UI.UiTheme.Bone, 1f);
            }

            var room = Room;
            if (!InRoom || room == null) return;
            if (IsHost) HostTick(room);
            ClientTick(room);
        }

        void HostTick(NetRoomModel room)
        {
            var phase = (RoomPhase)room.phase;
            foreach (var p in NetPlayer.All)
            {
                if (p == null || p.ClientId < 0) continue;
                _seenRequest.TryGetValue(p.ClientId, out int seen);
                if (p.RequestSeq == seen) continue;
                _seenRequest[p.ClientId] = p.RequestSeq;
                if (phase == RoomPhase.Lobby && p.RequestMode >= 0) { StartVote((GameMode)p.RequestMode); return; }
            }

            switch (phase)
            {
                case RoomPhase.Vote:
                    if (Now >= room.phaseEnds)
                    {
                        var vote = MapVote.Current;
                        var maps = GameSession.PlayableMaps((GameMode)room.mode);
                        int map = vote != null && vote.networked ? (int)vote.PickWinner()
                            : maps.Length > 0 ? (int)maps[UnityEngine.Random.Range(0, maps.Length)] : -1;
                        StartMatch(map);
                    }
                    break;
                case RoomPhase.Match:
                    // Over when a player in the round says so (their round ended), or after a long safety limit.
                    bool ended = NetPlayer.All.Any(p => p != null && InRoster(p.ClientId) && p.EndedRound == room.round);
                    if (ended || Now > room.matchStart + 900d)
                    {
                        room.phaseEnds = Now + 5d; // short results, then back to the lobby (quick play: straight into the next vote)
                        room.phase = (int)RoomPhase.Result;
                    }
                    break;
                case RoomPhase.Result:
                    if (Now >= room.phaseEnds)
                    {
                        if (room.quick) StartVote((GameMode)room.mode); // quick play rolls straight into the next vote
                        else room.phase = (int)RoomPhase.Lobby;
                    }
                    break;
            }
        }

        void ClientTick(NetRoomModel room)
        {
            var phase = (RoomPhase)room.phase;
            if (room.roster != _rosterSource) ParseRoster(room.roster);
            bool inLobby = SceneManager.GetActiveScene().name == GameSession.LobbyScene;

            if (phase == RoomPhase.Vote && inLobby && _shownVoteRound != room.round)
            {
                _shownVoteRound = room.round;
                _fedVotes.Clear();
                var maps = GameSession.PlayableMaps((GameMode)room.mode);
                if (maps.Length > 0)
                {
                    MapVote.VoteCast -= OnLocalVote;
                    MapVote.VoteCast += OnLocalVote;
                    MapVote.BeginNetworked((GameMode)room.mode, maps, (float)(room.phaseEnds - Now));
                }
            }

            // Everyone else's votes onto the boards.
            var vote = MapVote.Current;
            if (phase == RoomPhase.Vote && vote != null && vote.networked)
            {
                vote.seconds = Mathf.Max(0f, (float)(room.phaseEnds - Now));
                foreach (var p in NetPlayer.All)
                {
                    if (p == null || p.IsMine || p.VoteRound != room.round || p.Vote < 0) continue;
                    if (_fedVotes.TryGetValue(p.ClientId, out int fed) && fed == p.Vote) continue;
                    _fedVotes[p.ClientId] = p.Vote;
                    vote.ReceiveVote("net" + p.ClientId, (GameMap)p.Vote);
                }
            }

            // A new round: load the map together (unless we joined in the middle of it).
            if (phase == RoomPhase.Match && _loadedRound != room.round && room.round != _skipRound && inLobby)
            {
                _loadedRound = room.round;
                if (_me != null) _me.SetCaught(false);
                StartCoroutine(LoadMatch((GameMode)room.mode, room.map));
            }

            if (phase != _lastPhase)
            {
                if (phase == RoomPhase.Lobby && _lastPhase == RoomPhase.Result && !inLobby) GameSession.ReturnToLobby();
                _lastPhase = phase;
            }
        }

        IEnumerator LoadMatch(GameMode mode, int map)
        {
            var vote = MapVote.Current;
            if (vote != null && vote.networked && map >= 0) vote.ShowWinner((GameMap)map);
            yield return new WaitForSeconds(1.2f);
            if (map >= 0) GameSession.StartMatch(mode, (GameMap)map);
            else GameSession.StartFallback(mode);
        }

        void ParseRoster(string roster)
        {
            _rosterSource = roster;
            _roster.Clear();
            if (string.IsNullOrEmpty(roster)) return;
            foreach (var part in roster.Split(','))
                if (int.TryParse(part, out int id)) _roster.Add(id);
        }

        bool InRoster(int clientId) => _roster.Contains(clientId);

        // ------------------------------------------------------------------ IOnlineService: match

        public bool InMatch
        {
            get
            {
                var room = Room;
                if (!InRoom || room == null) return false;
                var phase = (RoomPhase)room.phase;
                if (phase != RoomPhase.Match && phase != RoomPhase.Result) return false;
                if (room.roster != _rosterSource) ParseRoster(room.roster);
                return _roster.Count >= 2 && InRoster(LocalClientId) && _loadedRound == room.round;
            }
        }

        public Role LocalRole => Room != null && Room.birdId == LocalClientId ? Role.Bird : Role.Turtle;

        public int LocalSpawnSlot
        {
            get
            {
                int bird = Room != null ? Room.birdId : -1;
                int slot = 0;
                foreach (int id in _roster)
                {
                    if (id == bird) continue;
                    if (id == LocalClientId) return slot;
                    slot++;
                }
                return 0;
            }
        }

        public float SecondsUntilStart => Room != null ? Mathf.Max(0f, (float)(Room.matchStart - Now)) : 0f;

        public IEnumerable<Participant> RemoteParticipants
        {
            get
            {
                foreach (var p in NetPlayer.All)
                    if (p != null && !p.IsMine && InRoster(p.ClientId) && p.Participant != null)
                        yield return p.Participant;
            }
        }

        public void ReportCatch(Participant remote)
        {
            if (_me == null) return;
            var target = NetPlayer.All.FirstOrDefault(p => p != null && p.Participant == remote);
            if (target != null) _me.SendCatch(target.ClientId);
        }

        public void ReportLocalCaught() { if (_me != null) _me.SetCaught(true); }

        public void ReportAbility() { if (_me != null) _me.SendAbility(); }

        // ------------------------------------------------------------------ grab / throw / rip
        // Nobody moves anyone else's rig. The grabber writes "I hold client X with hand H"; X's own client
        // sees that and hangs itself from the grabber's synced hand (no struggling free). Throws and rips are counters
        // (seq numbers) so each one is seen exactly once.

        NetPlayer FindRemote(Participant p) => p == null ? null : NetPlayer.All.FirstOrDefault(n => n != null && !n.IsMine && n.Participant == p);

        readonly Dictionary<int, int> _seenThrow = new Dictionary<int, int>(); // per thrower: the last throw seq I acted on

        public void ReportGrab(Participant target, int hand)
        {
            var t = FindRemote(target);
            if (_me == null || t == null) return;
            _me.SendGrab(t.ClientId, hand);
        }

        public void ReportThrow(Participant target, Vector3 velocity)
        {
            var t = FindRemote(target);
            if (_me != null) _me.SendThrow(t != null ? t.ClientId : -1, velocity);
        }

        public NetPlayerRef HeldBy(out Transform hand)
        {
            hand = null;
            int me = LocalClientId;
            if (me < 0) return default;
            foreach (var p in NetPlayer.All)
            {
                if (p == null || p.IsMine || p.GrabTarget != me) continue;
                hand = p.GrabHand == 0 ? p.leftHand : p.rightHand;
                return new NetPlayerRef(p.ClientId);
            }
            return default;
        }

        public bool TryTakeThrow(out Vector3 velocity)
        {
            velocity = Vector3.zero;
            int me = LocalClientId;
            if (me < 0) return false;
            foreach (var p in NetPlayer.All)
            {
                if (p == null || p.IsMine) continue;
                int seq = p.ThrowSeq;
                if (!_seenThrow.TryGetValue(p.ClientId, out int seen)) { _seenThrow[p.ClientId] = seq; continue; } // first sight: old throws don't count
                if (seq == seen) continue;
                _seenThrow[p.ClientId] = seq;
                if (p.ThrowTarget != me) continue;
                velocity = p.ThrowVelocity;
                return true;
            }
            return false;
        }

        public void ReportRip(Participant target, int side)
        {
            var t = FindRemote(target);
            if (_me != null && t != null) _me.SendRip(t.ClientId, side);
        }

        // ------------------------------------------------------------------ severed parts and eating

        /// <summary>The current room round (severed parts from another round are cleaned up).</summary>
        public int CurrentRound => Room != null ? Room.round : -1;

        /// <summary>Am I the room's host (lowest client id)?</summary>
        public bool AmHost => IsHost;

        public void SpawnPart(Participant victim, int kind, float cut, Vector3 at, Vector3 velocity)
        {
            if (!InRoom) return;
            int victimId = victim != null && victim.isLocal ? LocalClientId
                : NetPlayer.All.Where(n => n != null && n.Participant == victim).Select(n => n.ClientId).DefaultIfEmpty(-1).First();
            if (victimId < 0) return;
            // The view belongs to nobody, so anyone can pick the part up (take over its transform) or eat it
            // (destroy it); it goes when the room empties.
            var go = Realtime.Instantiate(PartPrefab, at, Quaternion.identity, new Realtime.InstantiateOptions
            {
                ownedByClient = false,
                preventOwnershipTakeover = false,
                destroyWhenOwnerLeaves = false,
                destroyWhenLastClientLeaves = true,
                useInstance = _realtime,
            });
            var part = go != null ? go.GetComponent<NetPart>() : null;
            if (part != null) part.Init(victimId, kind, cut, CurrentRound, velocity);
        }

        public Participant ParticipantFor(int clientId)
        {
            if (clientId < 0) return null;
            if (clientId == LocalClientId)
            {
                var manager = GameModeManager.Instance;
                return manager != null ? manager.LocalPlayer : null;
            }
            var p = NetPlayer.All.FirstOrDefault(n => n != null && n.ClientId == clientId);
            return p != null ? p.Participant : null;
        }

        public void ReportChomp() { if (_me != null) _me.SendChomp(); }

        public void MatchEnded()
        {
            if (_me != null && Room != null) _me.MarkEnded(Room.round);
        }

        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                if (_me != null) _me.SetMuted(value);
            }
        }
    }
}
#endif
