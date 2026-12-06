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
            if (!playing || Hold)
            {
                _agent.isStopped = true;
                return;
            }
            _agent.isStopped = false;

            _repath -= Time.deltaTime;
            if (_repath > 0f) return;
            _repath = 0.25f;

            // Flee from the nearest bird.
            var bird = manager.NearestBird(transform.position);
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
    /// AI bird: hunts the nearest turtle it can catch, screeches when it closes in, catches on
    /// contact, then pauses for a moment before the next hunt.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Participant))]
    public class BirdAI : MonoBehaviour
    {
        public float catchRadius = 1.1f;
        public float catchHeight = 2.2f;
        public float cooldown = 2.5f;
        public float screechRange = 7f;

        NavMeshAgent _agent;
        Participant _me;
        float _rest, _repath, _nextScreech;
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
            if (_rest > 0f)
            {
                _rest -= Time.deltaTime;
                _agent.isStopped = true;
                return;
            }
            _agent.isStopped = false;

            var prey = manager.NearestHuntable(transform.position);
            if (prey == null)
            {
                Patrol(manager);
                return;
            }

            Vector3 to = prey.Position - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.magnitude < catchRadius && Mathf.Abs(to.y) < catchHeight)
            {
                manager.Catch(prey, transform.position);
                _rest = cooldown;
                return;
            }
            if (flat.magnitude < screechRange && Time.time > _nextScreech)
            {
                _nextScreech = Time.time + 4f;
                Sfx.Play(Sfx.Screech, transform.position + Vector3.up * 2f, 0.9f, Random.Range(0.9f, 1.1f));
            }

            _repath -= Time.deltaTime;
            if (_repath <= 0f)
            {
                _repath = 0.2f;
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
