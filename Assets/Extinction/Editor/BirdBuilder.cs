using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using Extinction.Game;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the birds. The default (the vulture) is a tall, thin, hunched thing covered in ragged
    /// near-black feathers with a faint oily blue sheen, a too-long neck, a small head with a long hooked
    /// pale beak and four small pale glowing eyes, and long gangly wing-arms ending in bony clawed fingers
    /// with a fringe of torn feathers. The unlockable birds (<see cref="BirdKind"/>) share that skeleton and
    /// differ in plumage, head, beak, eyes and a feature or two:
    /// <list type="bullet">
    /// <item>Frigatebird: slim, black with a green sheen, a very long thin hooked beak and a swollen red throat pouch.</item>
    /// <item>Shrike: compact, ash grey, a black bandit mask over red eyes, a short thick hook, thorns on the wrists.</item>
    /// <item>Owl: mottled brown, a big flat face disc with two huge amber eyes, ear tufts, a tiny hooked beak.</item>
    /// <item>Gull: grimy off-white with soot-dark wing tips, a long yellow beak with a red spot, small mean yellow eyes.</item>
    /// </list>
    /// NO LEGS on any of them (design rule for every character): a long ragged body that ends in hanging
    /// tattered feathers, so they drift along like a cloak. Same toon/pixel look as the turtle.
    /// They use the same TurtleAvatar rig (head, body, two hands, stretchy neck and arms), so the player
    /// rig, the AI and the PC mode drive them exactly like the turtle. Every variant has the same part
    /// names and layout, so the game can re-skin the scene's bird at runtime (BirdLook).
    /// Menu: Extinction/Build Bird. Output: Assets/Extinction/Art/Bird/BirdAvatar.prefab (the vulture, used in
    /// scenes and by the AI) and Assets/Extinction/Resources/Birds/Bird_&lt;Kind&gt;.prefab (all five, for BirdLook).
    /// </summary>
    public static class BirdBuilder
    {
        public const string Folder = StyleKit.ArtFolder + "/Bird";
        public const string PrefabPath = Folder + "/BirdAvatar.prefab";
        /// <summary>Where the per-bird prefabs go (Resources, so BirdLook can load them by kind).</summary>
        public const string VariantFolder = "Assets/Extinction/Resources/Birds";

        // Layout (metres, root = ground, +Z forward). About 2.4 m tall to the top of the head; the body
        // hangs under the head (no legs) with its feather hem about 0.3 m off the ground. The same for
        // every bird (only the meshes change), so a re-skin never moves the rig's anchors.
        public static readonly Vector3 BodyPos = new Vector3(0f, 1.3f, -0.06f);
        public static readonly Vector3 HeadPos = new Vector3(0f, 2.22f, 0.34f);
        static readonly Vector3 LeftHandPos = new Vector3(-0.6f, 0.98f, 0.16f);
        /// <summary>The vulture's head is scaled up by this: a big, top-heavy, creepy head.</summary>
        public const float HeadScale = 1.45f;

        static readonly Color FeatherBase = new Color(0.92f, 0.92f, 0.95f);
        static readonly Color FeatherTip = new Color(0.95f, 1.05f, 1.3f); // tips catch the sheen

        /// <summary>Everything that differs between the birds.</summary>
        class Style
        {
            public BirdKind kind;
            public Vector3 torso = new Vector3(0.46f, 0.95f, 0.48f);
            public Vector3 skull = new Vector3(0.1f, 0.1f, 0.13f);
            public float headScale = HeadScale;
            public Material feather, wingFeather, skin, beak, eye, talon, extra;
            /// <summary>2 or 4 eyes, and how big.</summary>
            public int eyes = 4;
            public float eyeSize = 1f;
            /// <summary>Beak: length, how far the tip hooks down, thickness (1 = the vulture's).</summary>
            public float beakLength = 1f, beakHook = 1f, beakThick = 1f;
            public float crest = 1f;
            public bool pouch, mask, faceDisc, earTufts, thorns, beakSpot;
        }

        static Style _s;
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static Random _rng;

        [MenuItem("Extinction/Build Bird")]
        public static void BuildMenu()
        {
            StyleKit.BuildAll();
            Build();
        }

        /// <summary>Builds every bird; returns the vulture (the default bird in scenes).</summary>
        public static GameObject Build()
        {
            if (StyleKit.BirdFeather == null) StyleKit.BuildAll();
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(VariantFolder);
            Meshes.Clear();
            foreach (var guid in AssetDatabase.FindAssets("Bird_ t:Mesh", new[] { MeshKit.MeshFolder }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));

            GameObject vulture = null;
            foreach (BirdKind kind in System.Enum.GetValues(typeof(BirdKind)))
            {
                _s = StyleFor(kind);
                var root = BuildOne();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{VariantFolder}/Bird_{kind}.prefab");
                if (kind == BirdKind.Vulture) vulture = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Object.DestroyImmediate(root);
            }
            Debug.Log("[Extinction] Birds saved to " + PrefabPath + " and " + VariantFolder);
            return vulture;
        }

        /// <summary>Each bird's plumage, head and features. All muted, grimy and dark: nothing cute.</summary>
        static Style StyleFor(BirdKind kind)
        {
            var s = new Style
            {
                kind = kind, feather = StyleKit.BirdFeather, wingFeather = StyleKit.BirdFeather, skin = StyleKit.BirdSkin,
                beak = StyleKit.BirdBeak, eye = StyleKit.BirdEye, talon = StyleKit.BirdTalon,
            };
            switch (kind)
            {
                case BirdKind.Frigatebird:
                    s.feather = s.wingFeather = Feathers("Frigatebird", 51, "#0b0d0b", "#1a221c", "#26302a", "#2f5a3e", new Color(0.35f, 0.75f, 0.5f));
                    s.torso = new Vector3(0.36f, 0.98f, 0.4f);
                    s.skull = new Vector3(0.09f, 0.095f, 0.13f);
                    s.beakLength = 1.45f; s.beakHook = 0.7f; s.beakThick = 0.7f;
                    s.pouch = true;
                    s.extra = StyleKit.Toon("BirdPouch", null, new Color(0.45f, 0.06f, 0.05f), rim: 0.3f, rimColor: new Color(0.9f, 0.3f, 0.25f), gloss: 0.6f,
                        shade: new Color(0.35f, 0.2f, 0.3f));
                    break;
                case BirdKind.Shrike:
                    s.feather = Feathers("Shrike", 52, "#3a3a3c", "#5d5c5a", "#77746e", "#2a2a2e", new Color(0.6f, 0.6f, 0.7f));
                    s.wingFeather = StyleKit.BirdFeather; // black wings
                    s.torso = new Vector3(0.5f, 0.82f, 0.5f);
                    s.skull = new Vector3(0.11f, 0.1f, 0.12f);
                    s.beakLength = 0.55f; s.beakHook = 1.25f; s.beakThick = 1.5f;
                    s.eyes = 2; s.eyeSize = 1.2f;
                    s.eye = StyleKit.Toon("BirdEye_Shrike", null, new Color(0.9f, 0.3f, 0.25f), rim: 0f, emission: new Color(2.8f, 0.5f, 0.35f));
                    s.mask = true; s.thorns = true; s.crest = 1.4f;
                    break;
                case BirdKind.Owl:
                    s.feather = s.wingFeather = Feathers("Owl", 53, "#2a1e14", "#4f3a26", "#6e563a", "#1a120c", new Color(0.8f, 0.6f, 0.35f));
                    s.torso = new Vector3(0.52f, 0.9f, 0.5f);
                    s.skull = new Vector3(0.14f, 0.12f, 0.12f);
                    s.headScale = 1.6f;
                    s.beakLength = 0.35f; s.beakHook = 1.5f; s.beakThick = 1.1f;
                    s.eyes = 2; s.eyeSize = 1.9f;
                    s.eye = StyleKit.Toon("BirdEye_Owl", null, new Color(1f, 0.6f, 0.15f), rim: 0f, emission: new Color(3.6f, 2.0f, 0.35f));
                    s.faceDisc = true; s.earTufts = true; s.crest = 0f;
                    break;
                case BirdKind.Gull:
                    s.feather = Feathers("Gull", 54, "#6f6d66", "#9c988c", "#b3ad9f", "#4f4b43", new Color(0.75f, 0.72f, 0.62f));
                    s.wingFeather = StyleKit.BirdFeather; // soot-dark wing tips
                    s.torso = new Vector3(0.48f, 0.9f, 0.5f);
                    s.beakLength = 1.05f; s.beakHook = 0.35f; s.beakThick = 1.05f;
                    s.eyes = 2; s.eyeSize = 0.9f;
                    s.beak = StyleKit.Toon("BirdBeak_Gull", null, new Color(0.72f, 0.62f, 0.25f), rim: 0.15f, gloss: 0.35f, shade: new Color(0.5f, 0.45f, 0.4f));
                    s.eye = StyleKit.Toon("BirdEye_Gull", null, new Color(0.95f, 0.9f, 0.5f), rim: 0f, emission: new Color(2.6f, 2.4f, 0.9f));
                    s.extra = StyleKit.Toon("BirdBeakSpot", null, new Color(0.55f, 0.08f, 0.06f), rim: 0f, gloss: 0.3f);
                    s.beakSpot = true; s.crest = 0.4f;
                    break;
            }
            return s;
        }

        static Material Feathers(string name, int seed, string dark, string light, string tip, string glint, Color rim)
        {
            var tex = StyleKit.FeatherTexture("Feathers_" + name, seed, Hex(dark), Hex(light), Hex(tip), Hex(glint));
            return StyleKit.Toon("BirdFeather_" + name, tex, Color.white, vertexColor: true, rim: 0.4f, rimColor: rim, gloss: 0.3f,
                shade: new Color(0.45f, 0.42f, 0.55f), mapping: StyleKit.Mapping.Object, density: 1.4f);
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        static GameObject BuildOne()
        {
            _rng = new Random(4242);
            var root = new GameObject("Bird_" + _s.kind);
            var avatar = root.AddComponent<TurtleAvatar>();
            var hidden = new List<Renderer>();

            // ---- body: hunched, long and ragged, ending in a hem of hanging tattered feathers (no legs)
            var body = Group("Body", root.transform, BodyPos);
            var torsoTilt = Quaternion.Euler(18f, 0f, 0f); // hunched forward
            hidden.Add(Part("Torso", body, Cached("Torso", () => MeshKit.Blob(_s.torso, new Color(0.85f, 0.85f, 0.9f), 3)),
                _s.feather, Vector3.zero, torsoTilt));
            hidden.Add(Part("TorsoFeathers", body, Cached("TorsoFeathers", TorsoFeathers), _s.feather, Vector3.zero, torsoTilt));
            hidden.Add(Part("Tail", body, Cached("Tail", TailFeathers), _s.wingFeather, new Vector3(0f, -0.3f, -0.2f)));
            hidden.Add(Part("Ruff", body, Cached("Ruff", Ruff), _s.feather, new Vector3(0f, 0.4f, 0.12f)));
            var neckBase = Group("NeckBase", body, new Vector3(0f, 0.38f, 0.15f));
            var leftShoulder = Group("LeftShoulder", body, new Vector3(-0.2f, 0.28f, 0.07f));
            var rightShoulder = Group("RightShoulder", body, new Vector3(0.2f, 0.28f, 0.07f));
            foreach (var shoulder in new[] { leftShoulder, rightShoulder })
                hidden.Add(Part("ShoulderFeathers", shoulder, Cached("Shoulder", ShoulderFeathers), _s.feather, Vector3.zero,
                    Quaternion.Euler(0f, shoulder == leftShoulder ? -90f : 90f, 0f)));

            // ---- head: skull, beak, glowing eyes, and each bird's features
            var r = _s.skull;
            var head = Group("Head", root.transform, HeadPos);
            head.localScale = Vector3.one * _s.headScale;
            hidden.Add(Part("Skull", head, Cached("Skull", () => MeshKit.Blob(r * 2f, Color.white, 3)), _s.skin, Vector3.zero));
            hidden.Add(Part("HeadFeathers", head, Cached("HeadFeathers", HeadFeathers), _s.feather, Vector3.zero));
            hidden.Add(Part("Beak", head, Cached("Beak", Beak), _s.beak, _s.faceDisc ? new Vector3(0f, -0.02f, 0.02f) : Vector3.zero));
            var eyeDirs = _s.eyes == 4
                ? new[] { new Vector3(-0.62f, 0.38f, 0.68f), new Vector3(0.62f, 0.38f, 0.68f), new Vector3(-0.8f, 0.05f, 0.6f), new Vector3(0.78f, 0.02f, 0.62f) }
                : _s.faceDisc
                    ? new[] { new Vector3(-0.42f, 0.22f, 0.88f), new Vector3(0.42f, 0.22f, 0.88f) } // owl: both eyes front, in the disc
                    : new[] { new Vector3(-0.66f, 0.3f, 0.68f), new Vector3(0.66f, 0.3f, 0.68f) };
            var eyeSizes = new[] { 0.04f, 0.04f, 0.032f, 0.03f };
            for (int i = 0; i < eyeDirs.Length; i++)
            {
                float size = eyeSizes[i] * _s.eyeSize;
                Vector3 p = OnEllipsoid(r, eyeDirs[i]);
                if (_s.faceDisc) p += Vector3.forward * 0.018f; // sits in the face disc, in front of the skull
                hidden.Add(Part("Eye_" + i, head, Cached("Eye_" + i, () => MeshKit.Blob(Vector3.one * size, Color.white, 2)),
                    _s.eye, p * 0.99f));
            }
            if (_s.faceDisc)
                // A flat, dished face of pale-edged feathers around the eyes (the owl).
                hidden.Add(Part("FaceDisc", head, Cached("FaceDisc", () => MeshKit.Blob(new Vector3(r.x * 2.3f, r.y * 2.1f, 0.05f), new Color(1.25f, 1.15f, 1f), 3)),
                    _s.feather, new Vector3(0f, 0.005f, r.z * 0.82f)));
            if (_s.mask)
                // A black bandit mask across the eyes (the shrike).
                hidden.Add(Part("Mask", head, Cached("Mask", () => MeshKit.Blob(new Vector3(r.x * 2.15f, 0.055f, r.z * 1.7f), Color.white, 2)),
                    StyleKit.BirdSkin, new Vector3(0f, OnEllipsoid(r, eyeDirs[0]).y, 0.012f)));
            if (_s.pouch)
                // A swollen, veiny red throat sac hanging under the beak (the frigatebird).
                hidden.Add(Part("Pouch", head, Cached("Pouch", () => MeshKit.Blob(new Vector3(0.13f, 0.15f, 0.15f), Color.white, 3)),
                    _s.extra, new Vector3(0f, -0.11f, 0.07f)));
            if (_s.beakSpot)
                // The gull's red spot near the tip of the lower beak.
                hidden.Add(Part("BeakSpot", head, Cached("BeakSpot", () => MeshKit.Blob(new Vector3(0.024f, 0.03f, 0.045f), Color.white, 1)),
                    _s.extra, new Vector3(0f, -0.05f, 0.3f * _s.beakLength)));
            var neckTop = Group("NeckTop", head, new Vector3(0f, -0.04f, -0.08f));

            // ---- hands (follow the tracked hands): bony clawed fingers and a fringe of long torn feathers
            var left = Group("LeftFlipper", root.transform, LeftHandPos);
            left.localRotation = Quaternion.Euler(62f, -14f, 0f);
            var right = Group("RightFlipper", root.transform, Vector3.Scale(LeftHandPos, new Vector3(-1f, 1f, 1f)));
            right.localRotation = Quaternion.Euler(62f, 14f, 0f);
            foreach (var hand in new[] { left, right })
            {
                Part("Wrist", hand, Cached("Wrist", () => MeshKit.Blob(new Vector3(0.08f, 0.07f, 0.11f), Color.white, 2)), _s.skin, Vector3.zero);
                Part("Fingers", hand, Cached("Fingers", Fingers), _s.talon, Vector3.zero);
                Part("WingFringe", hand, Cached("WingFringe", WingFringe), _s.wingFeather, Vector3.zero);
                if (_s.thorns) Part("Thorns", hand, Cached("Thorns", Thorns), _s.talon, Vector3.zero);
            }

            var neck = Limb("Neck", root.transform, 0.07f, 0.045f, _s.skin);
            hidden.Add(neck.GetComponent<Renderer>());
            var leftArm = Limb("LeftArm", root.transform, 0.05f, 0.03f, _s.skin);
            var rightArm = Limb("RightArm", root.transform, 0.05f, 0.03f, _s.skin);

            avatar.head = head;
            avatar.body = body;
            avatar.leftFlipper = left;
            avatar.rightFlipper = right;
            avatar.neck = neck;
            avatar.neckBase = neckBase;
            avatar.neckTop = neckTop;
            avatar.leftArm = leftArm;
            avatar.leftShoulder = leftShoulder;
            avatar.rightArm = rightArm;
            avatar.rightShoulder = rightShoulder;
            avatar.bodyOffset = BodyPos - HeadPos;
            avatar.hiddenForLocal = hidden.ToArray();
            avatar.shellRenderers = new Renderer[0];
            avatar.shellVariants = new Material[0];
            avatar.shellNames = new string[0];
            avatar.UpdateLimbs();
            return root;
        }

        // ================================================================== feathers

        static float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>One ragged feather lying along dir, its flat side facing normal.</summary>
        static void Feather(List<(Mesh, Matrix4x4)> parts, Vector3 at, Vector3 dir, Vector3 normal, float length, float width,
            float droop = 0.04f, float tint = 1f)
        {
            var mesh = MeshKit.Frond(length, width, droop * length, 5, FeatherBase * tint, FeatherTip * tint, 0.15f);
            parts.Add((mesh, Matrix4x4.TRS(at, Quaternion.LookRotation(dir, normal), Vector3.one)));
        }

        static Vector3 OnEllipsoid(Vector3 r, Vector3 d)
        {
            d.Normalize();
            float k = 1f / Mathf.Sqrt(d.x * d.x / (r.x * r.x) + d.y * d.y / (r.y * r.y) + d.z * d.z / (r.z * r.z));
            return d * k;
        }

        static Vector3 EllipsoidNormal(Vector3 r, Vector3 p) => new Vector3(p.x / (r.x * r.x), p.y / (r.y * r.y), p.z / (r.z * r.z)).normalized;

        /// <summary>Overlapping rows of ragged feathers all over the torso, hanging down and back.</summary>
        static Mesh TorsoFeathers()
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            Vector3 r = _s.torso * 0.5f;
            const int rows = 6;
            for (int row = 0; row < rows; row++)
            {
                float lat = Mathf.Lerp(0.75f, -0.55f, row / (float)(rows - 1)); // top to bottom
                int count = Mathf.RoundToInt(Mathf.Lerp(9f, 14f, Mathf.Cos(lat)));
                for (int k = 0; k < count; k++)
                {
                    float lon = (k + (row % 2) * 0.5f) / count * Mathf.PI * 2f + Range(-0.12f, 0.12f);
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
                    Vector3 p = OnEllipsoid(r, d);
                    Vector3 n = EllipsoidNormal(r, p);
                    Vector3 down = Vector3.ProjectOnPlane(Vector3.down + Vector3.back * 0.25f, n).normalized;
                    Vector3 dir = (down + n * 0.28f).normalized;
                    float len = Range(0.2f, 0.34f) * (row == rows - 1 ? 1.9f : 1f); // the lowest row hangs in long tatters: the hem where legs would be
                    Feather(parts, p - n * 0.01f, dir, n, len, Range(0.045f, 0.07f), 0.05f, Range(0.85f, 1.1f));
                }
            }
            return MeshKit.Combine(parts);
        }

        static Mesh TailFeathers()
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < 9; i++)
            {
                float f = i / 8f - 0.5f;
                Vector3 dir = new Vector3(f * 0.9f, -0.75f + Mathf.Abs(f) * 0.3f, -0.65f).normalized;
                Feather(parts, new Vector3(f * 0.12f, 0f, 0f), dir, Vector3.Cross(dir, Vector3.right).normalized * -1f,
                    Range(0.45f, 0.7f) * (1f - Mathf.Abs(f) * 0.5f), Range(0.05f, 0.075f), 0.1f, Range(0.8f, 1.05f));
            }
            return MeshKit.Combine(parts);
        }

        /// <summary>A scruffy collar of feathers where the long neck leaves the body.</summary>
        static Mesh Ruff()
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 dir = (outward * 0.8f + Vector3.down * 0.6f).normalized;
                Feather(parts, outward * 0.07f + Vector3.up * Range(0f, 0.08f), dir, Vector3.Cross(dir, Vector3.Cross(Vector3.up, outward)).normalized,
                    Range(0.16f, 0.28f), Range(0.04f, 0.06f), 0.15f, Range(0.85f, 1.1f));
            }
            return MeshKit.Combine(parts);
        }

        static Mesh ShoulderFeathers()
        {
            // Local +Z points outwards along the arm.
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < 6; i++)
            {
                Vector3 dir = new Vector3(Range(-0.3f, 0.3f), -0.8f, 0.5f).normalized;
                Feather(parts, new Vector3(Range(-0.05f, 0.05f), Range(0f, 0.05f), Range(0f, 0.06f)), dir, Vector3.Cross(dir, Vector3.right),
                    Range(0.18f, 0.3f), Range(0.045f, 0.065f), 0.1f, Range(0.85f, 1.05f));
            }
            return MeshKit.Combine(parts);
        }

        static Mesh HeadFeathers()
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var r = _s.skull;
            // Torn crest sticking back off the top of the skull (longer and spikier on the shrike, none on the owl).
            int crest = Mathf.RoundToInt(7 * Mathf.Min(1f, _s.crest));
            for (int i = 0; i < crest; i++)
            {
                float x = (i - (crest - 1) * 0.5f) * 0.025f;
                Vector3 at = new Vector3(x, r.y * 0.8f, -r.z * 0.2f + Range(-0.02f, 0.02f));
                Vector3 dir = new Vector3(x * 2f, Range(0.25f, 0.6f), -1f).normalized;
                Feather(parts, at, dir, Vector3.Cross(dir, Vector3.right) * -1f, Range(0.12f, 0.22f) * _s.crest, Range(0.025f, 0.04f), 0.25f, Range(0.85f, 1.1f));
            }
            // Ear tufts (the owl): two ragged horns of feathers sticking up and out.
            if (_s.earTufts)
                foreach (float side in new[] { -1f, 1f })
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 at = new Vector3(side * r.x * 0.7f, r.y * 0.75f, r.z * 0.1f + i * 0.012f);
                        Vector3 dir = new Vector3(side * Range(0.3f, 0.55f), 1f, Range(-0.25f, 0.05f)).normalized;
                        Feather(parts, at, dir, Vector3.forward, Range(0.13f, 0.19f), Range(0.03f, 0.045f), 0.15f, Range(0.85f, 1.1f));
                    }
            // Short scruff round the back of the head.
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.Lerp(-2.2f, 2.2f, i / 9f) + Mathf.PI;
                var d = new Vector3(Mathf.Sin(a), Range(-0.4f, 0.1f), Mathf.Cos(a));
                Vector3 p = OnEllipsoid(r, d);
                Vector3 n = EllipsoidNormal(r, p);
                Vector3 dir = (Vector3.ProjectOnPlane(Vector3.down + Vector3.back * 0.5f, n).normalized + n * 0.3f).normalized;
                Feather(parts, p, dir, n, Range(0.08f, 0.14f), Range(0.025f, 0.04f), 0.05f, Range(0.85f, 1.05f));
            }
            return MeshKit.Combine(parts);
        }

        // ================================================================== beak, hands

        /// <summary>
        /// Pale upper beak that curves down into a sharp hook, with a shorter lower beak under it. The vulture's
        /// is long and hooked; each bird stretches it (length), bends the tip (hook) and thickens it.
        /// </summary>
        static Mesh Beak()
        {
            float len = _s.beakLength, hook = _s.beakHook, thick = _s.beakThick;
            Vector3 Shape(Vector3 p) => new Vector3(0f, p.y < 0f ? p.y * hook : p.y, 0.07f + (p.z - 0.07f) * len);
            var upper = new List<Vector3>
            {
                new Vector3(0f, 0.005f, 0.07f), new Vector3(0f, 0.012f, 0.17f), new Vector3(0f, 0.004f, 0.28f),
                new Vector3(0f, -0.02f, 0.37f), new Vector3(0f, -0.06f, 0.42f), new Vector3(0f, -0.1f, 0.425f), new Vector3(0f, -0.125f, 0.405f),
            }.ConvertAll(Shape);
            var upperR = new List<float> { 0.05f, 0.042f, 0.032f, 0.022f, 0.014f, 0.008f, 0.002f }.ConvertAll(x => x * thick);
            var lower = new List<Vector3> { new Vector3(0f, -0.035f, 0.07f), new Vector3(0f, -0.045f, 0.19f), new Vector3(0f, -0.05f, 0.3f), new Vector3(0f, -0.048f, 0.34f) }
                .ConvertAll(p => new Vector3(0f, p.y, 0.07f + (p.z - 0.07f) * len));
            var lowerR = new List<float> { 0.035f, 0.026f, 0.012f, 0.002f }.ConvertAll(x => x * thick);
            var a = MeshKit.Tube(upper, upperR, 10, (i, s) => Color.white);
            var b = MeshKit.Tube(lower, lowerR, 8, (i, s) => new Color(0.92f, 0.9f, 0.86f));
            // Flatten it a little side to side, like a real beak.
            var squash = Matrix4x4.Scale(new Vector3(0.75f, 1f, 1f));
            return MeshKit.Combine(new[] { (a, squash), (b, squash) });
        }

        /// <summary>The shrike's thorns: three hooked spikes up the back of each wrist, for impaling.</summary>
        static Mesh Thorns()
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int k = 0; k < 3; k++)
            {
                Vector3 start = new Vector3(0f, 0.03f, -0.02f - k * 0.07f);
                Vector3 dir = new Vector3(0f, 1f, -0.55f).normalized;
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (int i = 0; i <= 4; i++)
                {
                    float f = i / 4f;
                    path.Add(start + dir * (0.1f * f) + Vector3.forward * (f * f * 0.03f)); // tip hooks forward
                    radii.Add(Mathf.Lerp(0.016f, 0.001f, f));
                }
                parts.Add((MeshKit.Tube(path, radii, 6, (i, s) => i >= 3 ? new Color(1.15f, 1.12f, 1.05f) : new Color(0.45f, 0.45f, 0.48f)), Matrix4x4.identity));
            }
            return MeshKit.Combine(parts);
        }


        /// <summary>Three long bony fingers along +Z, slightly spread and curled, each ending in a hooked claw.</summary>
        static Mesh Fingers()
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int k = -1; k <= 1; k++)
            {
                float spread = k * 0.28f;
                var path = new List<Vector3>();
                var radii = new List<float>();
                const int n = 8;
                for (int i = 0; i <= n; i++)
                {
                    float f = i / (float)n;
                    float len = 0.3f - Mathf.Abs(k) * 0.05f;
                    float curl = f * f * 0.12f; // fingertips curl down into a claw
                    path.Add(new Vector3(Mathf.Sin(spread) * len * f, -curl - (f > 0.75f ? (f - 0.75f) * 0.25f : 0f), Mathf.Cos(spread) * len * f + 0.04f));
                    radii.Add(f < 0.75f ? Mathf.Lerp(0.017f, 0.011f, f / 0.75f) * (i % 3 == 1 ? 1.25f : 1f) : Mathf.Lerp(0.011f, 0.001f, (f - 0.75f) / 0.25f));
                }
                parts.Add((MeshKit.Tube(path, radii, 6, (i, s) => i >= 6 ? new Color(1.15f, 1.12f, 1.05f) : new Color(0.38f, 0.38f, 0.4f)), Matrix4x4.identity));
            }
            return MeshKit.Combine(parts);
        }

        /// <summary>Long torn primaries hanging off the back of the hand and trailing up the forearm: the "wing".</summary>
        static Mesh WingFringe()
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < 11; i++)
            {
                float f = i / 10f;
                Vector3 at = new Vector3(Range(-0.02f, 0.02f), -0.02f, Mathf.Lerp(0.02f, -0.42f, f));
                Vector3 dir = new Vector3(Range(-0.15f, 0.15f), -1f, Mathf.Lerp(0.15f, -0.25f, f)).normalized;
                float len = Mathf.Lerp(0.5f, 0.28f, f) * Range(0.8f, 1.15f);
                Feather(parts, at, dir, Vector3.right, len, Range(0.05f, 0.075f), 0.08f, Range(0.8f, 1.05f));
            }
            return MeshKit.Combine(parts);
        }

        // ================================================================== helpers

        static Transform Group(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static Renderer Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Quaternion? localRot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        /// <summary>A unit-length tube along +Y that TurtleAvatar stretches between two anchors (neck, arms).</summary>
        static Transform Limb(string name, Transform parent, float rootRadius, float tipRadius, Material mat)
        {
            var mesh = Cached($"Limb_{Mathf.RoundToInt(rootRadius * 1000)}_{Mathf.RoundToInt(tipRadius * 1000)}", () =>
            {
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (int i = 0; i <= 10; i++)
                {
                    float f = i / 10f;
                    path.Add(new Vector3(0f, f, 0f));
                    // Knobbly: a little bump every few rings, like vertebrae or finger joints.
                    radii.Add(Mathf.Lerp(rootRadius, tipRadius, f) * (i % 3 == 0 ? 1.15f : 1f));
                }
                return MeshKit.Tube(path, radii, 10, (i, s) => Color.white);
            });
            return Part(name, parent, mesh, mat, Vector3.zero).transform;
        }

        static Mesh Cached(string name, System.Func<Mesh> make)
        {
            string key = $"Bird_{_s.kind}_{name}"; // each bird its own meshes
            if (Meshes.TryGetValue(key, out var m)) return m;
            m = MeshKit.Save(make(), key);
            Meshes[key] = m;
            return m;
        }
    }
}
