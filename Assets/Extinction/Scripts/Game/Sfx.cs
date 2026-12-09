using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// The game's sound effects. Each one is a real recording when one is in the project
    /// (Resources/Audio/&lt;name&gt;.wav/.ogg, e.g. Audio/thud; several takes as thud_1, thud_2... and one is
    /// picked at random each time), otherwise a little sound made in code so nothing is ever silent:
    /// a squeaky pop, a bird screech, a foghorn, countdown beeps, a win jingle, a soft thud when a hand
    /// touches a surface, a crunch for a catch, a hollow "thunk" for the shell tuck and a wet chomp.
    /// Recordings are CC0 (credits in docs/AUDIO_CREDITS.md).
    /// <para>Every 3D sound gets a slight random pitch (so repeats don't sound copy-pasted), a natural
    /// logarithmic falloff, and the scene's reverb (cave echo underground, see <see cref="AudioAmbience"/>).</para>
    /// </summary>
    public static class Sfx
    {
        const int Rate = 22050;
        static AudioClip _pop, _screech, _horn, _beep, _go, _jingle, _pickup, _thud, _crunch, _tuck, _chomp, _thunder, _barkTurtle, _barkBird;

        /// <summary>Hand meets a surface: a short, low, dull knock (quiet; plays a lot).</summary>
        public static AudioClip Thud => Pick("thud", ref _thud, () => Make("Thud", 0.09f, t =>
            (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 90f, t / 0.09f) * t) * 0.7f + (Random.value - 0.5f) * 0.5f) * Mathf.Exp(-t * 45f)));

        /// <summary>A catch: a sharp noisy snap with a low body under it.</summary>
        public static AudioClip Crunch => Pick("crunch", ref _crunch, () => Make("Crunch", 0.32f, t =>
        {
            float noise = (Random.value - 0.5f) * Mathf.Exp(-t * 18f) * 1.2f;
            float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 60f, t / 0.32f) * t) * Mathf.Exp(-t * 9f) * 0.8f;
            return noise + body;
        }));

        /// <summary>Distant thunder: a low rumble of filtered noise that swells and rolls away (the Beach storm).</summary>
        public static AudioClip Thunder => Pick("thunder", ref _thunder, () =>
        {
            float lp = 0f;
            return Make("Thunder", 3.2f, t =>
            {
                lp += ((Random.value - 0.5f) - lp) * 0.035f; // heavy low-pass: a deep rumble
                float env = Mathf.Min(1f, t * 3f) * Mathf.Exp(-t * 1.1f) * (0.8f + 0.2f * Mathf.Sin(t * 9f));
                return lp * 9f * env;
            });
        });

        /// <summary>
        /// A turtle's voice: a short throaty squawk that bends up then down (played higher when it's hurt).
        /// Made from a buzzy wave through a rough vowel, so it sounds like a creature rather than a beep.
        /// </summary>
        public static AudioClip TurtleBark => Pick("bark_turtle", ref _barkTurtle, () => Make("TurtleBark", 0.28f, t =>
        {
            float f = 260f + 180f * Mathf.Sin(t / 0.28f * Mathf.PI) + Mathf.Sin(t * 70f) * 15f;
            float buzz = 2f * Mathf.Repeat(f * t, 1f) - 1f;
            float vowel = Mathf.Sin(2f * Mathf.PI * 720f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1150f * t) * 0.3f; // an "aw"
            return buzz * (0.5f + 0.5f * vowel) * 0.45f * Mathf.Min(1f, t * 60f) * Mathf.Min(1f, (0.28f - t) * 18f);
        }));

        /// <summary>The bird's voice: a dry, rattling rasp with a cackle in it.</summary>
        public static AudioClip BirdBark => Pick("bark_bird", ref _barkBird, () => Make("BirdBark", 0.5f, t =>
        {
            float rattle = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 38f * t)) * 0.5f + 0.5f;       // 38 clicks a second
            float rasp = (Random.value - 0.5f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 900f * t));
            float cackle = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 7f * t);                   // ha-ha-ha
            return rasp * rattle * cackle * 0.8f * Mathf.Min(1f, t * 30f) * Mathf.Exp(-t * 3f);
        }));

        /// <summary>Eating a severed part: three wet, crunchy bites in quick succession.</summary>
        public static AudioClip Chomp => Pick("chomp", ref _chomp, () => Make("Chomp", 0.5f, t =>
        {
            float local = t % (0.5f / 3f);                       // time inside the current bite
            float crunch = (Random.value - 0.5f) * Mathf.Exp(-local * 30f) * 1.1f;
            float wet = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(220f, 90f, local * 6f) * t) * Mathf.Exp(-local * 22f) * 0.6f;
            return crunch + wet;
        }));

        /// <summary>Shell tuck: a hollow wooden "thunk" that bends down.</summary>
        public static AudioClip Tuck => Pick("tuck", ref _tuck, () => Make("Tuck", 0.22f, t =>
        {
            float f = Mathf.Lerp(420f, 160f, Mathf.Sqrt(t / 0.22f));
            return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * f * 2.7f * t)) * 0.45f * Mathf.Exp(-t * 16f);
        }));

        public static AudioClip Pop => Pick("pop", ref _pop, () => Make("Pop", 0.35f, t =>
        {
            float f = Mathf.Lerp(520f, 1500f, Mathf.Sqrt(t / 0.35f));
            return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 11f) * 0.8f
                   + (Random.value - 0.5f) * Mathf.Exp(-t * 40f) * 0.6f;
        }));

        public static AudioClip Screech => Pick("screech", ref _screech, () => Make("Screech", 0.9f, t =>
        {
            float f = 1900f + Mathf.Sin(t * 38f) * 260f - t * 600f;
            float s = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.35f + (Random.value - 0.5f) * 0.45f;
            return s * Mathf.Min(1f, t * 20f) * Mathf.Exp(-t * 2.4f);
        }));

        public static AudioClip Horn => Pick("horn", ref _horn, () => Make("Horn", 1.4f, t =>
        {
            float saw = 2f * Mathf.Repeat(t * 146f, 1f) - 1f;
            float saw2 = 2f * Mathf.Repeat(t * 147.5f, 1f) - 1f;
            return (saw + saw2) * 0.25f * Mathf.Min(1f, t * 8f) * Mathf.Min(1f, (1.4f - t) * 5f);
        }));

        public static AudioClip Beep => Pick("beep", ref _beep, () => Make("Beep", 0.15f, t => Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.5f * Mathf.Min(1f, (0.15f - t) * 30f)));
        public static AudioClip Go => Pick("go", ref _go, () => Make("Go", 0.4f, t => Mathf.Sin(2f * Mathf.PI * 990f * t) * 0.55f * Mathf.Min(1f, (0.4f - t) * 10f)));
        public static AudioClip Pickup => Pick("pickup", ref _pickup, () => Make("Pickup", 0.2f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(700f, 1200f, t / 0.2f) * t) * 0.4f * Mathf.Exp(-t * 8f)));

        public static AudioClip Jingle => Pick("jingle", ref _jingle, () => Make("Jingle", 1.0f, t =>
        {
            float[] notes = { 523f, 659f, 784f, 1046f };
            int i = Mathf.Min(3, (int)(t / 0.2f));
            float local = t - i * 0.2f;
            return Mathf.Sin(2f * Mathf.PI * notes[i] * t) * 0.4f * Mathf.Exp(-local * 6f);
        }));

        // ------------------------------------------------------------------ recordings first

        static readonly System.Collections.Generic.Dictionary<string, AudioClip[]> Takes = new System.Collections.Generic.Dictionary<string, AudioClip[]>();

        /// <summary>
        /// A recording of this sound if the project has one (a random take when there are several),
        /// otherwise the made-in-code version (built once and cached in <paramref name="synth"/>).
        /// </summary>
        static AudioClip Pick(string name, ref AudioClip synth, System.Func<AudioClip> make)
        {
            if (!Takes.TryGetValue(name, out var takes))
            {
                var list = new System.Collections.Generic.List<AudioClip>();
                var single = Resources.Load<AudioClip>("Audio/" + name);
                if (single != null) list.Add(single);
                for (int i = 1; i <= 8; i++)
                {
                    var take = Resources.Load<AudioClip>($"Audio/{name}_{i}");
                    if (take == null) break;
                    list.Add(take);
                }
                Takes[name] = takes = list.ToArray();
            }
            if (takes.Length > 0) return takes[Random.Range(0, takes.Length)];
            return synth ??= make();
        }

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
            if (position.HasValue)
            {
                // A touch of random pitch on world sounds, so repeats don't sound copy-pasted.
                pitch *= Random.Range(0.94f, 1.06f);
                go.transform.position = position.Value;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic; // loud close up, fading naturally with distance
                src.minDistance = 1.5f;
                src.maxDistance = 35f;
                src.dopplerLevel = 0f;
                src.spread = 40f;
                src.reverbZoneMix = 1.1f; // a little wetter than default, so caves sound like caves
            }
            src.pitch = pitch;
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }
    }
}
