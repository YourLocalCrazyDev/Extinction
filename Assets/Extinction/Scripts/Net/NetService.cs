#if NORMCORE
using System.Collections;
using System.Linq;
using Extinction.Core;
using Extinction.Game;
using Extinction.Lobby;
using Extinction.Player;
using Normal.Realtime;
using UnityEngine;

namespace Extinction.Net
{
    /// <summary>
    /// Multiplayer with Normcore. One lives for the whole game. On the lobby computer, HOST makes a room with a
    /// random 4-digit code and JOIN types one in (room "ext-CODE"); LEAVE goes back offline. Up to 15 people;
    /// proximity voice through each player's head.
    /// <para>In a room, a drop shaft asks the host to start that mode; the host (lowest client id) picks the bird
    /// at random and bumps the round, and everyone in the room drops into the match together. When the host's
    /// round ends, the room goes back to the lobby.</para>
    /// It's also the match's online side (<see cref="IMatchNet"/>): who's the bird, reporting catches, rips,
    /// grabs and throws, and spawning shared severed parts. Online matches are people only: no bots.
    /// Your Normcore app key is read from Resources/NormcoreAppKey.txt (git-ignored); without it you play offline.
    /// </summary>
    public class NetService : MonoBehaviour, IMatchNet
    {
        public const int MaxPlayers = 15;
        public const string PlayerPrefab = "ExtNetPlayer", RoomPrefab = "ExtNetRoom", PartPrefab = "ExtNetPart";
        public static NetService Instance { get; private set; }

        Realtime _realtime;
        NetPlayer _me;
        string _code, _problem;
        int _startedRound = -1;
        readonly System.Collections.Generic.Dictionary<int, int> _seenRequest = new System.Collections.Generic.Dictionary<int, int>();

        public bool InRoom => _realtime != null && _realtime.connected;
        public int MyId => InRoom ? _realtime.clientID : -1;
        public int Round => NetRoom.Current != null && NetRoom.Current.State != null ? NetRoom.Current.State.round : -1;
        bool IsHost => InRoom && NetPlayer.All.Count > 0 && NetPlayer.All.Where(p => p != null).Min(p => p.ClientId) == MyId;

        static string AppKey
        {
            get
            {
                var key = Resources.Load<TextAsset>("NormcoreAppKey");
                return key != null && key.text.Trim().Length > 0 ? key.text.Trim() : null;
            }
        }

        /// <summary>Starts the online side if it can run: Normcore's key is present, and a headset is on (or -onlinetest).</summary>
        public static void StartIfPossible()
        {
            bool test = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-onlinetest") >= 0;
            if (Instance != null || AppKey == null || (!GameInfo.VrActive && !test)) return;
            var go = new GameObject("Online");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NetService>();
            Instance._realtime = go.AddComponent<Realtime>();
            Instance._realtime.didConnectToRoom += Instance.Connected;
            Terminal.Host = Instance.Join;
            Terminal.Join = Instance.Join;
            Terminal.Leave = Instance.Leave;
            Terminal.OnlineStatus = Instance.Status;
            Chomp.LocalAte = () => { if (Instance._me != null) Instance._me.State.chompSeq++; };
            Severed.Spawned = Instance.SpawnPart;
        }

        string Status()
        {
            if (_problem != null) return _problem;
            if (!InRoom) return _code != null ? $"CONNECTING TO {_code}..." : "OFFLINE  -  HOST or type a code + JOIN";
            return $"ROOM {_code}   {NetPlayer.All.Count}/{MaxPlayers} PLAYERS{(IsHost ? "   (HOST)" : "")}";
        }

        void Join(string code)
        {
            if (InRoom) Leave();
            _code = code;
            _problem = null;
            _realtime.Connect("ext-" + code, new Room.ConnectOptions { appKey = AppKey });
        }

        void Leave()
        {
            if (_realtime != null && _realtime.connected) _realtime.Disconnect();
            _code = null;
            _me = null;
        }

        void Connected(Realtime realtime)
        {
            var go = Realtime.Instantiate(PlayerPrefab, new Realtime.InstantiateOptions
            {
                ownedByClient = true, preventOwnershipTakeover = true, destroyWhenOwnerLeaves = true, destroyWhenLastClientLeaves = true, useInstance = _realtime,
            });
            _me = go != null ? go.GetComponent<NetPlayer>() : null;
            StartCoroutine(AfterConnect());
        }

        IEnumerator AfterConnect()
        {
            yield return new WaitForSeconds(1.5f); // let the room send us everyone and its state
            if (!InRoom) yield break;
            if (NetPlayer.All.Count > MaxPlayers && NetPlayer.All.Max(p => p.ClientId) == MyId) { Leave(); _problem = $"ROOM FULL ({MaxPlayers} MAX)"; yield break; }
            if (NetRoom.Current == null && IsHost)
                Realtime.Instantiate(RoomPrefab, new Realtime.InstantiateOptions { ownedByClient = false, destroyWhenLastClientLeaves = true, useInstance = _realtime });
            _startedRound = Round; // a match already running: wait for the next one
        }

        // ================================================================== starting matches together

        /// <summary>A drop shaft in a room: ask the host to start this mode for everyone. Returns false offline.</summary>
        public bool RequestMode(GameMode mode)
        {
            if (!InRoom || _me == null) return false;
            _me.State.requestMode = (int)mode;
            _me.State.requestSeq++;
            return true;
        }

        void Update()
        {
            if (!InRoom || NetRoom.Current == null || NetRoom.Current.State == null) return;
            var room = NetRoom.Current.State;
            if (IsHost) Host(room);
            // A new round has started: everyone in the lobby drops in.
            if (room.phase == 1 && room.round != _startedRound && Match.Current == null && Flow.Instance != null && !Flow.Instance.Busy)
            {
                _startedRound = room.round;
                Match.Online = this;
                StartCoroutine(DropIn((GameMode)room.mode));
            }
        }

        IEnumerator DropIn(GameMode mode)
        {
            yield return UI.ScreenFade.To(1f, 0.6f);
            Flow.Instance.StartMode(mode);
        }

        /// <summary>The host answers drop-shaft requests (starting a round) and puts the room back in the lobby after.</summary>
        void Host(NetRoomModel room)
        {
            if (room.phase == 1 && Match.Current == null && _startedRound == room.round && Time.frameCount % 30 == 0)
            {
                room.phase = 0; // my round is over: back to the lobby for everyone
                return;
            }
            if (room.phase != 0) return;
            foreach (var p in NetPlayer.All)
            {
                if (p == null || p.State == null) continue;
                int seq = p.State.requestSeq;
                if (!_seenRequest.TryGetValue(p.ClientId, out int seen)) { _seenRequest[p.ClientId] = seq; continue; }
                if (seq == seen) continue;
                _seenRequest[p.ClientId] = seq;
                if (p.State.requestMode < 0) continue;
                var ids = NetPlayer.All.Where(x => x != null).Select(x => x.ClientId).ToList();
                room.mode = p.State.requestMode;
                room.birdId = ids[Random.Range(0, ids.Count)]; // a random bird
                room.round = room.round + 1;
                room.phase = 1;
                return;
            }
        }

        // ================================================================== IMatchNet

        public bool LocalIsBird => NetRoom.Current != null && NetRoom.Current.State.birdId == MyId;

        public void SpawnOthers(Match match)
        {
            foreach (var p in NetPlayer.All) if (p != null && p.Creature != null) p.Creature.ResetForRound();
        }

        public bool MakesPartsFor(Creature victim, Creature actor) => actor != null ? actor.isLocal : victim.isLocal;

        public void ReportCatch(Creature victim, Creature catcher)
        {
            if (_me == null) return;
            if (victim.isLocal) { _me.State.caught = true; return; }
            var target = For(victim);
            if (target != null && catcher != null && catcher.isLocal) { _me.State.catchTarget = target.ClientId; _me.State.catchSeq++; }
        }

        public void ReportRip(Creature victim, int side, float cut, Creature ripper)
        {
            if (_me == null || victim == null) return;
            if (victim.isLocal) { _me.State.armsLost = victim.ArmsLost; return; }
            var target = For(victim);
            if (target != null && ripper != null && ripper.isLocal)
            {
                _me.State.ripTarget = target.ClientId; _me.State.ripSide = side; _me.State.ripCut = cut; _me.State.ripSeq++;
            }
        }

        public void ReportGrab(Creature target, int hand)
        {
            var t = For(target);
            if (_me == null || t == null) return;
            _me.State.grabTarget = t.ClientId;
            _me.State.grabHand = hand;
        }

        public void ReportRelease(Creature target, Vector3 velocity)
        {
            var t = For(target);
            if (_me == null) return;
            _me.State.grabTarget = -1;
            _me.State.throwTarget = t != null ? t.ClientId : -1;
            _me.State.throwVel = velocity;
            _me.State.throwSeq++;
        }

        static NetPlayer For(Creature c) => NetPlayer.All.FirstOrDefault(p => p != null && p.Creature == c);

        /// <summary>The creature for a client id (the local player for my own id).</summary>
        public Creature CreatureFor(int id)
        {
            if (id == MyId) return Match.Current != null ? Match.Current.Local : null;
            var p = NetPlayer.All.FirstOrDefault(x => x != null && x.ClientId == id);
            return p != null ? p.Creature : null;
        }

        /// <summary>Severed parts online: a network object every machine builds the same mesh for.</summary>
        bool SpawnPart(Creature victim, PartKind kind, float cut, Vector3 velocity)
        {
            if (!InRoom || victim == null || victim.isBot || Match.Current == null) return false;
            int id = victim.isLocal ? MyId : For(victim) != null ? For(victim).ClientId : -1;
            if (id < 0) return false;
            var go = Realtime.Instantiate(PartPrefab, victim.avatar.body.position, Quaternion.identity, new Realtime.InstantiateOptions
            {
                ownedByClient = false, preventOwnershipTakeover = false, destroyWhenOwnerLeaves = false, destroyWhenLastClientLeaves = true, useInstance = _realtime,
            });
            if (go == null) return false;
            go.GetComponent<NetPart>().Init(id, kind, cut, Round, velocity);
            return true;
        }
    }
}
#endif
