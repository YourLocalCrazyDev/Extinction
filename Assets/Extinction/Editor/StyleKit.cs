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

        public static readonly Color SkyTop = new Color(0.36f, 0.58f, 0.92f);
        public static readonly Color SkyMid = new Color(0.62f, 0.77f, 0.96f);
        public static readonly Color SkyHorizon = new Color(0.99f, 0.80f, 0.62f);
        public static readonly Color FogColor = new Color(0.96f, 0.82f, 0.68f);
        public static readonly Color SunColor = new Color(1f, 0.84f, 0.64f);

        public static Material Sand, WetSand, Rock, Wood, Driftwood, Bark, Leaf, Grass, Water, Rope,
            SignPaint, CrtCase, CrtScreen, Keycap, KeyAction, KeyDanger, KeyMode, Metal, AntennaBall, RedLight, Backdrop, MushroomCap, MushroomStem, LanternGlow, Firefly, Pebble,
            Sky;

        public static Material TurtleSkin, TurtleSkinPlain, TurtleBelly, TurtleShellUnder, TurtleEye, TurtlePupil, TurtleMouth, TurtleTongue,
            EggShell, NestWall, Root;
        public static Material[] TurtleShells;

        public static readonly (string name, Color color)[] ShellPalette =
        {
            ("Sand", new Color(0.86f, 0.72f, 0.50f)),
            ("Moss", new Color(0.55f, 0.66f, 0.40f)),
            ("Coral", new Color(0.90f, 0.55f, 0.45f)),
            ("Sky", new Color(0.52f, 0.70f, 0.82f)),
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
            _ropeTex, _skinTex, _signTex, _capTex, _eggTex, _wallTex;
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

        // Shell plates: a small tiling Voronoi pattern with darker seams.
        static Vector2[] _shellCells;

        static Color ShellPixel(int x, int y, Random r, Color baseColor)
        {
            if (_shellCells == null)
            {
                var cr = new Random(99);
                _shellCells = new Vector2[7];
                for (int i = 0; i < _shellCells.Length; i++)
                    _shellCells[i] = new Vector2((float)cr.NextDouble() * Size, (float)cr.NextDouble() * Size);
            }

            float best = float.MaxValue, second = float.MaxValue;
            int bestIndex = 0;
            for (int i = 0; i < _shellCells.Length; i++)
            for (int ox = -1; ox <= 1; ox++)
            for (int oy = -1; oy <= 1; oy++)
            {
                Vector2 p = _shellCells[i] + new Vector2(ox * Size, oy * Size);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                if (d < best) { second = best; best = d; bestIndex = i; }
                else if (d < second) second = d;
            }

            float shade = 0.92f + (bestIndex % 3) * 0.06f;
            Color c = baseColor * shade;
            c.a = 1f;
            if (second - best < 1.6f) c = Color.Lerp(baseColor, new Color(0.35f, 0.25f, 0.3f), 0.45f);
            else if (best < 2.5f) c = Color.Lerp(c, Color.white, 0.25f);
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
            Pebble = Toon("Pebble", null, Color.white, vertexColor: true, rim: 0.3f, gloss: 0.35f);
            Backdrop = Toon("Backdrop", null, new Color(0.93f, 0.90f, 0.86f), rim: 0f);

            TurtleSkin = Toon("TurtleSkin", _skinTex, Color.white, rim: 0.3f, rimColor: new Color(1f, 0.95f, 0.8f), mapping: Mapping.Object, density: 5f);
            TurtleSkinPlain = Toon("TurtleSkinPlain", null, new Color(0.62f, 0.68f, 0.36f), rim: 0.3f, rimColor: new Color(1f, 0.95f, 0.8f));
            TurtleBelly = Toon("TurtleBelly", null, new Color(0.97f, 0.93f, 0.76f), rim: 0.25f);
            TurtleShellUnder = Toon("TurtleShellUnder", null, new Color(0.30f, 0.27f, 0.20f), rim: 0f);
            TurtleEye = Toon("TurtleEyeWhite", null, new Color(1f, 1f, 0.98f), rim: 0f, gloss: 0.4f);
            TurtlePupil = Toon("TurtlePupil", null, new Color(0.07f, 0.06f, 0.06f), gloss: 0.8f, rim: 0f);
            TurtleMouth = Toon("TurtleMouth", null, new Color(0.25f, 0.10f, 0.10f), rim: 0f);
            TurtleTongue = Toon("TurtleTongue", null, new Color(0.95f, 0.50f, 0.52f), gloss: 0.4f, rim: 0.1f);
            EggShell = Toon("EggShell", _eggTex, Color.white, rim: 0.25f, gloss: 0.15f, density: 0.5f);
            NestWall = Toon("NestWall", _wallTex, Color.white, vertexColor: true, rim: 0.1f, density: 0.35f);
            Root = Toon("Root", _barkTex, new Color(0.72f, 0.58f, 0.48f), vertexColor: true, rim: 0.15f, density: 1.5f);

            TurtleShells = new Material[ShellPalette.Length];
            for (int i = 0; i < ShellPalette.Length; i++)
                TurtleShells[i] = Toon("TurtleShell_" + ShellPalette[i].name, _shellTex[i], Color.white, rim: 0.4f, gloss: 0.35f,
                    mapping: Mapping.Object, density: 2.2f);

            Sky = MakeSkyMaterial();
        }

        public enum Mapping { MeshUV = 0, World = 1, Object = 2 }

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
            mat.SetFloat("_TriDensity", density);
            foreach (var kw in new[] { "_TRI_MESHUV", "_TRI_WORLD", "_TRI_OBJECT" })
                mat.DisableKeyword(kw);
            mat.EnableKeyword(mapping == Mapping.World ? "_TRI_WORLD" : mapping == Mapping.Object ? "_TRI_OBJECT" : "_TRI_MESHUV");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_UseVertexColor", vertexColor ? 1f : 0f);
            mat.SetFloat("_RimStrength", rim);
            mat.SetColor("_RimColor", rimColor ?? new Color(1f, 0.88f, 0.72f));
            mat.SetFloat("_Gloss", gloss);
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            mat.SetColor("_ShadeColor", shade ?? new Color(0.62f, 0.55f, 0.85f));
            mat.enableInstancing = true;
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
            bloom.intensity.Override(0.45f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.78f));

            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var grade = Add<ColorAdjustments>(profile);
            grade.postExposure.Override(0.15f);
            grade.contrast.Override(8f);
            grade.saturation.Override(14f);
            grade.colorFilter.Override(new Color(1f, 0.96f, 0.90f));

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.25f, 0.12f, 0.08f));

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
