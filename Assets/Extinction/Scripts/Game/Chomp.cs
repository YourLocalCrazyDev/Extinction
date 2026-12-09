using Extinction.Characters;
using Extinction.Online;
using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Game
{
    /// <summary>
    /// Eating a severed part: hold it to your mouth and it's gone with a chomp. Everyone sees the eater's
    /// head snap shut three times and hears a wet crunch, with a puff (and a few drops of blood if blood is on).
    /// The local eater also feels it in both hands. Online, the eater's NetPlayer bumps a counter so others
    /// play the same thing (NetPlayer.ChompChanged).
    /// </summary>
    public static class Chomp
    {
        /// <summary>Plays the chomp. <paramref name="local"/>: I'm the eater (haptics, tell the others).</summary>
        public static void Play(TurtleAvatar eater, Vector3 mouth, bool local)
        {
            Sfx.Play(Sfx.Chomp, mouth, 0.9f, Random.Range(0.9f, 1.1f));
            Dismember.Puff(mouth, 7);
            if (Gore.Enabled) Gore.Burst(mouth, Vector3.down, 5);
            if (eater != null && eater.head != null)
            {
                var anim = eater.head.GetComponent<ChompAnim>();
                if (anim == null) anim = eater.head.gameObject.AddComponent<ChompAnim>();
                anim.Begin();
            }
            if (!local) return;
            Feedback.HitStop(0.04f);
            Feedback.Shake(0.02f, 0.15f);
            Feedback.Rumble(XRNode.LeftHand, 0.6f, 0.15f);
            Feedback.Rumble(XRNode.RightHand, 0.6f, 0.15f);
            if (OnlinePlay.InMatch) OnlinePlay.Service.ReportChomp();
        }
    }

    /// <summary>
    /// The head's chomp: three quick squash-and-snap bites over half a second, then back to normal.
    /// Only the scale changes (the avatar drives the head's position and rotation every frame).
    /// </summary>
    public class ChompAnim : MonoBehaviour
    {
        const float Duration = 0.5f;
        const int Bites = 3;
        Vector3 _base;
        float _t = -1f;

        public void Begin()
        {
            if (_t < 0f) _base = transform.localScale; // don't take a mid-bite scale as the rest pose
            _t = 0f;
        }

        void LateUpdate()
        {
            if (_t < 0f) return;
            _t += Time.deltaTime;
            if (_t >= Duration)
            {
                transform.localScale = _base;
                _t = -1f;
                return;
            }
            // Each bite: squash down (mouth shuts) fast, spring back a little wider.
            float phase = (_t / Duration) * Bites % 1f;
            float bite = phase < 0.35f ? Mathf.Sin(phase / 0.35f * Mathf.PI) : -0.35f * Mathf.Sin((phase - 0.35f) / 0.65f * Mathf.PI);
            transform.localScale = new Vector3(_base.x * (1f + bite * 0.12f), _base.y * (1f - bite * 0.22f), _base.z * (1f + bite * 0.06f));
        }
    }
}
