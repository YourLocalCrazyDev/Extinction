using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using UnityEditor;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the turtle avatar prefab: a proper turtle silhouette (domed shell on the back with an
    /// overhanging rim, a belly plate in front), a beaky head on a short thick neck, eyes on the sides
    /// of the head (mismatched, one droopy lid), a goofy open mouth with a tongue poking out, long
    /// flipper arms, stubby back legs and a tiny tail.
    /// The neck and arms are stretchy limbs that TurtleAvatar re-fits every frame, so parts never
    /// float apart. Menu: Extinction/Build Turtle Avatar.
    /// Output: Assets/Extinction/Art/Turtle/TurtleAvatar.prefab
    /// </summary>
    public static class TurtleBuilder
    {
        public const string Folder = StyleKit.ArtFolder + "/Turtle";
        public const string PrefabPath = Folder + "/TurtleAvatar.prefab";

        // Layout (metres, root = feet). The head pivot is between the eyes (where the headset is).
        public static readonly Vector3 BodyPos = new Vector3(0f, 0.42f, 0f);
        public static readonly Vector3 HeadPos = new Vector3(0f, 0.84f, 0.12f);
        static readonly Vector3 LeftFlipperPos = new Vector3(-0.28f, 0.40f, 0.16f);

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        [MenuItem("Extinction/Build Turtle Avatar")]
        public static void BuildMenu()
        {
            StyleKit.BuildAll();
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory(Folder);
            Meshes.Clear();
            foreach (var guid in AssetDatabase.FindAssets("Turtle_ t:Mesh", new[] { MeshKit.MeshFolder }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));

            var root = new GameObject("TurtleAvatar");
            var avatar = root.AddComponent<TurtleAvatar>();
            var hidden = new List<Renderer>();
            var skin = StyleKit.TurtleSkin;
            var plain = StyleKit.TurtleSkinPlain;

            // ---- body: torso, shell on the back, belly plate in front, legs, tail
            var body = Group("Body", root.transform, BodyPos);
            hidden.Add(Part("Torso", body, Blob("Torso", new Vector3(0.44f, 0.56f, 0.34f), 3), skin, Vector3.zero));
            var shell = Part("Shell", body, ShellMesh(), StyleKit.TurtleShells[0], new Vector3(0f, 0f, -0.02f),
                Quaternion.Euler(-90f, 0f, 0f), new Vector3(1f, 1f, 1.12f));
            hidden.Add(shell);
            hidden.Add(Part("ShellUnderside", body, Cached("ShellUnder", () => MeshKit.Disc(0.285f, 32, Color.white, Color.white)),
                StyleKit.TurtleShellUnder, new Vector3(0f, 0f, -0.017f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 1.12f)));
            hidden.Add(Part("BellyPlate", body, Blob("Belly", new Vector3(0.36f, 0.48f, 0.12f), 3), StyleKit.TurtleBelly, new Vector3(0f, -0.02f, 0.12f)));
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                hidden.Add(Part("Leg_" + s, body, Blob("Leg", new Vector3(0.13f, 0.14f, 0.16f)), skin,
                    new Vector3(0.13f * side, -0.29f, 0.07f), Quaternion.Euler(0f, 10f * side, 0f)));
            }
            hidden.Add(Part("Tail", body, Blob("Tail", new Vector3(0.06f, 0.06f, 0.12f)), skin, new Vector3(0f, -0.3f, -0.05f),
                Quaternion.LookRotation(new Vector3(0f, -0.5f, -1f))));
            var neckBase = Group("NeckBase", body, new Vector3(0f, 0.2f, 0.07f));
            var leftShoulder = Group("LeftShoulder", body, new Vector3(-0.17f, 0.12f, 0.04f));
            var rightShoulder = Group("RightShoulder", body, new Vector3(0.17f, 0.12f, 0.04f));

            // ---- head: round skull, beaky snout, side eyes, goofy mouth
            var head = Group("Head", root.transform, HeadPos);
            hidden.Add(Part("Skull", head, Blob("Skull", new Vector3(0.27f, 0.22f, 0.28f), 3), skin, new Vector3(0f, 0f, -0.02f)));
            hidden.Add(Part("Snout", head, Blob("Snout", new Vector3(0.2f, 0.14f, 0.15f), 3), skin, new Vector3(0f, -0.035f, 0.1f)));
            hidden.Add(Part("Mouth", head, Blob("Mouth", new Vector3(0.15f, 0.035f, 0.06f)), StyleKit.TurtleMouth,
                new Vector3(0f, -0.075f, 0.14f), Quaternion.Euler(0f, 0f, -4f)));
            hidden.Add(Part("Tongue", head, Blob("Tongue", new Vector3(0.05f, 0.018f, 0.06f)), StyleKit.TurtleTongue,
                new Vector3(0.025f, -0.088f, 0.165f), Quaternion.Euler(18f, 12f, 0f)));

            // Eyes stick out of the sides of the head, a bit mismatched.
            AddEye(head, hidden, "L", new Vector3(-0.13f, 0.035f, 0.03f), 0.096f, new Vector3(-1f, 0.15f, 0.35f), false);
            AddEye(head, hidden, "R", new Vector3(0.128f, 0.018f, 0.035f), 0.08f, new Vector3(1f, -0.3f, 0.05f), true);
            var neckTop = Group("NeckTop", head, new Vector3(0f, -0.08f, -0.05f));

            // ---- flippers (follow the tracked hands) and the stretchy limbs joining everything up
            var left = Group("LeftFlipper", root.transform, LeftFlipperPos);
            left.localRotation = Quaternion.Euler(60f, -10f, 0f);
            var right = Group("RightFlipper", root.transform, Vector3.Scale(LeftFlipperPos, new Vector3(-1f, 1f, 1f)));
            right.localRotation = Quaternion.Euler(60f, 10f, 0f);
            foreach (var (flipper, side) in new[] { (left, -1), (right, 1) })
            {
                Part("Wrist", flipper, Blob("Wrist", new Vector3(0.095f, 0.075f, 0.095f)), plain, Vector3.zero);
                Part("Paddle", flipper, Blob("Paddle", new Vector3(0.12f, 0.04f, 0.26f), 3), skin,
                    new Vector3(0.012f * side, 0f, 0.1f), Quaternion.Euler(0f, 6f * side, 0f));
                for (int k = -1; k <= 1; k += 2)
                    Part("Claw", flipper, Blob("Claw", new Vector3(0.026f, 0.02f, 0.03f)), StyleKit.TurtleBelly,
                        new Vector3(0.03f * k + 0.012f * side, 0.014f, 0.19f));
            }

            var neck = Limb("Neck", root.transform, 0.075f);
            hidden.Add(neck.GetComponent<Renderer>());
            var leftArm = Limb("LeftArm", root.transform, 0.045f);
            var rightArm = Limb("RightArm", root.transform, 0.045f);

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
            avatar.shellRenderers = new[] { shell };
            avatar.shellVariants = StyleKit.TurtleShells;
            avatar.shellNames = System.Array.ConvertAll(StyleKit.ShellPalette, p => p.name);
            avatar.shellVariant = 0;
            avatar.UpdateLimbs();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[Extinction] Turtle avatar saved to " + PrefabPath);
            return prefab;
        }

        static void AddEye(Transform head, List<Renderer> hidden, string s, Vector3 pos, float size, Vector3 look, bool droopy)
        {
            var eye = Group("Eye_" + s, head, pos);
            hidden.Add(Part("White", eye, Blob("EyeWhite_" + s, new Vector3(size * 0.95f, size * 1.08f, size)), StyleKit.TurtleEye, Vector3.zero));
            Vector3 dir = look.normalized;
            hidden.Add(Part("Pupil", eye, Blob("Pupil", new Vector3(0.036f, 0.04f, 0.022f)), StyleKit.TurtlePupil,
                dir * size * 0.46f, Quaternion.LookRotation(dir)));
            if (droopy)
                hidden.Add(Part("Lid", eye, Blob("Lid_" + s, new Vector3(size * 1.12f, size * 0.62f, size * 1.12f)), StyleKit.TurtleSkinPlain,
                    new Vector3(0f, size * 0.3f, 0f), Quaternion.Euler(0f, 0f, -14f)));
        }

        static Transform Group(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static Renderer Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Quaternion? localRot = null, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        /// <summary>A unit-length rounded tube along +Y that TurtleAvatar stretches between two anchors.</summary>
        static Transform Limb(string name, Transform parent, float radius)
        {
            var mesh = Cached("Limb_" + Mathf.RoundToInt(radius * 1000), () =>
            {
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (int i = 0; i <= 6; i++)
                {
                    float f = i / 6f;
                    path.Add(new Vector3(0f, f, 0f));
                    radii.Add(radius * (1f + 0.08f * Mathf.Sin(f * Mathf.PI)));
                }
                return MeshKit.Tube(path, radii, 12, (i, s) => Color.white);
            });
            return Part(name, parent, mesh, StyleKit.TurtleSkinPlain, Vector3.zero).transform;
        }

        static Mesh Blob(string name, Vector3 size, int subdivisions = 2) =>
            Cached(name, () => MeshKit.Blob(size, Color.white, subdivisions));

        static Mesh ShellMesh() => Cached("Shell", () => MeshKit.Dome(0.27f, 0.24f, 12, 32, Color.white, 0.06f));

        static Mesh Cached(string name, System.Func<Mesh> make)
        {
            string key = "Turtle_" + name;
            if (Meshes.TryGetValue(key, out var m)) return m;
            m = MeshKit.Save(make(), key);
            Meshes[key] = m;
            return m;
        }
    }
}
