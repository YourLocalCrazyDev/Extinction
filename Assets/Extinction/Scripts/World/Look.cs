using System.Collections.Generic;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// The game's one look: every surface uses one of a few materials made here, each a 32 px pixel texture
    /// (drawn in code, point-filtered, never smoothed) tinted by the mesh's vertex colours.
    /// Gritty, not cute: muted earth tones, grime and speckle in every texture, dark shading.
    /// Materials use our own <c>Extinction/Gritty</c> shader: vertex colour, banded light from the sun and every
    /// torch, fog, shadows, and grit (murky, desaturated shadows). One shader keeps everything cohesive.
    /// </summary>
    public static class Look
    {
        // ------------------------------------------------------------------ palette (dark, earthy, grim)
        public static readonly Color Bone = Hex(0xD8CCB0);
        public static readonly Color Ash = Hex(0x6B645C);
        public static readonly Color Soot = Hex(0x2A2522);
        public static readonly Color Pitch = Hex(0x110E0C);
        public static readonly Color Clay = Hex(0x7A5A44);
        public static readonly Color Mud = Hex(0x4A3A2E);
        public static readonly Color Sand = Hex(0x9C8667);
        public static readonly Color Moss = Hex(0x4C5A34);
        public static readonly Color DeepMoss = Hex(0x2C3620);
        public static readonly Color Olive = Hex(0x6E7148);     // turtle skin
        public static readonly Color ShellBrown = Hex(0x5A4630);
        public static readonly Color Blood = Hex(0x6E1410);
        public static readonly Color DriedBlood = Hex(0x3E0E0B);
        public static readonly Color Ember = Hex(0xF2A04A);
        public static readonly Color Feather = Hex(0x1C1A1D);   // the bird: near-black with a cold sheen
        public static readonly Color Beak = Hex(0xB8AC8E);

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        // ------------------------------------------------------------------ materials

        /// <summary>The kinds of surface (each its own pixel texture).</summary>
        public enum Surface { Earth, Rock, Bark, Leaf, Skin, Shell, Feather, Bone, Metal, Cloth, Water, Glow }

        static readonly Dictionary<Surface, Material> Cache = new Dictionary<Surface, Material>();
        static readonly Dictionary<Color, Material> GlowCache = new Dictionary<Color, Material>();

        /// <summary>The shared material for a surface kind.</summary>
        public static Material Get(Surface s)
        {
            if (Cache.TryGetValue(s, out var m) && m != null) return m;
            // Wet, shiny and hard things get more rim light.
            m = Make(s.ToString(), Texture(s), s == Surface.Water ? 0.4f : s == Surface.Metal || s == Surface.Shell || s == Surface.Feather ? 0.25f : 0.1f);
            Cache[s] = m;
            return m;
        }

        /// <summary>A material that glows (flames, lantern glass, mushroom caps, eyes) in a colour.</summary>
        public static Material Glow(Color c)
        {
            if (GlowCache.TryGetValue(c, out var m) && m != null) return m;
            m = Make("Glow", Texture(Surface.Glow), 0f);
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", c * 2.2f);
            GlowCache[c] = m;
            return m;
        }

        /// <summary>Our own shader (Shaders/Gritty.shader); it's in Always Included Shaders so builds keep it.</summary>
        static Shader _shader;
        static Shader Shader => _shader != null ? _shader : (_shader = Shader.Find("Extinction/Gritty") ?? Shader.Find("Universal Render Pipeline/Simple Lit"));

        static Material Make(string name, Texture2D tex, float rim)
        {
            var m = new Material(Shader) { name = "Ext " + name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Rim", rim);
            return m;
        }

        // ------------------------------------------------------------------ pixel textures (drawn in code)

        static readonly Dictionary<Surface, Texture2D> Textures = new Dictionary<Surface, Texture2D>();

        /// <summary>
        /// A 32 px greyscale-ish texture with the surface's pattern and grime; the vertex colour gives the hue.
        /// The same random seed per surface, so it looks the same every run.
        /// </summary>
        public static Texture2D Texture(Surface s)
        {
            if (Textures.TryGetValue(s, out var t) && t != null) return t;
            const int N = 32;
            t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Px " + s };
            var rng = new System.Random((int)s * 7919 + 13);
            float R() => (float)rng.NextDouble();
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float v = 0.82f + (R() - 0.5f) * 0.14f; // base speckle
                    switch (s)
                    {
                        case Surface.Earth: if (R() < 0.08f) v -= 0.25f; if (R() < 0.04f) v += 0.15f; break;           // grit and pebbles
                        case Surface.Rock: v += (Mathf.PerlinNoise(x * 0.25f, y * 0.25f) - 0.5f) * 0.35f; if ((x * 7 + y * 3) % 23 == 0) v -= 0.35f; break; // cracks
                        case Surface.Bark: v += ((x % 5 == 0) ? -0.3f : 0f) + (R() < 0.1f ? -0.15f : 0f); break;       // vertical grooves
                        case Surface.Leaf: v += ((x + y) % 6 == 0 ? -0.25f : 0f) + (R() - 0.5f) * 0.2f; break;          // veins
                        case Surface.Skin: v += (R() < 0.12f ? -0.18f : 0f) + ((x / 4 + y / 4) % 2 == 0 ? 0.04f : -0.04f); break; // scaly
                        case Surface.Shell: v += (x % 8 == 0 || y % 8 == 0 ? -0.4f : 0f) + (R() < 0.15f ? -0.15f : 0f); break; // plates and scratches
                        case Surface.Feather: v += ((y + x / 3) % 4 == 0 ? -0.3f : 0f) + (R() - 0.5f) * 0.1f; break;    // barbs
                        case Surface.Bone: v += (R() < 0.05f ? -0.3f : 0f) + (Mathf.PerlinNoise(x * 0.4f, y * 0.1f) - 0.5f) * 0.2f; break;
                        case Surface.Metal: v += (R() < 0.15f ? -0.3f : 0f) - 0.1f; break;                               // pitted
                        case Surface.Cloth: v += ((x + y) % 2 == 0 ? 0.05f : -0.05f); break;
                        case Surface.Water: v += Mathf.Sin(x * 0.6f + y * 0.2f) * 0.08f; break;
                        case Surface.Glow: v = 0.9f + (R() - 0.5f) * 0.15f; break;
                    }
                    // Grime: darker blotches everywhere (the gritty look), a little less on glowing things.
                    if (s != Surface.Glow) v -= Mathf.Max(0f, Mathf.PerlinNoise(x * 0.18f + (int)s, y * 0.18f) - 0.55f) * 0.9f;
                    v = Mathf.Clamp01(v);
                    px[y * N + x] = new Color(v, v, v, 1f);
                }
            t.SetPixels(px);
            t.Apply(false, true);
            Textures[s] = t;
            return t;
        }
    }
}
