using System.Collections.Generic;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// Trees and growing things, built in code: jungle trees (thick climbable trunks with buttress roots and
    /// a dark leaf crown), palms, fallen logs, glowing mushroom clusters, bush clumps and hanging vines.
    /// Everything solid has a collider, so it's cover, and something to climb with your arms.
    /// </summary>
    public static class Plants
    {
        /// <summary>A big jungle tree: buttress roots, a thick leaning trunk, a few branches, a heavy leaf crown.</summary>
        public static GameObject JungleTree(Transform parent, Vector3 at, float height, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var root = new GameObject("JungleTree").transform;
            root.SetParent(parent, false);
            root.position = at;

            var wood = new MeshBuilder().Seed(seed).Paint(Look.Mud);
            Vector3 lean = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 1.2f;
            var trunk = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float f = i / 6f;
                trunk.Add(Vector3.up * height * f + lean * f * f + new Vector3(Mathf.Sin(f * 5f + seed) * 0.15f, 0f, Mathf.Cos(f * 4f + seed) * 0.15f));
                radii.Add(Mathf.Lerp(0.75f, 0.28f, f));
            }
            wood.Tube(trunk, radii, 9);
            // Buttress roots: flared fins round the base, good handholds.
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + R();
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                wood.Tube(new[] { Vector3.up * 1.6f, dir * 0.9f + Vector3.up * 0.6f, dir * 1.8f - Vector3.up * 0.1f }, new[] { 0.3f, 0.22f, 0.08f }, 5);
            }
            // Branches reaching out from the top third.
            var crowns = new List<Vector3> { trunk[6] };
            for (int i = 0; i < 3; i++)
            {
                float a = R() * Mathf.PI * 2f;
                var from = trunk[4 + (i % 2)];
                var to = from + new Vector3(Mathf.Cos(a), 0.4f, Mathf.Sin(a)) * (2.2f + R() * 1.5f);
                wood.Tube(new[] { from, Vector3.Lerp(from, to, 0.5f) + Vector3.up * 0.4f, to }, new[] { 0.2f, 0.13f, 0.06f }, 6);
                crowns.Add(to);
            }
            wood.Spawn("Wood", root, Look.Get(Look.Surface.Bark), true);

            var leaves = new MeshBuilder().Seed(seed + 1);
            leaves.Grit = 0.15f;
            foreach (var c in crowns)
                for (int k = 0; k < 3; k++)
                {
                    leaves.Paint(Look.DeepMoss * (0.8f + R() * 0.4f));
                    leaves.At(c + new Vector3(R() - 0.5f, R() * 0.6f, R() - 0.5f) * 1.6f, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(2.2f, 1.1f, 2.2f) * (0.8f + R() * 0.5f))
                          .Ball(1f, 8, 0.3f, seed + k);
                }
            leaves.Spawn("Leaves", root, Look.Get(Look.Surface.Leaf), false);
            return root.gameObject;
        }

        /// <summary>A palm: a curving ringed trunk and a crown of drooping fronds.</summary>
        public static GameObject Palm(Transform parent, Vector3 at, float height, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var root = new GameObject("Palm").transform;
            root.SetParent(parent, false);
            root.position = at;
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Clay);
            Vector3 bend = new Vector3(R() - 0.5f, 0f, R() - 0.5f).normalized * height * 0.25f;
            var trunk = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= 8; i++)
            {
                float f = i / 8f;
                trunk.Add(Vector3.up * height * f + bend * f * f);
                radii.Add(Mathf.Lerp(0.26f, 0.15f, f) * (i % 2 == 0 ? 1f : 0.9f)); // ringed
            }
            mb.Tube(trunk, radii, 7);
            mb.Spawn("Trunk", root, Look.Get(Look.Surface.Bark), true);
            var fronds = new MeshBuilder().Seed(seed + 1);
            var top = trunk[8];
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + R() * 0.3f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                fronds.Paint(Look.Moss * (0.7f + R() * 0.3f));
                fronds.At(Vector3.zero).Tube(new[] { top, top + dir * 1.3f + Vector3.up * 0.4f, top + dir * 2.6f - Vector3.up * 0.6f, top + dir * 3.2f - Vector3.up * 1.6f },
                    new[] { 0.16f, 0.22f, 0.14f, 0.02f }, 4);
            }
            fronds.Spawn("Fronds", root, Look.Get(Look.Surface.Leaf), false);
            return root.gameObject;
        }

        /// <summary>A fallen log, hollow at the ends: cover to hide behind, or crawl along.</summary>
        public static GameObject Log(Transform parent, Vector3 at, float length, float yaw, int seed)
        {
            var mb = new MeshBuilder().Seed(seed).Paint(Look.Mud);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var a = rot * new Vector3(-length / 2f, 0.4f, 0f);
            var b = rot * new Vector3(length / 2f, 0.35f, 0f);
            mb.Tube(new[] { a, Vector3.Lerp(a, b, 0.5f) + Vector3.up * 0.08f, b }, new[] { 0.42f, 0.45f, 0.38f }, 8);
            mb.Paint(Look.Moss).At(Vector3.Lerp(a, b, 0.3f) + Vector3.up * 0.38f, rot, new Vector3(1.2f, 0.12f, 0.5f)).Ball(1f, 6, 0.3f, seed);
            var go = mb.Spawn("Log", parent, Look.Get(Look.Surface.Bark), true);
            go.transform.position = at;
            return go;
        }

        /// <summary>A cluster of pale glowing mushrooms with a soft cold light: the jungle's own lamps.</summary>
        public static GameObject Mushrooms(Transform parent, Vector3 at, float scale, int seed, bool light = true)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var root = new GameObject("Mushrooms").transform;
            root.SetParent(parent, false);
            root.position = at;
            var stems = new MeshBuilder().Seed(seed).Paint(Look.Bone * 0.8f);
            var caps = new MeshBuilder().Seed(seed + 1).Paint(Color.white);
            int n = 4 + rng.Next(4);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.9f * scale;
                float h = (0.2f + R() * 0.5f) * scale, r = (0.08f + R() * 0.12f) * scale;
                stems.At(p).Tube(new[] { Vector3.zero, new Vector3(0.02f, h * 0.6f, 0f), new Vector3(0f, h, 0.01f) }, new[] { r * 0.35f, r * 0.28f, r * 0.3f }, 6);
                caps.At(p + Vector3.up * h, Quaternion.Euler(R() * 12f, 0f, R() * 12f), new Vector3(1f, 0.45f, 1f)).Ball(r, 8);
            }
            stems.Spawn("Stems", root, Look.Get(Look.Surface.Bone), false);
            caps.Spawn("Caps", root, Look.Glow(new Color(0.35f, 0.8f, 0.85f)), false, false);
            if (light)
            {
                var l = new GameObject("Glow").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.localPosition = Vector3.up * 0.5f * scale;
                l.type = LightType.Point;
                l.color = new Color(0.35f, 0.85f, 0.9f);
                l.range = 3.5f * scale;
                l.intensity = 0.9f;
                l.shadows = LightShadows.None;
            }
            return root.gameObject;
        }

        /// <summary>A thick clump of bushes: cover you can crouch behind (solid at the base).</summary>
        public static GameObject Bush(Transform parent, Vector3 at, float size, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var mb = new MeshBuilder().Seed(seed);
            mb.Grit = 0.18f;
            for (int i = 0; i < 5; i++)
            {
                mb.Paint(Look.DeepMoss * (0.75f + R() * 0.5f));
                mb.At(new Vector3(R() - 0.5f, 0.35f + R() * 0.3f, R() - 0.5f) * size, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * size * (0.5f + R() * 0.3f)).Ball(1f, 7, 0.35f, seed + i);
            }
            var go = mb.Spawn("Bush", parent, Look.Get(Look.Surface.Leaf), true);
            go.transform.position = at;
            return go;
        }

        /// <summary>Vines hanging from a height down to just above the ground (to look at, and to swing on: they're solid).</summary>
        public static void Vines(MeshBuilder mb, Vector3 top, float length, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var path = new List<Vector3>();
            var radii = new List<float>();
            for (int k = 0; k <= 5; k++)
            {
                float f = k / 5f;
                path.Add(top + new Vector3(Mathf.Sin(f * 3f + seed) * 0.2f, -length * f, Mathf.Cos(f * 2f + seed) * 0.15f));
                radii.Add(Mathf.Lerp(0.07f, 0.03f, f));
            }
            mb.Paint(Look.Moss * (0.6f + R() * 0.3f)).At(Vector3.zero).Tube(path, radii, 5);
        }
    }
}
