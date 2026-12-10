using System;
using System.Collections.Generic;
using UnityEngine;

namespace Extinction.Audio
{
    /// <summary>
    /// Every sound effect. Each has a name; if <c>Resources/Audio/&lt;name&gt;</c> exists (or takes
    /// <c>&lt;name&gt;_1</c>, <c>_2</c>... picked at random) that recording plays, otherwise a sound made in code,
    /// so nothing is ever silent. CC0 recordings are credited in docs/AUDIO_CREDITS.md.
    /// World sounds get a slight random pitch, a natural logarithmic falloff and the place's reverb.
    /// </summary>
    public static class Sfx
    {
        public const string Thud = "thud", Crunch = "crunch", Rip = "rip", Chomp = "chomp", Pop = "pop", Screech = "screech",
            Horn = "horn", Beep = "beep", Click = "click", Wind = "wind", Whoosh = "whoosh", Grunt = "grunt", Cackle = "cackle", Thunder = "thunder";

        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip[]> Clips = new Dictionary<string, AudioClip[]>();

        /// <summary>The clip for a sound name (a random take if there are several recordings).</summary>
        public static AudioClip Get(string name)
        {
            if (!Clips.TryGetValue(name, out var takes))
            {
                var list = new List<AudioClip>();
                var one = Resources.Load<AudioClip>("Audio/" + name);
                if (one != null) list.Add(one);
                for (int i = 1; i <= 8; i++)
                {
                    var take = Resources.Load<AudioClip>($"Audio/{name}_{i}");
                    if (take == null) break;
                    list.Add(take);
                }
                if (list.Count == 0) list.Add(Synth(name));
                Clips[name] = takes = list.ToArray();
            }
            return takes[UnityEngine.Random.Range(0, takes.Length)];
        }

        /// <summary>Plays a sound at a point in the world (or flat, in your ears, with no position).</summary>
        public static AudioSource Play(string name, Vector3? at = null, float volume = 1f, float pitch = 1f)
        {
            var clip = Get(name);
            if (clip == null) return null;
            var go = new GameObject("Sfx " + name);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            if (at.HasValue)
            {
                go.transform.position = at.Value;
                pitch *= UnityEngine.Random.Range(0.93f, 1.07f);
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 1.2f;
                src.maxDistance = 35f;
                src.dopplerLevel = 0f;
                src.reverbZoneMix = 1.1f;
            }
            src.pitch = pitch;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
            return src;
        }

        // ------------------------------------------------------------------ sounds made in code

        static float Noise() => UnityEngine.Random.value * 2f - 1f;

        static AudioClip Synth(string name)
        {
            switch (name)
            {
                case Thud: return Make(name, 0.1f, t => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(170f, 80f, t * 10f) * t) * 0.7f + Noise() * 0.4f) * Mathf.Exp(-t * 40f));
                case Crunch: return Make(name, 0.35f, t => Noise() * Mathf.Exp(-t * 16f) + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 55f, t * 3f) * t) * Mathf.Exp(-t * 9f) * 0.7f);
                case Rip:
                {
                    float lp = 0f; // a tearing, wet rasp
                    return Make(name, 0.45f, t => { lp += (Noise() - lp) * 0.3f; return lp * (0.6f + 0.4f * Mathf.Sin(t * 180f)) * Mathf.Min(1f, t * 40f) * Mathf.Exp(-t * 5f) * 1.6f; });
                }
                case Chomp: return Make(name, 0.5f, t => { float l = t % (0.5f / 3f); return Noise() * Mathf.Exp(-l * 30f) + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 90f, l * 6f) * t) * Mathf.Exp(-l * 22f) * 0.6f; });
                case Pop: return Make(name, 0.3f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(300f, 900f, t / 0.3f) * t) * Mathf.Exp(-t * 12f) * 0.7f);
                case Screech: return Make(name, 0.9f, t => (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (1700f + Mathf.Sin(t * 35f) * 240f - t * 500f) * t)) * 0.3f + Noise() * 0.45f) * Mathf.Min(1f, t * 20f) * Mathf.Exp(-t * 2.5f));
                case Horn: return Make(name, 1.4f, t => ((2f * Mathf.Repeat(t * 110f, 1f) - 1f) + (2f * Mathf.Repeat(t * 111.3f, 1f) - 1f)) * 0.25f * Mathf.Min(1f, t * 6f) * Mathf.Min(1f, (1.4f - t) * 4f));
                case Beep: return Make(name, 0.12f, t => Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.4f * Mathf.Min(1f, (0.12f - t) * 30f));
                case Click: return Make(name, 0.05f, t => Noise() * Mathf.Exp(-t * 120f) * 0.7f);
                case Wind:
                {
                    float lp = 0f; // a long rising howl of filtered noise (falling down a shaft)
                    return Make(name, 3f, t => { lp += (Noise() - lp) * Mathf.Lerp(0.02f, 0.12f, t / 3f); return lp * 4f * Mathf.Min(1f, t * 2f) * (0.7f + 0.3f * Mathf.Sin(t * 5f)); });
                }
                case Whoosh:
                {
                    float lp = 0f;
                    return Make(name, 0.6f, t => { lp += (Noise() - lp) * 0.08f; return lp * 3f * Mathf.Sin(t / 0.6f * Mathf.PI); });
                }
                case Thunder:
                {
                    float lp = 0f; // a deep rumble that swells and rolls away
                    return Make(name, 3.2f, t => { lp += (Noise() - lp) * 0.03f; return lp * 9f * Mathf.Min(1f, t * 3f) * Mathf.Exp(-t * 1.1f) * (0.8f + 0.2f * Mathf.Sin(t * 9f)); });
                }
                case Grunt: return Make(name, 0.25f, t => (2f * Mathf.Repeat((240f + 140f * Mathf.Sin(t / 0.25f * Mathf.PI)) * t, 1f) - 1f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 700f * t)) * 0.4f * Mathf.Min(1f, t * 60f) * Mathf.Min(1f, (0.25f - t) * 16f));
                case Cackle: return Make(name, 0.55f, t => Noise() * (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 36f * t)) * 0.5f + 0.5f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 7f * t)) * 0.8f * Mathf.Exp(-t * 2.8f));
                default: return Make(name, 0.08f, t => Noise() * Mathf.Exp(-t * 60f) * 0.4f);
            }
        }

        static AudioClip Make(string name, float seconds, Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
