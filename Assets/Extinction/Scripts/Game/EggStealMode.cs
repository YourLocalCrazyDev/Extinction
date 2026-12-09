using System.Collections.Generic;
using System.Text;
using Extinction.Lobby;
using Extinction.UI;
using UnityEngine;
using UnityEngine.AI;

namespace Extinction.Game
{
    /// <summary>
    /// EGG STEAL: three eggs in three nests. Turtles carry them home (slower while carrying);
    /// a caught carrier drops the egg, which goes back to its nest after a while.
    /// Turtles win with all eggs home; the bird wins on time or when every turtle is caught.
    /// </summary>
    public class EggStealMode : GameModeManager
    {
        [Tooltip("Round length: 2.5 minutes.")]
        public float roundSeconds = 150f;
        public StealEgg[] eggs;
        public Transform home;
        public float homeRadius = 2.2f;

        public override GameMode Mode => GameMode.EggSteal;
        protected override float RoundLength => roundSeconds;
        public override Vector3 BirdPatrolCentre => eggs != null && eggs.Length > 0 && eggs[0] != null ? eggs[Random.Range(0, eggs.Length)].nest.position : ArenaCentre;

        int Delivered
        {
            get
            {
                int n = 0;
                if (eggs != null) foreach (var e in eggs) if (e != null && e.State == StealEgg.EggState.Delivered) n++;
                return n;
            }
        }

        protected override string RoleHint() => LocalRole == Role.Bird
            ? "Guard the eggs! Catch the thieves."
            : "Steal the 3 eggs and bring them to the burrow!";

        protected override void OnRoundSetup()
        {
            if (eggs == null) return;
            for (int i = 0; i < eggs.Length; i++) if (eggs[i] != null) eggs[i].Index = i;
        }

        protected override string StatusLine()
        {
            var sb = new StringBuilder("EGGS ");
            if (eggs != null)
                foreach (var e in eggs)
                {
                    if (e == null) continue;
                    sb.Append(e.State switch
                    {
                        StealEgg.EggState.Delivered => "<color=#ffe680>●</color> ",
                        StealEgg.EggState.Carried => "<color=#9fd8ff>◐</color> ",
                        StealEgg.EggState.Dropped => "<color=#ff9a80>○</color> ",
                        _ => "<color=#888888>○</color> ",
                    });
                }
            sb.Append($"  {Clock(TimeLeft)}");
            var local = LocalPlayer;
            if (local != null && local.Carrying != null) sb.Append("   Carrying an egg: get home!");
            return sb.ToString();
        }

        protected override void Tick()
        {
            if (home == null) return;
            // Anyone carrying an egg into the burrow delivers it.
            foreach (var p in Turtles())
            {
                if (p.Caught || p.Carrying == null) continue;
                if (Flat(p.Position - home.position) < homeRadius)
                {
                    var egg = p.Carrying;
                    int slot = Delivered;
                    egg.Deliver(home.position + Quaternion.Euler(0f, slot * 120f, 0f) * new Vector3(0.5f, 0.3f, 0f));
                    OnCarryChanged(p, false);
                    Hud.Show("EGG HOME!", $"{Delivered} / {eggs.Length}", UiTheme.Ember, 1.5f, UiTheme.Icon.Egg);
                    if (p.isLocal)
                    {
                        Economy.Seaweed.Award(Economy.Seaweed.EggReward, "egg delivered");
                        Feedback.Score();
                        Sfx.Play(Sfx.Jingle, null, 0.6f, 1.1f);
                    }
                }
            }

            // The local turtle grabs an egg just by reaching it (VR flipper touch and PC click also work).
            var local = LocalPlayer;
            if (local != null && local.role == Role.Turtle && !local.Caught && local.Carrying == null)
            {
                var near = NearestFreeEgg(local.Position);
                if (near != null && Flat(local.Position - near.transform.position) < 1.1f)
                    near.TryPickUp(local);
            }

            // AI turtles: go for the nearest free egg, then run home.
            foreach (var ai in AiTurtles)
            {
                if (ai == null || ai.Me.Caught) continue;
                if (ai.Me.Carrying != null) { ai.Goal = home.position; continue; }
                var target = NearestFreeEgg(ai.transform.position);
                if (target == null) { ai.Goal = null; continue; }
                ai.Goal = target.transform.position;
                if (Flat(ai.transform.position - target.transform.position) < 0.9f)
                    target.TryPickUp(ai.Me);
            }
        }

        StealEgg NearestFreeEgg(Vector3 from)
        {
            StealEgg best = null;
            float bestD = float.MaxValue;
            if (eggs == null) return null;
            foreach (var e in eggs)
            {
                if (e == null || (e.State != StealEgg.EggState.InNest && e.State != StealEgg.EggState.Dropped)) continue;
                float d = (e.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        public override void OnEggPicked(StealEgg egg, Participant who)
        {
            OnCarryChanged(who, true);
            if (who.isLocal)
            {
                Hud.Show("GOT AN EGG!", "Bring it to the burrow", UiTheme.Phosphor, 1.5f, UiTheme.Icon.Egg);
                Feedback.Pickup();
            }
        }

        /// <summary>
        /// Turtle: the burrow while carrying, otherwise the nearest egg you can grab (a BIRD! warning takes
        /// over when the bird is very close). Bird: whoever is carrying an egg, else the nearest turtle.
        /// </summary>
        public override ObjectiveInfo? Objective(Participant me)
        {
            if (me.role == Role.Bird)
            {
                Participant thief = null;
                float best = float.MaxValue;
                foreach (var p in Turtles())
                {
                    if (p.Carrying == null || !p.Huntable) continue;
                    float d = (p.Position - me.Position).sqrMagnitude;
                    if (d < best) { best = d; thief = p; }
                }
                return thief != null ? new ObjectiveInfo(thief.Position, "THIEF", UiTheme.Blood) : base.Objective(me);
            }
            var danger = BirdWarning(me, 5f);
            if (danger.HasValue) return danger;
            if (me.Carrying != null && home != null) return new ObjectiveInfo(home.position, "BURROW", UiTheme.Ember);
            var egg = NearestFreeEgg(me.Position);
            return egg != null ? new ObjectiveInfo(egg.transform.position, "EGG", UiTheme.Phosphor) : (ObjectiveInfo?)null;
        }

        public override void OnEggDropped(StealEgg egg, Participant who) => OnCarryChanged(who, false);

        void OnCarryChanged(Participant who, bool carrying)
        {
            if (who.isLocal && localRig != null) localRig.SetCarrying(carrying);
            var agent = who.GetComponent<NavMeshAgent>();
            if (agent != null) agent.speed = aiTurtleSpeed * (carrying ? 0.7f : 1f);
        }

        protected override Role? CheckWinner()
        {
            if (eggs != null && Delivered >= eggs.Length) return Role.Turtle;
            if (TurtlesLeft() == 0 || TimeLeft <= 0f) return Role.Bird;
            return null;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }

}
