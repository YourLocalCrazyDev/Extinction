using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Procedural mesh helpers for organic level art: lumpy rocks, heightfields, tubes (logs, trunks),
    /// leaves, domes, rounded boxes and discs. All meshes carry vertex colours and UVs.
    /// </summary>
    public static class MeshKit
    {
        public const string MeshFolder = "Assets/Extinction/Art/Meshes";

        // ------------------------------------------------------------------ assets

        public static Mesh Save(Mesh mesh, string name)
        {
            Directory.CreateDirectory(MeshFolder);
            string path = $"{MeshFolder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        public static Mesh Finish(List<Vector3> v, List<int> t, List<Color> c, List<Vector2> uv, List<Vector3> orient = null, bool keepNormals = false)
        {
            var m = new Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.SetColors(c);
            m.SetUVs(0, uv);
            if (orient != null)
            {
                // Orient every triangle to face the hinted direction, so generators needn't care about winding.
                m.SetNormals(orient);
                FixWinding(m);
                if (!keepNormals) m.RecalculateNormals();
            }
            else
            {
                m.RecalculateNormals();
            }
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        public static Mesh Combine(IEnumerable<(Mesh mesh, Matrix4x4 matrix)> parts)
        {
            var list = new List<CombineInstance>();
            foreach (var (mesh, matrix) in parts)
                list.Add(new CombineInstance { mesh = mesh, transform = matrix });
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.CombineMeshes(list.ToArray(), true, true);
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Tinted(Mesh source, Color color)
        {
            var m = UnityEngine.Object.Instantiate(source);
            var cols = new Color[m.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = color;
            m.colors = cols;
            return m;
        }

        // ------------------------------------------------------------------ noise

        public static float Noise3(Vector3 p) =>
            (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 31.7f, p.z + 11.3f) + Mathf.PerlinNoise(p.z + 57.1f, p.x + 3.9f)) / 3f;

        // ------------------------------------------------------------------ icosphere / rocks

        public static void Icosphere(int subdivisions, out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
                new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
                new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };

            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>();
                var vs = verts;
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    vs.Add(((vs[a] + vs[b]) * 0.5f).normalized);
                    cache[key] = vs.Count - 1;
                    return vs.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
        }

        /// <summary>A lumpy, organic rock. size = full width/height/depth.</summary>
        public static Mesh Rock(int seed, Vector3 size, float lumpiness, Color baseTint, Color topTint, float mossAmount,
            int subdivisions = 3, float uvScale = 0.5f)
        {
            Icosphere(subdivisions, out var dirs, out var tris);
            var rng = new Random(seed);
            var off = new Vector3((float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f);
            var moss = new Color(0.55f, 0.75f, 0.42f);

            var v = new List<Vector3>(dirs.Count);
            var c = new List<Color>(dirs.Count);
            var uv = new List<Vector2>(dirs.Count);
            foreach (var n in dirs)
            {
                float d = 1f
                          + (Noise3(n * 1.3f + off) - 0.5f) * 1.2f * lumpiness
                          + (Noise3(n * 3.5f + off * 2f) - 0.5f) * 0.35f * lumpiness;
                Vector3 p = n * d;
                if (p.y < -0.25f) p.y = -0.25f + (p.y + 0.25f) * 0.35f;
                p = Vector3.Scale(p, size * 0.5f);
                v.Add(p);

                float up = Mathf.Clamp01(n.y * 0.5f + 0.5f);
                Color col = Color.Lerp(baseTint, topTint, up);
                if (n.y > 0.55f) col = Color.Lerp(col, moss, Mathf.Clamp01((n.y - 0.55f) * 3f) * mossAmount);
                c.Add(col);

                Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                Vector2 u = a.y > a.x && a.y > a.z ? new Vector2(p.x, p.z) : a.x > a.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                uv.Add(u * uvScale);
            }
            return Finish(v, tris, c, uv, new List<Vector3>(dirs));
        }

        /// <summary>Small smooth blob (shells, pebbles, eyes) with one colour.</summary>
        public static Mesh Blob(Vector3 size, Color color, int subdivisions = 1)
        {
            Icosphere(subdivisions, out var dirs, out var tris);
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var n = new List<Vector3>();
            foreach (var d in dirs)
            {
                v.Add(Vector3.Scale(d, size * 0.5f));
                n.Add(new Vector3(d.x / Mathf.Max(size.x, 1e-4f), d.y / Mathf.Max(size.y, 1e-4f), d.z / Mathf.Max(size.z, 1e-4f)).normalized);
                c.Add(color);
                uv.Add(new Vector2(d.x * 0.5f + 0.5f, d.z * 0.5f + 0.5f));
            }
            return Finish(v, tris, c, uv, n, keepNormals: true);
        }

        // ------------------------------------------------------------------ heightfield

        public static Mesh Heightfield(float halfSize, int resolution, Func<float, float, float> height,
            Func<float, float, float, Color> color, float uvScale)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            int row = resolution + 1;
            for (int iz = 0; iz <= resolution; iz++)
            for (int ix = 0; ix <= resolution; ix++)
            {
                float x = -halfSize + 2f * halfSize * ix / resolution;
                float z = -halfSize + 2f * halfSize * iz / resolution;
                float y = height(x, z);
                v.Add(new Vector3(x, y, z));
                c.Add(color(x, y, z));
                uv.Add(new Vector2(x, z) * uvScale);
            }
            for (int iz = 0; iz < resolution; iz++)
            for (int ix = 0; ix < resolution; ix++)
            {
                int a = iz * row + ix, b = a + 1, d = a + row, e = d + 1;
                t.AddRange(new[] { a, d, b, b, d, e });
            }
            return Finish(v, t, c, uv);
        }

        // ------------------------------------------------------------------ tubes

        /// <summary>
        /// A tube along a path (logs, trunks, poles, ropes, smiles). Radii per path point.
        /// wobble adds organic noise to the surface. inward flips it (for the inside of a hollow log).
        /// </summary>
        public static Mesh Tube(IList<Vector3> path, IList<float> radii, int sides, Func<int, float, Color> color,
            bool capStart = true, bool capEnd = true, bool inward = false, float wobble = 0f, int seed = 0, float uvScale = 1f)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            var hint = new List<Vector3>();
            var off = new Vector3(seed * 1.31f, seed * 2.17f, seed * 0.73f);

            Vector3 prevTangent = (path[1] - path[0]).normalized;
            Vector3 normal = Vector3.Cross(prevTangent, Mathf.Abs(prevTangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            float along = 0f;

            for (int i = 0; i < path.Count; i++)
            {
                Vector3 tangent = i < path.Count - 1 ? (path[i + 1] - path[i]).normalized : (path[i] - path[i - 1]).normalized;
                if (i > 0)
                {
                    along += Vector3.Distance(path[i], path[i - 1]);
                    var q = Quaternion.FromToRotation(prevTangent, tangent);
                    normal = (q * normal).normalized;
                }
                prevTangent = tangent;
                Vector3 binormal = Vector3.Cross(tangent, normal);

                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    float r = radii[i] * (1f + (wobble > 0 ? (Noise3(path[i] * 1.7f + dir * 0.9f + off) - 0.5f) * 2f * wobble : 0f));
                    v.Add(path[i] + dir * r);
                    hint.Add(inward ? -dir : dir);
                    c.Add(color(i, s / (float)sides));
                    uv.Add(new Vector2(s / (float)sides, along * uvScale));
                }
            }

            int ring = sides + 1;
            for (int i = 0; i < path.Count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * ring + s, b = a + 1, d = a + ring, e = d + 1;
                if (inward) t.AddRange(new[] { a, b, d, b, e, d });
                else t.AddRange(new[] { a, d, b, b, d, e });
            }

            Vector3 startDir = -(path[1] - path[0]).normalized;
            Vector3 endDir = (path[path.Count - 1] - path[path.Count - 2]).normalized;
            if (capStart) Cap(v, c, uv, t, hint, 0, ring, path[0], startDir, color(0, 0));
            if (capEnd) Cap(v, c, uv, t, hint, (path.Count - 1) * ring, ring, path[path.Count - 1], endDir, color(path.Count - 1, 0));
            return Finish(v, t, c, uv, hint);
        }

        static void Cap(List<Vector3> v, List<Color> c, List<Vector2> uv, List<int> t, List<Vector3> hint, int start, int ring,
            Vector3 centre, Vector3 facing, Color col)
        {
            int ci = v.Count;
            v.Add(centre);
            hint.Add(facing);
            c.Add(col);
            uv.Add(new Vector2(0.5f, 0.5f));
            int first = v.Count;
            for (int s = 0; s < ring; s++)
            {
                v.Add(v[start + s]);
                hint.Add(facing);
                c.Add(col);
                uv.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(s * Mathf.PI * 2f / (ring - 1)), 0.5f + 0.5f * Mathf.Sin(s * Mathf.PI * 2f / (ring - 1))));
            }
            for (int s = 0; s < ring - 1; s++)
                t.AddRange(new[] { ci, first + s, first + s + 1 });
        }

        /// <summary>Flat ring between two radii, facing +Y (or -Y when flipped).</summary>
        public static Mesh Annulus(float inner, float outer, int sides, Color color, bool faceDown = false, float wobble = 0f, int seed = 0)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float w = 1f + (wobble > 0 ? (Mathf.PerlinNoise(s * 0.4f + seed, seed * 0.3f) - 0.5f) * 2f * wobble : 0f);
                v.Add(d * inner * w);
                v.Add(d * outer * w);
                c.Add(color); c.Add(color);
                uv.Add(new Vector2(s / (float)sides, 0f));
                uv.Add(new Vector2(s / (float)sides, 1f));
            }
            for (int s = 0; s < sides; s++)
            {
                int a = s * 2, b = a + 1, d = a + 2, e = a + 3;
                if (faceDown) t.AddRange(new[] { a, d, b, b, d, e });
                else t.AddRange(new[] { a, b, d, b, e, d });
            }
            var up = new List<Vector3>(); for (int i = 0; i < v.Count; i++) up.Add(faceDown ? Vector3.down : Vector3.up);
            return Finish(v, t, c, uv, up, keepNormals: true);
        }

        /// <summary>A hollow log standing on end along +Y, centred at the origin.</summary>
        public static Mesh HollowLog(float length, float radius, float thickness, int seed)
        {
            var path = new List<Vector3>();
            var outerR = new List<float>();
            var innerR = new List<float>();
            const int rings = 10;
            var rng = new Random(seed);
            float bendX = (float)(rng.NextDouble() - 0.5) * 0.3f, bendZ = (float)(rng.NextDouble() - 0.5) * 0.3f;
            for (int i = 0; i <= rings; i++)
            {
                float f = i / (float)rings;
                float y = -length * 0.5f + length * f;
                float bend = Mathf.Sin(f * Mathf.PI);
                path.Add(new Vector3(bendX * bend, y, bendZ * bend));
                float r = radius * (1f + 0.06f * Mathf.Sin(f * 9f + seed));
                outerR.Add(r);
                innerR.Add(r - thickness);
            }
            var bark = new Color(0.78f, 0.66f, 0.55f);
            var heart = new Color(0.55f, 0.40f, 0.30f);
            var outer = Tube(path, outerR, 18, (i, s) => bark * (0.9f + 0.1f * ((i + Mathf.RoundToInt(s * 18)) % 2)), false, false, false, 0.08f, seed, 0.5f);
            var inner = Tube(path, innerR, 18, (i, s) => heart, false, false, true, 0.04f, seed + 7, 0.5f);
            var top = Annulus(radius - thickness, radius, 18, new Color(0.92f, 0.82f, 0.62f));
            var bottom = Annulus(radius - thickness, radius, 18, new Color(0.92f, 0.82f, 0.62f), true);
            return Combine(new[]
            {
                (outer, Matrix4x4.identity),
                (inner, Matrix4x4.identity),
                (top, Matrix4x4.Translate(path[rings])),
                (bottom, Matrix4x4.Translate(path[0])),
            });
        }

        // ------------------------------------------------------------------ plants

        /// <summary>A drooping leaf blade along +Z (palm frond / fern leaf), double sided.</summary>
        public static Mesh Frond(float length, float width, float droop, int segments, Color baseColor, Color tipColor, float fold = 0.25f)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float f = i / (float)segments;
                float z = length * f;
                float y = -droop * f * f;
                float w = width * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Min(1f, f * 1.1f + 0.05f))), 0.7f);
                // serrated edge for a hand-made look
                if (i % 2 == 1) w *= 0.8f;
                Color col = Color.Lerp(baseColor, tipColor, f);
                v.Add(new Vector3(-w, y - w * fold, z));
                v.Add(new Vector3(0f, y, z));
                v.Add(new Vector3(w, y - w * fold, z));
                c.Add(col); c.Add(col * 1.1f); c.Add(col);
                uv.Add(new Vector2(0f, f)); uv.Add(new Vector2(0.5f, f)); uv.Add(new Vector2(1f, f));
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 3;
                t.AddRange(new[] { a, a + 3, a + 1, a + 1, a + 3, a + 4, a + 1, a + 4, a + 2, a + 2, a + 4, a + 5 });
            }
            var front = Finish(v, t, c, uv);

            var back = UnityEngine.Object.Instantiate(front);
            var bt = back.triangles;
            for (int i = 0; i < bt.Length; i += 3) (bt[i + 1], bt[i + 2]) = (bt[i + 2], bt[i + 1]);
            back.triangles = bt;
            var bn = back.normals;
            for (int i = 0; i < bn.Length; i++) bn[i] = -bn[i];
            back.normals = bn;
            return Combine(new[] { (front, Matrix4x4.identity), (back, Matrix4x4.identity) });
        }

        // ------------------------------------------------------------------ shapes

        /// <summary>Hemisphere dome (y up), open at the bottom, with planar UVs over the top.</summary>
        public static Mesh Dome(float radius, float height, int lat, int lon, Color color, float lip = 0f)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= lat; i++)
            {
                float phi = i / (float)lat * Mathf.PI * 0.5f; // 0 = top
                for (int j = 0; j <= lon; j++)
                {
                    float th = j / (float)lon * Mathf.PI * 2f;
                    float r = Mathf.Sin(phi) * radius * (i == lat ? 1f + lip : 1f);
                    var p = new Vector3(Mathf.Cos(th) * r, Mathf.Cos(phi) * height, Mathf.Sin(th) * r);
                    v.Add(p);
                    c.Add(color);
                    uv.Add(new Vector2(p.x / (radius * 2f) + 0.5f, p.z / (radius * 2f) + 0.5f) * 2f);
                }
            }
            int row = lon + 1;
            for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = i * row + j, b = a + 1, d = a + row, e = d + 1;
                t.AddRange(new[] { a, b, d, b, e, d });
            }
            var hint = new List<Vector3>(); foreach (var pt in v) hint.Add(new Vector3(pt.x / radius, pt.y / Mathf.Max(height, 1e-4f), pt.z / radius).normalized);
            return Finish(v, t, c, uv, hint);
        }

        /// <summary>Box with rounded edges (CRT monitor, keycaps, sign boards).</summary>
        public static Mesh RoundedBox(Vector3 size, float radius, int segments, Color color)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            Vector3 half = size * 0.5f;
            Vector3 inner = new Vector3(Mathf.Max(0, half.x - radius), Mathf.Max(0, half.y - radius), Mathf.Max(0, half.z - radius));

            Vector3[] faceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var fn in faceN)
            {
                Vector3 u = fn.y != 0 ? Vector3.right : Vector3.Cross(Vector3.up, fn);
                Vector3 w = Vector3.Cross(fn, u);
                int start = v.Count;
                for (int i = 0; i <= segments; i++)
                for (int j = 0; j <= segments; j++)
                {
                    Vector3 p = fn + u * (i / (float)segments * 2f - 1f) + w * (j / (float)segments * 2f - 1f);
                    Vector3 point = Vector3.Scale(p, half);
                    Vector3 core = new Vector3(Mathf.Clamp(point.x, -inner.x, inner.x), Mathf.Clamp(point.y, -inner.y, inner.y), Mathf.Clamp(point.z, -inner.z, inner.z));
                    Vector3 dir = point - core;
                    dir = dir.sqrMagnitude < 1e-8f ? fn : dir.normalized;
                    v.Add(core + dir * radius);
                    n.Add(dir);
                    c.Add(color);
                    uv.Add(new Vector2(i / (float)segments, j / (float)segments));
                }
                int row = segments + 1;
                for (int i = 0; i < segments; i++)
                for (int j = 0; j < segments; j++)
                {
                    int a = start + i * row + j, b = a + 1, d = a + row, e = d + 1;
                    t.AddRange(new[] { a, b, d, b, e, d });
                }
            }
            var mesh = Finish(v, t, c, uv, n, keepNormals: true);
            // Make sure faces point outward whatever the axis order did.
            FixWinding(mesh);
            return mesh;
        }

        static void FixWinding(Mesh mesh)
        {
            var verts = mesh.vertices;
            var normals = mesh.normals;
            var tris = mesh.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                Vector3 faceNormal = Vector3.Cross(b - a, c - a);
                Vector3 avg = normals[tris[i]] + normals[tris[i + 1]] + normals[tris[i + 2]];
                if (Vector3.Dot(faceNormal, avg) < 0)
                    (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            }
            mesh.triangles = tris;
        }

        /// <summary>Flat disc facing +Y, optional wobbly edge; colour from centre to edge.</summary>
        public static Mesh Disc(float radius, int sides, Color centre, Color edge, float wobble = 0f, int seed = 0, float uvScale = 1f)
        {
            var v = new List<Vector3> { Vector3.zero };
            var c = new List<Color> { centre };
            var uv = new List<Vector2> { Vector2.zero };
            var t = new List<int>();
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                float w = 1f + (wobble > 0 ? (Mathf.PerlinNoise(Mathf.Cos(a) * 1.5f + seed, Mathf.Sin(a) * 1.5f + seed) - 0.5f) * 2f * wobble : 0f);
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * w;
                v.Add(p);
                c.Add(edge);
                uv.Add(new Vector2(p.x, p.z) * uvScale);
            }
            for (int s = 1; s <= sides; s++)
                t.AddRange(new[] { 0, s + 1, s });
            var up = new List<Vector3>(); for (int i = 0; i < v.Count; i++) up.Add(Vector3.up);
            return Finish(v, t, c, uv, up, keepNormals: true);
        }
    }
}
