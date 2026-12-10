using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Blood, stylized: chunky dark-red pixel cubes that fly, fall and leave flat splats that fade.
    /// With blood switched off (the lobby computer's BLOOD key, <see cref="Settings.Blood"/>) every burst is a puff
    /// of grey dust instead. Cheap for Quest: few droplets, no lights, at most <see cref="MaxSplats"/> splats.
    /// </summary>
    public static class Gore
    {
        const int MaxSplats = 40;
        static readonly Queue<GameObject> Splats = new Queue<GameObject>();
        static Mesh _cube;
        static Material _blood, _dust;

        static Mesh Cube => _cube != null ? _cube : (_cube = new MeshBuilder { Grit = 0f }.Box(Vector3.one).ToMesh("Bit"));
        static Material BloodMat => _blood != null ? _blood : (_blood = Look.Glow(Look.Blood * 0.35f));
        static Material DustMat => _dust != null ? _dust : (_dust = Look.Get(Look.Surface.Earth));

        /// <summary>A burst of droplets from a point, mostly along a direction (or a dust puff with blood off).</summary>
        public static void Burst(Vector3 at, Vector3 direction, int count)
        {
            bool blood = Settings.Blood;
            Vector3 dir = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject(blood ? "Blood" : "Dust");
                go.transform.position = at + Random.insideUnitSphere * 0.06f;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * Random.Range(0.03f, 0.07f);
                go.AddComponent<MeshFilter>().sharedMesh = Cube;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = blood ? BloodMat : DustMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var bit = go.AddComponent<Bit>();
                bit.velocity = (dir * 1.6f + Random.insideUnitSphere + Vector3.up * 0.9f) * Random.Range(1.4f, 3.4f);
                bit.splat = blood;
                if (!blood) { bit.velocity *= 0.4f; bit.floaty = true; }
            }
        }

        /// <summary>A flat blood splat on whatever's under a point (nothing with blood off).</summary>
        public static void SplatBelow(Vector3 at, float size)
        {
            if (!Settings.Blood) return;
            if (Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var hit, 3f, GameInfo.SolidMask, QueryTriggerInteraction.Ignore))
                Splat(hit.point, hit.normal, size);
        }

        public static void Splat(Vector3 point, Vector3 normal, float size)
        {
            var go = new GameObject("Splat");
            go.transform.SetPositionAndRotation(point + normal * 0.01f, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            // A blob of a few flat squares: pixel blood.
            var mb = new MeshBuilder { Grit = 0.25f }.Paint(Look.Blood * 0.7f);
            for (int i = 0; i < 5; i++)
            {
                var off = new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f)) * size;
                float s = Random.Range(0.3f, 0.6f) * size;
                mb.At(off).Quad(new Vector3(-s, 0f, -s), new Vector3(-s, 0f, s), new Vector3(s, 0f, s), new Vector3(s, 0f, -s));
            }
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("Splat");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = BloodMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<Fade>();
            Splats.Enqueue(go);
            while (Splats.Count > MaxSplats) { var old = Splats.Dequeue(); if (old != null) Object.Destroy(old); }
        }

        /// <summary>A droplet (or dust mote): flies, falls, and on landing leaves a little splat.</summary>
        class Bit : MonoBehaviour
        {
            public Vector3 velocity;
            public bool splat, floaty;
            float _age;

            void Update()
            {
                _age += Time.deltaTime;
                velocity += Physics.gravity * (floaty ? 0.05f : 1f) * Time.deltaTime;
                if (floaty) velocity *= Mathf.Exp(-3f * Time.deltaTime);
                Vector3 step = velocity * Time.deltaTime;
                if (!floaty && Physics.Raycast(transform.position, step.normalized, out var hit, step.magnitude + 0.02f, GameInfo.SolidMask, QueryTriggerInteraction.Ignore))
                {
                    if (splat && Random.value < 0.35f) Splat(hit.point, hit.normal, 0.08f);
                    Destroy(gameObject);
                    return;
                }
                transform.position += step;
                if (_age > (floaty ? 0.9f : 2.5f)) Destroy(gameObject);
                if (floaty) transform.localScale *= 1f - Time.deltaTime;
            }
        }

        /// <summary>A splat stays a few seconds, then shrinks away.</summary>
        class Fade : MonoBehaviour
        {
            float _t;
            Vector3 _scale;
            void Start() => _scale = transform.localScale;
            void Update()
            {
                _t += Time.deltaTime;
                if (_t > 6f) transform.localScale = _scale * Mathf.Clamp01(1f - (_t - 6f) / 1.5f);
                if (_t > 7.5f) Destroy(gameObject);
            }
        }
    }
}
