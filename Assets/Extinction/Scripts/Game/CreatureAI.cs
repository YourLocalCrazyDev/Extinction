using UnityEngine;
using UnityEngine.AI;

namespace Extinction.Game
{
    /// <summary>
    /// AI turtle: runs from the bird when it gets close, otherwise goes where the mode tells it
    /// (an egg, home, the ocean) or wanders. Moves on the baked navmesh.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Participant))]
    public class TurtleAI : MonoBehaviour
    {
        public float fleeRadius = 7f;
        public float wanderRadius = 9f;
        [Header("Shell tuck (same move players have)")]
        [Tooltip("Considers tucking when the bird is this close (m).")]
        public float tuckWhenWithin = 1.6f;
        [Range(0f, 1f)] public float tuckChance = 0.35f;
        public float tuckCooldown = 6f;

        float _panicUntil, _nextTuck, _baseSpeed = -1f;

        /// <summary>A bird screeched nearby: run at half speed for this many seconds.</summary>
        public void Panic(float seconds) => _panicUntil = Mathf.Max(_panicUntil, Time.time + seconds);

        /// <summary>A gull's stun screech: stand still for this many seconds.</summary>
        public void Stun(float seconds) => _stunUntil = Mathf.Max(_stunUntil, Time.time + seconds);
        float _stunUntil;

        /// <summary>Set by the mode. Null = wander.</summary>
        public Vector3? Goal { get; set; }
        /// <summary>Stay put (e.g. waiting in the nest for the horn).</summary>
        public bool Hold { get; set; }
        public bool Brave { get; set; }

        NavMeshAgent _agent;
        Participant _me;
        float _repath;
        Vector3 _wander;

        public Participant Me => _me;
        public NavMeshAgent Agent => _agent;

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _me = GetComponent<Participant>();
            _wander = transform.position;
        }

        public bool Arrived(float within = 0.8f) =>
            Goal.HasValue && Flat(transform.position - Goal.Value).magnitude < within;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void Update()
        {
            if (_me.Caught || !_agent.enabled || !_agent.isOnNavMesh) return;
            var manager = GameModeManager.Instance;
            bool playing = manager != null && manager.State == RoundState.Playing;
            if (!playing || Hold || Time.time < _stunUntil)
            {
                _agent.isStopped = true;
                return;
            }
            _agent.isStopped = false;

            // Panicked by a bird's screech: stumble along at reduced speed for a moment.
            float speedScale = Time.time < _panicUntil ? 0.5f : 1f;
            if (_baseSpeed < 0f) _baseSpeed = _agent.speed;
            if (!Mathf.Approximately(_agent.speed, _baseSpeed * speedScale) && _me.Carrying == null) // carrying speed is the mode's business
                _agent.speed = _baseSpeed * speedScale;

            // Sometimes tuck into the shell when the bird is right on top of us (as players can).
            var near = manager.NearestBird(transform.position);
            if (near != null && !_me.Safe && Time.time >= _nextTuck &&
                Flat(transform.position - near.Position).magnitude < tuckWhenWithin)
            {
                _nextTuck = Time.time + tuckCooldown;
                if (Random.value < tuckChance)
                {
                    _me.ProtectFor(0.6f);
                    ShellTuck.Play(_me.avatar, 0.6f);
                    Sfx.Play(Sfx.Tuck, transform.position, 0.7f);
                }
            }

            _repath -= Time.deltaTime;
            if (_repath > 0f) return;
            _repath = 0.25f;

            // Flee from the nearest bird.
            var bird = near;
            if (!Brave && bird != null && !_me.Safe)
            {
                Vector3 away = Flat(transform.position - bird.Position);
                float d = away.magnitude;
                if (d < fleeRadius)
                {
                    Vector3 dir = away.normalized;
                    if (Goal.HasValue) dir = (dir * 1.3f + Flat(Goal.Value - transform.position).normalized).normalized;
                    TrySet(transform.position + dir * 5f);
                    return;
                }
            }

            if (Goal.HasValue)
            {
                TrySet(Goal.Value);
                return;
            }

            if (Flat(transform.position - _wander).magnitude < 1.2f || !_agent.hasPath)
            {
                var r = Random.insideUnitCircle * wanderRadius;
                _wander = manager.ArenaCentre + new Vector3(r.x, 0f, r.y);
            }
            TrySet(_wander);
        }

        void TrySet(Vector3 target)
        {
            if (NavMesh.SamplePosition(target, out var hit, 4f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }
    }

    /// <summary>
    /// AI bird: hunts the nearest turtle it can catch, screeches when it closes in, and catches it if it
    /// stays within reach through a short wind-up (so a quick turtle, or a shell tuck, can get away).
    /// After a catch it rests for a while. It sits still for a few seconds at the start of a round.
    /// Tuned to be beatable: see the fields below and GameModeManager.aiBirdSpeed.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Participant))]
    public class BirdAI : MonoBehaviour
    {
        public float catchRadius = 0.95f;
        public float catchHeight = 2.2f;
        [Tooltip("Rest after a catch (s).")]
        public float cooldown = 5f;
        public float screechRange = 7f;
        [Tooltip("The prey has to stay within reach this long (s) before the catch lands: the dodge window.")]
        public float windUp = 0.3f;
        [Tooltip("Head start for the turtles at the start of the round (s).")]
        public float startGrace = 3f;
        [Tooltip("How often it re-aims at its prey (s). Slower = easier to juke.")]
        public float repathEvery = 0.35f;

        NavMeshAgent _agent;
        Participant _me;
        float _rest, _repath, _nextScreech, _inReachFor, _graceUntil = -1f;
        Vector3 _patrol;

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _me = GetComponent<Participant>();
        }

        void Update()
        {
            var manager = GameModeManager.Instance;
            if (manager == null || manager.State != RoundState.Playing || !_agent.enabled || !_agent.isOnNavMesh)
            {
                if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
                return;
            }
            // Head start: the bird waits a few seconds when the round begins.
            if (_graceUntil < 0f) _graceUntil = Time.time + startGrace;
            if (Time.time < _graceUntil || _rest > 0f)
            {
                _rest -= Time.deltaTime;
                _agent.isStopped = true;
                return;
            }
            _agent.isStopped = false;

            var prey = manager.NearestHuntable(transform.position);
            if (prey == null)
            {
                _inReachFor = 0f;
                Patrol(manager);
                return;
            }

            Vector3 to = prey.Position - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.magnitude < catchRadius && Mathf.Abs(to.y) < catchHeight)
            {
                // Wind-up: only a catch if the prey is still in reach (and not tucked) a moment later.
                _inReachFor += Time.deltaTime;
                if (_inReachFor >= windUp)
                {
                    manager.Catch(prey, transform.position, _me);
                    _rest = cooldown;
                    _inReachFor = 0f;
                }
                return;
            }
            _inReachFor = 0f;
            if (flat.magnitude < screechRange && Time.time > _nextScreech)
            {
                _nextScreech = Time.time + 4f;
                Sfx.Play(Sfx.Screech, transform.position + Vector3.up * 2f, 0.9f, Random.Range(0.9f, 1.1f));
            }

            _repath -= Time.deltaTime;
            if (_repath <= 0f)
            {
                _repath = repathEvery;
                if (NavMesh.SamplePosition(prey.Position, out var hit, 5f, NavMesh.AllAreas))
                    _agent.SetDestination(hit.position);
            }
        }

        void Patrol(GameModeManager manager)
        {
            if (_agent.hasPath && _agent.remainingDistance > 1f) return;
            var r = Random.insideUnitCircle * 10f;
            if (NavMesh.SamplePosition(manager.BirdPatrolCentre + new Vector3(r.x, 0f, r.y), out var hit, 4f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }
    }
}
