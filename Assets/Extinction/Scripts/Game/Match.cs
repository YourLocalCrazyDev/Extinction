using System.Collections;
using System.Collections.Generic;
using Extinction.Audio;
using Extinction.Core;
using Extinction.Player;
using Extinction.UI;
using Extinction.World;
using Unity.AI.Navigation;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// One round on the island. Builds the island and its navmesh (behind the fade), puts everyone in place,
    /// picks the bird at random, fills the match with bots, then runs: role reveal, countdown, play, result,
    /// back to the lobby.
    /// <list type="bullet">
    /// <item><b>Purge:</b> turtles start spread through the jungle; survive 3 minutes, anywhere. The bird wins
    /// if it catches every turtle.</item>
    /// <item><b>Egg Steal:</b> turtles start at the camp; carry the eggs from the 3 nests (jungle, north
    /// grounds, beside the path) home to the burrow within 2:30. Carrying slows you; caught carriers drop
    /// the egg.</item>
    /// <item><b>Escape the Island:</b> a bulldog run. Each of 3 waves, every turtle left starts at the camp and
    /// has 35 s to get down the winding path into the sea past the bird. Not there in time: you're out.
    /// Turtles win if anyone survives all three waves.</item>
    /// </list>
    /// Catching: the bird grabs a turtle and squeezes, or rips both its arms off. Caught turtles burst into
    /// parts that stay for the round. Online, the network side (multiplayer milestone) plugs into
    /// <see cref="Online"/> to share roles, catches and rips.
    /// </summary>
    public class Match : MonoBehaviour
    {
        public static Match Current { get; private set; }

        public GameMode Mode { get; private set; }
        public IslandWorld Island { get; private set; }
        public bool Playing { get; private set; }
        public float TimeLeft { get; private set; }
        public Creature Local { get; private set; }

        /// <summary>Bots in a match (PC BOT MODE: 7; also when playing alone in VR).</summary>
        public const int BotCount = 7;
        const float PurgeTime = 180f, EggTime = 150f, WaveTime = 35f;
        const int Waves = 3;

        readonly List<StealEgg> _eggs = new List<StealEgg>();
        readonly List<GameObject> _spawned = new List<GameObject>();
        int _wave, _delivered;

        /// <summary>The network side, when online (null offline).</summary>
        public static IMatchNet Online;

        public static Match Begin(GameMode mode)
        {
            var go = new GameObject("Match");
            var m = go.AddComponent<Match>();
            m.Mode = mode;
            Current = m;
            m.StartCoroutine(m.Run());
            return m;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Time.timeScale = 1f; // never leave the game frozen by a hit-stop
        }

        // ================================================================== the round

        IEnumerator Run()
        {
            var rig = PlayerRig.Local;
            // ---- build (behind the black fade from the drop)
            Island = IslandWorld.Build();
            Island.transform.SetParent(transform, false);
            var surface = Island.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = GameInfo.SolidMask;
            surface.BuildNavMesh();
            Audio.Places.Island(Island.transform, (IslandWorld.X0 + IslandWorld.JungleEdge) / 2f, 24f);
            yield return null;

            // ---- who's who
            bool bird = Online != null ? Online.LocalIsBird
                : !rig.IsVr && Settings.NextRoundBird.HasValue ? Settings.NextRoundBird.Value   // PC perk: chosen with B / T
                : Random.value < 1f / (BotCount + 1);                                         // random bird
            rig.SetCreature(bird, Settings.ShellColor);
            Local = Severed.Get<Creature>(rig.gameObject);
            Local.isLocal = true;
            Local.role = bird ? Role.Bird : Role.Turtle;
            Local.displayName = Settings.PlayerName;
            Local.avatar = rig.Avatar;
            Local.feet = rig.transform;
            Local.ResetForRound();
            Severed.Get<LocalGrab>(rig.gameObject).rig = rig;

            Place(rig);
            if (Online == null) SpawnBots(bird);
            else Online.SpawnOthers(this);
            if (Mode == GameMode.EggSteal)
                for (int i = 0; i < Island.Nests.Count; i++) _eggs.Add(StealEgg.Make(transform, Island.Nests[i], 500 + i));

            // ---- intro
            rig.SetControl(false);
            yield return ScreenFade.To(0f, 0.8f);
            Hud.Show(bird ? "YOU ARE THE BIRD" : "YOU ARE A TURTLE", GameModes.Title(Mode) + "  -  " + Goal(bird), bird ? Look.Blood * 2.2f : Look.Bone, 3f);
            yield return new WaitForSeconds(3f);
            for (int n = 3; n > 0; n--)
            {
                Hud.Show(n.ToString(), null, Look.Bone, 0.9f);
                Sfx.Play(Sfx.Beep);
                yield return new WaitForSeconds(1f);
            }

            // ---- play
            Sfx.Play(Sfx.Horn, null, 0.8f);
            Hud.Show("GO!", null, Look.Ember, 1f);
            rig.SetControl(true);
            Playing = true;
            TimeLeft = Mode == GameMode.Purge ? PurgeTime : Mode == GameMode.EggSteal ? EggTime : WaveTime;
            _wave = 1;
            Role? winner = null;
            while (winner == null)
            {
                TimeLeft -= Time.deltaTime;
                Rules();
                Hud.Status(StatusLine());
                winner = Winner();
                yield return null;
            }
            Playing = false;

            // ---- result
            bool won = winner == Local.role;
            Seaweed.Earn(Seaweed.Round, "for playing");
            if (Local.role == Role.Turtle && !Local.Caught) Seaweed.Earn(Seaweed.Survive, "survived");
            if (won) Seaweed.Earn(Seaweed.Win, "won");
            Hud.Show(winner == Role.Turtle ? "TURTLES WIN" : "THE BIRD WINS", won ? "you won" : "you lost", won ? Look.Ember : Look.Blood * 2.2f, 4.5f);
            Sfx.Play(won ? Sfx.Horn : Sfx.Cackle);
            yield return new WaitForSeconds(4.5f);
            yield return ScreenFade.To(1f, 0.8f);
            End();
        }

        /// <summary>Clears the round away and goes back to the lobby.</summary>
        void End()
        {
            Severed.ClearAll();
            Hud.Clear();
            foreach (var go in _spawned) if (go != null) Destroy(go);
            if (Local != null && Local.avatar != null) Severed.Restore(Local.avatar);
            Destroy(gameObject);
            Flow.Instance.EnterLobby();
        }

        string Goal(bool bird) => Mode switch
        {
            GameMode.Purge => bird ? "catch every turtle" : "survive 3 minutes",
            GameMode.EggSteal => bird ? "stop them stealing the eggs" : "bring the 3 eggs home to the burrow",
            _ => bird ? "catch them before they reach the sea" : "run for the sea",
        };

        // ================================================================== placing everyone

        void Place(PlayerRig rig)
        {
            Vector3 at = Local.role == Role.Bird ? Island.BirdSpawns[Mode == GameMode.Purge ? 2 : 0]
                : Mode == GameMode.Purge ? Island.JungleSpawns[0] : Island.CampSpawns[0];
            rig.Teleport(at + Vector3.up * 0.3f, Local.role == Role.Bird ? 0f : 90f);
        }

        void SpawnBots(bool playerIsBird)
        {
            int turtles = playerIsBird ? BotCount : BotCount - 1;
            for (int i = 0; i < turtles; i++)
            {
                var spawns = Mode == GameMode.Purge ? Island.JungleSpawns : Island.CampSpawns;
                var at = spawns[(i + 1) % spawns.Count] + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
                var c = Bot.Spawn(Role.Turtle, at, BotNames[i % BotNames.Length], i % Characters.TurtleModel.ShellColors.Length);
                _spawned.Add(c.gameObject);
            }
            if (!playerIsBird)
            {
                var b = Bot.Spawn(Role.Bird, Island.BirdSpawns[Mode == GameMode.Purge ? 2 : 0], "THE BIRD");
                _spawned.Add(b.gameObject);
            }
        }

        static readonly string[] BotNames = { "GRUBTOOTH", "SILTFANG", "ASHBACK", "MIREMAW", "SCABHIDE", "ROTJAW", "DUSKCRAWL", "MUDCLAW" };

        // ================================================================== rules

        void Rules()
        {
            switch (Mode)
            {
                case GameMode.EggSteal:
                    foreach (var c in Creature.All)
                    {
                        if (c.role != Role.Turtle || c.Caught) continue;
                        foreach (var e in _eggs)
                            if (e.Now != StealEgg.State.Carried && e.Now != StealEgg.State.Delivered && (e.transform.position - c.Position).sqrMagnitude < 1.4f * 1.4f)
                                e.TryPick(c);
                        if (c.Carrying != null && (c.Position - Island.HomeBurrow).sqrMagnitude < 3.5f * 3.5f)
                        {
                            c.Carrying.Deliver();
                            _delivered++;
                            Sfx.Play(Sfx.Pop, Island.HomeBurrow, 1f, 1.3f);
                            Hud.Show("EGG HOME!", $"{_delivered} of {_eggs.Count}", Look.Ember, 1.5f);
                            if (c.isLocal) Seaweed.Earn(Seaweed.Egg, "egg home");
                        }
                    }
                    break;
                case GameMode.Escape:
                    foreach (var c in Creature.All)
                        if (c.role == Role.Turtle && !c.Caught && !c.Safe && c.Position.x > IslandWorld.ShoreX)
                        {
                            c.Safe = true;
                            if (c.isLocal) { Hud.Show("SAFE!", "wait for the next wave", Look.Moss, 1.5f); Seaweed.Earn(Seaweed.Sea, "reached the sea"); }
                        }
                    if (TimeLeft <= 0f) NextWave();
                    break;
            }
        }

        /// <summary>Escape: whoever didn't make the sea is out; everyone left goes back to the camp for the next run.</summary>
        void NextWave()
        {
            foreach (var c in Creature.All)
                if (c.role == Role.Turtle && !c.Caught && !c.Safe) Catch(c, null);
            _wave++;
            if (_wave > Waves) return;
            int i = 0;
            foreach (var c in Creature.All)
            {
                if (c.role != Role.Turtle || c.Caught) continue;
                c.Safe = false;
                var at = Island.CampSpawns[i++ % Island.CampSpawns.Count];
                if (c.isLocal) PlayerRig.Local.Teleport(at, 90f);
                else if (c.isBot) { var agent = c.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (agent != null && agent.enabled) agent.Warp(at); }
            }
            TimeLeft = WaveTime;
            Sfx.Play(Sfx.Horn, null, 0.8f);
            Hud.Show($"WAVE {_wave}", "run for the sea!", Look.Ember, 2f);
        }

        Role? Winner()
        {
            int left = 0;
            foreach (var c in Creature.All) if (c.role == Role.Turtle && !c.Caught) left++;
            if (left == 0) return Role.Bird;
            switch (Mode)
            {
                case GameMode.Purge: return TimeLeft <= 0f ? Role.Turtle : (Role?)null;
                case GameMode.EggSteal:
                    if (_delivered >= _eggs.Count && _eggs.Count > 0) return Role.Turtle;
                    return TimeLeft <= 0f ? Role.Bird : (Role?)null;
                default: return _wave > Waves ? Role.Turtle : (Role?)null;
            }
        }

        string StatusLine()
        {
            int left = 0;
            foreach (var c in Creature.All) if (c.role == Role.Turtle && !c.Caught) left++;
            string clock = $"{Mathf.Max(0, Mathf.CeilToInt(TimeLeft)) / 60}:{Mathf.Max(0, Mathf.CeilToInt(TimeLeft)) % 60:00}";
            string extra = Mode == GameMode.EggSteal ? $"   EGGS {_delivered}/{_eggs.Count}" : Mode == GameMode.Escape ? $"   WAVE {Mathf.Min(_wave, Waves)}/{Waves}" : "";
            string bots = PlayerRig.Local != null && !PlayerRig.Local.IsVr ? "BOT MODE   " : "";
            return $"{bots}{GameModes.Title(Mode)}   {clock}   TURTLES LEFT {left}{extra}";
        }

        /// <summary>Where a turtle bot should head right now (null: wander).</summary>
        public Vector3? ObjectiveFor(Creature c)
        {
            switch (Mode)
            {
                case GameMode.EggSteal:
                    if (c.Carrying != null) return Island.HomeBurrow;
                    StealEgg best = null;
                    foreach (var e in _eggs)
                        if (e.Now != StealEgg.State.Delivered && e.Now != StealEgg.State.Carried &&
                            (best == null || (e.transform.position - c.Position).sqrMagnitude < (best.transform.position - c.Position).sqrMagnitude)) best = e;
                    return best != null ? best.transform.position : (Vector3?)null;
                case GameMode.Escape:
                    if (c.Safe) return c.Position;
                    // Follow the winding path: head for the next point along it that's further right than us.
                    foreach (var p in IslandWorld.EscapePath)
                        if (p.x > c.Position.x + 2f) return IslandWorld.Ground(p.x, p.y);
                    return IslandWorld.Ground(IslandWorld.ShoreX + 3f, 0f);
                default: return null;
            }
        }

        // ================================================================== catching and ripping

        /// <summary>A turtle is caught: it bursts into parts (which stay), drops its egg, and is out of the round.</summary>
        public void Catch(Creature victim, Creature catcher)
        {
            if (victim == null || victim.Caught || victim.role != Role.Turtle) return;
            victim.MarkCaught();
            if (victim.Carrying != null) victim.Carrying.Drop();
            Vector3 from = catcher != null ? catcher.Position + Vector3.up : victim.Position + Vector3.up * 2f;
            bool makeParts = Online == null || Online.MakesPartsFor(victim, catcher);
            Severed.Burst(victim, from, makeParts);
            Online?.ReportCatch(victim, catcher);
            if (catcher != null && catcher.isLocal) { Seaweed.Earn(Seaweed.Catch, "catch"); Hud.Show("GOT ONE!", victim.displayName, Look.Ember, 1.2f); }
            if (catcher != null) Sfx.Play(Sfx.Cackle, catcher.Position + Vector3.up * 1.8f, 0.8f);
            if (victim.isLocal)
            {
                Hud.Show("CAUGHT!", "watch the rest from the shadows", Look.Blood * 2.2f, 3f);
                PlayerRig.Local.SetControl(false);
            }
        }

        /// <summary>A hit-stop: time all but stops for a few hundredths of a second, then snaps back.</summary>
        public IEnumerator HitStop(float seconds)
        {
            if (Time.timeScale < 0.99f) yield break;
            Time.timeScale = 0.03f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = 1f;
        }

        /// <summary>
        /// An arm is ripped off at <paramref name="cut"/> (0 shoulder .. 1 hand): a stump stays, the rest flies off
        /// as a part. A local victim loses that hand. Both arms gone counts as caught.
        /// </summary>
        public void Rip(Creature victim, int side, float cut, Creature ripper, Vector3? pullDirection = null)
        {
            if (victim == null || victim.Caught || victim.LostArm(side)) return;
            victim.ArmsLost |= 1 << side;
            var a = victim.avatar;
            Vector3 shoulder = a.Shoulder(side).position;
            var piece = Severed.CutArm(a, side, cut);
            Vector3 v = (pullDirection ?? (a.Hand(side).position - shoulder)).normalized * 3f + Vector3.up * 1.5f;
            if (piece != null && (Online == null || Online.MakesPartsFor(victim, ripper)))
            {
                var kind = side == 0 ? PartKind.LeftLimbCut : PartKind.RightLimbCut;
                if (Severed.Spawned == null || !Severed.Spawned(victim, kind, cut, v)) Severed.Make(kind, piece, v);
            }
            Gore.Burst(shoulder, v, 16);
            Gore.SplatBelow(shoulder, 0.4f);
            Sfx.Play(Sfx.Rip, shoulder);
            if (victim.isLocal || (ripper != null && ripper.isLocal)) StartCoroutine(HitStop(0.07f)); // the rip lands with weight
            Online?.ReportRip(victim, side, cut, ripper);
            if (victim.isLocal)
            {
                PlayerRig.Local.Hand(side).CanPlant = false;
                Hud.Show("ARM RIPPED OFF!", victim.ArmsLost == 3 ? null : "that hand is gone", Look.Blood * 2.2f, 1.5f);
            }
            if (victim.ArmsLost == 3) Catch(victim, ripper);
        }
    }

    /// <summary>What the match needs from the online side (the multiplayer milestone fills it in).</summary>
    public interface IMatchNet
    {
        bool LocalIsBird { get; }
        void SpawnOthers(Match match);
        /// <summary>Does this machine make the severed parts for this event (so nobody gets duplicates)?</summary>
        bool MakesPartsFor(Creature victim, Creature actor);
        void ReportCatch(Creature victim, Creature catcher);
        void ReportRip(Creature victim, int side, float cut, Creature ripper);
        /// <summary>I grabbed another player with this hand (they hang from it on their own machine).</summary>
        void ReportGrab(Creature target, int hand);
        /// <summary>I let go of the player I held, with this throw velocity (zero: just dropped).</summary>
        void ReportRelease(Creature target, Vector3 velocity);
    }
}
