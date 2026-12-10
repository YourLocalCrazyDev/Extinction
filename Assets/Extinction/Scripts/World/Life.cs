using Extinction.Audio;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// The island is alive: crabs skitter across the beach, gulls wheel overhead crying, and tiny hatchlings
    /// wobble round the nests. All cheap: a few triangles each, simple motion in Update, no physics,
    /// no AI. No legs on anything (house rule): crabs skim on their bellies, gulls are all wing.
    /// </summary>
    public static class Life
    {
        static Mesh _crab, _gull, _hatchling;

        public static void Crab(Transform parent, Vector3 at, float wander, int seed)
        {
            _crab ??= CrabMesh();
            var go = Spawn("Crab", parent, at, _crab, Look.Get(Look.Surface.Shell));
            var c = go.AddComponent<Scuttle>();
            c.home = at;
            c.wander = wander;
            c.seed = seed;
        }

        public static void Gull(Transform parent, Vector3 centre, float radius, float height, int seed)
        {
            _gull ??= GullMesh();
            var go = Spawn("Gull", parent, centre, _gull, Look.Get(Look.Surface.Feather));
            var g = go.AddComponent<Circle>();
            g.centre = centre + Vector3.up * height;
            g.radius = radius;
            g.seed = seed;
        }

        public static void Hatchling(Transform parent, Vector3 at, int seed)
        {
            _hatchling ??= HatchlingMesh();
            var go = Spawn("Hatchling", parent, at, _hatchling, Look.Get(Look.Surface.Skin));
            var w = go.AddComponent<Wobble>();
            w.home = at;
            w.seed = seed;
        }

        static GameObject Spawn(string name, Transform parent, Vector3 at, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Mesh CrabMesh()
        {
            var mb = new MeshBuilder().Seed(3).Paint(Look.Hex(0x6A2A1C));
            mb.At(new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Vector3(0.16f, 0.06f, 0.12f)).Ball(1f, 8, 0.1f);
            foreach (float s in new[] { -1f, 1f })
            {
                mb.At(new Vector3(s * 0.12f, 0.08f, 0.1f), Quaternion.Euler(0f, s * 30f, 0f), new Vector3(0.05f, 0.035f, 0.06f)).Ball(1f, 6); // claws held up
                mb.At(new Vector3(s * 0.04f, 0.11f, 0.08f)).Ball(0.012f, 4); // eye stalks
            }
            return mb.ToMesh("Crab");
        }

        static Mesh GullMesh()
        {
            var mb = new MeshBuilder().Seed(4).Paint(Look.Ash);
            mb.At(Vector3.zero, Quaternion.identity, new Vector3(0.09f, 0.08f, 0.26f)).Ball(1f, 7);
            mb.Paint(Look.Bone * 0.7f);
            foreach (float s in new[] { -1f, 1f }) // wings: long thin slivers, both faces
            {
                Vector3 a = new Vector3(s * 0.05f, 0.02f, 0.06f), b = new Vector3(s * 0.55f, 0.08f, -0.05f), c = new Vector3(s * 0.05f, 0.02f, -0.1f);
                mb.Transform = Matrix4x4.identity;
                mb.Tri(a, b, c); mb.Tri(a, c, b);
            }
            mb.Paint(Look.Beak).At(new Vector3(0f, 0f, 0.27f), Quaternion.Euler(90f, 0f, 0f), Vector3.one).Spike(new Vector3(0f, 0.1f, 0f), 0.02f, 4);
            return mb.ToMesh("Gull");
        }

        static Mesh HatchlingMesh()
        {
            var mb = new MeshBuilder().Seed(5).Paint(Look.Olive);
            mb.At(new Vector3(0f, 0.045f, 0f), Quaternion.identity, new Vector3(0.06f, 0.04f, 0.075f)).Ball(1f, 7);       // shell
            mb.At(new Vector3(0f, 0.06f, 0.075f)).Ball(0.03f, 6);                                                   // big head
            foreach (float s in new[] { -1f, 1f })
                mb.At(new Vector3(s * 0.06f, 0.03f, 0.03f), Quaternion.identity, new Vector3(0.035f, 0.008f, 0.02f)).Ball(1f, 4); // flippers
            return mb.ToMesh("Hatchling");
        }
    }

    /// <summary>A crab: skitters sideways in short bursts round its home spot, pausing between.</summary>
    public class Scuttle : MonoBehaviour
    {
        public Vector3 home;
        public float wander = 3f;
        public int seed;
        Vector3 _target;
        float _wait;

        void Update()
        {
            _wait -= Time.deltaTime;
            if (_wait > 0f) return;
            var p = transform.position;
            if ((p - _target).sqrMagnitude < 0.01f || _target == Vector3.zero)
            {
                var r = Random.insideUnitCircle * wander;
                _target = home + new Vector3(r.x, 0f, r.y);
                _wait = Random.Range(0.4f, 2.5f);
                return;
            }
            var to = _target - p;
            transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, to.normalized)); // sideways, like crabs do
            transform.position = Vector3.MoveTowards(p, _target, Time.deltaTime * 1.6f);
            transform.position += Vector3.up * Mathf.Sin(Time.time * 40f) * 0.002f;
        }
    }

    /// <summary>A gull: wheels round in a wide lazy circle, rising and dipping, flapping now and then, crying.</summary>
    public class Circle : MonoBehaviour
    {
        public Vector3 centre;
        public float radius = 12f;
        public int seed;
        float _angle, _nextCry;

        void Start()
        {
            _angle = seed * 1.3f;
            _nextCry = Time.time + Random.Range(4f, 15f);
        }

        void Update()
        {
            _angle += Time.deltaTime * 5f / Mathf.Max(radius, 1f);
            var p = centre + new Vector3(Mathf.Cos(_angle) * radius, Mathf.Sin(_angle * 2.3f + seed) * 1.5f, Mathf.Sin(_angle) * radius);
            var fwd = new Vector3(-Mathf.Sin(_angle), 0f, Mathf.Cos(_angle));
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, -25f + Mathf.Sin(Time.time * 9f + seed) * 6f));
            float flap = Mathf.Sin(Time.time * 7f + seed) > 0.6f ? Mathf.Sin(Time.time * 18f) * 0.25f : 0f;
            transform.localScale = new Vector3(1f, 1f + flap, 1f);
            if (Time.time >= _nextCry)
            {
                _nextCry = Time.time + Random.Range(6f, 18f);
                Sfx.Play(Sfx.Screech, p, 0.35f, 1.8f);
            }
        }
    }

    /// <summary>A hatchling: wobbles a little way from its nest and back, rocking side to side.</summary>
    public class Wobble : MonoBehaviour
    {
        public Vector3 home;
        public int seed;

        void Update()
        {
            float t = Time.time * 0.4f + seed;
            var off = new Vector3(Mathf.Sin(t) * 0.8f, 0f, Mathf.Cos(t * 0.7f) * 0.6f);
            var p = home + off;
            var fwd = new Vector3(Mathf.Cos(t) * 0.8f, 0f, -Mathf.Sin(t * 0.7f) * 0.42f);
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 9f + seed) * 12f));
        }
    }
}
