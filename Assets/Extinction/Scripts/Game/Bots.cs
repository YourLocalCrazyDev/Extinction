using Extinction.Audio;
using Extinction.Characters;
using UnityEngine;
using UnityEngine.AI;

namespace Extinction.Game
{
    /// <summary>
    /// A bot: an AI turtle or the AI bird, filling the match so it's never empty (PC BOT MODE plays against
    /// 7 of them). It walks the island's navmesh (built when the match starts) and moves its creature's head and
    /// hands like a player would, so it looks alive: the head bobs, the hands swing as it runs.
    /// <list type="bullet">
    /// <item><b>Turtle:</b> runs from the bird when it's close; otherwise heads for what the mode wants
    /// (<see cref="Match.ObjectiveFor"/>: an egg, the burrow, the sea) or wanders.</item>
    /// <item><b>Bird:</b> hunts the nearest catchable turtle. Close enough, it grabs: the turtle is held (it can't
    /// get away), sometimes has an arm ripped off, and after a squeeze it's caught. It rests a moment after
    /// each catch, so it doesn't sweep everyone in seconds.</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Bot : MonoBehaviour
    {
        public Creature me;
        NavMeshAgent _agent;
        Transform _head, _left, _right;
        float _headHeight, _think, _restUntil, _bob, _squeezeEnd;
        Creature _prey;

        public static Creature Spawn(Role role, Vector3 at, string name, int shell = 0)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = role == Role.Bird ? 0.45f : 0.3f;
            agent.height = role == Role.Bird ? 2.2f : 0.9f;
            agent.speed = role == Role.Bird ? 3.7f : 2.7f;
            agent.acceleration = 14f;
            agent.angularSpeed = 540f;
            agent.autoBraking = false;
            var c = go.AddComponent<Creature>();
            c.role = role;
            c.isBot = true;
            c.displayName = name;
            c.feet = go.transform;
            var bot = go.AddComponent<Bot>();
            bot.me = c;
            c.avatar = role == Role.Bird ? BirdModel.Build(null) : TurtleModel.Build(null, shell, name.GetHashCode());
            bot._headHeight = role == Role.Bird ? 1.85f : 0.82f;
            bot._head = Target(go.transform, "HeadTarget", new Vector3(0f, bot._headHeight, 0f));
            bot._left = Target(go.transform, "LeftTarget", new Vector3(-0.35f, bot._headHeight * 0.55f, 0.15f));
            bot._right = Target(go.transform, "RightTarget", new Vector3(0.35f, bot._headHeight * 0.55f, 0.15f));
            c.avatar.headTarget = bot._head;
            c.avatar.leftHandTarget = bot._left;
            c.avatar.rightHandTarget = bot._right;
            return c;
        }

        static Transform Target(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        void Awake() => _agent = GetComponent<NavMeshAgent>();

        void OnDestroy() { if (me != null && me.avatar != null) Destroy(me.avatar.gameObject); }

        void Update()
        {
            var match = Match.Current;
            // Held (by the bird or a player): no walking, the holder moves us. Let go: back onto the navmesh.
            if (me.Held || me.Caught) { if (_agent.enabled) _agent.enabled = false; Animate(); return; }
            if (!_agent.enabled)
            {
                _agent.enabled = true;
                if (NavMesh.SamplePosition(transform.position, out var land, 6f, NavMesh.AllAreas)) _agent.Warp(land.position);
            }
            if (!_agent.isOnNavMesh) return;
            bool playing = match != null && match.Playing;
            _agent.isStopped = !playing || Time.time < _restUntil;
            _agent.speed = (me.role == Role.Bird ? 3.7f : 2.7f) * (me.Carrying != null ? StealEgg.CarrySlow : 1f) * (me.LostArm(0) || me.LostArm(1) ? 0.7f : 1f);
            Animate();
            if (!playing || me.Held) return;
            if (Time.time >= _think)
            {
                _think = Time.time + Random.Range(0.25f, 0.5f);
                if (me.role == Role.Bird) ThinkBird(match); else ThinkTurtle(match);
            }
            if (me.role == Role.Bird) Squeeze(match);
        }

        // ------------------------------------------------------------------ turtle

        void ThinkTurtle(Match match)
        {
            var bird = Nearest(Role.Bird, 9f);
            if (bird != null)
            {
                Vector3 away = (me.Position - bird.Position);
                away.y = 0f;
                Go(me.Position + away.normalized * 7f + Random.insideUnitSphere * 2f);
                if (Random.value < 0.08f) Sfx.Play(Sfx.Grunt, me.Position + Vector3.up * 0.8f, 0.5f, 1.2f);
                return;
            }
            var goal = match.ObjectiveFor(me);
            if (goal.HasValue) { Go(goal.Value); return; }
            if (!_agent.hasPath || _agent.remainingDistance < 1f) Go(me.Position + Random.insideUnitSphere * 10f);
        }

        // ------------------------------------------------------------------ bird

        void ThinkBird(Match match)
        {
            if (_prey != null) return; // busy squeezing
            if (Time.time < _restUntil) return;
            Creature target = null;
            float best = float.MaxValue;
            foreach (var c in Creature.All)
            {
                if (c == me || !c.Huntable || c.Held) continue;
                float d = (c.Position - me.Position).sqrMagnitude;
                if (d < best) { best = d; target = c; }
            }
            if (target == null) { if (!_agent.hasPath) Go(me.Position + Random.insideUnitSphere * 12f); return; }
            Go(target.Position);
            if (best < 9f && Random.value < 0.1f) Sfx.Play(Sfx.Screech, me.Position + Vector3.up * 1.9f, 0.9f);
            // Close enough: grab.
            if (best < 1.3f * 1.3f)
            {
                _prey = target;
                _prey.Held = true;
                _prey.HeldBy = me.avatar.rightHand;
                _squeezeEnd = Time.time + 2f;
                Sfx.Play(Sfx.Thud, target.Position + Vector3.up * 0.5f);
                // Sometimes it tears an arm off first.
                if (Random.value < 0.4f)
                {
                    int side = Random.value < 0.5f ? 0 : 1;
                    if (!target.LostArm(side)) match.Rip(target, side, Random.Range(0.3f, 1f), me);
                }
            }
        }

        /// <summary>The bird holds its prey up in its talons, then the squeeze catches it.</summary>
        void Squeeze(Match match)
        {
            if (_prey == null) return;
            if (_prey.Caught || !_prey.Held) { _prey = null; return; }
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            // Hang the prey from the right talon (bots move themselves; players hang themselves, see LocalGrab).
            if (_prey.isBot) _prey.transform.position = me.avatar.rightHand.position - Vector3.up * 0.6f;
            if (Time.time >= _squeezeEnd)
            {
                var p = _prey;
                _prey = null;
                p.Held = false;
                p.HeldBy = null;
                match.Catch(p, me);
                _restUntil = Time.time + 3f;
            }
        }

        // ------------------------------------------------------------------ helpers

        Creature Nearest(Role role, float within)
        {
            Creature best = null;
            float d2 = within * within;
            foreach (var c in Creature.All)
            {
                if (c == me || c.role != role || c.Caught) continue;
                float d = (c.Position - me.Position).sqrMagnitude;
                if (d < d2) { d2 = d; best = c; }
            }
            return best;
        }

        void Go(Vector3 to)
        {
            if (!_agent.isOnNavMesh) return;
            if (NavMesh.SamplePosition(to, out var hit, 4f, NavMesh.AllAreas)) _agent.SetDestination(hit.position);
        }

        /// <summary>Head bob and hand swing from how fast the bot moves; the bird reaches for its prey.</summary>
        void Animate()
        {
            float speed = _agent.enabled ? _agent.velocity.magnitude : 0f;
            _bob += Time.deltaTime * (2f + speed * 3f);
            float s = Mathf.Sin(_bob);
            _head.localPosition = new Vector3(0f, _headHeight + Mathf.Abs(s) * 0.04f * speed, Mathf.Min(speed, 3f) * 0.05f);
            float reach = _prey != null ? 0.6f : 0f;
            _left.localPosition = new Vector3(-0.38f, _headHeight * 0.55f + reach * 0.4f, 0.15f + s * 0.12f * speed * 0.3f + reach);
            _right.localPosition = new Vector3(0.38f, _headHeight * 0.55f + reach * 0.6f, 0.15f - s * 0.12f * speed * 0.3f + reach);
        }
    }
}
