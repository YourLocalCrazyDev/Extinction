using System.Collections.Generic;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Cuts meshes with a plane, for precise dismemberment: a limb is cut exactly where it was grabbed or
    /// hit, and both cut ends get a clean flat cap (dark flesh with a small bone-white core).
    /// <para>How it works: each renderer's mesh is first baked into world space (<see cref="Baked"/>), so
    /// stretchy limbs (scaled arms) cut where they look. Every triangle is sorted by which side of the
    /// plane its corners are on; triangles that straddle the plane are split into three, and the new
    /// corners on the plane are remembered. Those points are then sorted round their centre and fanned
    /// into a cap. Cross-sections here are convex (arm tubes, flippers), so a fan is a clean cap.</para>
    /// Cheap enough for Quest: limbs are a few hundred triangles and this runs once per cut.
    /// </summary>
    public static class MeshSlicer
    {
        /// <summary>A mesh baked into one space, split by material (one triangle list per material).</summary>
        public class Baked
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<Material> materials = new List<Material>();
            public readonly List<List<int>> tris = new List<List<int>>();

            public bool Empty
            {
                get
                {
                    foreach (var t in tris) if (t.Count > 0) return false;
                    return true;
                }
            }

            /// <summary>The triangle list for a material (made on first use).</summary>
            public List<int> TrisFor(Material m)
            {
                int i = materials.IndexOf(m);
                if (i < 0) { materials.Add(m); tris.Add(new List<int>()); i = materials.Count - 1; }
                return tris[i];
            }

            public int Add(Vector3 v, Vector3 n, Vector2 uv)
            {
                verts.Add(v); normals.Add(n); uvs.Add(uv);
                return verts.Count - 1;
            }

            /// <summary>Appends another baked mesh (materials merge by reference).</summary>
            public void Append(Baked other)
            {
                int start = verts.Count;
                verts.AddRange(other.verts); normals.AddRange(other.normals); uvs.AddRange(other.uvs);
                for (int m = 0; m < other.materials.Count; m++)
                {
                    var list = TrisFor(other.materials[m]);
                    foreach (int i in other.tris[m]) list.Add(i + start);
                }
            }

            /// <summary>Moves every vertex by a matrix (e.g. world space into a piece's local space).</summary>
            public void Transform(Matrix4x4 m)
            {
                var nm = m.inverse.transpose;
                for (int i = 0; i < verts.Count; i++)
                {
                    verts[i] = m.MultiplyPoint3x4(verts[i]);
                    normals[i] = nm.MultiplyVector(normals[i]).normalized;
                }
            }

            public Bounds Bounds()
            {
                if (verts.Count == 0) return new Bounds();
                var b = new Bounds(verts[0], Vector3.zero);
                foreach (var v in verts) b.Encapsulate(v);
                return b;
            }

            /// <summary>Makes a Unity mesh (one submesh per material) and the matching material array.</summary>
            public Mesh ToMesh(out Material[] mats, string name = "Sliced")
            {
                var mesh = new Mesh { name = name };
                if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                var used = new List<Material>();
                var lists = new List<List<int>>();
                for (int i = 0; i < materials.Count; i++)
                    if (tris[i].Count > 0) { used.Add(materials[i]); lists.Add(tris[i]); }
                mesh.subMeshCount = lists.Count;
                for (int i = 0; i < lists.Count; i++) mesh.SetTriangles(lists[i], i);
                mesh.RecalculateBounds();
                mats = used.ToArray();
                return mesh;
            }
        }

        /// <summary>Bakes a renderer's mesh into world space (its scale, including stretchy limbs, applied).</summary>
        public static Baked Bake(MeshRenderer r)
        {
            var b = new Baked();
            var mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return b;
            var mesh = mf.sharedMesh;
            if (!mesh.isReadable) return b; // generated meshes are readable; imported ones must have Read/Write on
            var m = r.localToWorldMatrix;
            var nm = m.inverse.transpose;
            var v = mesh.vertices;
            var n = mesh.normals;
            var uv = mesh.uv;
            for (int i = 0; i < v.Length; i++)
                b.Add(m.MultiplyPoint3x4(v[i]),
                      n.Length == v.Length ? nm.MultiplyVector(n[i]).normalized : Vector3.up,
                      uv.Length == v.Length ? uv[i] : Vector2.zero);
            var mats = r.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var mat = mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null;
                b.TrisFor(mat).AddRange(mesh.GetTriangles(s));
            }
            // A mirrored scale (negative) flips the winding: put it back so faces point out.
            if (m.determinant < 0f)
                foreach (var list in b.tris)
                    for (int i = 0; i < list.Count; i += 3) (list[i + 1], list[i + 2]) = (list[i + 2], list[i + 1]);
            return b;
        }

        /// <summary>
        /// Splits <paramref name="src"/> by a plane. <paramref name="front"/> is the part on the side the
        /// plane's normal points to, <paramref name="back"/> the rest. Each cut face is capped with
        /// <paramref name="flesh"/> (and a smaller <paramref name="bone"/> core when given).
        /// </summary>
        public static void Slice(Baked src, Plane plane, Material flesh, Material bone, out Baked front, out Baked back)
        {
            front = new Baked();
            back = new Baked();
            var cut = new List<Vector3>();
            var mapF = new Dictionary<int, int>();
            var mapB = new Dictionary<int, int>();

            for (int m = 0; m < src.materials.Count; m++)
            {
                var mat = src.materials[m];
                var t = src.tris[m];
                var fT = front.TrisFor(mat);
                var bT = back.TrisFor(mat);
                for (int i = 0; i + 2 < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    float da = plane.GetDistanceToPoint(src.verts[a]);
                    float db = plane.GetDistanceToPoint(src.verts[b]);
                    float dc = plane.GetDistanceToPoint(src.verts[c]);
                    bool fa = da >= 0f, fb = db >= 0f, fc = dc >= 0f;
                    if (fa && fb && fc) { Copy(src, front, mapF, fT, a, b, c); continue; }
                    if (!fa && !fb && !fc) { Copy(src, back, mapB, bT, a, b, c); continue; }

                    // Straddles the plane: rotate the corners so 'a' is the one alone on its side.
                    if (fa == fb) { Rot(ref a, ref b, ref c, ref da, ref db, ref dc); Rot(ref a, ref b, ref c, ref da, ref db, ref dc); }
                    else if (fa == fc) Rot(ref a, ref b, ref c, ref da, ref db, ref dc);
                    // Now a is alone; b and c share a side.
                    bool aFront = da >= 0f;
                    var lone = aFront ? front : back;
                    var pair = aFront ? back : front;
                    var loneMap = aFront ? mapF : mapB;
                    var pairMap = aFront ? mapB : mapF;
                    var loneT = aFront ? fT : bT;
                    var pairT = aFront ? bT : fT;

                    float tab = da / (da - db), tac = da / (da - dc);
                    Vector3 pab = Vector3.Lerp(src.verts[a], src.verts[b], tab);
                    Vector3 pac = Vector3.Lerp(src.verts[a], src.verts[c], tac);
                    Vector3 nab = Vector3.Lerp(src.normals[a], src.normals[b], tab).normalized;
                    Vector3 nac = Vector3.Lerp(src.normals[a], src.normals[c], tac).normalized;
                    Vector2 uab = Vector2.Lerp(src.uvs[a], src.uvs[b], tab);
                    Vector2 uac = Vector2.Lerp(src.uvs[a], src.uvs[c], tac);
                    cut.Add(pab); cut.Add(pac);

                    // Lone side: one triangle a, ab, ac.
                    int la = Map(src, lone, loneMap, a);
                    int lab = lone.Add(pab, nab, uab), lac = lone.Add(pac, nac, uac);
                    loneT.Add(la); loneT.Add(lab); loneT.Add(lac);
                    // Pair side: the quad ab, b, c, ac as two triangles.
                    int pb = Map(src, pair, pairMap, b), pc = Map(src, pair, pairMap, c);
                    int pab2 = pair.Add(pab, nab, uab), pac2 = pair.Add(pac, nac, uac);
                    pairT.Add(pab2); pairT.Add(pb); pairT.Add(pc);
                    pairT.Add(pab2); pairT.Add(pc); pairT.Add(pac2);
                }
            }

            if (cut.Count >= 3 && flesh != null)
            {
                // The front piece's cap faces back along the normal; the back piece's faces forward.
                Cap(front, cut, -plane.normal, flesh, 1f, 0.0f);
                Cap(back, cut, plane.normal, flesh, 1f, 0.0f);
                if (bone != null)
                {
                    Cap(front, cut, -plane.normal, bone, 0.32f, 0.002f);
                    Cap(back, cut, plane.normal, bone, 0.32f, 0.002f);
                }
            }
        }

        static void Rot(ref int a, ref int b, ref int c, ref float da, ref float db, ref float dc)
        {
            (a, b, c) = (b, c, a);
            (da, db, dc) = (db, dc, da);
        }

        static int Map(Baked src, Baked dst, Dictionary<int, int> map, int i)
        {
            if (map.TryGetValue(i, out int j)) return j;
            j = dst.Add(src.verts[i], src.normals[i], src.uvs[i]);
            map[i] = j;
            return j;
        }

        static void Copy(Baked src, Baked dst, Dictionary<int, int> map, List<int> tris, int a, int b, int c)
        {
            tris.Add(Map(src, dst, map, a));
            tris.Add(Map(src, dst, map, b));
            tris.Add(Map(src, dst, map, c));
        }

        /// <summary>
        /// A flat cap over the cut points, facing <paramref name="facing"/>: the points are sorted by angle
        /// round their centre and fanned. <paramref name="shrink"/> scales towards the centre (the bone core);
        /// <paramref name="lift"/> pushes it out a hair so it doesn't flicker against the flesh.
        /// </summary>
        static void Cap(Baked dst, List<Vector3> pts, Vector3 facing, Material mat, float shrink, float lift)
        {
            Vector3 centre = Vector3.zero;
            foreach (var p in pts) centre += p;
            centre /= pts.Count;
            Vector3 u = Vector3.Cross(facing, Mathf.Abs(facing.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 w = Vector3.Cross(facing, u);
            var ring = new List<(float ang, Vector3 p)>();
            foreach (var p in pts)
            {
                Vector3 d = p - centre;
                ring.Add((Mathf.Atan2(Vector3.Dot(d, w), Vector3.Dot(d, u)), p));
            }
            ring.Sort((x, y) => x.ang.CompareTo(y.ang));

            var tris = dst.TrisFor(mat);
            Vector3 off = facing * lift;
            int c = dst.Add(centre + off, facing, new Vector2(0.5f, 0.5f));
            int first = -1, prev = -1;
            Vector3 lastP = new Vector3(float.NaN, 0, 0);
            foreach (var (ang, p) in ring)
            {
                if ((p - lastP).sqrMagnitude < 1e-10f) continue; // duplicates from neighbouring triangles
                lastP = p;
                Vector3 q = centre + (p - centre) * shrink + off;
                int i = dst.Add(q, facing, new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f));
                if (prev >= 0) AddFacing(dst, tris, c, prev, i, facing);
                else first = i;
                prev = i;
            }
            if (first >= 0 && prev != first) AddFacing(dst, tris, c, prev, first, facing);
        }

        /// <summary>Adds a triangle wound so its face points along <paramref name="facing"/>.</summary>
        static void AddFacing(Baked b, List<int> tris, int i0, int i1, int i2, Vector3 facing)
        {
            Vector3 n = Vector3.Cross(b.verts[i1] - b.verts[i0], b.verts[i2] - b.verts[i0]);
            // Unity's face normal is cross(b - a, c - a) (what RecalculateNormals uses): flip if it points the wrong way.
            if (Vector3.Dot(n, facing) < 0f) (i1, i2) = (i2, i1);
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
        }
    }
}
