using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using UnityEditor;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the turtle avatar prefab from the notebook turnaround: a little legless turtle (no legs on any
    /// character: head, body and arms only) whose body sits on the ground, a tall oval shell on its back made of stacked horizontal plates, a round light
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
        public static readonly Vector3 BodyPos = new Vector3(0f, 0.27f, 0f);
        public static readonly Vector3 HeadPos = new Vector3(0f, 0.72f, 0.05f);
        /// <summary>
        /// The head (skull, eyes, smile, and any hat or glasses worn on it) is built at the sizes below and
        /// then scaled up by this, so the turtle has a big cute head. The head pivot stays where the headset is.
        /// </summary>
        public const float HeadScale = 1.2f; // (was 1.4: a smaller head reads less cute)
        static readonly Vector3 LeftFlipperPos = new Vector3(-0.54f, 0.37f, 0.03f);

        // Head shape (ellipsoid radii), used to put the eyes and mouth right on its surface. Longer than it is
        // wide and a little flat on top: a reptile's wedge, not a ball. (No snout: the face stays flat.)
        static readonly Vector3 SkullRadii = new Vector3(0.165f, 0.145f, 0.19f);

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

            // ---- body: torso, banded oval shell on the back, round belly plate in front, tail (no legs)
            var body = Group("Body", root.transform, BodyPos);
            hidden.Add(Part("Torso", body, Blob("Torso", new Vector3(0.42f, 0.48f, 0.34f), 3), skin, Vector3.zero));
            var shell = Part("Shell", body, ShellMesh(), StyleKit.TurtleShells[0], new Vector3(0f, -0.03f, -0.04f));
            hidden.Add(shell);
            // Inside of the shell (seen past the body's edges from the front): shell coloured, so it reads as the shell rim.
            var shellInside = Part("ShellUnderside", body, Cached("ShellUnder", () => MeshKit.Disc(0.2f, 32, new Color(0.8f, 0.8f, 0.8f), new Color(0.8f, 0.8f, 0.8f))),
                StyleKit.TurtleShells[0], new Vector3(0f, -0.03f, -0.035f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.2f, 1f, 1.4f));
            hidden.Add(shellInside);
            hidden.Add(Part("BellyPlate", body, Blob("Belly", new Vector3(0.31f, 0.37f, 0.14f), 3), StyleKit.TurtleBelly,
                new Vector3(0f, -0.03f, 0.105f)));
            hidden.Add(Part("Tail", body, Blob("Tail", new Vector3(0.06f, 0.06f, 0.1f)), skin, new Vector3(0f, -0.21f, -0.16f),
                Quaternion.LookRotation(new Vector3(0f, -0.6f, -1f))));
            var neckBase = Group("NeckBase", body, new Vector3(0f, 0.19f, 0.03f));
            var leftShoulder = Group("LeftShoulder", body, new Vector3(-0.17f, 0.1f, 0.03f));
            var rightShoulder = Group("RightShoulder", body, new Vector3(0.17f, 0.1f, 0.03f));

            // ---- head: a weathered wedge, small narrow eyes sunk under heavy brows, a grim line of a mouth
            var head = Group("Head", root.transform, HeadPos);
            head.localScale = Vector3.one * HeadScale;
            hidden.Add(Part("Skull", head, Blob("Skull", SkullRadii * 2f, 3), skin, Vector3.zero));
            foreach (int side in new[] { -1, 1 })
            {
                AddEye(head, hidden, side < 0 ? "L" : "R", new Vector3(side, 0.1f, 0.7f));
                // A heavy bony brow over each eye, sloping down towards the middle: a permanent scowl.
                Vector3 browAt = OnEllipsoid(Vector3.zero, SkullRadii, new Vector3(side * 0.85f, 0.38f, 0.75f));
                hidden.Add(Part("Brow_" + (side < 0 ? "L" : "R"), head, Blob("Brow", new Vector3(0.11f, 0.035f, 0.07f), 2), skin,
                    browAt * 0.97f, Quaternion.Euler(8f, side * -28f, side * 16f)));
            }
            hidden.Add(Part("Mouth", head, Cached("Mouth", MouthMesh), StyleKit.TurtleMouth, Vector3.zero));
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

        /// <summary>A small, narrow, plain black eye (no shine), slanted a little, set into the side of the head.</summary>
        static void AddEye(Transform head, List<Renderer> hidden, string s, Vector3 dir)
        {
            Vector3 p = OnEllipsoid(Vector3.zero, SkullRadii, dir);
            Vector3 n = EllipsoidNormal(Vector3.zero, SkullRadii, p);
            var eye = Group("Eye_" + s, head, p - n * 0.006f);
            eye.localRotation = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, s == "L" ? -14f : 14f);
            hidden.Add(Part("Pupil", eye, Blob("Pupil", new Vector3(0.05f, 0.026f, 0.022f), 2), StyleKit.TurtlePupil, Vector3.zero));
        }

        /// <summary>A wide, hard, slightly down-turned mouth line across the front of the head. No smile.</summary>
        static Mesh MouthMesh()
        {
            var path = new List<Vector3>();
            const int n = 10;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                float x = Mathf.Lerp(-0.085f, 0.085f, f);
                float y = -0.07f + 0.012f * Mathf.Sin(f * Mathf.PI) - 0.008f * Mathf.Abs(f - 0.5f) * 2f; // a frown at the corners
                // Sit on the front of the head at (x, y).
                float zSkull = SkullRadii.z * Mathf.Sqrt(Mathf.Max(0f, 1f - Sq(x / SkullRadii.x) - Sq(y / SkullRadii.y)));
                path.Add(new Vector3(x, y, zSkull - 0.001f));
            }
            var radii = new List<float>();
            for (int i = 0; i <= n; i++) radii.Add(Mathf.Lerp(0.006f, 0.0035f, Mathf.Abs(i / (float)n - 0.5f) * 2f));
            return MeshKit.Tube(path, radii, 6, (i, k) => Color.white);
        }

        static float Sq(float v) => v * v;

        /// <summary>Old scars across the shell (u, v start and end), scraped paler than the plates around them.</summary>
        static readonly (Vector2 from, Vector2 to)[] ShellScars =
        {
            (new Vector2(0.22f, 0.78f), new Vector2(0.41f, 0.52f)),
            (new Vector2(0.27f, 0.74f), new Vector2(0.44f, 0.5f)), // a claw mark: three close parallel gouges
            (new Vector2(0.32f, 0.71f), new Vector2(0.47f, 0.49f)),
            (new Vector2(0.62f, 0.35f), new Vector2(0.81f, 0.43f)),
            (new Vector2(0.55f, 0.86f), new Vector2(0.66f, 0.66f)),
        };

        /// <summary>
        /// The shell's vertex colour at (u, v): the plate shade, split into segments (scutes) by dark seams,
        /// with old pale scars, grime collecting low down and blotchy weathering.
        /// </summary>
        static Color ShellColour(Color plate, float u, float v, float b, int band, int plates)
        {
            Color col = plate;
            bool inside = b > 0.2f && b < plates - 0.2f;
            // Scute seams: each plate row is cut into segments, staggered from row to row like brickwork.
            float s = u * 7f + (band % 2) * 0.5f;
            float sf = s - Mathf.Floor(s);
            if (inside && Mathf.Min(sf, 1f - sf) < 0.045f) col = new Color(0.5f, 0.46f, 0.44f);
            // Weathering: blotchy dark patches, and dirt that builds up towards the bottom.
            float blotch = Mathf.PerlinNoise(u * 9f + 17f, v * 9f + 5f);
            col *= Mathf.Lerp(0.78f, 1f, blotch) * Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(v * 2.2f));
            // Scars: lighter scraped lines.
            foreach (var (from, to) in ShellScars)
            {
                var p = new Vector2(u, v);
                var ab = to - from;
                float t = Mathf.Clamp01(Vector2.Dot(p - from, ab) / ab.sqrMagnitude);
                if ((from + ab * t - p).magnitude < 0.014f) col = new Color(1.12f, 1.06f, 0.95f);
            }
            col.a = 1f;
            return col;
        }

        /// <summary>
        /// The shell: the back half of a tall oval dome, made of stacked horizontal plates (alternating
        /// shades with dark grooves between them, via vertex colours) and a slightly rolled rim.
        /// </summary>
        static Mesh ShellMesh() => Cached("Shell", () =>
        {
            const float rx = 0.25f, ry = 0.29f, rz = 0.24f; // a bit wider and taller than the body, so its rim shows around the body from the front
            const int rows = 64, cols = 96, plates = 5; // fine enough for the seams and scars in the vertex colours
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
                    float u = j / (float)cols, vv = i / (float)rows;
                    float a = Mathf.Lerp(-0.14f, 1.14f, u) * Mathf.PI; // round the back and curling forward past the sides
                    float rim = 1f + 0.06f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 6f); // rolled edge where it meets the body
                    // Chipped, uneven edges: the outermost rows get bitten into.
                    float chip = i < 4 || i > rows - 3 ? 1f - 0.07f * Mathf.PerlinNoise(j * 0.9f, i * 0.5f + 3f) : 1f;
                    var p = new Vector3(Mathf.Cos(a) * rx * ring * rim * puff * chip, y, -Mathf.Sin(a) * rz * ring * puff * chip);
                    v.Add(p);
                    nrm.Add(new Vector3(p.x / (rx * rx), p.y / (ry * ry), p.z / (rz * rz)).normalized);
                    c.Add(ShellColour(col, u, vv, b, band, plates));
                    uv.Add(new Vector2(u, vv));
                }
            }
            int row = cols + 1;
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                int a = i * row + j, b = a + 1, d = a + row, e = d + 1;
                t.AddRange(new[] { a, b, d, b, e, d });
            }
            // Inner layer facing inwards, so the shell is solid when seen from the front past the body.
            int outer = v.Count;
            for (int k = 0; k < outer; k++)
            {
                v.Add(v[k] * 0.97f);
                nrm.Add(-nrm[k]);
                c.Add(c[k] * 0.8f);
                uv.Add(uv[k]);
            }
            int tc = t.Count;
            for (int k = 0; k < tc; k += 3) t.AddRange(new[] { t[k] + outer, t[k + 2] + outer, t[k + 1] + outer });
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
