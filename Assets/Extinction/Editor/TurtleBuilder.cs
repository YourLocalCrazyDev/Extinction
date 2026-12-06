using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using UnityEditor;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the cute turtle avatar prefab from smooth procedural shapes:
    /// big round head, large glossy eyes with highlights, rosy cheeks, a small smile,
    /// a domed pastel shell with a pixel plate pattern, stubby flippers.
    /// Menu: Extinction/Build Turtle Avatar. Output: Assets/Extinction/Art/Turtle/TurtleAvatar.prefab
    /// </summary>
    public static class TurtleBuilder
    {
        public const string Folder = StyleKit.ArtFolder + "/Turtle";
        public const string PrefabPath = Folder + "/TurtleAvatar.prefab";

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

            var root = new GameObject("TurtleAvatar");
            var avatar = root.AddComponent<TurtleAvatar>();
            var hidden = new List<Renderer>();

            // ---- head (pivot = between the eyes, where the headset is)
            var head = Group("Head", root.transform, new Vector3(0f, 0.52f, 0f));
            hidden.Add(Part("HeadBall", head, BlobMesh("HeadBall", new Vector3(0.30f, 0.27f, 0.29f)), StyleKit.TurtleSkin, new Vector3(0f, -0.01f, 0.01f)));
            hidden.Add(Part("Snout", head, BlobMesh("Snout", new Vector3(0.21f, 0.14f, 0.13f)), StyleKit.TurtleSkin, new Vector3(0f, -0.055f, 0.105f)));
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                hidden.Add(Part("Eye_" + s, head, BlobMesh("Eye", new Vector3(0.085f, 0.098f, 0.06f), 2), StyleKit.TurtleEye,
                    new Vector3(0.068f * side, 0.03f, 0.128f), Quaternion.Euler(0f, 18f * side, 0f)));
                hidden.Add(Part("EyeShine_" + s, head, BlobMesh("EyeShine", new Vector3(0.026f, 0.026f, 0.014f)), StyleKit.TurtleEyeShine,
                    new Vector3(0.068f * side - 0.014f, 0.055f, 0.158f)));
                hidden.Add(Part("EyeShineSmall_" + s, head, BlobMesh("EyeShineSmall", new Vector3(0.012f, 0.012f, 0.008f)), StyleKit.TurtleEyeShine,
                    new Vector3(0.068f * side + 0.016f, 0.012f, 0.16f)));
                hidden.Add(Part("Cheek_" + s, head, BlobMesh("Cheek", new Vector3(0.055f, 0.032f, 0.018f)), StyleKit.TurtleCheek,
                    new Vector3(0.108f * side, -0.045f, 0.118f), Quaternion.Euler(0f, 38f * side, 0f)));
            }
            hidden.Add(Part("Smile", head, SmileMesh(), StyleKit.TurtleMouth, Vector3.zero));

            // ---- body (hangs below the head)
            var body = Group("Body", root.transform, new Vector3(0f, 0.2f, -0.04f));
            hidden.Add(Part("Neck", body, BlobMesh("Neck", new Vector3(0.13f, 0.11f, 0.13f)), StyleKit.TurtleSkin, new Vector3(0f, 0.17f, 0.05f)));
            hidden.Add(Part("Belly", body, BlobMesh("Belly", new Vector3(0.32f, 0.3f, 0.28f), 2), StyleKit.TurtleBelly, new Vector3(0f, 0f, 0.02f)));
            var shell = Part("Shell", body, DomeMesh(), StyleKit.TurtleShells[0], new Vector3(0f, 0.03f, -0.03f), Quaternion.Euler(-84f, 0f, 0f));
            hidden.Add(shell);
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                hidden.Add(Part("Leg_" + s, body, BlobMesh("Leg", new Vector3(0.10f, 0.12f, 0.13f)), StyleKit.TurtleSkin,
                    new Vector3(0.11f * side, -0.15f, 0.05f)));
            }
            hidden.Add(Part("Tail", body, BlobMesh("Tail", new Vector3(0.05f, 0.05f, 0.09f)), StyleKit.TurtleSkin, new Vector3(0f, -0.1f, -0.17f),
                Quaternion.Euler(25f, 0f, 0f)));

            // ---- flippers (follow the tracked hands; the only part the local player sees)
            var left = Group("LeftFlipper", root.transform, new Vector3(-0.22f, 0.24f, 0.08f));
            left.localRotation = Quaternion.Euler(-10f, -25f, 40f);
            var right = Group("RightFlipper", root.transform, new Vector3(0.22f, 0.24f, 0.08f));
            right.localRotation = Quaternion.Euler(-10f, 25f, -40f);
            foreach (var (flipper, side) in new[] { (left, -1), (right, 1) })
            {
                Part("Flipper", flipper, BlobMesh("Flipper", new Vector3(0.095f, 0.036f, 0.17f), 2), StyleKit.TurtleSkin,
                    new Vector3(0.01f * side, 0f, 0.035f), Quaternion.Euler(0f, 0f, -8f * side));
                Part("FlipperSpot", flipper, BlobMesh("FlipperSpot", new Vector3(0.035f, 0.012f, 0.045f)), StyleKit.TurtleBelly,
                    new Vector3(0.012f * side, 0.016f, 0.06f));
            }

            avatar.head = head;
            avatar.body = body;
            avatar.leftFlipper = left;
            avatar.rightFlipper = right;
            avatar.hiddenForLocal = hidden.ToArray();
            avatar.shellRenderers = new[] { shell };
            avatar.shellVariants = StyleKit.TurtleShells;
            avatar.shellVariant = 0;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[Extinction] Turtle avatar saved to " + PrefabPath);
            return prefab;
        }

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

        static Mesh BlobMesh(string name, Vector3 size, int subdivisions = 2)
        {
            string key = "Turtle_" + name;
            if (Meshes.TryGetValue(key, out var m)) return m;
            m = MeshKit.Save(MeshKit.Blob(size, Color.white, subdivisions), key);
            Meshes[key] = m;
            return m;
        }

        static Mesh DomeMesh()
        {
            const string key = "Turtle_Shell";
            if (Meshes.TryGetValue(key, out var m)) return m;
            m = MeshKit.Save(MeshKit.Dome(0.24f, 0.2f, 10, 24, Color.white, 0.16f), key);
            Meshes[key] = m;
            return m;
        }

        static Mesh SmileMesh()
        {
            const string key = "Turtle_Smile";
            if (Meshes.TryGetValue(key, out var m)) return m;
            var path = new List<Vector3>();
            var radii = new List<float>();
            const int n = 8;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                float x = Mathf.Lerp(-0.034f, 0.034f, f);
                float sag = Mathf.Sin(f * Mathf.PI) * 0.016f;
                path.Add(new Vector3(x, -0.072f - sag, 0.168f + Mathf.Sin(f * Mathf.PI) * 0.004f));
                radii.Add(0.0065f);
            }
            m = MeshKit.Save(MeshKit.Tube(path, radii, 6, (i, s) => Color.white), key);
            Meshes[key] = m;
            return m;
        }
    }
}
