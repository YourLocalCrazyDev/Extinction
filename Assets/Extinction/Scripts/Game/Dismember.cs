using System.Collections.Generic;
using Extinction.Characters;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// When a turtle is caught it bursts into its parts (head, shell, body, arms; characters have no legs),
    /// which bounce around as physics bits and shrink away after a few seconds.
    /// With blood on (<see cref="Gore.Enabled"/>, the default) it sprays pixel blood, leaves splats and the
    /// pieces drip as they fly; with blood off it's the old cartoon pop: a puff of pixel dust, no blood.
    /// </summary>
    public static class Dismember
    {
        // Which renderers (by object name) make up each part.
        static readonly (string part, string[] names)[] Parts =
        {
            ("Head", new[] { "Head" }),
            ("Shell", new[] { "Shell", "ShellUnderside" }),
            ("Body", new[] { "Torso", "BellyPlate", "Tail" }),
            ("LeftArm", new[] { "LeftArm", "LeftFlipper" }),
            ("RightArm", new[] { "RightArm", "RightFlipper" }),
        };

        /// <summary>Pops the avatar apart and hides the original. Returns the parts root.</summary>
        public static GameObject Pop(TurtleAvatar avatar, Vector3 hitFrom, float lifetime = 4f)
        {
            if (avatar == null) return null;
            avatar.UpdateLimbs();
            var root = new GameObject("PoppedTurtle");
            Vector3 centre = avatar.body != null ? avatar.body.position : avatar.transform.position;

            var all = avatar.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var (part, names) in Parts)
            {
                var renderers = new List<MeshRenderer>();
                foreach (var r in all)
                    if (BelongsTo(r.transform, avatar.transform, names))
                        renderers.Add(r);
                if (renderers.Count == 0) continue;
                MakePiece(root.transform, part, renderers, centre, hitFrom);
            }

            // Cosmetics worn on the body (scarves, sails...) fly off as their own piece.
            var worn = new List<MeshRenderer>();
            foreach (var r in all)
                if (BelongsToPrefix(r.transform, avatar.transform, "Cosmetic_") && !BelongsTo(r.transform, avatar.transform, new[] { "Head" }))
                    worn.Add(r);
            if (worn.Count > 0) MakePiece(root.transform, "Cosmetic", worn, centre, hitFrom);

            if (Gore.Enabled)
            {
                Gore.Burst(centre, centre - hitFrom, 18);
                Gore.SplatAt(centre, 0.7f);
                Puff(centre, 5); // a little dust still, so the hit reads from far away
                foreach (Transform piece in root.transform) piece.gameObject.AddComponent<BloodTrail>();
            }
            else Puff(centre, 16);
            Sfx.Play(Sfx.Pop, centre, 1f, Random.Range(0.9f, 1.15f));
            avatar.gameObject.SetActive(false);
            root.AddComponent<ShrinkAway>().delay = lifetime;
            return root;
        }

        /// <summary>
        /// One limb (a ripped flipper and its arm) flies off as its own physics piece, dripping blood if
        /// blood is on, and shrinks away after a few seconds. The original stays (the caller hides it).
        /// </summary>
        public static GameObject FlyOff(Transform limb, Transform arm, Vector3 hitFrom, float lifetime = 4f)
        {
            if (limb == null) return null;
            var renderers = new List<MeshRenderer>(limb.GetComponentsInChildren<MeshRenderer>());
            if (arm != null) renderers.AddRange(arm.GetComponentsInChildren<MeshRenderer>());
            renderers.RemoveAll(r => r == null || !r.enabled);
            if (renderers.Count == 0) return null;
            var root = new GameObject("RippedLimb");
            MakePiece(root.transform, "Limb", renderers, limb.position, hitFrom);
            foreach (Transform piece in root.transform)
            {
                if (Gore.Enabled) piece.gameObject.AddComponent<BloodTrail>().duration = 2f;
                var rb = piece.GetComponent<Rigidbody>();
                if (rb != null) rb.linearVelocity *= 0.7f;
            }
            root.AddComponent<ShrinkAway>().delay = lifetime;
            return root;
        }

        static bool BelongsTo(Transform t, Transform stop, string[] names)
        {
            for (var p = t; p != null && p != stop; p = p.parent)
                foreach (var n in names)
                    if (p.name == n) return true;
            return false;
        }

        static bool BelongsToPrefix(Transform t, Transform stop, string prefix)
        {
            for (var p = t; p != null && p != stop; p = p.parent)
                if (p.name.StartsWith(prefix)) return true;
            return false;
        }

        static void MakePiece(Transform parent, string name, List<MeshRenderer> renderers, Vector3 centre, Vector3 hitFrom)
        {
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);

            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.transform.position = b.center;
            piece.layer = 0;
            foreach (var r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var copy = new GameObject(r.name);
                copy.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                copy.transform.localScale = r.transform.lossyScale;
                copy.transform.SetParent(piece.transform, true);
                copy.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                copy.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }

            var col = piece.AddComponent<BoxCollider>();
            col.size = Vector3.Max(b.size * 0.8f, Vector3.one * 0.06f);
            var rb = piece.AddComponent<Rigidbody>();
            rb.mass = 0.3f;
            rb.linearDamping = 0.2f;
            rb.angularDamping = 0.3f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Vector3 away = (b.center - centre);
            Vector3 fromHit = centre - hitFrom;
            fromHit.y = 0f;
            Vector3 dir = (away.normalized * 1.2f + fromHit.normalized * 0.6f + Vector3.up * 1.4f).normalized;
            rb.linearVelocity = dir * Random.Range(3f, 5.5f);
            rb.angularVelocity = Random.insideUnitSphere * 12f;
        }

        /// <summary>A puff of little pixel cubes.</summary>
        public static void Puff(Vector3 at, int count)
        {
            var art = GameArt.Instance;
            var mesh = CubeMesh();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Dust");
                go.transform.position = at + Random.insideUnitSphere * 0.2f;
                go.transform.localScale = Vector3.one * Random.Range(0.06f, 0.12f);
                go.transform.rotation = Random.rotation;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                if (art != null && art.dust != null) r.sharedMaterial = art.dust;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var d = go.AddComponent<DustBit>();
                d.velocity = (Random.insideUnitSphere + Vector3.up * 0.8f) * Random.Range(1.2f, 2.6f);
            }
        }

        static Mesh _cube;
        /// <summary>Unity's cube mesh (for dust and blood bits).</summary>
        public static Mesh CubeMesh()
        {
            if (_cube != null) return _cube;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(tmp);
            else Object.DestroyImmediate(tmp); // editor previews (screenshots)
            return _cube;
        }
    }

    /// <summary>A flying body part (or ripped flipper) drips a few blood drops for its first second.</summary>
    public class BloodTrail : MonoBehaviour
    {
        public float duration = 1.2f;
        float _age, _next;

        void Update()
        {
            _age += Time.deltaTime;
            if (_age > duration) { Destroy(this); return; }
            if (Time.time < _next) return;
            _next = Time.time + 0.12f;
            Gore.Burst(transform.position, Vector3.down, 1);
        }
    }

    /// <summary>A bit of dust that drifts, slows and shrinks away.</summary>
    public class DustBit : MonoBehaviour
    {
        public Vector3 velocity;
        public float life = 0.9f;
        float _age;
        Vector3 _scale;

        void Start() => _scale = transform.localScale;

        void Update()
        {
            _age += Time.deltaTime;
            velocity *= Mathf.Exp(-Time.deltaTime * 3f);
            velocity += Vector3.up * (0.6f * Time.deltaTime);
            transform.position += velocity * Time.deltaTime;
            transform.localScale = _scale * Mathf.Clamp01(1f - _age / life);
            if (_age >= life) Destroy(gameObject);
        }
    }

    /// <summary>Waits, then shrinks the object to nothing with a little dust and removes it.</summary>
    public class ShrinkAway : MonoBehaviour
    {
        public float delay = 4f;
        public float duration = 0.6f;
        float _t;

        void Update()
        {
            _t += Time.deltaTime;
            if (_t < delay) return;
            float k = Mathf.Clamp01(1f - (_t - delay) / duration);
            foreach (Transform child in transform)
                child.localScale = Vector3.one * k;
            if (k <= 0f)
            {
                foreach (Transform child in transform)
                    Dismember.Puff(child.position, 3);
                Destroy(gameObject);
            }
        }
    }
}
