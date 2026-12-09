using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// The game's look: procedurally painted pixel textures (32x32, Point filtered, no mipmaps),
    /// toon materials, the pixel sky, the post-processing profile and URP quality settings.
    /// Everything here is generated, so it can be regenerated or retuned from code.
    /// </summary>
    public static class StyleKit
    {
        public const string ArtFolder = "Assets/Extinction/Art";
        public const string TextureFolder = ArtFolder + "/Textures";
        public const string MaterialFolder = ArtFolder + "/Materials";
        const int Size = 32;

        // Gritty pass: a hazy, washed-out sky and dusty, heavier light (was a bright postcard blue and peach).
        public static readonly Color SkyTop = new Color(0.30f, 0.38f, 0.48f);
        public static readonly Color SkyMid = new Color(0.52f, 0.57f, 0.62f);
        public static readonly Color SkyHorizon = new Color(0.74f, 0.64f, 0.53f);
        public static readonly Color FogColor = new Color(0.62f, 0.57f, 0.50f);
        public static readonly Color SunColor = new Color(0.92f, 0.80f, 0.64f);

        public static Material Sand, WetSand, Rock, Wood, Driftwood, Bark, Leaf, Grass, Water, Rope,
            SignPaint, CrtCase, CrtScreen, Keycap, KeyAction, KeyDanger, KeyMode, Metal, AntennaBall, RedLight, Backdrop, MushroomCap, MushroomStem, LanternGlow, Firefly, Pebble,
            Sky;

        public static Material TurtleSkin, TurtleSkinPlain, TurtleBelly, TurtleShellUnder, TurtleEye, TurtlePupil, TurtleMouth, TurtleTongue,
            EggShell, NestWall, Root;
        public static Material[] TurtleShells;

        // The bird, game-mode bits and the maps.
        public static Material BirdFeather, BirdSkin, BirdBeak, BirdEye, BirdTalon, Dust, Ghost, EggGlow,
            JungleFloor, Ruin, Moss, Burrow, Seaweed, Foam, Canopy;

        // Cosmetics (vertex coloured), the tunnels map and the map vote boards.
        public static Material Cosmetic, CosmeticShiny, TunnelEarth, LightShaft, SkyHole;

        // The dark maps: torch flames, fossil bone landmarks, iron for lantern cages and wall spikes.
        public static Material Flame, FossilBone, Iron;

        public static readonly (string name, Color color)[] ShellPalette =
        {
            ("Sand", new Color(0.62f, 0.53f, 0.40f)), // muted, dirty earth tones (gritty pass)
            ("Moss", new Color(0.40f, 0.46f, 0.31f)),
            ("Coral", new Color(0.60f, 0.38f, 0.31f)),
            ("Sky", new Color(0.38f, 0.46f, 0.50f)),
        };

        static Shader _toon;

        [MenuItem("Extinction/Rebuild Look (textures, materials, post FX)")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(TextureFolder);
            Directory.CreateDirectory(MaterialFolder);
            _toon = Shader.Find("Extinction/Toon");
            if (_toon == null)
                throw new InvalidOperationException("Extinction/Toon shader not found (did it fail to compile?).");

            BuildTextures();
            BuildMaterials();
            ConfigureUrp();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ textures

        static Texture2D _sandTex, _rockTex, _woodTex, _driftTex, _barkTex, _leafTex, _grassTex, _waterTex,
            _ropeTex, _skinTex, _signTex, _capTex, _eggTex, _wallTex, _featherTex, _jungleTex, _ruinTex, _mossTex;
        static Texture2D[] _shellTex;

        static void BuildTextures()
        {
            _sandTex = Paint("Sand", 11, SandPixel);
            _rockTex = Paint("Rock", 12, RockPixel);
            _woodTex = Paint("WoodPlanks", 13, WoodPixel);
            _driftTex = Paint("Driftwood", 14, DriftPixel);
            _barkTex = Paint("PalmBark", 15, BarkPixel);
            _leafTex = Paint("Leaf", 16, LeafPixel);
            _grassTex = Paint("Grass", 17, GrassPixel);
            _waterTex = Paint("Water", 18, WaterPixel);
            _ropeTex = Paint("Rope", 19, RopePixel);
            _skinTex = Paint("TurtleSkin", 20, SkinPixel);
            _signTex = Paint("SignBoard", 21, SignPixel);
            _capTex = Paint("MushroomCap", 22, CapPixel);
            _eggTex = Paint("EggShell", 23, EggPixel);
            _wallTex = Paint("PackedSand", 24, WallPixel);
            _featherTex = Paint("Feathers", 25, FeatherPixel);
            _jungleTex = Paint("JungleFloor", 26, JunglePixel);
            _ruinTex = Paint("RuinStone", 27, RuinPixel);
            _mossTex = Paint("Moss", 28, MossPixel);

            _shellTex = new Texture2D[ShellPalette.Length];
            for (int i = 0; i < ShellPalette.Length; i++)
            {
                Color c = ShellPalette[i].color;
                _shellTex[i] = Paint("Shell_" + ShellPalette[i].name, 30 + i, (x, y, r) => ShellPixel(x, y, r, c));
            }
        }

        static Texture2D Paint(string name, int seed, Func<int, int, Random, Color> pixel)
        {
            var rng = new Random(seed);
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                tex.SetPixel(x, y, pixel(x, y, rng));
            tex.Apply();

            string path = $"{TextureFolder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Ragged feathers in any colours (the unlockable birds): the same streaky strands, gaps, torn tips
        /// and glints as the vulture's, in its own palette, with blotchy grime so nothing looks freshly washed.
        /// </summary>
        public static Texture2D FeatherTexture(string name, int seed, Color dark, Color light, Color tipColor, Color glint)
        {
            Color gap = dark * 0.6f; gap.a = 1f;
            return Paint(name, seed, (x, y, r) =>
            {
                int strand = (x + (int)(Noise(x, y, 0.2f, 8f) * 3f)) / 3;
                Color c = Color.Lerp(dark, light, Noise(strand * 5, y, 0.09f, 4f));
                if ((x + (int)(Noise(x, y, 0.3f, 2f) * 4f)) % 3 == 0) c = gap;
                if ((y + strand * 7) % 10 == 0) c = tipColor;
                if (r.NextDouble() < 0.05) c = glint;
                if (Noise(x, y, 0.05f, 11f) > 0.72f) c = Color.Lerp(c, dark * 0.5f, 0.5f);
                c.a = 1f;
                return c;
            });
        }

        static float Noise(int x, int y, float scale, float seed) =>
            Mathf.PerlinNoise(x * scale + seed, y * scale + seed * 1.7f);

        static Color Pick(Color[] palette, float t) =>
            palette[Mathf.Clamp(Mathf.FloorToInt(t * palette.Length), 0, palette.Length - 1)];

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        static Color SandPixel(int x, int y, Random r)
        {
            Color[] pal = { Hex("#d9b77e"), Hex("#e6c690"), Hex("#efd3a0"), Hex("#f5dfb2") };
            Color c = Pick(pal, Noise(x, y, 0.18f, 3.1f) * 0.9f + (float)r.NextDouble() * 0.2f);
            double s = r.NextDouble();
            if (s < 0.05) c = Hex("#b8935f");
            else if (s < 0.08) c = Hex("#fff1d2");
            return c;
        }

        static Color RockPixel(int x, int y, Random r)
        {
            Color[] pal = { Hex("#6f625a"), Hex("#85766a"), Hex("#9a8a7b"), Hex("#ad9d8b") };
            float strata = (y + Noise(x, y, 0.15f, 7f) * 6f) / 5f;
            float band = Mathf.Repeat(strata, 1f);
            Color c = Pick(pal, Mathf.Repeat(Mathf.Floor(strata) * 0.37f, 1f));
            if (band < 0.14f) c = Color.Lerp(c, Hex("#5a4e47"), 0.6f);
            if (r.NextDouble() < 0.05) c = Color.Lerp(c, Color.white, 0.25f);
            return c;
        }

        static Color WoodPixel(int x, int y, Random r)
        {
            int plank = x / 8;
            Color[] pal = { Hex("#9a6a43"), Hex("#a8774c"), Hex("#8d5f3b"), Hex("#b3845a") };
            Color c = pal[plank % pal.Length];
            if (x % 8 == 0) return Hex("#5c3b22");
            float grain = Mathf.Sin((y + plank * 13) * 0.9f + Noise(x, y, 0.3f, plank) * 4f);
            if (grain > 0.85f) c = Color.Lerp(c, Hex("#6e4729"), 0.5f);
            if ((y + plank * 11) % 29 == 0 && x % 8 == 4) c = Hex("#4a2f1b"); // nail
            return c;
        }

        static Color DriftPixel(int x, int y, Random r)
        {
            Color[] pal = { Hex("#a49480"), Hex("#b8a891"), Hex("#c9baa2"), Hex("#d8cbb3") };
            float streak = Noise(x, y * 4, 0.12f, 5f);
            Color c = Pick(pal, streak);
            if (r.NextDouble() < 0.04) c = Hex("#8a7a66");
            return c;
        }

        static Color BarkPixel(int x, int y, Random r)
        {
            Color c = Color.Lerp(Hex("#8a6a48"), Hex("#a4825a"), Noise(x, y, 0.25f, 2f));
            if (y % 6 == 0 || (y % 6 == 1 && (x + y) % 3 == 0)) c = Hex("#6a4e33");
            if (r.NextDouble() < 0.05) c = Hex("#c19b6c");
            return c;
        }

        static Color LeafPixel(int x, int y, Random r)
        {
            float t = y / (float)Size;
            Color c = Color.Lerp(Hex("#3f8f4a"), Hex("#8fd16a"), t);
            if (Mathf.Abs(x - Size / 2) <= 0) c = Hex("#c8ef9a");
            else if ((x + y / 3) % 5 == 0) c = Color.Lerp(c, Hex("#2f6e3a"), 0.4f);
            return c;
        }

        static Color GrassPixel(int x, int y, Random r)
        {
            Color c = Color.Lerp(Hex("#5aa04d"), Hex("#9ad46b"), y / (float)Size);
            if (r.NextDouble() < 0.08) c = Hex("#c3ea8e");
            return c;
        }

        static Color WaterPixel(int x, int y, Random r)
        {
            Color c = Color.Lerp(Hex("#3c9cc4"), Hex("#57b9d8"), Noise(x, y, 0.2f, 9f));
            if (r.NextDouble() < 0.03) c = Hex("#dff7ff");
            return c;
        }

        static Color RopePixel(int x, int y, Random r) =>
            ((x + y) % 4 < 2) ? Hex("#c8a66d") : Hex("#a88650");

        static Color SkinPixel(int x, int y, Random r)
        {
            // Muted, natural olive greens with a few scaly spots.
            Color c = Color.Lerp(Hex("#7f9a5c"), Hex("#93ad6b"), Noise(x, y, 0.2f, 4f));
            if ((x * 3 + y * 5) % 13 == 0) c = Hex("#6c8650");
            else if (r.NextDouble() < 0.06) c = Hex("#a7bd7e");
            return c;
        }

        static Color EggPixel(int x, int y, Random r)
        {
            // Cream shell with soft speckles.
            Color c = Color.Lerp(Hex("#f3ead6"), Hex("#fbf5e8"), Noise(x, y, 0.15f, 6f));
            double s = r.NextDouble();
            if (s < 0.035) c = Hex("#c9b08c");
            else if (s < 0.06) c = Hex("#dfcfb2");
            return c;
        }

        static Color WallPixel(int x, int y, Random r)
        {
            // Packed sand: soft blotches, a few faint layer lines and grit (the big strata come from vertex colours).
            Color[] pal = { Hex("#d6b48a"), Hex("#dcbc93"), Hex("#e3c59d"), Hex("#cfab80") };
            Color c = Pick(pal, Noise(x, y, 0.16f, 2f) * 0.85f + (float)r.NextDouble() * 0.15f);
            float layer = y + Noise(x, y, 0.12f, 6f) * 3f;
            if (Mathf.Repeat(layer, 11f) < 1f) c = Color.Lerp(c, Hex("#b48b62"), 0.45f);
            double s = r.NextDouble();
            if (s < 0.05) c = Hex("#f0dcb8");
            else if (s < 0.085) c = Hex("#a98261");
            return c;
        }

        static Color SignPixel(int x, int y, Random r)
        {
            Color c = Color.Lerp(Hex("#d9b07a"), Hex("#e8c590"), Noise(x, y * 3, 0.15f, 1f));
            if (y % 11 == 0) c = Hex("#a87b4b");
            if (r.NextDouble() < 0.04) c = Hex("#c79a63");
            return c;
        }

        static Color CapPixel(int x, int y, Random r)
        {
            Color c = Hex("#ffffff");
            int cx = (x * 7 + y * 3) % 11, cy = (y * 5 + x) % 9;
            if (cx < 2 && cy < 2) c = Hex("#fff6d6");
            return c;
        }

        static Color FeatherPixel(int x, int y, Random r)
        {
            // Ragged near-black feathers: long downward streaks, a few torn lighter edges and oily blue glints.
            int strand = (x + (int)(Noise(x, y, 0.2f, 8f) * 3f)) / 3;
            float shade = Noise(strand * 5, y, 0.09f, 4f);
            Color c = Color.Lerp(Hex("#0d0d12"), Hex("#1c1d26"), shade);
            if ((x + (int)(Noise(x, y, 0.3f, 2f) * 4f)) % 3 == 0) c = Hex("#08080b"); // gaps between strands
            int tip = (y + strand * 7) % 10;
            if (tip == 0) c = Hex("#2b2c38"); // ragged feather tips
            double s = r.NextDouble();
            if (s < 0.05) c = Hex("#25395a");
            else if (s < 0.07) c = Hex("#3b5582");
            return c;
        }

        static Color JunglePixel(int x, int y, Random r)
        {
            // Dark loamy earth with leaf litter.
            Color[] pal = { Hex("#5b4630"), Hex("#6a5236"), Hex("#735a3c"), Hex("#4f3d2a") };
            Color c = Pick(pal, Noise(x, y, 0.2f, 5f) * 0.85f + (float)r.NextDouble() * 0.15f);
            double s = r.NextDouble();
            if (s < 0.06) c = Hex("#7b8a3e");
            else if (s < 0.1) c = Hex("#9a7a45");
            return c;
        }

        static Color RuinPixel(int x, int y, Random r)
        {
            // Old carved stone blocks: offset rows with dark mortar.
            int row = y / 8;
            int bx = (x + (row % 2) * 6) % 12;
            Color[] pal = { Hex("#8d8a7c"), Hex("#9b9787"), Hex("#a7a391"), Hex("#858173") };
            Color c = pal[(row * 3 + (x + (row % 2) * 6) / 12) % pal.Length];
            if (y % 8 == 0 || bx == 0) c = Hex("#5d5a50");
            else if (r.NextDouble() < 0.07) c = Color.Lerp(c, Hex("#6f8a4a"), 0.5f);
            return c;
        }

        static Color MossPixel(int x, int y, Random r)
        {
            Color c = Color.Lerp(Hex("#4f7d35"), Hex("#77a548"), Noise(x, y, 0.25f, 12f));
            if (r.NextDouble() < 0.07) c = Hex("#9cc760");
            return c;
        }

        // Shell plates: a small tiling Voronoi pattern with darker seams.

        static Color ShellPixel(int x, int y, Random r, Color baseColor)
        {
            // Clean base colour with a soft speckle; the shell mesh paints the horizontal plate bands.
            Color c = baseColor * (0.96f + 0.06f * Noise(x, y, 0.25f, 3f));
            double s = r.NextDouble();
            if (s < 0.04) c = Color.Lerp(c, Color.white, 0.18f);
            else if (s < 0.07) c *= 0.93f;
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------------ materials

        static void BuildMaterials()
        {
            // Every textured material projects its pixel texture at a fixed real-world density
            // (density = texture tiles per metre; 32 px textures, so 0.5 = 16 px per metre).
            // Static world props use World mapping; moving things (turtles) use Object mapping.
            Sand = Toon("Sand", _sandTex, Color.white, vertexColor: true, rim: 0.12f, density: 0.5f);
            WetSand = Toon("WetSand", _sandTex, new Color(0.78f, 0.70f, 0.62f), vertexColor: true, gloss: 0.25f, density: 0.5f);
            Rock = Toon("Rock", _rockTex, Color.white, vertexColor: true, rim: 0.22f, density: 0.5f);
            Wood = Toon("Wood", _woodTex, Color.white, rim: 0.15f, density: 1f);
            Driftwood = Toon("Driftwood", _driftTex, Color.white, vertexColor: true, rim: 0.2f, density: 1f);
            Bark = Toon("PalmBark", _barkTex, Color.white, vertexColor: true, rim: 0.15f, density: 1f);
            Leaf = Toon("Leaf", _leafTex, Color.white, vertexColor: true, rim: 0.35f, shade: new Color(0.35f, 0.55f, 0.75f), density: 1.5f);
            Grass = Toon("Grass", _grassTex, Color.white, vertexColor: true, rim: 0.3f, density: 2f);
            Water = Toon("Water", _waterTex, Color.white, gloss: 0.9f, rim: 0.45f, rimColor: new Color(0.85f, 0.97f, 1f), density: 0.25f);
            Rope = Toon("Rope", _ropeTex, Color.white, density: 4f);
            SignPaint = Toon("SignBoard", _signTex, Color.white, rim: 0.15f, density: 1f);
            CrtCase = Toon("CrtCase", null, new Color(0.93f, 0.89f, 0.80f), rim: 0.25f, gloss: 0.3f);
            CrtScreen = Toon("CrtScreen", null, new Color(0.05f, 0.12f, 0.09f), gloss: 0.8f, emission: new Color(0.10f, 0.45f, 0.28f));
            Keycap = Toon("Keycap", null, new Color(0.80f, 0.75f, 0.66f), rim: 0.2f);
            KeyAction = Toon("KeyAction", null, new Color(0.55f, 0.85f, 0.55f), rim: 0.25f);
            KeyDanger = Toon("KeyDanger", null, new Color(1f, 0.55f, 0.50f), rim: 0.25f);
            KeyMode = Toon("KeyMode", null, new Color(0.60f, 0.78f, 1f), rim: 0.25f);
            Metal = Toon("AntennaMetal", null, new Color(0.62f, 0.66f, 0.72f), rim: 0.35f, gloss: 0.5f, rimColor: new Color(1f, 0.95f, 0.85f));
            AntennaBall = Toon("AntennaBall", null, new Color(1f, 0.9f, 0.6f), emission: new Color(1.6f, 1.1f, 0.4f), gloss: 0.6f);
            RedLight = Toon("RedLight", null, new Color(1f, 0.2f, 0.15f), emission: new Color(3f, 0.25f, 0.15f));
            MushroomCap = Toon("MushroomCap", _capTex, new Color(0.55f, 0.85f, 1f), emission: new Color(0.25f, 0.75f, 1.1f), mapping: Mapping.Object, density: 8f);
            MushroomStem = Toon("MushroomStem", null, new Color(0.95f, 0.92f, 0.85f), emission: new Color(0.12f, 0.22f, 0.28f));
            LanternGlow = Toon("LanternGlow", null, new Color(1f, 0.85f, 0.55f), emission: new Color(2.2f, 1.4f, 0.55f));
            Firefly = Toon("Firefly", null, new Color(1f, 0.95f, 0.6f), emission: new Color(2.5f, 2.1f, 0.7f));
            // A hot orange flame (emissive, so it glows even where its light doesn't reach).
            Flame = Toon("Flame", null, new Color(1f, 0.55f, 0.2f), emission: new Color(3.2f, 1.3f, 0.3f));
            // Old yellowed bone for the giant fossil landmarks, and dark pitted iron.
            FossilBone = Toon("FossilBone", _rockTex, new Color(0.78f, 0.72f, 0.6f), rim: 0.2f, mapping: Mapping.Object, density: 2f);
            Iron = Toon("Iron", _rockTex, new Color(0.22f, 0.2f, 0.19f), gloss: 0.3f, density: 2f);
            Pebble = Toon("Pebble", null, Color.white, vertexColor: true, rim: 0.3f, gloss: 0.35f);
            Backdrop = Toon("Backdrop", null, new Color(0.93f, 0.90f, 0.86f), rim: 0f);

            TurtleSkin = Toon("TurtleSkin", _skinTex, Color.white, rim: 0.3f, rimColor: new Color(1f, 0.95f, 0.8f), mapping: Mapping.Object, density: 5f);
            // A weathered olive (was a bright cartoon green), the same everywhere so stretchy limbs match the head and body.
            TurtleSkinPlain = Toon("TurtleSkinPlain", null, Hex("#5b6646"), rim: 0.3f, rimColor: new Color(1f, 0.95f, 0.8f));
            // A dirty, scuffed pale khaki plate (no glow any more).
            TurtleBelly = Toon("TurtleBelly", null, new Color(0.62f, 0.60f, 0.47f), rim: 0.15f);
            TurtleShellUnder = Toon("TurtleShellUnder", null, new Color(0.30f, 0.27f, 0.20f), rim: 0f);
            // Slightly cool white with a touch of glow, so the warm sun and sand bounce do not turn it peach.
            TurtleEye = Toon("TurtleEyeWhite", null, new Color(0.9f, 0.95f, 1f), rim: 0f, gloss: 0.4f,
                emission: new Color(0.16f, 0.17f, 0.19f), shade: new Color(0.8f, 0.85f, 1f));
            TurtlePupil = Toon("TurtlePupil", null, new Color(0.07f, 0.06f, 0.06f), gloss: 0f, rim: 0f); // plain dot, no shine
            TurtleMouth = Toon("TurtleMouth", null, new Color(0.25f, 0.10f, 0.10f), rim: 0f);
            TurtleTongue = Toon("TurtleTongue", null, new Color(0.95f, 0.50f, 0.52f), gloss: 0.4f, rim: 0.1f);
            EggShell = Toon("EggShell", _eggTex, Color.white, rim: 0.25f, gloss: 0.15f, density: 0.5f);
            NestWall = Toon("NestWall", _wallTex, Color.white, vertexColor: true, rim: 0.1f, density: 0.35f);
            Root = Toon("Root", _barkTex, new Color(0.72f, 0.58f, 0.48f), vertexColor: true, rim: 0.15f, density: 1.5f);

            // The bird: near-black ragged feathers with a faint oily blue sheen, bone-pale beak and talons,
            // small pale glowing eyes.
            BirdFeather = Toon("BirdFeather", _featherTex, Color.white, vertexColor: true, rim: 0.55f, rimColor: new Color(0.35f, 0.5f, 0.95f), gloss: 0.45f,
                shade: new Color(0.45f, 0.45f, 0.7f), mapping: Mapping.Object, density: 1.4f);
            BirdSkin = Toon("BirdSkin", null, new Color(0.13f, 0.12f, 0.15f), rim: 0.35f, rimColor: new Color(0.4f, 0.5f, 0.9f), gloss: 0.3f);
            // Bone-pale and a little cool, with a faint glow so the warm sun doesn't turn it orange.
            BirdBeak = Toon("BirdBeak", null, new Color(0.82f, 0.82f, 0.78f), rim: 0.15f, gloss: 0.35f, shade: new Color(0.55f, 0.58f, 0.7f),
                emission: new Color(0.12f, 0.12f, 0.13f));
            BirdEye = Toon("BirdEye", null, new Color(0.95f, 0.97f, 0.88f), rim: 0f, emission: new Color(3.2f, 3.4f, 2.6f));
            // Scaly grey bony fingers (vertex colours make the claw tips pale).
            BirdTalon = Toon("BirdTalon", null, new Color(0.7f, 0.72f, 0.78f), vertexColor: true, rim: 0.2f, gloss: 0.4f,
                shade: new Color(0.45f, 0.45f, 0.6f), emission: new Color(0.03f, 0.03f, 0.04f));
            Dust = Toon("Dust", null, new Color(1f, 0.95f, 0.85f), rim: 0f, emission: new Color(0.35f, 0.33f, 0.3f));
            Ghost = GhostMaterial();
            EggGlow = Toon("EggGlow", _eggTex, Color.white, rim: 0.5f, rimColor: new Color(1f, 0.95f, 0.6f), gloss: 0.3f,
                emission: new Color(0.35f, 0.3f, 0.12f), mapping: Mapping.Object, density: 3f);
            JungleFloor = Toon("JungleFloor", _jungleTex, Color.white, vertexColor: true, rim: 0.1f, density: 0.5f);
            Ruin = Toon("RuinStone", _ruinTex, Color.white, vertexColor: true, rim: 0.2f, density: 0.5f);
            Moss = Toon("Moss", _mossTex, Color.white, vertexColor: true, rim: 0.3f, density: 1f);
            Burrow = Toon("Burrow", null, new Color(0.18f, 0.12f, 0.08f), rim: 0f);
            Seaweed = Toon("SeaweedLeaf", _leafTex, new Color(0.55f, 0.8f, 0.55f), vertexColor: true, rim: 0.3f, density: 2f);
            Canopy = Toon("Canopy", _mossTex, new Color(0.85f, 1f, 0.8f), vertexColor: true, rim: 0.35f, shade: new Color(0.35f, 0.55f, 0.75f), density: 0.6f);
            Cosmetic = Toon("Cosmetic", null, Color.white, vertexColor: true, rim: 0.3f, gloss: 0.2f);
            CosmeticShiny = Toon("CosmeticShiny", null, Color.white, vertexColor: true, rim: 0.35f, gloss: 0.7f, rimColor: new Color(1f, 0.97f, 0.9f));
            // Packed earth and sand inside the nest tunnels: the packed-sand texture, darker, vertex coloured for damp/roots.
            TunnelEarth = Toon("TunnelEarth", _wallTex, new Color(0.78f, 0.66f, 0.54f), vertexColor: true, rim: 0.12f, density: 0.45f,
                shade: new Color(0.42f, 0.32f, 0.45f));
            LightShaft = GlowMaterial("LightShaft", new Color(1f, 0.93f, 0.7f, 0.16f));
            SkyHole = Toon("SkyHole", null, new Color(0.85f, 0.93f, 1f), rim: 0f, emission: new Color(2.2f, 2.4f, 2.6f));
            Foam = Toon("Foam", null, new Color(0.96f, 0.98f, 1f), rim: 0f, emission: new Color(0.25f, 0.27f, 0.3f));

            TurtleShells = new Material[ShellPalette.Length];
            for (int i = 0; i < ShellPalette.Length; i++)
                TurtleShells[i] = Toon("TurtleShell_" + ShellPalette[i].name, _shellTex[i], Color.white, vertexColor: true, rim: 0.4f, gloss: 0.35f,
                    mapping: Mapping.Object, density: 2.2f);

            Sky = MakeSkyMaterial();
        }

        public enum Mapping { MeshUV = 0, World = 1, Object = 2 }

        /// <summary>Texture tiles per metre for every triplanar material: 32 px textures, so 32 px per metre.</summary>
        public const float TexelDensity = 1f;
        /// <summary>The one shadow tint every material shares: a dark, cool, dusty grey-violet.</summary>
        static readonly Color ShadowTint = new Color(0.42f, 0.40f, 0.48f);

        public static Material Toon(string name, Texture2D tex, Color color, bool vertexColor = false, float rim = 0.25f,
            Color? rimColor = null, float gloss = 0f, Color? emission = null, Color? shade = null,
            Mapping mapping = Mapping.World, float density = 1f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(_toon);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = _toon;
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetFloat("_Tri", (float)mapping);
            // One texel density for everything (the cohesive look): every 32 px texture covers the same
            // real-world size, so a pixel on a pebble is the same size as a pixel on a cliff. The per-material
            // density argument is kept for reference but no longer used.
            mat.SetFloat("_TriDensity", TexelDensity);
            foreach (var kw in new[] { "_TRI_MESHUV", "_TRI_WORLD", "_TRI_OBJECT" })
                mat.DisableKeyword(kw);
            mat.EnableKeyword(mapping == Mapping.World ? "_TRI_WORLD" : mapping == Mapping.Object ? "_TRI_OBJECT" : "_TRI_MESHUV");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_UseVertexColor", vertexColor ? 1f : 0f);
            // Shared shading for every material: only a slight rim light (in a dusty warm grey), less shine,
            // and one cool, dark, desaturated shadow tint, so everything sits in the same light.
            mat.SetFloat("_RimStrength", Mathf.Min(rim * 0.55f, 0.25f));
            mat.SetColor("_RimColor", Color.Lerp(rimColor ?? new Color(1f, 0.88f, 0.72f), new Color(0.78f, 0.72f, 0.64f), 0.5f));
            mat.SetFloat("_Gloss", gloss * 0.6f);
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            mat.SetColor("_ShadeColor", Color.Lerp(shade ?? ShadowTint, ShadowTint, 0.7f));
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Soft see-through glow (light shafts): URP Unlit, transparent, additive-ish.</summary>
        static Material GlowMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f); // additive
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f); // both sides
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>See-through pale blue for ghosts (URP Unlit, transparent, so it works on Quest).</summary>
        static Material GhostMaterial()
        {
            string path = $"{MaterialFolder}/Ghost.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", new Color(0.75f, 0.9f, 1f, 0.38f));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material MakeSkyMaterial()
        {
            string path = $"{MaterialFolder}/PixelSky.mat";
            var shader = Shader.Find("Extinction/PixelSky");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_TopColor", SkyTop);
            mat.SetColor("_MidColor", SkyMid);
            mat.SetColor("_HorizonColor", SkyHorizon);
            mat.SetColor("_SunColor", SunColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ post FX + URP

        public static VolumeProfile BuildPostProfile()
        {
            string path = ArtFolder + "/LobbyPostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = Add<Bloom>(profile);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.78f));

            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var grade = Add<ColorAdjustments>(profile);
            // Moody grade: a little darker, harder contrast, colours drained towards earth tones.
            grade.postExposure.Override(-0.2f);
            grade.contrast.Override(18f);
            grade.saturation.Override(-22f);
            grade.colorFilter.Override(new Color(0.95f, 0.91f, 0.84f));

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.08f, 0.05f, 0.04f));

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        static void ConfigureUrp()
        {
            for (int i = 0; i < QualitySettings.count; i++)
            {
                if (QualitySettings.GetRenderPipelineAssetAt(i) is not UniversalRenderPipelineAsset asset)
                    continue;
                var so = new SerializedObject(asset);
                SetBool(so, "m_SoftShadowsSupported", true);
                SetFloat(so, "m_ShadowDistance", 40f);
                SetInt(so, "m_MSAA", 4);
                SetFloat(so, "m_RenderScale", 1f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        static void SetBool(SerializedObject so, string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }
        static void SetInt(SerializedObject so, string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
        static void SetFloat(SerializedObject so, string name, float v) { var p = so.FindProperty(name); if (p != null) p.floatValue = v; }
    }
}
