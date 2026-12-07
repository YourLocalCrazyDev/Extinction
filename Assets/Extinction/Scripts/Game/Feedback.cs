using System.Collections;
using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Game
{
    /// <summary>
    /// Game feel in one place: controller rumble (haptics) and the short "catch moment" (a split second of
    /// slow motion with a coloured flash) when a catch happens to or by you.
    /// Everything here is local to this player and safe to call in PC mode (no controllers = no rumble).
    /// </summary>
    public static class Feedback
    {
        // ---- haptic presets (amplitude 0-1, seconds), so the same event always feels the same
        public static void Touch(XRNode hand) => Rumble(hand, 0.25f, 0.035f);
        public static void Pickup() => RumbleBoth(0.5f, 0.08f);
        public static void Score() => RumbleBoth(0.3f, 0.06f);
        public static void Ability() => RumbleBoth(0.45f, 0.1f);
        public static void Caught() => RumbleBoth(1f, 0.35f);
        public static void MadeCatch() => RumbleBoth(0.85f, 0.15f);

        /// <summary>Rumbles one controller (does nothing without a headset).</summary>
        public static void Rumble(XRNode hand, float amplitude, float seconds)
        {
            var device = InputDevices.GetDeviceAtXRNode(hand);
            if (device.isValid) device.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), seconds);
        }

        public static void RumbleBoth(float amplitude, float seconds)
        {
            Rumble(XRNode.LeftHand, amplitude, seconds);
            Rumble(XRNode.RightHand, amplitude, seconds);
        }

        // ---- the catch moment

        /// <summary>How slow time goes at the moment of a catch, and for how long (real seconds).</summary>
        const float SlowScale = 0.2f, SlowHold = 0.12f, SlowEase = 0.22f;

        static CatchMomentRunner _runner;

        /// <summary>
        /// A catch involving the local player: a sharp sound, a rumble, a quick flash (coral when you were
        /// caught, sun-yellow when you caught someone) and about a third of a second of slow motion.
        /// </summary>
        public static void CatchMoment(bool iWasCaught, Vector3 at)
        {
            if (iWasCaught) Caught(); else MadeCatch();
            Sfx.Play(Sfx.Crunch, at, 1f, Random.Range(0.92f, 1.06f));
            if (_runner == null) _runner = new GameObject("CatchMoment").AddComponent<CatchMomentRunner>();
            _runner.Play(iWasCaught ? new Color(1f, 0.35f, 0.25f, 0.22f) : new Color(1f, 0.85f, 0.35f, 0.16f));
        }

        /// <summary>Runs the slow motion on unscaled time and puts time back to normal afterwards.</summary>
        class CatchMomentRunner : MonoBehaviour
        {
            SpriteRenderer _flash;
            Coroutine _running;

            public void Play(Color flash)
            {
                if (_running != null) StopCoroutine(_running);
                _running = StartCoroutine(Run(flash));
            }

            IEnumerator Run(Color flash)
            {
                ShowFlash(flash);
                Time.timeScale = SlowScale;
                yield return new WaitForSecondsRealtime(SlowHold);
                float t = 0f;
                while (t < SlowEase)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / SlowEase);
                    Time.timeScale = Mathf.Lerp(SlowScale, 1f, k * k);
                    if (_flash != null) { var c = flash; c.a *= 1f - k; _flash.color = c; }
                    yield return null;
                }
                Time.timeScale = 1f;
                if (_flash != null) _flash.enabled = false;
                _running = null;
            }

            /// <summary>A big see-through card just in front of the eyes (works the same in VR and PC mode).</summary>
            void ShowFlash(Color color)
            {
                var cam = Camera.main;
                if (cam == null) return;
                if (_flash == null)
                {
                    var tex = Texture2D.whiteTexture;
                    var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
                    _flash = new GameObject("CatchFlash").AddComponent<SpriteRenderer>();
                    _flash.sprite = sprite;
                    _flash.sortingOrder = 200;
                    if (UI.UiTheme.SpriteMaterial != null) _flash.sharedMaterial = UI.UiTheme.SpriteMaterial;
                }
                _flash.transform.SetParent(cam.transform, false);
                _flash.transform.localPosition = new Vector3(0f, 0f, 0.4f);
                _flash.transform.localRotation = Quaternion.identity;
                _flash.transform.localScale = new Vector3(3f, 3f, 1f);
                _flash.color = color;
                _flash.enabled = true;
            }

            void OnDestroy() { Time.timeScale = 1f; } // never leave the game in slow motion (scene change mid-moment)
        }
    }
}
