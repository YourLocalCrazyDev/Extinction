using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using UnityEditor;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the turtle avatar prefab from the notebook turnaround: a little turtle standing upright on
    /// two proper legs, a tall oval shell on its back made of stacked horizontal plates, a round light
    /// belly plate in front, a big round head sitting close to the shell, simple dot eyes on the sides
    /// of the head, a small closed smile, and long flat paddle arms held out to the sides.
    /// One green skin colour throughout. The neck and arms are stretchy limbs that TurtleAvatar
    /// re-fits every frame, so parts never float apart. Menu: Extinction/Build Turtle Avatar.
    /// Output: Assets/Extinction/Art/Turtle/TurtleAvatar.prefab
    /// </summary>
    public static class TurtleBuilder
    {
        public const string Folder = StyleKit.ArtFolder + "/Turtle";
        public const string PrefabPath = Folder + "/TurtleAvatar.prefab";

        // Layout (metres, root = feet). The head pivot is between the eyes (where the headset is).
        public static readonly Vector3 BodyPos = new Vector3(0f, 0.47f, 0f);
        public static readonly Vector3 HeadPos = new Vector3(0f, 0.85f, 0.05f);
        static readonly Vector3 LeftFlipperPos = new Vector3(-0.54f, 0.57f, 0.03f);

        // Head shape (ellipsoid radii), used to put the eyes and smile right on its surface.
        static readonly Vector3 SkullRadii = new Vector3(0.185f, 0.17f, 0.175f);
        static readonly Vector3 MuzzleCentre = new Vector3(0f, -0.055f, 0.09f);
        static readonly Vector3 MuzzleRadii = new Vector3(0.12f, 0.08f, 0.075f);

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
            var skin = StyleKit.TurtleSkinPlain; // one green everywhere

            // ---- body: torso, banded oval shell on the back, round belly plate in front, two legs, tail
            var body = Group("Body", root.transform, BodyPos);
            hidden.Add(Part("Torso", body, Blob("Torso", new Vector3(0.42f, 0.48f, 0.34f), 3), skin, Vector3.zero));
            var shell = Part("Shell", body, ShellMesh(), StyleKit.TurtleShells[0], new Vector3(0f, 0.03f, -0.04f));
            hidden.Add(shell);
            // Inside of the shell (seen past the body's edges from the front): shell coloured, so it reads as the shell rim.
            var shellInside = Part("ShellUnderside", body, Cached("ShellUnder", () => MeshKit.Disc(0.25f, 32, new Color(0.8f, 0.8f, 0.8f), new Color(0.8f, 0.8f, 0.8f))),
                StyleKit.TurtleShells[0], new Vector3(0f, 0.03f, -0.035f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 1.24f));
            hidden.Add(shellInside);
            hidden.Add(Part("BellyPlate", body, Blob("Belly", new Vector3(0.31f, 0.37f, 0.14f), 3), StyleKit.TurtleBelly,
                new Vector3(0f, -0.03f, 0.105f)));
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                // Proper little legs: a thick rounded leg down to a round foot, about a quarter of the height.
                var legPath = new List<Vector3> { new Vector3(0.11f * side, -0.12f, 0f), new Vector3(0.115f * side, -0.28f, 0.005f), new Vector3(0.12f * side, -0.42f, 0.01f) };
                hidden.Add(Part("Leg_" + s, body, Cached("Leg_" + s, () => MeshKit.Tube(legPath, new List<float> { 0.075f, 0.068f, 0.064f }, 14,
                    (i, k) => Color.white)), skin, Vector3.zero));
                hidden.Add(Part("Foot_" + s, body, Blob("Foot", new Vector3(0.14f, 0.08f, 0.18f), 3), skin,
                    new Vector3(0.125f * side, -0.43f, 0.035f), Quaternion.Euler(0f, 8f * side, 0f)));
            }
            hidden.Add(Part("Tail", body, Blob("Tail", new Vector3(0.06f, 0.06f, 0.1f)), skin, new Vector3(0f, -0.21f, -0.16f),
                Quaternion.LookRotation(new Vector3(0f, -0.6f, -1f))));
            var neckBase = Group("NeckBase", body, new Vector3(0f, 0.19f, 0.03f));
            var leftShoulder = Group("LeftShoulder", body, new Vector3(-0.17f, 0.1f, 0.03f));
            var rightShoulder = Group("RightShoulder", body, new Vector3(0.17f, 0.1f, 0.03f));

            // ---- head: big and round, a soft muzzle, dot eyes on the sides, a small closed smile
            var head = Group("Head", root.transform, HeadPos);
            hidden.Add(Part("Skull", head, Blob("Skull", SkullRadii * 2f, 3), skin, Vector3.zero));
            hidden.Add(Part("Muzzle", head, Blob("Muzzle", MuzzleRadii * 2f, 3), skin, MuzzleCentre));
            foreach (int side in new[] { -1, 1 })
                AddEye(head, hidden, side < 0 ? "L" : "R", new Vector3(side, 0.12f, 0.62f));
            hidden.Add(Part("Smile", head, Cached("Smile", SmileMesh), StyleKit.TurtleMouth, Vector3.zero));
            var neckTop = Group("NeckTop", head, new Vector3(0f, -0.12f, -0.03f));

            // ---- flippers (follow the tracked hands): long flat paddles with rounded ends, held out sideways at rest
            var left = Group("LeftFlipper", root.transform, LeftFlipperPos);
            left.localRotation = Quaternion.Euler(0f, -90f, 0f);
            var right = Group("RightFlipper", root.transform, Vector3.Scale(LeftFlipperPos, new Vector3(-1f, 1f, 1f)));
            right.localRotation = Quaternion.Euler(0f, 90f, 0f);
            foreach (var (flipper, side) in new[] { (left, -1), (right, 1) })
            {
                Part("Wrist", flipper, Blob("Wrist", new Vector3(0.1f, 0.075f, 0.11f), 3), skin, Vector3.zero);
                Part("Paddle", flipper, Blob("Paddle", new Vector3(0.14f, 0.045f, 0.3f), 3), skin, new Vector3(0f, 0f, 0.12f));
            }

            var neck = Limb("Neck", root.transform, 0.095f, 0.085f);
            hidden.Add(neck.GetComponent<Renderer>());
            var leftArm = Limb("LeftArm", root.transform, 0.058f, 0.046f);
            var rightArm = Limb("RightArm", root.transform, 0.058f, 0.046f);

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
            avatar.shellRenderers = new[] { shell, shellInside };
            avatar.shellVariants = StyleKit.TurtleShells;
            avatar.shellNames = System.Array.ConvertAll(StyleKit.ShellPalette, p => p.name);
            avatar.shellVariant = 0;
            avatar.UpdateLimbs();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[Extinction] Turtle avatar saved to " + PrefabPath);
            return prefab;
        }

        /// <summary>Point on an ellipsoid (centre c, radii r) in the direction d from its centre.</summary>
        static Vector3 OnEllipsoid(Vector3 c, Vector3 r, Vector3 d)
        {
            d.Normalize();
            float k = 1f / Mathf.Sqrt(d.x * d.x / (r.x * r.x) + d.y * d.y / (r.y * r.y) + d.z * d.z / (r.z * r.z));
            return c + d * k;
        }

        static Vector3 EllipsoidNormal(Vector3 c, Vector3 r, Vector3 p)
        {
            var q = p - c;
            return new Vector3(q.x / (r.x * r.x), q.y / (r.y * r.y), q.z / (r.z * r.z)).normalized;
        }

        /// <summary>A simple round black dot eye with one small highlight, sitting on the side of the head.</summary>
        static void AddEye(Transform head, List<Renderer> hidden, string s, Vector3 dir)
        {
            Vector3 p = OnEllipsoid(Vector3.zero, SkullRadii, dir);
            Vector3 n = EllipsoidNormal(Vector3.zero, SkullRadii, p);
            var eye = Group("Eye_" + s, head, p - n * 0.006f);
            eye.localRotation = Quaternion.LookRotation(n, Vector3.up);
            hidden.Add(Part("Pupil", eye, Blob("Pupil", new Vector3(0.062f, 0.072f, 0.026f), 2), StyleKit.TurtlePupil, Vector3.zero));
            hidden.Add(Part("Highlight", eye, Blob("EyeGlint", new Vector3(0.02f, 0.02f, 0.01f), 1), StyleKit.TurtleEye,
                new Vector3(dir.x < 0 ? 0.012f : -0.012f, 0.016f, 0.012f)));
        }

        /// <summary>A small gentle closed smile: a thin curved line lying on the front of the muzzle.</summary>
        static Mesh SmileMesh()
        {
            var path = new List<Vector3>();
            const int n = 10;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                float x = Mathf.Lerp(-0.05f, 0.05f, f);
                float y = -0.07f - 0.016f * Mathf.Sin(f * Mathf.PI);
                // Find the front surface (skull or muzzle, whichever sticks out further) at (x, y).
                float zSkull = SkullRadii.z * Mathf.Sqrt(Mathf.Max(0f, 1f - Sq(x / SkullRadii.x) - Sq(y / SkullRadii.y)));
                float dy = y - MuzzleCentre.y;
                float zMuzzle = MuzzleCentre.z + MuzzleRadii.z * Mathf.Sqrt(Mathf.Max(0f, 1f - Sq(x / MuzzleRadii.x) - Sq(dy / MuzzleRadii.y)));
                path.Add(new Vector3(x, y, Mathf.Max(zSkull, zMuzzle) - 0.001f));
            }
            var radii = new List<float>();
            for (int i = 0; i <= n; i++) radii.Add(Mathf.Lerp(0.0075f, 0.0055f, Mathf.Abs(i / (float)n - 0.5f) * 2f));
            return MeshKit.Tube(path, radii, 6, (i, k) => Color.white);
        }

        static float Sq(float v) => v * v;

        /// <summary>
        /// The shell: the back half of a tall oval dome, made of stacked horizontal plates (alternating
        /// shades with dark grooves between them, via vertex colours) and a slightly rolled rim.
        /// </summary>
        static Mesh ShellMesh() => Cached("Shell", () =>
        {
            const float rx = 0.255f, ry = 0.31f, rz = 0.2f;
            const int rows = 64, cols = 40, plates = 5;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var nrm = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= rows; i++)
            {
                float th = i / (float)rows * Mathf.PI; // 0 = bottom, PI = top
                float y = -Mathf.Cos(th) * ry;
                float ring = Mathf.Sin(th);
                float b = (y / ry + 1f) * 0.5f * plates;
                float frac = b - Mathf.Floor(b);
                int band = Mathf.Clamp(Mathf.FloorToInt(b), 0, plates - 1);
                float groove = Mathf.Min(frac, 1f - frac);
                Color col = Color.white * (band % 2 == 0 ? 1f : 0.9f);
                if (groove < 0.07f && b > 0.2f && b < plates - 0.2f) col = new Color(0.55f, 0.5f, 0.5f);
                // Each plate bulges a little in the middle so the bands read as stacked plates.
                float puff = 1f + 0.035f * Mathf.Sin(frac * Mathf.PI);
                col.a = 1f;
                for (int j = 0; j <= cols; j++)
                {
                    float a = Mathf.Lerp(-0.35f, Mathf.PI + 0.35f, j / (float)cols); // wraps a little round the sides, past the body
                    float rim = 1f + 0.06f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 6f); // rolled edge where it meets the body
                    var p = new Vector3(Mathf.Cos(a) * rx * ring * rim * puff, y, -Mathf.Sin(a) * rz * ring * puff);
                    v.Add(p);
                    nrm.Add(new Vector3(p.x / (rx * rx), p.y / (ry * ry), p.z / (rz * rz)).normalized);
                    c.Add(col);
                    uv.Add(new Vector2(j / (float)cols, i / (float)rows));
                }
            }
            int row = cols + 1;
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                int a = i * row + j, b = a + 1, d = a + row, e = d + 1;
                t.AddRange(new[] { a, b, d, b, e, d });
            }
            return MeshKit.Finish(v, t, c, uv, nrm);
        });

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
        static Transform Limb(string name, Transform parent, float rootRadius, float tipRadius)
        {
            var mesh = Cached($"Limb_{Mathf.RoundToInt(rootRadius * 1000)}_{Mathf.RoundToInt(tipRadius * 1000)}", () =>
            {
                // Thick where it leaves the body, tapering to the wrist (or head), with a soft swell in the middle.
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (int i = 0; i <= 8; i++)
                {
                    float f = i / 8f;
                    path.Add(new Vector3(0f, f, 0f));
                    radii.Add(Mathf.Lerp(rootRadius, tipRadius, Mathf.SmoothStep(0f, 1f, f)) * (1f + 0.07f * Mathf.Sin(f * Mathf.PI)));
                }
                return MeshKit.Tube(path, radii, 12, (i, s) => Color.white);
            });
            return Part(name, parent, mesh, StyleKit.TurtleSkinPlain, Vector3.zero).transform;
        }

        static Mesh Blob(string name, Vector3 size, int subdivisions = 2) =>
            Cached(name, () => MeshKit.Blob(size, Color.white, subdivisions));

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
