using UnityEngine;

namespace Extinction.Visuals
{
    /// <summary>Gentle floating motion for fireflies and other little ambient things.</summary>
    public class Bobber : MonoBehaviour
    {
        public float height = 0.12f;
        public float drift = 0.15f;
        public float speed = 0.8f;

        Vector3 _home;
        float _phase;

        void Start()
        {
            _home = transform.localPosition;
            _phase = Random.value * 100f;
        }

        void Update()
        {
            float t = Time.time * speed + _phase;
            transform.localPosition = _home + new Vector3(
                Mathf.Sin(t * 0.7f) * drift,
                Mathf.Sin(t * 1.3f) * height,
                Mathf.Cos(t * 0.5f) * drift);
        }
    }
}
