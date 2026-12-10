using System.Collections.Generic;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// The big things you steer by, and the turtles' camp: a fossil ribcage, a colossal fossil shell, a leaning
    /// drowned lighthouse, mud-dome huts, sand nests with eggs, the home burrow, and lanterns on ropes.
    /// All original, all built in code, all solid (climb them, hide in them).
    /// </summary>
    public static class Landmarks
    {
        /// <summary>
        /// The ribcage of something enormous, half sunk in the ground: a spine and curved ribs arching 6 m
        /// high. Climb the ribs; hide between them.
        /// </summary>
        public static GameObject FossilRibs(Transform parent, Vector3 at, float yaw, float length, int seed)
        {
            var root = Group("FossilRibs", parent, at, yaw);
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Bone * 0.9f);
            var spine = new List<Vector3>();
            for (int k = 0; k <= 8; k++)
            {
                float f = k / 8f;
                spine.Add(new Vector3(0f, 0.3f + Mathf.Sin(f * Mathf.PI) * 0.5f, (f - 0.5f) * length));
            }
            mb.Tube(spine, new List<float> { 0.3f, 0.42f, 0.48f, 0.5f, 0.5f, 0.48f, 0.42f, 0.36f, 0.25f }, 8);
            for (int i = 1; i < 8; i++)
            {
                float size = Mathf.Sin(i / 8f * Mathf.PI) * 0.8f + 0.25f;
                foreach (float side in new[] { -1f, 1f })
                {
                    var rib = new List<Vector3>();
                    var radii = new List<float>();
                    for (int k = 0; k <= 8; k++)
                    {
                        float u = k / 8f;
                        rib.Add(spine[i] + new Vector3(side * Mathf.Sin(u * Mathf.PI * 0.85f) * 3.1f * size, u * 6f * size, 0f));
                        radii.Add(Mathf.Lerp(0.24f, 0.08f, u));
                    }
                    if (i == 3 && side > 0f) { rib.RemoveRange(5, 4); radii.RemoveRange(5, 4); } // one rib snapped off
                    mb.Tube(rib, radii, 6);
                }
            }
            mb.Spawn("Bones", root, Look.Get(Look.Surface.Bone), true);
            Props.Torch(root, root.TransformPoint(new Vector3(2.8f, 0f, length * 0.55f)), 8f, seed);
            return root.gameObject;
        }

        /// <summary>A colossal fossil turtle shell propped up on rocks: climb onto its back, crawl under it to hide.</summary>
        public static GameObject GiantShell(Transform parent, Vector3 at, float yaw, int seed)
        {
            var root = Group("GiantShell", parent, at, yaw);
            var mb = new MeshBuilder().Seed(seed);
            mb.Grit = 0.12f;
            var profile = new List<Vector2>();
            for (int i = 0; i <= 6; i++)
            {
                float a = i / 6f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(Mathf.Cos(a) * 5f + 0.001f, Mathf.Sin(a) * 2.6f));
            }
            // A dome is a lathe from the rim up to the top (normals face out and up).
            mb.Paint(Look.Bone * 0.75f).At(new Vector3(0f, 1.1f, 0f), Quaternion.Euler(10f, 0f, 0f), Vector3.one).Lathe(profile, 20, 0.04f, false, seed);
            mb.Lathe(new[] { profile[6], profile[5], profile[4], profile[3], profile[2], profile[1], profile[0] }, 20, 0.04f, false, seed); // and its underside
            mb.Spawn("Shell", root, Look.Get(Look.Surface.Shell), true);
            foreach (var p in new[] { new Vector3(-3.5f, 0.6f, 2.4f), new Vector3(3.5f, 0.6f, 2.4f), new Vector3(0f, 0.5f, 3.8f) })
                Props.Rock(root, root.TransformPoint(p), new Vector3(1.6f, 1.3f, 1.6f), seed + (int)p.x);
            Hanging(root, root.TransformPoint(new Vector3(0f, 0f, -1.5f)) + Vector3.up * 0.9f, 0.6f, seed); // a lantern left underneath
            return root.gameObject;
        }

        /// <summary>
        /// A leaning, half-drowned stone lighthouse with a spiral of steps up the outside to a platform, and a fire
        /// still burning on top: the light you run towards on Escape.
        /// </summary>
        public static GameObject Lighthouse(Transform parent, Vector3 at, int seed)
        {
            var root = Group("Lighthouse", parent, at, 0f);
            root.rotation = Quaternion.Euler(4f, 0f, -5f);
            const float h = 13f;
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Ash);
            mb.Lathe(new[] { new Vector2(2.3f, -1f), new Vector2(1.9f, h * 0.5f), new Vector2(1.6f, h), new Vector2(0.001f, h + 0.05f) }, 14, 0.04f, false, seed);
            for (int i = 0; i < 22; i++)
            {
                float a = i * 0.6f, y = 0.6f + i * (h - 1.2f) / 22f;
                float r = Mathf.Lerp(2.3f, 1.6f, y / h) + 0.45f;
                mb.At(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one).Box(new Vector3(0.9f, 0.22f, 0.7f));
            }
            mb.At(new Vector3(0f, h + 0.1f, 0f)).Lathe(new[] { new Vector2(2.4f, 0f), new Vector2(2.4f, 0.25f), new Vector2(0.001f, 0.25f) }, 14); // platform
            mb.Spawn("Stone", root, Look.Get(Look.Surface.Rock), true);
            var fire = Props.Torch(root, root.TransformPoint(new Vector3(0.3f, h + 0.3f, 0.2f)), 18f, seed);
            fire.transform.localScale = Vector3.one * 2f;
            return root.gameObject;
        }

        /// <summary>A turtle hut: a low mud dome with a dark doorway and a patched roof. Hide inside.</summary>
        public static GameObject Hut(Transform parent, Vector3 at, float yaw, float size, int seed)
        {
            var root = Group("Hut", parent, at, yaw);
            const int sides = 16;
            var profile = new List<Vector2>();
            for (int i = 0; i <= 5; i++)
            {
                float a = i / 5f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(Mathf.Cos(a) * 2.2f * size + 0.001f, Mathf.Sin(a) * 2f * size));
            }
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Clay);
            // Outside, with a doorway gap facing +Z (side 4 of 16 is +Z), and the inside surface too.
            mb.Lathe(profile, sides, 0.06f, false, seed, (band, side) => band < 3 && (side == 3 || side == 4));
            mb.Paint(Look.Mud * 0.6f).Lathe(profile, sides, 0.06f, true, seed, (band, side) => band < 3 && (side == 3 || side == 4));
            // Sticks and thatch on top.
            mb.Paint(Look.Mud);
            var rng = new System.Random(seed);
            for (int i = 0; i < 7; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a) * 0.9f, 1.75f * size, Mathf.Sin(a) * 0.9f) * size;
                mb.At(Vector3.zero).Tube(new[] { p, p * 0.3f + Vector3.up * 2.4f * size }, new[] { 0.05f, 0.02f }, 4);
            }
            mb.Spawn("Hut", root, Look.Get(Look.Surface.Earth), true);
            return root.gameObject;
        }

        /// <summary>A nest: a raised ring of sand and twigs round a hollow, with eggs in it.</summary>
        public static GameObject Nest(Transform parent, Vector3 at, int eggs, int seed)
        {
            var root = Group("Nest", parent, at, seed * 31f);
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Sand);
            mb.Lathe(new[] { new Vector2(2.1f, 0f), new Vector2(1.7f, 0.45f), new Vector2(1.3f, 0.4f), new Vector2(0.001f, 0.05f) }, 18, 0.08f, false, seed);
            mb.Paint(Look.Mud);
            var rng = new System.Random(seed);
            for (int i = 0; i < 14; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.7f + Vector3.up * 0.4f;
                var d = new Vector3(-Mathf.Sin(a), 0.1f, Mathf.Cos(a)) * 0.6f;
                mb.At(Vector3.zero).Tube(new[] { p - d, p + d }, new[] { 0.03f, 0.02f }, 4);
            }
            mb.Spawn("Nest", root, Look.Get(Look.Surface.Earth), true);
            for (int i = 0; i < eggs; i++)
            {
                float a = i / (float)Mathf.Max(1, eggs) * Mathf.PI * 2f;
                Props.Egg(root, root.position + new Vector3(Mathf.Cos(a) * 0.4f, 0.08f, Mathf.Sin(a) * 0.4f), 0.36f, seed * 10 + i);
            }
            return root.gameObject;
        }

        /// <summary>The home burrow: a mound with a dark hole in it, marked by a ring of stones and two torches.</summary>
        public static GameObject Burrow(Transform parent, Vector3 at, float yaw, int seed)
        {
            var root = Group("HomeBurrow", parent, at, yaw);
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Mud);
            var profile = new List<Vector2>();
            for (int i = 0; i <= 5; i++)
            {
                float a = i / 5f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(Mathf.Cos(a) * 2.6f + 0.001f, Mathf.Sin(a) * 1.4f));
            }
            mb.Lathe(profile, 16, 0.07f, false, seed, (band, side) => band < 2 && side == 4); // the mouth faces +Z
            mb.Paint(Look.Pitch).At(new Vector3(0f, 0.45f, 2.0f), Quaternion.identity, new Vector3(1f, 0.8f, 0.4f)).Ball(0.6f, 8); // darkness inside
            mb.Spawn("Burrow", root, Look.Get(Look.Surface.Earth), true);
            for (int i = 0; i < 8; i++)
            {
                float a = -0.9f + i * 0.26f;
                Props.Rock(root, root.TransformPoint(new Vector3(Mathf.Sin(a) * 3.4f, 0.1f, Mathf.Cos(a) * 3.4f)), new Vector3(0.45f, 0.35f, 0.45f), seed + i, Look.Bone * 0.6f);
            }
            Props.Torch(root, root.TransformPoint(new Vector3(-1.6f, 0f, 3f)), 7f, seed + 1);
            Props.Torch(root, root.TransformPoint(new Vector3(1.6f, 0f, 3f)), 7f, seed + 2);
            return root.gameObject;
        }

        /// <summary>An iron lantern hanging on a rope from a point, with a steady warm glow.</summary>
        public static GameObject Hanging(Transform parent, Vector3 top, float drop, int seed)
        {
            var root = new GameObject("Lantern").transform;
            root.SetParent(parent, false);
            root.position = top;
            var at = Vector3.down * drop;
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Mud);
            mb.Tube(new[] { Vector3.up * 0.2f, at + Vector3.up * 0.2f }, new[] { 0.02f, 0.02f }, 4);
            mb.Paint(Look.Soot).At(at + Vector3.up * 0.17f).Box(new Vector3(0.26f, 0.05f, 0.26f));
            mb.At(at - Vector3.up * 0.17f).Box(new Vector3(0.26f, 0.05f, 0.26f));
            foreach (var c in new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) })
                mb.At(at + c * 0.11f).Box(new Vector3(0.025f, 0.34f, 0.025f));
            mb.Spawn("Cage", root, Look.Get(Look.Surface.Metal), false);
            new MeshBuilder().At(at, Quaternion.identity, new Vector3(1f, 1.3f, 1f)).Ball(0.09f, 6).Spawn("Glass", root, Look.Glow(Look.Ember), false, false);
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = at - Vector3.up * 0.1f;
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.42f);
            l.range = 8f;
            l.intensity = 1.4f;
            l.shadows = LightShadows.None;
            var f = root.gameObject.AddComponent<Flicker>();
            f.target = l;
            f.amount = 0.12f;
            f.speed = 3f;
            return root.gameObject;
        }

        static Transform Group(string name, Transform parent, Vector3 at, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return t;
        }
    }
}
