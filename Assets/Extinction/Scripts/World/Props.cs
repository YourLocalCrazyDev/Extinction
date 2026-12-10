using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// Small things placed around the world, each built in code: torches (the main light source),
    /// rocks (cover and climbing), eggs. Each returns its root object.
    /// </summary>
    public static class Props
    {
        /// <summary>
        /// A torch on a crooked stake: a wrapped head, a flame that wavers and a warm light about
        /// <paramref name="range"/> metres round it (no shadows: cheap on Quest).
        /// </summary>
        public static GameObject Torch(Transform parent, Vector3 at, float range = 7f, int seed = 0)
        {
            var root = new GameObject("Torch");
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            var mb = new MeshBuilder().Seed(seed);
            mb.Paint(Look.Mud).Tube(new[] { Vector3.zero, new Vector3(0.03f, 0.7f, 0.01f), new Vector3(-0.02f, 1.4f, 0.02f) }, new[] { 0.05f, 0.04f, 0.045f }, 6);
            mb.Paint(Look.Soot).At(new Vector3(-0.02f, 1.47f, 0.02f), Quaternion.identity, new Vector3(1f, 1.3f, 1f)).Ball(0.09f, 7, 0.2f, seed);
            mb.Spawn("Stake", root.transform, Look.Get(Look.Surface.Bark), true);

            var flame = new MeshBuilder().Paint(Color.white).At(Vector3.zero, Quaternion.identity, new Vector3(0.8f, 1.8f, 0.8f)).Ball(0.08f, 6, 0.25f, seed + 1)
                .Spawn("Flame", root.transform, Look.Glow(Look.Ember), false, false);
            flame.transform.localPosition = new Vector3(-0.02f, 1.62f, 0.02f);

            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.3f);
            light.range = range;
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;
            var f = root.AddComponent<Flicker>();
            f.target = light;
            f.flame = flame.transform;
            return root;
        }

        /// <summary>A lumpy rock (a squashed, roughened ball) with a collider: cover, and something to climb.</summary>
        public static GameObject Rock(Transform parent, Vector3 at, Vector3 size, int seed, Color? tint = null)
        {
            var mb = new MeshBuilder().Seed(seed);
            mb.Paint(tint ?? Look.Ash).At(Vector3.zero, Quaternion.Euler(0f, seed * 37f % 360f, 0f), size).Ball(0.5f, 9, 0.28f, seed);
            var go = mb.Spawn("Rock", parent, Look.Get(Look.Surface.Rock), true);
            go.transform.position = at;
            return go;
        }

        /// <summary>A turtle egg: leathery, off-white, a little lopsided.</summary>
        public static GameObject Egg(Transform parent, Vector3 at, float height, int seed)
        {
            var mb = new MeshBuilder().Seed(seed);
            var profile = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                float y = t * height;
                float r = Mathf.Sin(t * Mathf.PI) * height * 0.38f * (t < 0.5f ? 1.05f : 0.92f); // fatter at the bottom
                profile.Add(new Vector2(Mathf.Max(r, 0.001f), y));
            }
            mb.Paint(Look.Bone).Lathe(profile, 10, 0.04f, false, seed);
            var go = mb.Spawn("Egg", parent, Look.Get(Look.Surface.Bone), true);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(seed % 7 * 3f - 9f, seed * 53f % 360f, seed % 5 * 3f - 6f);
            return go;
        }
    }

    /// <summary>Makes a fire light (and its flame) waver on smooth noise; each one out of step with the others.</summary>
    public class Flicker : MonoBehaviour
    {
        public Light target;
        public Transform flame;
        [Range(0f, 1f)] public float amount = 0.3f;
        public float speed = 7f;
        float _base, _seed;
        Vector3 _flame;

        void Start()
        {
            _base = target != null ? target.intensity : 1f;
            _flame = flame != null ? flame.localScale : Vector3.one;
            _seed = Random.value * 100f;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * speed) * 2f - 1f;
            float k = 1f + n * amount;
            if (target != null) target.intensity = _base * k;
            if (flame != null) flame.localScale = new Vector3(_flame.x * (1.5f - k * 0.5f), _flame.y * k, _flame.z * (1.5f - k * 0.5f));
        }
    }
}
