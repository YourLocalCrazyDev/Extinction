using System.Collections.Generic;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Cuts meshes with a plane, for dismemberment at the exact hit point. Each renderer's mesh is first copied
    /// into world space (so a stretched arm cuts where it looks); every triangle is kept on one side, or split in
    /// three where it crosses the plane; the new edge points on the plane are fanned into flat caps, so both cut
    /// ends get a clean face: dark flesh with a smaller bone-white core in the middle.
    /// Limbs are a few hundred triangles and this runs once per cut, so it's fine on Quest.
    /// </summary>
    public static class Slicer
    {
        /// <summary>Triangles in world space, grouped by material.</summary>
        public class Piece
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly Dictionary<Material, List<int>> tris = new Dictionary<Material, List<int>>();

            public bool Empty { get { foreach (var t in tris.Values) if (t.Count > 0) return false; return true; } }

            public List<int> For(Material m) { if (!tris.TryGetValue(m, out var l)) tris[m] = l = new List<int>(); return l; }

            public int Add(Vector3 p, Color col, Vector2 u) { v.Add(p); c.Add(col); uv.Add(u); return v.Count - 1; }

            public void Append(Piece o)
            {
                int s = v.Count;
                v.AddRange(o.v); c.AddRange(o.c); uv.AddRange(o.uv);
                foreach (var kv in o.tris) { var l = For(kv.Key); foreach (int i in kv.Value) l.Add(i + s); }
            }

            public Bounds Bounds()
            {
                var b = new Bounds(v.Count > 0 ? v[0] : Vector3.zero, Vector3.zero);
                foreach (var p in v) b.Encapsulate(p);
                return b;
            }

            /// <summary>A Unity mesh (one submesh per material), with its vertices moved by <paramref name="offset"/>.</summary>
            public Mesh ToMesh(Vector3 offset, out Material[] mats)
            {
                var m = new Mesh { name = "Severed" };
                var verts = new List<Vector3>(v.Count);
                foreach (var p in v) verts.Add(p + offset);
                m.SetVertices(verts);
                m.SetColors(c);
                m.SetUVs(0, uv);
                var used = new List<Material>();
                foreach (var kv in tris) if (kv.Value.Count > 0) used.Add(kv.Key);
                m.subMeshCount = used.Count;
                for (int i = 0; i < used.Count; i++) m.SetTriangles(tris[used[i]], i);
                m.RecalculateNormals(); // flat-ish: shared vertices are rare in our meshes
                m.RecalculateBounds();
                mats = used.ToArray();
                return m;
            }
        }

        /// <summary>Copies a renderer's mesh into world space.</summary>
        public static Piece Bake(MeshRenderer r)
        {
            var p = new Piece();
            var mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return p;
            var mesh = mf.sharedMesh;
            var m = r.localToWorldMatrix;
            var verts = mesh.vertices; var cols = mesh.colors; var uvs = mesh.uv;
            for (int i = 0; i < verts.Length; i++)
                p.Add(m.MultiplyPoint3x4(verts[i]), cols.Length == verts.Length ? cols[i] : Color.white, uvs.Length == verts.Length ? uvs[i] : Vector2.zero);
            var mats = r.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var list = p.For(mats[Mathf.Min(s, mats.Length - 1)]);
                var t = mesh.GetTriangles(s);
                bool flip = m.determinant < 0f;
                for (int i = 0; i < t.Length; i += 3)
                {
                    list.Add(t[i]);
                    list.Add(flip ? t[i + 2] : t[i + 1]);
                    list.Add(flip ? t[i + 1] : t[i + 2]);
                }
            }
            return p;
        }

        /// <summary>
        /// Splits a piece by a plane: <paramref name="front"/> is the side the normal points to. Both get capped.
        /// </summary>
        public static void Cut(Piece src, Plane plane, Material flesh, Material bone, out Piece front, out Piece back)
        {
            front = new Piece(); back = new Piece();
            var edge = new List<Vector3>();
            var mapF = new Dictionary<int, int>(); var mapB = new Dictionary<int, int>();
            foreach (var kv in src.tris)
            {
                var t = kv.Value;
                var fT = front.For(kv.Key); var bT = back.For(kv.Key);
                for (int i = 0; i + 2 < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    float da = plane.GetDistanceToPoint(src.v[a]), db = plane.GetDistanceToPoint(src.v[b]), dc = plane.GetDistanceToPoint(src.v[c]);
                    bool fa = da >= 0f, fb = db >= 0f, fc = dc >= 0f;
                    if (fa && fb && fc) { Keep(src, front, mapF, fT, a, b, c); continue; }
                    if (!fa && !fb && !fc) { Keep(src, back, mapB, bT, a, b, c); continue; }
                    // Rotate so 'a' is the corner alone on its side (keeps the winding).
                    if (fa == fb) { (a, b, c) = (c, a, b); (da, db, dc) = (dc, da, db); }
                    else if (fa == fc) { (a, b, c) = (b, c, a); (da, db, dc) = (db, dc, da); }
                    bool aFront = da >= 0f;
                    var lone = aFront ? front : back; var pair = aFront ? back : front;
                    var lm = aFront ? mapF : mapB; var pm = aFront ? mapB : mapF;
                    var lt = aFront ? fT : bT; var pt = aFront ? bT : fT;
                    float tab = da / (da - db), tac = da / (da - dc);
                    Vector3 pab = Vector3.Lerp(src.v[a], src.v[b], tab), pac = Vector3.Lerp(src.v[a], src.v[c], tac);
                    Color cab = Color.Lerp(src.c[a], src.c[b], tab), cac = Color.Lerp(src.c[a], src.c[c], tac);
                    Vector2 uab = Vector2.Lerp(src.uv[a], src.uv[b], tab), uac = Vector2.Lerp(src.uv[a], src.uv[c], tac);
                    edge.Add(pab); edge.Add(pac);
                    int la = Map(src, lone, lm, a);
                    lt.Add(la); lt.Add(lone.Add(pab, cab, uab)); lt.Add(lone.Add(pac, cac, uac));
                    int pb = Map(src, pair, pm, b), pc = Map(src, pair, pm, c);
                    int qab = pair.Add(pab, cab, uab), qac = pair.Add(pac, cac, uac);
                    pt.Add(qab); pt.Add(pb); pt.Add(pc);
                    pt.Add(qab); pt.Add(pc); pt.Add(qac);
                }
            }
            if (edge.Count < 3) return;
            Cap(front, edge, -plane.normal, flesh, 1f, 0f);
            Cap(back, edge, plane.normal, flesh, 1f, 0f);
            Cap(front, edge, -plane.normal, bone, 0.33f, 0.003f);
            Cap(back, edge, plane.normal, bone, 0.33f, 0.003f);
        }

        static int Map(Piece src, Piece dst, Dictionary<int, int> map, int i)
        {
            if (!map.TryGetValue(i, out int j)) map[i] = j = dst.Add(src.v[i], src.c[i], src.uv[i]);
            return j;
        }

        static void Keep(Piece src, Piece dst, Dictionary<int, int> map, List<int> t, int a, int b, int c)
        {
            t.Add(Map(src, dst, map, a)); t.Add(Map(src, dst, map, b)); t.Add(Map(src, dst, map, c));
        }

        /// <summary>A flat cap over the cut: edge points sorted by angle round their middle, fanned, facing <paramref name="facing"/>.</summary>
        static void Cap(Piece dst, List<Vector3> pts, Vector3 facing, Material mat, float shrink, float lift)
        {
            Vector3 mid = Vector3.zero;
            foreach (var p in pts) mid += p;
            mid /= pts.Count;
            Vector3 u = Vector3.Cross(facing, Mathf.Abs(facing.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(facing, u);
            var ring = new List<(float a, Vector3 p)>();
            foreach (var p in pts) ring.Add((Mathf.Atan2(Vector3.Dot(p - mid, w), Vector3.Dot(p - mid, u)), p));
            ring.Sort((x, y) => x.a.CompareTo(y.a));
            var t = dst.For(mat);
            Vector3 off = facing * lift;
            int centre = dst.Add(mid + off, Color.white, Vector2.one * 0.5f);
            int first = -1, prev = -1;
            Vector3 last = new Vector3(float.NaN, 0f, 0f);
            foreach (var (a, p) in ring)
            {
                if ((p - last).sqrMagnitude < 1e-10f) continue;
                last = p;
                int i = dst.Add(mid + (p - mid) * shrink + off, Color.white, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f + Vector2.one * 0.5f);
                if (prev >= 0) Face(dst, t, centre, prev, i, facing); else first = i;
                prev = i;
            }
            if (first >= 0 && prev != first) Face(dst, t, centre, prev, first, facing);
        }

        /// <summary>A triangle wound so its face (Unity: cross(b-a, c-a)) points along <paramref name="facing"/>.</summary>
        static void Face(Piece d, List<int> t, int a, int b, int c, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(d.v[b] - d.v[a], d.v[c] - d.v[a]), facing) < 0f) (b, c) = (c, b);
            t.Add(a); t.Add(b); t.Add(c);
        }
    }
}
