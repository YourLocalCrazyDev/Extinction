using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the bird: a tall, thin, hunched thing covered in ragged near-black feathers with a faint
    /// oily blue sheen, a too-long neck, a small head with a long hooked pale beak and four small pale
    /// glowing eyes, long gangly wing-arms ending in bony clawed fingers with a fringe of torn feathers,
    /// and skinny backward-bending legs with talons. Same toon/pixel look as the turtle.
    /// It uses the same TurtleAvatar rig (head, body, two hands, stretchy neck and arms), so the player
    /// rig, the AI and the PC mode drive it exactly like the turtle.
    /// Menu: Extinction/Build Bird. Output: Assets/Extinction/Art/Bird/BirdAvatar.prefab
    /// </summary>
    public static class BirdBuilder
    {
        public const string Folder = StyleKit.ArtFolder + "/Bird";
        public const string PrefabPath = Folder + "/BirdAvatar.prefab";

        // Layout (metres, root = feet, +Z forward). About 2.4 m tall to the top of the head.
        public static readonly Vector3 BodyPos = new Vector3(0f, 1.38f, -0.06f);
        public static readonly Vector3 HeadPos = new Vector3(0f, 2.22f, 0.34f);
        static readonly Vector3 LeftHandPos = new Vector3(-0.6f, 0.98f, 0.16f);
        static readonly Vector3 TorsoSize = new Vector3(0.44f, 0.72f, 0.46f);
        static readonly Vector3 SkullRadii = new Vector3(0.1f, 0.1f, 0.13f);

        static readonly Color FeatherBase = new Color(0.92f, 0.92f, 0.95f);
        static readonly Color FeatherTip = new Color(0.95f, 1.05f, 1.3f); // tips catch the blue sheen

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static Random _rng;

        [MenuItem("Extinction/Build Bird")]
        public static void BuildMenu()
        {
            StyleKit.BuildAll();
            Build();
        }

        public static GameObject Build()
        {
            if (StyleKit.BirdFeather == null) StyleKit.BuildAll();
            Directory.CreateDirectory(Folder);
            Meshes.Clear();
            _rng = new Random(4242);
            foreach (var guid in AssetDatabase.FindAssets("Bird_ t:Mesh", new[] { MeshKit.MeshFolder }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));

            var root = new GameObject("BirdAvatar");
            var avatar = root.AddComponent<TurtleAvatar>();
            var hidden = new List<Renderer>();

            // ---- body: hunched, narrow, ragged; thighs and legs hang from it so they move together
            var body = Group("Body", root.transform, BodyPos);
            var torsoTilt = Quaternion.Euler(18f, 0f, 0f); // hunched forward
            hidden.Add(Part("Torso", body, Cached("Torso", () => MeshKit.Blob(TorsoSize, new Color(0.85f, 0.85f, 0.9f), 3)),
                StyleKit.BirdFeather, Vector3.zero, torsoTilt));
            hidden.Add(Part("TorsoFeathers", body, Cached("TorsoFeathers", TorsoFeathers), StyleKit.BirdFeather, Vector3.zero, torsoTilt));
            hidden.Add(Part("Tail", body, Cached("Tail", TailFeathers), StyleKit.BirdFeather, new Vector3(0f, -0.22f, -0.2f)));
            hidden.Add(Part("Ruff", body, Cached("Ruff", Ruff), StyleKit.BirdFeather, new Vector3(0f, 0.3f, 0.1f)));
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                var leg = Group("Leg_" + s, body, new Vector3(0.12f * side, -0.3f, -0.02f));
                hidden.Add(Part("Thigh", leg, Cached("Thigh", Thigh), StyleKit.BirdFeather, Vector3.zero));
                hidden.Add(Part("Shin", leg, Cached("Shin", Shin), StyleKit.BirdTalon, Vector3.zero));
                hidden.Add(Part("Foot", leg, Cached("Foot", Foot), StyleKit.BirdTalon, Vector3.zero));
            }
            var neckBase = Group("NeckBase", body, new Vector3(0f, 0.28f, 0.13f));
            var leftShoulder = Group("LeftShoulder", body, new Vector3(-0.2f, 0.2f, 0.06f));
            var rightShoulder = Group("RightShoulder", body, new Vector3(0.2f, 0.2f, 0.06f));
            foreach (var shoulder in new[] { leftShoulder, rightShoulder })
                hidden.Add(Part("ShoulderFeathers", shoulder, Cached("Shoulder", ShoulderFeathers), StyleKit.BirdFeather, Vector3.zero,
                    Quaternion.Euler(0f, shoulder == leftShoulder ? -90f : 90f, 0f)));

            // ---- head: small skull, long hooked pale beak, four small pale glowing eyes, a few torn crest feathers
            var head = Group("Head", root.transform, HeadPos);
            hidden.Add(Part("Skull", head, Cached("Skull", () => MeshKit.Blob(SkullRadii * 2f, Color.white, 3)), StyleKit.BirdSkin, Vector3.zero));
            hidden.Add(Part("HeadFeathers", head, Cached("HeadFeathers", HeadFeathers), StyleKit.BirdFeather, Vector3.zero));
            hidden.Add(Part("Beak", head, Cached("Beak", Beak), StyleKit.BirdBeak, Vector3.zero));
            var eyeDirs = new[] { new Vector3(-0.62f, 0.38f, 0.68f), new Vector3(0.62f, 0.38f, 0.68f), new Vector3(-0.8f, 0.05f, 0.6f), new Vector3(0.78f, 0.02f, 0.62f) };
            var eyeSizes = new[] { 0.04f, 0.04f, 0.032f, 0.03f };
            for (int i = 0; i < eyeDirs.Length; i++)
            {
                Vector3 p = OnEllipsoid(SkullRadii, eyeDirs[i]);
                hidden.Add(Part("Eye_" + i, head, Cached("Eye_" + i, () => MeshKit.Blob(Vector3.one * eyeSizes[i], Color.white, 2)),
                    StyleKit.BirdEye, p * 0.99f));
            }
            var neckTop = Group("NeckTop", head, new Vector3(0f, -0.04f, -0.08f));

            // ---- hands (follow the tracked hands): bony clawed fingers and a fringe of long torn feathers
            var left = Group("LeftFlipper", root.transform, LeftHandPos);
            left.localRotation = Quaternion.Euler(62f, -14f, 0f);
            var right = Group("RightFlipper", root.transform, Vector3.Scale(LeftHandPos, new Vector3(-1f, 1f, 1f)));
            right.localRotation = Quaternion.Euler(62f, 14f, 0f);
            foreach (var hand in new[] { left, right })
            {
                Part("Wrist", hand, Cached("Wrist", () => MeshKit.Blob(new Vector3(0.08f, 0.07f, 0.11f), Color.white, 2)), StyleKit.BirdSkin, Vector3.zero);
                Part("Fingers", hand, Cached("Fingers", Fingers), StyleKit.BirdTalon, Vector3.zero);
                Part("WingFringe", hand, Cached("WingFringe", WingFringe), StyleKit.BirdFeather, Vector3.zero);
            }

            var neck = Limb("Neck", root.transform, 0.07f, 0.045f, StyleKit.BirdSkin);
            hidden.Add(neck.GetComponent<Renderer>());
            var leftArm = Limb("LeftArm", root.transform, 0.05f, 0.03f, StyleKit.BirdSkin);
            var rightArm = Limb("RightArm", root.transform, 0.05f, 0.03f, StyleKit.BirdSkin);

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

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[Extinction] Bird avatar saved to " + PrefabPath);
            return prefab;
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
            Vector3 r = TorsoSize * 0.5f;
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
                    float len = Range(0.2f, 0.34f) * (row == rows - 1 ? 1.4f : 1f); // the lowest row hangs in long tatters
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
            // Torn crest sticking back off the top of the skull, and short scruff round the back of the head.
            for (int i = 0; i < 7; i++)
            {
                float x = (i - 3) * 0.025f;
                Vector3 at = new Vector3(x, SkullRadii.y * 0.8f, -SkullRadii.z * 0.2f + Range(-0.02f, 0.02f));
                Vector3 dir = new Vector3(x * 2f, Range(0.25f, 0.6f), -1f).normalized;
                Feather(parts, at, dir, Vector3.Cross(dir, Vector3.right) * -1f, Range(0.12f, 0.22f), Range(0.025f, 0.04f), 0.25f, Range(0.85f, 1.1f));
            }
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.Lerp(-2.2f, 2.2f, i / 9f) + Mathf.PI;
                var d = new Vector3(Mathf.Sin(a), Range(-0.4f, 0.1f), Mathf.Cos(a));
                Vector3 p = OnEllipsoid(SkullRadii, d);
                Vector3 n = EllipsoidNormal(SkullRadii, p);
                Vector3 dir = (Vector3.ProjectOnPlane(Vector3.down + Vector3.back * 0.5f, n).normalized + n * 0.3f).normalized;
                Feather(parts, p, dir, n, Range(0.08f, 0.14f), Range(0.025f, 0.04f), 0.05f, Range(0.85f, 1.05f));
            }
            return MeshKit.Combine(parts);
        }

        // ================================================================== beak, hands, legs

        /// <summary>Long pale upper beak that curves down into a sharp hook, with a shorter lower beak under it.</summary>
        static Mesh Beak()
        {
            var upper = new List<Vector3>
            {
                new Vector3(0f, 0.005f, 0.07f), new Vector3(0f, 0.012f, 0.17f), new Vector3(0f, 0.004f, 0.28f),
                new Vector3(0f, -0.02f, 0.37f), new Vector3(0f, -0.06f, 0.42f), new Vector3(0f, -0.1f, 0.425f), new Vector3(0f, -0.125f, 0.405f),
            };
            var upperR = new List<float> { 0.05f, 0.042f, 0.032f, 0.022f, 0.014f, 0.008f, 0.002f };
            var lower = new List<Vector3> { new Vector3(0f, -0.035f, 0.07f), new Vector3(0f, -0.045f, 0.19f), new Vector3(0f, -0.05f, 0.3f), new Vector3(0f, -0.048f, 0.34f) };
            var lowerR = new List<float> { 0.035f, 0.026f, 0.012f, 0.002f };
            var a = MeshKit.Tube(upper, upperR, 10, (i, s) => Color.white);
            var b = MeshKit.Tube(lower, lowerR, 8, (i, s) => new Color(0.92f, 0.9f, 0.86f));
            // Flatten it a little side to side, like a real beak.
            var squash = Matrix4x4.Scale(new Vector3(0.75f, 1f, 1f));
            return MeshKit.Combine(new[] { (a, squash), (b, squash) });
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

        // Leg points (relative to the hip, which hangs under the body): the knee bends backwards like a heron's.
        static readonly Vector3 Knee = new Vector3(0.02f, -0.42f, -0.16f);
        static readonly Vector3 Ankle = new Vector3(0f, -0.95f, 0.04f);
        static readonly Vector3 Heel = new Vector3(0f, -1.3f, 0.02f);

        static Mesh Thigh()
        {
            // A ragged feathered "trouser" over the top of the leg.
            var parts = new List<(Mesh, Matrix4x4)>();
            parts.Add((MeshKit.Blob(new Vector3(0.13f, 0.3f, 0.15f), Color.white, 2), Matrix4x4.TRS(Knee * 0.4f, Quaternion.FromToRotation(Vector3.up, -Knee), Vector3.one)));
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 dir = (Vector3.down + outward * 0.25f).normalized;
                Feather(parts, outward * 0.06f + Vector3.up * 0.05f, dir, outward, Range(0.24f, 0.36f), Range(0.045f, 0.06f), -0.1f, Range(0.85f, 1.05f));
            }
            return MeshKit.Combine(parts);
        }

        static Mesh Shin()
        {
            // Skinny scaly bone-grey leg: knee joint, long shin, ankle.
            var path = new List<Vector3> { Knee * 0.55f, Knee, Vector3.Lerp(Knee, Ankle, 0.5f), Ankle, Heel };
            var radii = new List<float> { 0.04f, 0.034f, 0.022f, 0.026f, 0.02f };
            return MeshKit.Tube(path, radii, 8, (i, s) => (i % 2 == 0) ? new Color(0.42f, 0.42f, 0.44f) : new Color(0.36f, 0.36f, 0.38f));
        }

        static Mesh Foot()
        {
            // Three long forward toes and one back toe, each ending in a pale hooked talon.
            var parts = new List<(Mesh, Matrix4x4)>();
            float groundY = -BodyPos.y + 0.3f + 0.025f; // the hip sits 0.3 below the body centre
            foreach (var (yaw, len) in new[] { (-32f, 0.2f), (0f, 0.25f), (32f, 0.2f), (180f, 0.11f) })
            {
                var rot = Quaternion.Euler(0f, yaw, 0f);
                var path = new List<Vector3>();
                var radii = new List<float>();
                const int n = 7;
                for (int i = 0; i <= n; i++)
                {
                    float f = i / (float)n;
                    Vector3 p = rot * new Vector3(0f, 0f, len * f);
                    float y = Mathf.Lerp(Heel.y, groundY, Mathf.Clamp01(f * 3f));
                    if (f > 0.7f) y -= (f - 0.7f) * 0.08f; // talon hooks into the ground
                    path.Add(new Vector3(p.x + Heel.x, y, p.z + Heel.z));
                    radii.Add(f < 0.7f ? 0.017f : Mathf.Lerp(0.012f, 0.001f, (f - 0.7f) / 0.3f));
                }
                parts.Add((MeshKit.Tube(path, radii, 6, (i, s) => i >= 5 ? new Color(1.15f, 1.12f, 1.05f) : new Color(0.4f, 0.4f, 0.42f)), Matrix4x4.identity));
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
            string key = "Bird_" + name;
            if (Meshes.TryGetValue(key, out var m)) return m;
            m = MeshKit.Save(make(), key);
            Meshes[key] = m;
            return m;
        }
    }
}
