using UnityEngine;

namespace Extinction.Visuals
{
    /// <summary>
    /// Makes a torch or lantern light (and its flame) waver like fire: the light's brightness and the
    /// flame's height wobble on smooth noise. Each one is out of step with the others (random seed).
    /// Cheap: one Perlin lookup per frame, no shadows.
    /// </summary>
    public class Flicker : MonoBehaviour
    {
        public Light target;
        [Tooltip("Optional: the flame mesh, which stretches and shrinks with the light.")]
        public Transform flame;
        [Range(0f, 1f)] public float amount = 0.3f;
        public float speed = 7f;

        float _base, _seed;
        Vector3 _flameScale;

        void Start()
        {
            if (target == null) target = GetComponentInChildren<Light>();
            _base = target != null ? target.intensity : 1f;
            if (flame != null) _flameScale = flame.localScale;
            _seed = Random.value * 100f;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * speed) * 2f - 1f;           // -1..1, smooth
            float spike = Mathf.PerlinNoise(_seed + 7f, Time.time * speed * 3f) - 0.5f; // a little crackle
            float k = 1f + (n * 0.75f + spike * 0.5f) * amount;
            if (target != null) target.intensity = _base * k;
            if (flame != null) flame.localScale = new Vector3(_flameScale.x * (2f - k) * 0.5f + _flameScale.x * 0.5f, _flameScale.y * k, _flameScale.z);
        }
    }
}
