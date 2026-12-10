using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// The lobby antenna's signal: thin glowing rings that grow out from the tip and fade, one every
    /// <see cref="every"/> seconds, with the bulb blinking as each one leaves. Three rings exist at most.
    /// </summary>
    public class SignalRings : MonoBehaviour
    {
        public float every = 1.4f, life = 2.6f, grow = 3.2f;
        readonly Transform[] _rings = new Transform[3];
        readonly float[] _born = new float[3];
        Light _light;
        float _next;
        int _cursor;

        void Start()
        {
            _light = GetComponent<Light>();
            var mesh = RingMesh();
            var mat = Look.Glow(new Color(0.9f, 0.3f, 0.22f));
            for (int i = 0; i < _rings.Length; i++)
            {
                var go = new GameObject("Ring");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                _rings[i] = go.transform;
            }
        }

        static Mesh RingMesh()
        {
            // A flat band (outer radius 1, 0.06 thick) facing up, seen from both sides.
            var mb = new MeshBuilder { Grit = 0f };
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                float a0 = i / (float)n * Mathf.PI * 2f, a1 = (i + 1) / (float)n * Mathf.PI * 2f;
                Vector3 o0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), o1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 i0 = o0 * 0.94f, i1 = o1 * 0.94f;
                mb.Quad(o0, i0, i1, o1);
                mb.Quad(o0, o1, i1, i0);
            }
            return mb.ToMesh("SignalRing");
        }

        void Update()
        {
            if (Time.time >= _next)
            {
                _next = Time.time + every;
                _born[_cursor] = Time.time;
                _rings[_cursor].gameObject.SetActive(true);
                _cursor = (_cursor + 1) % _rings.Length;
            }
            for (int i = 0; i < _rings.Length; i++)
            {
                if (!_rings[i].gameObject.activeSelf) continue;
                float t = (Time.time - _born[i]) / life;
                if (t >= 1f) { _rings[i].gameObject.SetActive(false); continue; }
                // Grows and tilts a little as it goes; thins out (shrinks in y does nothing to a flat ring, so fade by size).
                _rings[i].localScale = Vector3.one * Mathf.Lerp(0.1f, grow, t);
                _rings[i].localRotation = Quaternion.Euler(12f * Mathf.Sin(t * 3f + i), 0f, 8f);
            }
            if (_light != null) _light.intensity = 0.6f + 1.4f * Mathf.Clamp01(1f - (Time.time - (_next - every)) * 3f);
        }
    }
}
