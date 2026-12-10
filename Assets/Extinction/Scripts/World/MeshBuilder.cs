using System;
using System.Collections.Generic;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// Builds meshes in code: every model and every piece of the world in Extinction comes from here.
    /// <para>Shapes are added in place (with a transform) to one growing mesh, so a whole prop becomes one
    /// mesh (one draw call). Colours go in the vertex colours (tinting the shared pixel texture), and UVs are
    /// projected per face in world-sized units (<see cref="TexelsPerMetre"/>): a pixel is the same size on a
    /// pebble and on a cliff, and nothing is ever stretched.</para>
    /// Faces are flat-shaded (each triangle its own normal) for the chunky, faceted look.
    /// </summary>
    public class MeshBuilder
    {
        /// <summary>How many texture pixels per metre (textures are 32 px, so one tile every 32/16 = 2 m).</summary>
        public const float TexelsPerMetre = 16f;

        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();

        /// <summary>Where the next shape goes (position, rotation, scale), relative to the mesh's origin.</summary>
        public Matrix4x4 Transform = Matrix4x4.identity;
        /// <summary>The colour of the next shape (multiplied with the texture).</summary>
        public Color Color = Color.white;
        /// <summary>Random colour wobble per face (0 = none), for a hand-made, weathered look.</summary>
        public float Grit = 0.06f;
        System.Random _rng = new System.Random(1);

        public int VertexCount => _v.Count;

        public MeshBuilder Seed(int seed) { _rng = new System.Random(seed); return this; }

        /// <summary>Places the next shapes at a position / rotation / scale.</summary>
        public MeshBuilder At(Vector3 pos, Quaternion rot, Vector3 scale) { Transform = Matrix4x4.TRS(pos, rot, scale); return this; }
        public MeshBuilder At(Vector3 pos) => At(pos, Quaternion.identity, Vector3.one);
        public MeshBuilder Paint(Color c) { Color = c; return this; }

        // ------------------------------------------------------------------ the one primitive: a triangle

        /// <summary>
        /// Adds a triangle (corners in local shape space, before <see cref="Transform"/>), wound clockwise as seen
        /// from the side it faces. Flat-shaded, with world-scaled UVs from the face's main axis.
        /// </summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            a = Transform.MultiplyPoint3x4(a); b = Transform.MultiplyPoint3x4(b); c = Transform.MultiplyPoint3x4(c);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return; // degenerate
            n.Normalize();
            float wobble = 1f + ((float)_rng.NextDouble() - 0.5f) * 2f * Grit;
            var col = new Color(Color.r * wobble, Color.g * wobble, Color.b * wobble, Color.a);
            int i = _v.Count;
            foreach (var p in new[] { a, b, c })
            {
                _v.Add(p);
                _n.Add(n);
                _c.Add(col);
                _uv.Add(Project(p, n));
            }
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>World-sized UVs: drop the axis the face points along most.</summary>
        static Vector2 Project(Vector3 p, Vector3 n)
        {
            float s = TexelsPerMetre / 32f;
            Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (a.y >= a.x && a.y >= a.z) return new Vector2(p.x, p.z) * s;
            if (a.x >= a.z) return new Vector2(p.z, p.y) * s;
            return new Vector2(p.x, p.y) * s;
        }

        // ------------------------------------------------------------------ shapes

        /// <summary>A box of a size, centred on the origin.</summary>
        public MeshBuilder Box(Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(int x, int y, int z) => new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));   // front (-z)
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));       // back
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1));   // left
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));       // right
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));       // top
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));   // bottom
            return this;
        }

        /// <summary>
        /// A lathe: a profile of (radius, height) points spun round the Y axis. The workhorse for round things
        /// (heads, bodies, eggs, nests, the lobby bowl, drop shafts). <paramref name="noise"/> roughens the surface
        /// (fraction of the radius); <paramref name="inside"/> faces the surface inwards (bowls, shafts).
        /// </summary>
        /// <paramref name="skip"/> (profile band, side) leaves holes, e.g. a tunnel mouth in a wall.
        public MeshBuilder Lathe(IList<Vector2> profile, int sides, float noise = 0f, bool inside = false, int noiseSeed = 0,
            Func<int, int, bool> skip = null)
        {
            var rings = new Vector3[profile.Count][];
            for (int i = 0; i < profile.Count; i++)
            {
                rings[i] = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    float r = profile[i].x;
                    if (noise > 0f && r > 1e-4f)
                        r *= 1f + (Mathf.PerlinNoise(noiseSeed * 7.1f + s * 0.9f, noiseSeed * 3.3f + i * 0.9f) - 0.5f) * 2f * noise;
                    rings[i][s] = new Vector3(Mathf.Cos(a) * r, profile[i].y, Mathf.Sin(a) * r);
                }
            }
            for (int i = 0; i + 1 < profile.Count; i++)
                for (int s = 0; s < sides; s++)
                {
                    if (skip != null && skip(i, s)) continue;
                    int s2 = (s + 1) % sides;
                    Vector3 a = rings[i][s], b = rings[i][s2], c = rings[i + 1][s2], d = rings[i + 1][s];
                    // (a, b, c, d) goes round anticlockwise seen from outside, so it faces in; reversed it faces out.
                    if (inside) Quad(a, b, c, d);
                    else Quad(a, d, c, b);
                }
            return this;
        }

        /// <summary>A ball (an ellipsoid when the transform scales it), roughened by <paramref name="noise"/>.</summary>
        public MeshBuilder Ball(float radius, int sides = 10, float noise = 0f, int seed = 0)
        {
            int rings = Mathf.Max(3, sides / 2);
            var profile = new List<Vector2>();
            for (int i = 0; i <= rings; i++)
            {
                float a = -Mathf.PI / 2f + i / (float)rings * Mathf.PI;
                profile.Add(new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius));
            }
            return Lathe(profile, sides, noise, false, seed);
        }

        /// <summary>
        /// A tube along a path (radius per point), capped at both ends: arms, necks, roots, branches, beaks, ropes.
        /// </summary>
        public MeshBuilder Tube(IList<Vector3> path, IList<float> radius, int sides = 7, bool caps = true)
        {
            int n = path.Count;
            var rings = new Vector3[n][];
            Vector3 up = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = (i < n - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
                if (i > 0 && i < n - 1) dir = ((path[i + 1] - path[i]).normalized + (path[i] - path[i - 1]).normalized).normalized;
                if (Mathf.Abs(Vector3.Dot(dir, up)) > 0.95f) up = Vector3.right;
                Vector3 side = Vector3.Cross(dir, up).normalized, side2 = Vector3.Cross(side, dir);
                up = side2; // carry the frame along so the tube doesn't twist
                rings[i] = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    rings[i][s] = path[i] + (side * Mathf.Cos(a) + side2 * Mathf.Sin(a)) * radius[i];
                }
            }
            for (int i = 0; i + 1 < n; i++)
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    Quad(rings[i][s], rings[i + 1][s], rings[i + 1][s2], rings[i][s2]);
                }
            if (caps)
            {
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    Tri(path[0], rings[0][s], rings[0][s2]);
                    Tri(path[n - 1], rings[n - 1][s2], rings[n - 1][s]);
                }
            }
            return this;
        }

        /// <summary>A cone or spike from a base radius at the origin to a tip (teeth, thorns, stalactites, talons).</summary>
        public MeshBuilder Spike(Vector3 tip, float radius, int sides = 5)
        {
            return Tube(new[] { Vector3.zero, tip }, new[] { radius, 0.0005f }, sides);
        }

        /// <summary>
        /// A height-field patch (ground): x and z over a rectangle at a resolution, y from a function.
        /// Colour per vertex from <paramref name="color"/> (or the current colour).
        /// </summary>
        public MeshBuilder Ground(float x0, float x1, float z0, float z1, int resX, int resZ, Func<float, float, float> height,
            Func<float, float, float, Color> color = null, bool faceDown = false)
        {
            var saved = Color;
            for (int iz = 0; iz < resZ; iz++)
                for (int ix = 0; ix < resX; ix++)
                {
                    float xa = Mathf.Lerp(x0, x1, ix / (float)resX), xb = Mathf.Lerp(x0, x1, (ix + 1) / (float)resX);
                    float za = Mathf.Lerp(z0, z1, iz / (float)resZ), zb = Mathf.Lerp(z0, z1, (iz + 1) / (float)resZ);
                    Vector3 a = new Vector3(xa, height(xa, za), za), b = new Vector3(xa, height(xa, zb), zb);
                    Vector3 c = new Vector3(xb, height(xb, zb), zb), d = new Vector3(xb, height(xb, za), za);
                    if (color != null) { Vector3 m = (a + c) * 0.5f; Color = color(m.x, m.y, m.z); }
                    if (faceDown) { Tri(a, c, b); Tri(a, d, c); }
                    else { Tri(a, b, c); Tri(a, c, d); }
                }
            Color = saved;
            return this;
        }

        // ------------------------------------------------------------------ out

        /// <summary>Makes the Unity mesh. Call once.</summary>
        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetColors(_c);
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Makes a game object with this mesh (and optionally a collider), under a parent.
        /// </summary>
        public GameObject Spawn(string name, Transform parent, Material material, bool collider = false, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }
}
