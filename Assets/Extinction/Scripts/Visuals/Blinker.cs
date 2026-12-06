using UnityEngine;

namespace Extinction.Visuals
{
    /// <summary>Blinks a renderer and an optional light on and off (antenna warning light).</summary>
    public class Blinker : MonoBehaviour
    {
        public Renderer target;
        public Light glow;
        public float period = 1.2f;
        [Range(0f, 1f)] public float onFraction = 0.35f;

        void Update()
        {
            bool on = Mathf.Repeat(Time.time, period) < period * onFraction;
            if (target != null) target.enabled = on;
            if (glow != null) glow.enabled = on;
        }
    }
}
