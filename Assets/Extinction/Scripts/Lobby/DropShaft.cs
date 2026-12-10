using System.Collections;
using Extinction.Audio;
using Extinction.Core;
using Extinction.Player;
using Extinction.UI;
using UnityEngine;

namespace Extinction.Lobby
{
    /// <summary>
    /// A mode hole in the lobby floor: a long vertical drop shaft. Step (or push yourself) into it and you fall:
    /// your hands can't grip, the wind howls louder as you drop past the dark walls, the view fades to black
    /// and you land in that mode's match (<see cref="Flow.StartMode"/>).
    /// </summary>
    public class DropShaft : MonoBehaviour
    {
        public GameMode mode;
        public float radius = 0.6f;
        bool _dropping;

        void Update()
        {
            var rig = PlayerRig.Local;
            if (_dropping || rig == null || Flow.Instance == null || Flow.Instance.Busy) return;
            Vector3 p = rig.Body.position, c = transform.position;
            Vector2 flat = new Vector2(p.x - c.x, p.z - c.z);
            // In the hole: over the opening and sinking below the rim.
            if (flat.sqrMagnitude < radius * radius && p.y < c.y - 0.15f) StartCoroutine(Drop(rig));
        }

        IEnumerator Drop(PlayerRig rig)
        {
            _dropping = true;
            Flow.Instance.Busy = true;
            rig.SetControl(false); // no gripping the walls, no walking: just falling
            var body = rig.Body;
            var c = transform.position;
            var wind = Sfx.Play(Sfx.Wind, null, 0.2f);
            float t = 0f;
            while (t < 2.2f)
            {
                t += Time.deltaTime;
                // Keep the faller in the middle of the shaft (no snagging on the walls), falling fast.
                Vector3 v = body.linearVelocity;
                Vector3 toMiddle = new Vector3(c.x - body.position.x, 0f, c.z - body.position.z);
                body.linearVelocity = new Vector3(toMiddle.x * 4f, Mathf.Min(v.y, -2f) - 9f * Time.deltaTime, toMiddle.z * 4f);
                if (wind != null) wind.volume = Mathf.Lerp(0.2f, 1f, t / 2.2f);
                if (t > 1.1f && t - Time.deltaTime <= 1.1f) StartCoroutine(ScreenFade.To(1f, 1f));
                yield return null;
            }
            _dropping = false;
            Flow.Instance.Busy = false;
            Flow.Instance.StartMode(mode);
        }
    }
}
