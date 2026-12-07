using System.Collections.Generic;
using System.Text;
using Extinction.Lobby;
using UnityEngine;
using UnityEngine.AI;

namespace Extinction.Game
{
    /// <summary>
    /// ESCAPE THE ISLAND: turtles wait in the nest, a horn sounds, everyone runs for the ocean past
    /// the bird. Reaching the water is safe; caught is out. Three waves; survivors go back to the nest.
    /// Turtles win if anyone makes it through every wave.
    /// </summary>
    public class EscapeMode : GameModeManager
    {
        public int waves = 3;
        public float waveSeconds = 30f;
        public float holdSeconds = 4f;
        [Tooltip("Forward points out to sea: past this plane a turtle is safe.")]
        public Transform waterLine;
        public Transform nest;

        public override GameMode Mode => GameMode.EscapeTheIsland;
        protected override float RoundLength => waveSeconds;

        int _wave;
        bool _holding;
        float _hornAt;
        bool _done;

        protected override string RoleHint() => LocalRole == Role.Bird
            ? "Catch the turtles before they reach the sea!"
            : "Wait for the horn, then run for the ocean!";

        public override Vector3 BirdPatrolCentre => waterLine != null && nest != null
            ? Vector3.Lerp(nest.position, waterLine.position, 0.55f)
            : ArenaCentre;

        protected override void OnRoundStart()
        {
            _wave = 0;
            _done = false;
            StartWave();
        }

        void StartWave()
        {
            _wave++;
            _holding = true;
            _hornAt = Time.time + holdSeconds;
            TimeLeft = waveSeconds + holdSeconds;
            int i = 0;
            foreach (var p in Turtles())
            {
                if (p.Caught) continue;
                p.Safe = true; // nobody gets caught in the nest
                var at = Spawn(i++);
                if (p.isLocal) Place(localRig, at);
                else
                {
                    var agent = p.GetComponent<NavMeshAgent>();
                    if (agent != null && agent.enabled) agent.Warp(at.position);
                }
            }
            foreach (var ai in AiTurtles) if (ai != null) { ai.Hold = true; ai.Goal = SeaPoint(ai.transform.position); }
            Hud.Show($"WAVE {_wave} / {waves}", LocalRole == Role.Bird ? "Get ready..." : "Wait for the horn...", Color.white, holdSeconds);
        }

        Vector3 SeaPoint(Vector3 from)
        {
            if (waterLine == null) return from;
            Vector3 side = Vector3.Project(from - waterLine.position, waterLine.right);
            return waterLine.position + side + waterLine.forward * 3f;
        }

        bool InSea(Vector3 p) => waterLine != null && Vector3.Dot(p - waterLine.position, waterLine.forward) > 0f;

        protected override string StatusLine()
        {
            int safe = 0, running = 0;
            foreach (var p in Turtles()) { if (p.Caught) continue; if (p.Safe && !_holding) safe++; else running++; }
            return _holding
                ? $"ESCAPE   WAVE {_wave}/{waves}   Horn in {Mathf.CeilToInt(_hornAt - Time.time)}"
                : $"ESCAPE   WAVE {_wave}/{waves}   {Clock(TimeLeft)}   Safe: {safe}  Running: {running}";
        }

        protected override void Tick()
        {
            if (_done) return;
            if (_holding)
            {
                // Keep the local turtle in the nest until the horn.
                var local = LocalPlayer;
                if (local != null && local.role == Role.Turtle && !local.Caught && nest != null &&
                    new Vector2(local.Position.x - nest.position.x, local.Position.z - nest.position.z).magnitude > 6f)
                    Place(localRig, Spawn(0));
                if (Time.time >= _hornAt)
                {
                    _holding = false;
                    foreach (var p in Turtles()) if (!p.Caught) p.Safe = false;
                    foreach (var ai in AiTurtles) if (ai != null) ai.Hold = false;
                    Sfx.Play(Sfx.Horn, null, 1f);
                    Hud.Show("RUN!", null, new Color(0.6f, 1f, 0.6f), 1.2f);
                }
                return;
            }

            bool anyRunning = false;
            foreach (var p in Turtles())
            {
                if (p.Caught || p.Safe) continue;
                if (InSea(p.Position))
                {
                    p.Safe = true;
                    if (p.isLocal)
                    {
                        Hud.Show("SAFE!", "Wait for the others", new Color(0.55f, 0.85f, 1f), 1.5f);
                        Economy.Seaweed.Award(Economy.Seaweed.OceanReward, "reached the ocean");
                        Feedback.Score();
                    }
                    Dismember.Puff(p.Position, 5);
                }
                else anyRunning = true;
            }

            if (!anyRunning || TimeLeft <= 0f)
            {
                // Anyone still on the sand when the wave ends is out.
                foreach (var p in Turtles())
                    if (!p.Caught && !p.Safe) Catch(p, p.Position + Vector3.up);
                if (_wave >= waves || TurtlesLeft() == 0) _done = true;
                else StartWave();
            }
        }

        protected override Role? CheckWinner()
        {
            if (TurtlesLeft() == 0) return Role.Bird;
            if (_done) return Role.Turtle;
            return null;
        }

        /// <summary>Turtle: the ocean, once the horn has gone and you're still on the sand. Bird: the nearest turtle.</summary>
        public override ObjectiveInfo? Objective(Participant me)
        {
            if (me.role == Role.Bird) return base.Objective(me);
            if (_holding || me.Safe || waterLine == null) return null;
            return new ObjectiveInfo(SeaPoint(me.Position), "OCEAN", UI.UiTheme.Aqua);
        }
    }
}
