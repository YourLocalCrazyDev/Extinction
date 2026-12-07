using System.Collections.Generic;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Natural barriers that make the maps' routes wind and branch instead of letting you walk straight
    /// across: rock ridges, dense bush walls, fallen giant trees, log bridges over ravines, plus helpers
    /// for carving ravines and raising dune ridges in a map's height function. Barriers are about 2 m tall:
    /// too high to walk or hop over, but you can climb them with your arms (shortcuts for good climbers).
    /// The AI walks round them on the navmesh.
    /// </summary>
    public static partial class MapBuilder
    {
        /// <summary>Distance in XZ from (x, z) to a polyline.</summary>
        static float PolyDist(float x, float z, Vector2[] line)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int i = 0; i < line.Length - 1; i++)
                best = Mathf.Min(best, SegDist(p, line[i], line[i + 1]));
            return best;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float u = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (a + ab * u - p).magnitude;
        }

        /// <summary>Points every `spacing` metres along a polyline, nudged a little so it doesn't look ruled.</summary>
        static List<Vector2> Along(Vector2[] line, float spacing, float jitter)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / spacing));
                for (int k = 0; k < n; k++)
                {
                    var p = Vector2.Lerp(a, b, k / (float)n);
                    pts.Add(p + new Vector2(Range(-jitter, jitter), Range(-jitter, jitter)));
                }
            }
            pts.Add(line[line.Length - 1]);
            return pts;
        }

        /// <summary>A ridge of big overlapping boulders (about 0.55 x size tall) along a line.</summary>
        static void RockRidge(Transform parent, Vector2[] line, float size, int seed, float moss)
        {
            var ridge = Group("RockRidge", parent, Vector3.zero);
            int k = 0;
            foreach (var p in Along(line, size * 0.5f, size * 0.08f))
                Rock(ridge, p.x, p.y, size * Range(0.85f, 1.1f), seed + k++, moss);
        }

        /// <summary>A dense wall of jungle bushes (lumpy leaf blobs with colliders) with ferns at its foot.</summary>
        static void BushWall(Transform parent, Vector2[] line, float height, int seed)
        {
            var wall = Group("BushWall", parent, Vector3.zero);
            int k = 0;
            foreach (var p in Along(line, 1.5f, 0.25f))
            {
                var size = new Vector3(Range(2.4f, 3f), height * Range(0.95f, 1.15f), Range(2.2f, 2.8f));
                var mesh = Save(MeshKit.Rock(seed * 31 + k, size, 0.45f, new Color(0.7f, 0.85f, 0.65f), new Color(1.05f, 1.12f, 0.9f), 0f, 2), "Bush");
                MeshObject("Bush", wall, mesh, StyleKit.Canopy, OnGround(p.x, p.y, size.y * 0.38f), Quaternion.Euler(0f, Range(0f, 360f), 0f), true);
                if (k % 2 == 0)
                    LobbyBuilder.BuildFern(wall, $"WallFern_{seed}_{k}", OnGround(p.x + Range(-1.2f, 1.2f), p.y + Range(-1.2f, 1.2f), -0.05f), Range(1.1f, 1.6f));
                k++;
            }
        }

        /// <summary>A huge fallen tree lying across the ground: trunk, a torn-up root plate at one end, a few broken branches.</summary>
        static void FallenTree(Transform parent, Vector2 from, Vector2 to, float radius, int seed)
        {
            var tree = Group("FallenTree", parent, OnGround(from.x, from.y));
            var a = OnGround(from.x, from.y, radius * 0.85f);
            var b = OnGround(to.x, to.y, radius * 0.6f);
            Stick(tree, a, b, radius, radius * 0.6f, StyleKit.Bark, seed, true);
            // The root plate: a ragged disc of roots and earth standing up at the base.
            var dir = (b - a).normalized;
            var plate = Save(MeshKit.Rock(seed, new Vector3(radius * 4.2f, radius * 3.8f, radius * 1.2f), 0.6f,
                new Color(0.55f, 0.42f, 0.32f), new Color(0.75f, 0.62f, 0.45f), 0.3f, 2), "RootPlate");
            MeshObject("RootPlate", tree, plate, StyleKit.Root, a - dir * radius * 0.6f, Quaternion.LookRotation(dir), true);
            for (int k = 0; k < 4; k++)
            {
                float f = Range(0.3f, 0.85f);
                var at = Vector3.Lerp(a, b, f);
                var side = Vector3.Cross(dir, Vector3.up).normalized * (k % 2 == 0 ? 1f : -1f);
                var tip = at + side * Range(1.2f, 2.2f) + Vector3.up * Range(0.5f, 1.8f) + dir * Range(-0.5f, 0.8f);
                Stick(tree, at + Vector3.up * radius * 0.4f, tip, radius * 0.3f, 0.06f, StyleKit.Bark, seed + 10 + k, false);
            }
            MeshObject("TrunkMoss", tree, Save(MeshKit.Blob(new Vector3(radius * 1.4f, 0.18f, (b - a).magnitude * 0.6f), Color.white, 2), "TrunkMoss"),
                StyleKit.Moss, Vector3.Lerp(a, b, 0.45f) + Vector3.up * radius * 0.9f, Quaternion.LookRotation(dir), false);
        }

        /// <summary>A walkable bridge of lashed logs and a plank deck between two banks (over a ravine).</summary>
        static void LogBridge(Transform parent, Vector2 from, Vector2 to, float width, int seed)
        {
            var bridge = Group("LogBridge", parent, OnGround(from.x, from.y));
            var a = OnGround(from.x, from.y, 0.12f);
            var b = OnGround(to.x, to.y, 0.12f);
            var dir = (b - a);
            float len = dir.magnitude;
            dir /= len;
            var side = Vector3.Cross(dir, Vector3.up).normalized;
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            MeshObject("Deck", bridge, Save(MeshKit.RoundedBox(new Vector3(width, 0.18f, len + 1.2f), 0.06f, 2, new Color(0.95f, 0.88f, 0.78f)), "BridgeDeck"),
                StyleKit.Wood, (a + b) * 0.5f, rot, true);
            foreach (float s in new[] { -1f, 1f })
                Stick(bridge, a + side * s * width * 0.5f - dir * 0.6f, b + side * s * width * 0.5f + dir * 0.6f, 0.16f, 0.14f, StyleKit.Driftwood, seed + (int)s, false);
        }

        /// <summary>A raised dune ridge: add this to a height function (steep enough that you climb, not walk, over it).</summary>
        static float Ridge(float x, float z, Vector2[] line, float height, float halfWidth)
        {
            float d = PolyDist(x, z, line);
            float bump = 1f - Smooth(halfWidth * 0.25f, halfWidth, d);
            float wobble = 0.85f + 0.3f * Mathf.PerlinNoise(x * 0.25f + 3f, z * 0.25f + 9f);
            return height * bump * wobble;
        }
    }
}
