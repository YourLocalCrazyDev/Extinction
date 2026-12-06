using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Little sounds made in code (no audio files needed): a squeaky pop, a bird screech,
    /// a foghorn, countdown beeps and a win jingle.
    /// </summary>
    public static class Sfx
    {
        const int Rate = 22050;
        static AudioClip _pop, _screech, _horn, _beep, _go, _jingle, _pickup;

        public static AudioClip Pop => _pop ??= Make("Pop", 0.35f, t =>
        {
            float f = Mathf.Lerp(520f, 1500f, Mathf.Sqrt(t / 0.35f));
            return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 11f) * 0.8f
                   + (Random.value - 0.5f) * Mathf.Exp(-t * 40f) * 0.6f;
        });

        public static AudioClip Screech => _screech ??= Make("Screech", 0.9f, t =>
        {
            float f = 1900f + Mathf.Sin(t * 38f) * 260f - t * 600f;
            float s = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.35f + (Random.value - 0.5f) * 0.45f;
            return s * Mathf.Min(1f, t * 20f) * Mathf.Exp(-t * 2.4f);
        });

        public static AudioClip Horn => _horn ??= Make("Horn", 1.4f, t =>
        {
            float saw = 2f * Mathf.Repeat(t * 146f, 1f) - 1f;
            float saw2 = 2f * Mathf.Repeat(t * 147.5f, 1f) - 1f;
            return (saw + saw2) * 0.25f * Mathf.Min(1f, t * 8f) * Mathf.Min(1f, (1.4f - t) * 5f);
        });

        public static AudioClip Beep => _beep ??= Make("Beep", 0.15f, t => Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.5f * Mathf.Min(1f, (0.15f - t) * 30f));
        public static AudioClip Go => _go ??= Make("Go", 0.4f, t => Mathf.Sin(2f * Mathf.PI * 990f * t) * 0.55f * Mathf.Min(1f, (0.4f - t) * 10f));
        public static AudioClip Pickup => _pickup ??= Make("Pickup", 0.2f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(700f, 1200f, t / 0.2f) * t) * 0.4f * Mathf.Exp(-t * 8f));

        public static AudioClip Jingle => _jingle ??= Make("Jingle", 1.0f, t =>
        {
            float[] notes = { 523f, 659f, 784f, 1046f };
            int i = Mathf.Min(3, (int)(t / 0.2f));
            float local = t - i * 0.2f;
            return Mathf.Sin(2f * Mathf.PI * notes[i] * t) * 0.4f * Mathf.Exp(-local * 6f);
        });

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
                data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Plays a clip in 3D at a point (or flat in 2D when position is null).</summary>
        public static void Play(AudioClip clip, Vector3? position = null, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            var go = new GameObject("Sfx_" + clip.name);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            if (position.HasValue)
            {
                go.transform.position = position.Value;
                src.spatialBlend = 1f;
                src.minDistance = 2f;
                src.maxDistance = 40f;
            }
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }
    }
}
