using System.Collections.Generic;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Blood, in the game's chunky pixel style: dark red cube droplets that fly, fall and leave flat
    /// pixel splats on whatever they land on; splats fade after a few seconds.
    /// Switchable: the BLOOD key on the lobby computer (saved between sessions, on by default).
    /// With blood off, callers fall back to the old pixel-dust puffs (<see cref="Dismember.Puff"/>),
    /// which keeps a no-blood version for younger players and store age ratings.
    /// Kept cheap for Quest: few droplets, no lights, and a cap on how many splats exist at once.
    /// </summary>
    public static class Gore
    {
        const string PrefKey = "Extinction.Blood";
        /// <summary>Most splats on the ground at once; the oldest disappears when a new one lands.</summary>
        const int MaxSplats = 40;
        /// <summary>How long a splat stays before it fades (seconds), and the fade itself.</summary>
        public const float SplatLife = 6f, SplatFade = 1.5f;

        static readonly Color Dark = new Color(0.30f, 0.02f, 0.03f);
        static readonly Color Mid = new Color(0.45f, 0.04f, 0.04f);

        static bool? _enabled;
        static Material _dropMat;
        static Sprite[] _splatSprites;
        static readonly Queue<GameObject> Splats = new Queue<GameObject>();

        /// <summary>Is blood on? (Default yes; remembered in PlayerPrefs.)</summary>
        public static bool Enabled
        {
            get => _enabled ??= PlayerPrefs.GetInt(PrefKey, 1) == 1;
            set
            {
                _enabled = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// A burst of blood droplets from a point, thrown mostly along <paramref name="direction"/> (zero =
        /// all round). With blood off this is a dust puff instead.
        /// </summary>
        public static void Burst(Vector3 at, Vector3 direction, int count)
        {
            if (!Enabled) { Dismember.Puff(at, Mathf.Max(3, count / 2)); return; }
            var mat = DropMaterial();
            var mesh = Dismember.CubeMesh();
            Vector3 dir = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Blood");
                go.transform.position = at + Random.insideUnitSphere * 0.08f;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * Random.Range(0.035f, 0.075f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var drop = go.AddComponent<BloodDrop>();
                drop.velocity = (dir * 1.6f + Random.insideUnitSphere + Vector3.up * 0.9f) * Random.Range(1.4f, 3.4f);
            }
        }

        /// <summary>A flat blood splat on the surface under (or behind) a point. Nothing when blood is off.</summary>
        public static void SplatAt(Vector3 at, float size = 0.35f)
        {
            if (!Enabled) return;
            if (!Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return;
            Splat(hit.point, hit.normal, size);
        }

        /// <summary>Lays a splat on a surface: a random pixel blob, slightly off the surface so it doesn't flicker.</summary>
        public static void Splat(Vector3 point, Vector3 normal, float size)
        {
            if (!Enabled) return;
            var go = new GameObject("BloodSplat");
            go.transform.position = point + normal * 0.012f;
            go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            go.transform.localScale = Vector3.one * size * Random.Range(0.7f, 1.3f);
            var sr = go.AddComponent<SpriteRenderer>();
            var sprites = SplatSprites();
            sr.sprite = sprites[Random.Range(0, sprites.Length)];
            if (UI.UiTheme.SpriteMaterial != null) sr.sharedMaterial = UI.UiTheme.SpriteMaterial;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<FadeAway>();
            Splats.Enqueue(go);
            while (Splats.Count > MaxSplats)
            {
                var old = Splats.Dequeue();
                if (old != null) Object.Destroy(old);
            }
        }

        /// <summary>The droplet material: the dust material's toon shader, painted dark red, no glow.</summary>
        static Material DropMaterial()
        {
            if (_dropMat != null) return _dropMat;
            var art = GameArt.Instance;
            _dropMat = art != null && art.dust != null ? new Material(art.dust) : new Material(Shader.Find("Extinction/Toon"));
            _dropMat.name = "BloodDrop";
            _dropMat.SetColor("_BaseColor", Mid);
            _dropMat.SetColor("_EmissionColor", new Color(0.05f, 0f, 0f));
            _dropMat.SetFloat("_RimStrength", 0.15f);
            _dropMat.SetColor("_RimColor", new Color(0.8f, 0.2f, 0.2f));
            return _dropMat;
        }

        /// <summary>Four 16x16 pixel splat shapes, made once in code: a dark core, a lighter rim, a few flecks.</summary>
        static Sprite[] SplatSprites()
        {
            if (_splatSprites != null) return _splatSprites;
            _splatSprites = new Sprite[4];
            for (int s = 0; s < _splatSprites.Length; s++)
            {
                const int n = 16;
                var rng = new System.Random(900 + s);
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "BloodSplat" + s };
                // A lumpy blob: a few overlapping circles, plus loose flecks round it.
                var blobs = new List<(float x, float y, float r)> { (7.5f, 7.5f, 4.2f) };
                for (int k = 0; k < 4; k++)
                    blobs.Add((4f + (float)rng.NextDouble() * 8f, 4f + (float)rng.NextDouble() * 8f, 1.5f + (float)rng.NextDouble() * 2.2f));
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float best = 99f;
                    foreach (var (bx, by, br) in blobs)
                        best = Mathf.Min(best, Mathf.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by)) - br);
                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (best < -1.2f) c = Dark;
                    else if (best < 0f) c = Mid;
                    else if (best < 2.5f && rng.NextDouble() < 0.12) c = Mid; // flecks
                    tex.SetPixel(x, y, c);
                }
                tex.Apply(false, true);
                _splatSprites[s] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            }
            return _splatSprites;
        }
    }

    /// <summary>One blood droplet: flies under gravity; where it hits something it leaves a small splat.</summary>
    public class BloodDrop : MonoBehaviour
    {
        public Vector3 velocity;
        float _age;

        void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            velocity += Physics.gravity * dt;
            Vector3 step = velocity * dt;
            if (Physics.Raycast(transform.position, step, out var hit, step.magnitude + 0.02f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Random.value < 0.6f) Gore.Splat(hit.point, hit.normal, Random.Range(0.12f, 0.3f));
                Destroy(gameObject);
                return;
            }
            transform.position += step;
            if (_age > 2.5f) Destroy(gameObject); // fell off the world
        }
    }

    /// <summary>Keeps a sprite for a while, then fades it out and removes it.</summary>
    public class FadeAway : MonoBehaviour
    {
        public float life = Gore.SplatLife, fade = Gore.SplatFade;
        float _age;
        SpriteRenderer _sr;

        void Awake() => _sr = GetComponent<SpriteRenderer>();

        void Update()
        {
            _age += Time.deltaTime;
            if (_age < life) return;
            float a = 1f - (_age - life) / fade;
            if (a <= 0f) { Destroy(gameObject); return; }
            if (_sr != null) { var c = _sr.color; c.a = a; _sr.color = c; }
        }
    }
}
