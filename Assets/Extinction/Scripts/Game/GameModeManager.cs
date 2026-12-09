using System.Collections;
using System.Collections.Generic;
using Extinction.Characters;
using Extinction.Economy;
using Extinction.Lobby;
using Extinction.Online;
using Extinction.Player;
using Extinction.UI;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace Extinction.Game
{
    /// <summary>
    /// Runs one round of a mode: role reveal, countdown, play, result, back to the lobby.
    /// Keeps every participant in a list (local player, AI, later network players), decides roles,
    /// handles catches and asks the mode subclass for its rules (timer, win checks, objectives).
    /// </summary>
    public abstract class GameModeManager : MonoBehaviour
    {
        public static GameModeManager Instance { get; private set; }

        [Header("Scene")]
        public PlayerRole localRig;
        public Transform[] turtleSpawns;
        public Transform birdSpawn;
        public Transform arenaCentre;
        public TextMeshPro bigTimer;

        [Header("Round")]
        // Short and snappy: about 6 s from loading in to GO, and 5 s of results before the next vote.
        public float introSeconds = 2.5f;
        public int countdownSeconds = 3;
        public float resultSeconds = 5f;
        public int aiTurtlesWithPlayer = 2;
        public int aiTurtlesVsBird = 4;
        [Tooltip("BOT MODE (PC, no headset): how many bots fill the match (AI turtles plus the AI bird).")]
        public int botModeBots = 7;

        /// <summary>
        /// BOT MODE: playing on PC (no headset) is always offline against a full match of bots. Online
        /// multiplayer is for VR (see OnlinePlay.Available).
        /// </summary>
        public static bool BotMode => DesktopRig.PcModeActive && !OnlinePlay.InMatch;
        public float aiTurtleSpeed = 3.4f;
        [Tooltip("Kept a little slower than an AI turtle so a player can outrun it with good arm swings.")]
        public float aiBirdSpeed = 3.0f;

        public RoundState State { get; private set; } = RoundState.Intro;
        public float TimeLeft { get; protected set; }
        public Participant LocalPlayer => localRig != null ? localRig.participant : null;
        public Vector3 ArenaCentre => arenaCentre != null ? arenaCentre.position : transform.position;
        public virtual Vector3 BirdPatrolCentre => ArenaCentre;

        protected readonly List<Participant> Players = new List<Participant>();
        protected readonly List<TurtleAI> AiTurtles = new List<TurtleAI>();
        readonly List<GameObject> _spawned = new List<GameObject>();
        Role _localRole;
        Role? _lastForced;

        public abstract GameMode Mode { get; }
        protected abstract float RoundLength { get; }
        /// <summary>Null while the round goes on; otherwise the winning side.</summary>
        protected abstract Role? CheckWinner();
        protected virtual void OnRoundSetup() { }
        protected virtual void OnRoundStart() { }
        protected virtual void Tick() { }
        protected virtual void OnTurtleCaught(Participant p) { }
        protected virtual string StatusLine() => $"{GameSession.Title(Mode)}   {Clock(TimeLeft)}";
        public virtual void OnEggPicked(StealEgg egg, Participant who) { }
        public virtual void OnEggDropped(StealEgg egg, Participant who) { }

        UiJuice _timerJuice;

        void Awake()
        {
            Instance = this;
            // The big clock on the map: pixel font, pulses in the last 10 seconds.
            if (bigTimer != null)
            {
                UiTheme.Style(bigTimer, TextKind.Title, UiTheme.Bone);
                _timerJuice = bigTimer.gameObject.AddComponent<UiJuice>();
            }
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        IEnumerator Start()
        {
            GameSession.Mode = Mode;
            var desktop = localRig != null ? localRig.desktop : null;
            if (desktop != null) desktop.Clicked += OnClick;
            yield return null; // let the PC/VR rig decide what it is first

            // Online: everyone starts together on the room clock (people load the map at different speeds).
            if (OnlinePlay.InMatch)
            {
                while (OnlinePlay.InMatch && OnlinePlay.Service.SecondsUntilStart > 0f)
                {
                    Hud.Status($"Waiting for everyone... {Mathf.CeilToInt(OnlinePlay.Service.SecondsUntilStart)}");
                    yield return null;
                }
                Hud.Status("");
            }

            SetupRound();
            // Role reveal (PC mode: B / T can still switch until the countdown ends).
            float until = Time.time + introSeconds;
            while (Time.time < until)
            {
                if (RoleKeyChanged()) { SetupRound(); until = Time.time + introSeconds; }
                yield return null;
            }

            State = RoundState.Countdown;
            for (int i = countdownSeconds; i > 0; i--)
            {
                Hud.Show(i.ToString(), RoleLine(), UiTheme.Ember, 1.1f, UiTheme.Icon.Clock);
                Sfx.Play(Sfx.Beep);
                float t = Time.time + 1f;
                while (Time.time < t)
                {
                    if (RoleKeyChanged()) SetupRound(false);
                    yield return null;
                }
            }
            Hud.Show("GO!", null, UiTheme.Moss, 1.2f);
            Sfx.Play(Sfx.Go);

            State = RoundState.Playing;
            TimeLeft = RoundLength;
            _earnedThisRound = 0;
            OnRoundStart();

            Role? winner = null;
            while (winner == null)
            {
                TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
                Tick();
                Hud.Status(StatusLine()); // the special move has its own badge now (AbilityBadge)
                bool urgent = TimeLeft > 0f && TimeLeft <= 10f;
                Hud.Urgent(urgent);
                if (bigTimer != null)
                {
                    bigTimer.text = Clock(TimeLeft);
                    bigTimer.color = urgent ? UiTheme.Blood : UiTheme.Bone;
                    if (_timerJuice != null) _timerJuice.SetPulse(urgent, 9f, 0.1f);
                }
                winner = CheckWinner();
                yield return null;
            }

            State = RoundState.Ended;
            Hud.Urgent(false);
            if (_timerJuice != null) _timerJuice.SetPulse(false);
            if (OnlinePlay.InMatch) OnlinePlay.Service.MatchEnded();
            bool won = winner == _localRole;
            // Round-end seaweed (played, survived, team win, daily bonus); each pops up on the HUD.
            var me = LocalPlayer;
            bool survived = _localRole == Role.Turtle && me != null && !me.Caught;
            Seaweed.AwardRound(won, survived);
            GameSession.LastResult = winner == Role.Turtle ? "TURTLES WIN" : "BIRD WINS";
            Hud.Show(GameSession.LastResult, $"{(won ? "You won!" : "You lost.")}   +{_earnedThisRound} seaweed this round",
                winner == Role.Turtle ? UiTheme.Moss : UiTheme.Blood, resultSeconds,
                won ? UiTheme.Icon.Crown : UiTheme.Icon.Seaweed);
            Sfx.Play(won ? Sfx.Jingle : Sfx.Screech);
            float back = Time.time + resultSeconds;
            // Offline, go straight to the next map vote for the same mode; online the room decides.
            bool revote = !OnlinePlay.InRoom && GameSession.ModeChosen;
            while (Time.time < back)
            {
                Hud.Status(revote ? $"Next vote in {Mathf.CeilToInt(back - Time.time)}" : $"Back to the nest in {Mathf.CeilToInt(back - Time.time)}");
                yield return null;
            }
            GameSession.RevotePending = revote;
            SeveredPart.ClearAll(); // the round's severed parts go with it
            GameSession.ReturnToLobby();
        }

        /// <summary>Seaweed paid to the local player since the round started (shown on the result banner).</summary>
        int _earnedThisRound;
        void CountEarned(int amount, string _) => _earnedThisRound += amount;
        void OnEnable() => Seaweed.Awarded += CountEarned;
        void OnDisable() => Seaweed.Awarded -= CountEarned;

        bool RoleKeyChanged()
        {
            if (!DesktopRig.PcModeActive || OnlinePlay.InMatch) return false;
            if (GameSession.ForcedRole == _lastForced) return false;
            _lastForced = GameSession.ForcedRole;
            return GameSession.ForcedRole.HasValue && GameSession.ForcedRole.Value != _localRole;
        }

        string RoleLine() => _localRole == Role.Bird ? "You are the BIRD" : "You are a TURTLE";

        /// <summary>Decides roles and (re)spawns the AI for them.</summary>
        void SetupRound(bool reveal = true)
        {
            _lastForced = GameSession.ForcedRole;
            bool online = OnlinePlay.InMatch;
            _localRole = online ? OnlinePlay.Service.LocalRole
                : GameSession.ForcedRole ?? (Random.value < 0.5f ? Role.Bird : Role.Turtle);

            foreach (var go in _spawned) if (go != null) Destroy(go);
            _spawned.Clear();
            SeveredPart.ClearAll(); // a fresh round starts clean
            Players.Clear();
            AiTurtles.Clear();

            var local = LocalPlayer;
            localRig.SetRole(_localRole);
            local.isLocal = true;
            local.ResetForRound();
            Players.Add(local);

            if (online)
            {
                // Real people instead of AI: the host picked one bird, everyone else is a turtle.
                Place(localRig, _localRole == Role.Bird ? birdSpawn : Spawn(OnlinePlay.Service.LocalSpawnSlot));
                foreach (var remote in OnlinePlay.Service.RemoteParticipants)
                {
                    if (remote == null) continue;
                    remote.ResetForRound();
                    Players.Add(remote);
                }
            }
            else if (_localRole == Role.Bird)
            {
                Place(localRig, birdSpawn);
                int turtles = BotMode ? botModeBots : aiTurtlesVsBird;
                for (int i = 0; i < turtles; i++) SpawnTurtleAI(i);
            }
            else
            {
                Place(localRig, Spawn(0));
                // Bot mode: a full match of bots, the AI bird counting as one of them.
                int turtles = BotMode ? botModeBots - 1 : aiTurtlesWithPlayer;
                for (int i = 0; i < turtles; i++) SpawnTurtleAI(i + 1);
                SpawnBirdAI();
            }
            OnRoundSetup();

            if (reveal)
            {
                Hud.Show(_localRole == Role.Bird ? "You are the BIRD" : "You are a TURTLE", RoleHint(),
                    _localRole == Role.Bird ? UiTheme.Blood : UiTheme.Moss, introSeconds + 0.5f,
                    _localRole == Role.Bird ? UiTheme.Icon.Bird : UiTheme.Icon.Turtle);
                Sfx.Play(_localRole == Role.Bird ? Sfx.Screech : Sfx.Pickup);
            }
        }

        protected virtual string RoleHint() => _localRole == Role.Bird
            ? "Catch every turtle!"
            : "Don't get caught!";

        protected Role LocalRole => _localRole;

        protected Transform Spawn(int i) => turtleSpawns != null && turtleSpawns.Length > 0 ? turtleSpawns[i % turtleSpawns.Length] : transform;

        protected void Place(PlayerRole rig, Transform at)
        {
            if (at == null) return;
            rig.TeleportTo(at.position, at.eulerAngles.y);
        }

        static readonly string[] TurtleNames = { "Pebble", "Kelp", "Biscuit", "Nori", "Sunny", "Moss", "Grit", "Barnacle" };

        void SpawnTurtleAI(int index)
        {
            var art = GameArt.Instance;
            var at = Spawn(index);
            var go = Instantiate(art.turtlePrefab, Snap(at.position), at.rotation);
            go.name = "AI Turtle " + index;
            var avatar = go.GetComponent<TurtleAvatar>();
            avatar.SetShellVariant(index);
            var p = go.AddComponent<Participant>();
            p.isAI = true;
            p.role = Role.Turtle;
            p.avatar = avatar;
            p.displayName = TurtleNames[index % TurtleNames.Length];
            // AI turtles dress up too: a random outfit from the cosmetics.
            var wearer = go.AddComponent<Cosmetics.CosmeticWearer>();
            wearer.source = Cosmetics.CosmeticWearer.Source.Random;
            wearer.randomSeed = index * 7919 + System.Environment.TickCount;
            wearer.Refresh();

            var agent = go.AddComponent<NavMeshAgent>();
            agent.speed = aiTurtleSpeed;
            agent.acceleration = 14f;
            agent.angularSpeed = 540f;
            agent.radius = 0.3f;
            agent.height = 1f;
            go.AddComponent<CreatureMotion>();
            var ai = go.AddComponent<TurtleAI>();

            var trigger = new GameObject("CatchZone");
            trigger.transform.SetParent(go.transform, false);
            trigger.layer = 2; // Ignore Raycast: no effect on locomotion, still clickable/touchable
            var col = trigger.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.radius = 0.45f;
            col.height = 1.2f;
            col.center = new Vector3(0f, 0.55f, 0f);
            trigger.AddComponent<CatchTarget>().participant = p;

            _spawned.Add(go);
            Players.Add(p);
            AiTurtles.Add(ai);
        }

        void SpawnBirdAI()
        {
            var art = GameArt.Instance;
            var go = Instantiate(art.birdPrefab, Snap(birdSpawn.position), birdSpawn.rotation);
            go.name = "AI Bird";
            var avatar = go.GetComponent<TurtleAvatar>();
            var p = go.AddComponent<Participant>();
            p.isAI = true;
            p.role = Role.Bird;
            p.avatar = avatar;
            p.displayName = "Bird";
            var agent = go.AddComponent<NavMeshAgent>();
            agent.speed = aiBirdSpeed;
            agent.acceleration = 18f;
            agent.angularSpeed = 600f;
            agent.radius = 0.35f;
            agent.height = 2.2f;
            var motion = go.AddComponent<CreatureMotion>();
            motion.flap = true;
            motion.bobHeight = 0.07f;
            motion.stepRate = 7f;
            go.AddComponent<BirdAI>();
            _spawned.Add(go);
            Players.Add(p);
        }

        static Vector3 Snap(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 5f, NavMesh.AllAreas) ? hit.position : p;

        /// <summary>
        /// A bird caught a turtle. <paramref name="catcher"/> is who did it, when known: if that is the
        /// local player, they earn seaweed for the catch.
        /// </summary>
        public void Catch(Participant p, Vector3 from, Participant catcher = null)
        {
            if (State != RoundState.Playing || p == null || p.Caught || p.role != Role.Turtle) return;
            p.MarkCaught();
            if (catcher != null && catcher.isLocal) Seaweed.Award(Seaweed.CatchReward, "catch!");
            if (p.Carrying != null) p.Carrying.Drop();
            Vector3 at = p.Position;
            var rot = p.avatar != null ? p.avatar.transform.rotation : Quaternion.identity;
            int shell = p.avatar != null ? p.avatar.shellVariant : 0;
            // The parts stay as props for the round. Online, one machine makes them for everyone: the
            // catcher's (or, with no catcher, e.g. stranded at the end of a wave, the victim's own).
            bool makeParts = !OnlinePlay.InMatch || p.isAI || (catcher != null ? catcher.isLocal : p.isLocal);
            Dismember.Pop(p.avatar, from, p, makeParts);

            if (p.isAI)
            {
                var agent = p.GetComponent<NavMeshAgent>();
                if (agent != null) agent.enabled = false;
                var ghost = GhostTurtle.Spawn(at, rot, shell);
                if (ghost != null) _spawned.Add(ghost.gameObject);
            }
            if (OnlinePlay.InMatch)
            {
                if (p.isLocal) OnlinePlay.Service.ReportLocalCaught();
                else if (!p.isAI && LocalPlayer != null && LocalPlayer.role == Role.Bird) OnlinePlay.Service.ReportCatch(p);
            }
            if (p.isLocal)
            {
                Feedback.CatchMoment(true, at); // slow-mo, coral flash, crunch, big rumble
                localRig.BecomeGhost();
                Hud.Show("CAUGHT!", DesktopRig.PcModeActive ? "Spectating: fly with WASD, Space, Ctrl" : "Spectating: hold a trigger to fly", UiTheme.Blood, 3f);
            }
            else if (catcher != null && catcher.isLocal)
            {
                Feedback.CatchMoment(false, at);
                int left = TurtlesLeft();
                Hud.Show("GOT ONE!", left > 0 ? $"{p.displayName}  ·  {left} left" : p.displayName, UiTheme.Ember, 1.2f, UiTheme.Icon.Bird);
            }
            if (catcher != null) Feedback.Bark(catcher, catcher.Position + Vector3.up * 1.8f, false); // the bird cackles
            if (p.isLocal || (catcher != null && catcher.isLocal)) Feedback.Shake(0.05f, 0.3f);
            OnTurtleCaught(p);
        }

        /// <summary>
        /// Where the HUD arrow should point the local player right now, or null for nothing.
        /// Default: the bird points at the nearest turtle it can catch; a turtle gets a warning arrow at
        /// the bird when it's within 14 m. Modes with a clear goal (eggs, the sea) override this.
        /// </summary>
        public virtual ObjectiveInfo? Objective(Participant me)
        {
            if (me.role == Role.Bird)
            {
                var prey = NearestHuntable(me.Position);
                return prey != null ? new ObjectiveInfo(prey.Position, "TURTLE", UiTheme.Ember) : (ObjectiveInfo?)null;
            }
            return BirdWarning(me);
        }

        /// <summary>A coral "BIRD!" arrow when the bird is close, so turtles know which way to run.</summary>
        protected ObjectiveInfo? BirdWarning(Participant me, float within = 14f)
        {
            var bird = NearestBird(me.Position);
            if (bird == null || (bird.Position - me.Position).sqrMagnitude > within * within) return null;
            return new ObjectiveInfo(bird.Position, "BIRD!", UiTheme.Blood);
        }

        bool OnClick(Ray ray)
        {
            // PC: the bird catches what it clicks in reach (wing length).
            var local = LocalPlayer;
            if (State != RoundState.Playing || local == null || local.Caught) return false;
            if (local.role == Role.Bird)
            {
                if (Physics.SphereCast(ray, 0.25f, out var hit, 3.2f, ~0, QueryTriggerInteraction.Collide))
                {
                    var target = hit.collider.GetComponentInParent<CatchTarget>();
                    if (target != null && target.participant != null && target.participant.Huntable)
                    {
                        Catch(target.participant, local.Position, local);
                        return true;
                    }
                }
            }
            return false;
        }

        public Participant NearestBird(Vector3 from) => Nearest(from, p => p.role == Role.Bird);
        public Participant NearestHuntable(Vector3 from) => Nearest(from, p => p.Huntable);

        Participant Nearest(Vector3 from, System.Func<Participant, bool> filter)
        {
            Participant best = null;
            float bestD = float.MaxValue;
            foreach (var p in Players)
            {
                if (p == null || !filter(p)) continue;
                float d = (p.Position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        protected int TurtlesLeft()
        {
            int n = 0;
            foreach (var p in Players) if (p != null && p.role == Role.Turtle && !p.Caught) n++;
            return n;
        }

        protected IEnumerable<Participant> Turtles()
        {
            foreach (var p in Players) if (p != null && p.role == Role.Turtle) yield return p;
        }

        public static string Clock(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
