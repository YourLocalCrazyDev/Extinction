using System.Collections.Generic;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// The one island every mode plays on, from Bred's map sketch (X runs left to right, about 110 x 70 m):
    /// <list type="bullet">
    /// <item><b>Left third: the jungle.</b> Dense and dark under a solid leaf canopy (climb up into it), thick
    /// climbable trunks, hanging vines, cave pockets of piled rock, glowing mushrooms, lanterns on ropes, and the
    /// fossil ribcage.</item>
    /// <item><b>Centre: the nesting grounds and the camp.</b> Sand nests full of eggs, mud-dome huts, the home
    /// burrow, logs, rocks, torches, and the giant fossil shell.</item>
    /// <item><b>Right: the escape.</b> From the camp a long winding path snakes down through a gully between
    /// rock ridges (climb them for shortcuts), past ledges, to the beach and the stormy sea, with the leaning
    /// lighthouse burning on the point and crabs on the sand.</item>
    /// <item>Palm-topped cliffs close it in at the back, front and far left. Gulls circle overhead.</item>
    /// </list>
    /// Packed: every 10 m has cover, a climb or a landmark (a last pass fills any empty spot). Dark and gritty:
    /// stormy dusk light, lit by torches, lanterns and fungus. Built in code from fixed seeds: the same island
    /// every time, on every machine.
    /// </summary>
    public class IslandWorld : MonoBehaviour
    {
        // ---- the layout (metres)
        public const float X0 = -55f, X1 = 52f, Z0 = -36f, Z1 = 36f;
        /// <summary>The jungle is everything left of this.</summary>
        public const float JungleEdge = -17f;
        /// <summary>Where the sand meets the sea (Escape's goal line).</summary>
        public const float ShoreX = 44f;
        const float Plateau = 2.5f;

        /// <summary>The winding escape path, from the camp down to the beach.</summary>
        public static readonly Vector2[] EscapePath =
        {
            new Vector2(10f, 2f), new Vector2(17f, -7f), new Vector2(24f, -14f), new Vector2(30f, -6f), new Vector2(27f, 6f),
            new Vector2(32f, 15f), new Vector2(38f, 9f), new Vector2(41f, -1f), new Vector2(47f, -2f),
        };

        // ---- what the modes need (filled in when built)
        public readonly List<Vector3> JungleSpawns = new List<Vector3>();
        public readonly List<Vector3> CampSpawns = new List<Vector3>();
        public readonly List<Vector3> BirdSpawns = new List<Vector3>();
        /// <summary>The three nests the Egg Steal eggs start in (jungle, north grounds, down the path).</summary>
        public readonly List<Vector3> Nests = new List<Vector3>();
        public Vector3 HomeBurrow { get; private set; }

        readonly List<(Vector2 p, float r)> _taken = new List<(Vector2, float)>();
        System.Random _rng;
        float R() => (float)_rng.NextDouble();
        float R(float a, float b) => a + R() * (b - a);

        public static IslandWorld Build()
        {
            var go = new GameObject("Island");
            var island = go.AddComponent<IslandWorld>();
            island.Make();
            return island;
        }

        // ================================================================== shape

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>Distance from a point to the escape path (a polyline).</summary>
        public static float PathDistance(float x, float z)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int i = 0; i + 1 < EscapePath.Length; i++)
            {
                Vector2 a = EscapePath[i], b = EscapePath[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        /// <summary>The ground height anywhere on the island.</summary>
        public static float Height(float x, float z)
        {
            // A plateau that slopes down to the sea on the right.
            float h = Plateau - Smooth(14f, ShoreX, x) * (Plateau + 0.2f) - Smooth(ShoreX, ShoreX + 8f, x) * 1.8f;
            // Bumpy jungle floor; the camp is flatter.
            float bumps = (Mathf.PerlinNoise(x * 0.08f + 3f, z * 0.08f + 7f) - 0.5f) * 1.6f + (Mathf.PerlinNoise(x * 0.3f, z * 0.3f) - 0.5f) * 0.3f;
            float camp = Smooth(10f, 16f, new Vector2(x, z).magnitude);
            h += bumps * (x < JungleEdge ? 1.2f : 0.5f) * Mathf.Lerp(0.3f, 1f, camp);
            // The escape gully: ridges of rock everywhere on the right except along the path.
            float zone = Smooth(13f, 17f, x) * (1f - Smooth(39f, 43f, x));
            h += zone * 3.2f * Smooth(2.2f, 4.2f, PathDistance(x, z)) * (0.8f + 0.4f * Mathf.PerlinNoise(x * 0.2f, z * 0.2f));
            // Cliffs at the back, the front and the far left (the right is open sea).
            float edge = Mathf.Max(Smooth(26f, 34f, Mathf.Abs(z)), Smooth(-44f, -52f, x));
            h += edge * (11f + 3f * Mathf.PerlinNoise(x * 0.05f, z * 0.05f)) * (1f - Smooth(ShoreX - 2f, ShoreX + 6f, x));
            return h;
        }

        /// <summary>The underside of the jungle canopy: 9-11 m above the floor, coming down to the ground at the cliffs.</summary>
        static float Canopy(float x, float z)
        {
            float g = Height(x, z);
            return g + 9f + 2f * Mathf.PerlinNoise(x * 0.1f + 20f, z * 0.1f);
        }

        /// <summary>A point on the ground (plus a lift).</summary>
        public static Vector3 Ground(float x, float z, float lift = 0f) => new Vector3(x, Height(x, z) + lift, z);

        // ================================================================== build

        void Make()
        {
            _rng = new System.Random(4242);
            var t = transform;
            Atmosphere.StormyDusk();
            BuildGround(t);
            BuildSea(t);
            BuildJungle(t);
            BuildCamp(t);
            BuildEscape(t);
            BuildCliffTops(t);
            FillEmptySpots(t);
            BuildLife(t);
            BuildWalls(t);
            new GameObject("Rain").AddComponent<Rain>().transform.SetParent(t, false);
        }

        /// <summary>The ground in 12 m tiles (on Quest each object takes only its 4 nearest lights; tiles let every torch light its patch).</summary>
        void BuildGround(Transform t)
        {
            var g = new GameObject("Ground").transform;
            g.SetParent(t, false);
            const float tile = 12f, cell = 1f;
            for (float x = X0; x < X1; x += tile)
                for (float z = Z0; z < Z1; z += tile)
                {
                    float x1 = Mathf.Min(x + tile, X1), z1 = Mathf.Min(z + tile, Z1);
                    var mb = new MeshBuilder().Seed((int)(x * 31 + z));
                    mb.Grit = 0.08f;
                    mb.Ground(x, x1, z, z1, Mathf.CeilToInt((x1 - x) / cell), Mathf.CeilToInt((z1 - z) / cell), Height, GroundColor);
                    mb.Spawn($"Ground {x},{z}", g, Look.Get(Look.Surface.Earth), true);
                }
        }

        /// <summary>Earth colours by zone: dark loam in the jungle, sandy camp, pale sand on the beach, grey rock on ridges and cliffs.</summary>
        static Color GroundColor(float x, float y, float z)
        {
            float steep = Mathf.Abs(Height(x + 0.5f, z) - Height(x - 0.5f, z)) + Mathf.Abs(Height(x, z + 0.5f) - Height(x, z - 0.5f));
            Color c = x < JungleEdge ? Color.Lerp(Look.Mud, Look.DeepMoss, Mathf.PerlinNoise(x * 0.2f, z * 0.2f) * 0.7f)
                : x < 14f ? Color.Lerp(Look.Sand * 0.8f, Look.Mud, Mathf.PerlinNoise(x * 0.15f, z * 0.15f) * 0.5f)
                : Look.Sand;
            if (x > ShoreX - 3f) c = Color.Lerp(c, Look.Sand * 0.65f, Smooth(ShoreX - 3f, ShoreX + 1f, x)); // wet sand
            return Color.Lerp(c, Look.Ash, Smooth(0.8f, 2f, steep));                                             // rock on slopes
        }

        void BuildSea(Transform t)
        {
            var mb = new MeshBuilder { Grit = 0.03f }.Paint(Look.Hex(0x1F2A2C));
            mb.Ground(ShoreX - 4f, 110f, -80f, 80f, 20, 24, (x, z) => -0.05f);
            mb.Spawn("Sea", t, Look.Get(Look.Surface.Water), false, false).layer = 4; // Water: you wade in, nothing to stand on
        }

        // ------------------------------------------------------------------ jungle (left third)

        void BuildJungle(Transform t)
        {
            var j = new GameObject("Jungle").transform;
            j.SetParent(t, false);

            // The canopy: a roof of leaves over the whole jungle, solid and climbable, in tiles.
            var roof = new GameObject("Canopy").transform;
            roof.SetParent(j, false);
            for (float x = X0; x < JungleEdge; x += 12f)
                for (float z = Z0; z < Z1; z += 12f)
                {
                    float x1 = Mathf.Min(x + 12f, JungleEdge + 2f), z1 = Mathf.Min(z + 12f, Z1);
                    var mb = new MeshBuilder().Seed((int)(x * 7 + z));
                    mb.Grit = 0.2f;
                    mb.Ground(x, x1, z, z1, 8, 8, Canopy, (cx, cy, cz) => Look.DeepMoss * (0.6f + Mathf.PerlinNoise(cx * 0.3f, cz * 0.3f) * 0.5f), faceDown: true);
                    mb.Spawn("Canopy", roof, Look.Get(Look.Surface.Leaf), true, false);
                }

            // Big trees holding it up (climb the trunks), and the vines hanging from it.
            var vines = new MeshBuilder().Seed(77);
            for (int i = 0; i < 26; i++)
            {
                if (!Spot(X0 + 6f, JungleEdge - 2f, Z0 + 7f, Z1 - 7f, 2.2f, out var p)) continue;
                Plants.JungleTree(j, Ground(p.x, p.y, -0.3f), R(8f, 10.5f), 300 + i);
            }
            for (int i = 0; i < 45; i++)
            {
                float x = R(X0 + 6f, JungleEdge), z = R(Z0 + 6f, Z1 - 6f);
                Plants.Vines(vines, new Vector3(x, Canopy(x, z) + 0.3f, z), R(4f, 7.5f), i);
            }
            vines.Spawn("Vines", j, Look.Get(Look.Surface.Leaf), true, false);

            // The fossil ribcage, cave pockets, mushrooms, lanterns, bushes.
            if (Spot(-40f, -24f, -14f, 14f, 6f, out var ribs)) Landmarks.FossilRibs(j, Ground(ribs.x, ribs.y, -0.2f), R(0f, 360f), 13f, 21);
            for (int i = 0; i < 4; i++)
                if (Spot(X0 + 8f, JungleEdge - 4f, Z0 + 8f, Z1 - 8f, 3.2f, out var cave)) CavePocket(j, cave, R(0f, 360f), 600 + i);
            for (int i = 0; i < 16; i++)
                if (Spot(X0 + 6f, JungleEdge, Z0 + 6f, Z1 - 6f, 1f, out var m)) Plants.Mushrooms(j, Ground(m.x, m.y), R(1f, 2.4f), 700 + i, i % 2 == 0);
            for (int i = 0; i < 7; i++)
            {
                float x = R(X0 + 8f, JungleEdge - 3f), z = R(Z0 + 8f, Z1 - 8f);
                float top = Canopy(x, z);
                Landmarks.Hanging(j, new Vector3(x, top, z), Mathf.Clamp(top - Height(x, z) - 3.2f, 1f, 8f), 800 + i);
            }
            for (int i = 0; i < 22; i++)
                if (Spot(X0 + 6f, JungleEdge, Z0 + 6f, Z1 - 6f, 1.3f, out var b)) Plants.Bush(j, Ground(b.x, b.y), R(1.1f, 1.8f), 900 + i);

            // Turtles start a Purge spread through the jungle.
            for (int i = 0; i < 10; i++)
                if (Spot(X0 + 10f, JungleEdge - 3f, Z0 + 10f, Z1 - 10f, 1f, out var s)) JungleSpawns.Add(Ground(s.x, s.y, 0.3f));
            // One of the three Egg Steal nests, deep in the jungle.
            if (Spot(-42f, -30f, 4f, 20f, 3f, out var nest)) { Nests.Add(Ground(nest.x, nest.y)); Landmarks.Nest(j, Ground(nest.x, nest.y, -0.1f), 0, 51); }
        }

        /// <summary>A cave pocket: big rocks piled in a horseshoe with a slab over the top. Dark inside: hide.</summary>
        void CavePocket(Transform parent, Vector2 at, float yaw, int seed)
        {
            var g = new GameObject("CavePocket").transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(Ground(at.x, at.y), Quaternion.Euler(0f, yaw, 0f));
            foreach (var (p, s) in new[] { (new Vector3(-1.6f, 0.8f, 0.2f), new Vector3(1.6f, 2f, 2.4f)), (new Vector3(1.6f, 0.8f, 0.2f), new Vector3(1.6f, 2f, 2.4f)), (new Vector3(0f, 0.8f, 1.6f), new Vector3(3f, 2f, 1.4f)) })
                Props.Rock(g, g.TransformPoint(p), s, seed + (int)(p.x * 10));
            Props.Rock(g, g.TransformPoint(new Vector3(0f, 2.1f, 0.6f)), new Vector3(4.4f, 0.9f, 3.6f), seed + 9);
            Plants.Mushrooms(g, g.TransformPoint(new Vector3(0.3f, 0f, 0.6f)), 0.7f, seed, true);
        }

        // ------------------------------------------------------------------ camp and nesting grounds (centre)

        void BuildCamp(Transform t)
        {
            var c = new GameObject("Camp").transform;
            c.SetParent(t, false);
            // The home burrow at the heart of the camp (Egg Steal's goal), facing the open ground.
            HomeBurrow = Ground(0f, -6f);
            Landmarks.Burrow(c, HomeBurrow, 0f, 61);
            Take(new Vector2(0f, -6f), 4.5f);
            // A ring of huts.
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.4f;
                var p = new Vector2(Mathf.Cos(a) * 11f, Mathf.Sin(a) * 9f + 2f);
                if (!Free(p, 3f)) continue;
                Landmarks.Hut(c, Ground(p.x, p.y, -0.1f), Mathf.Atan2(-p.x, -p.y) * Mathf.Rad2Deg, R(0.8f, 1.1f), 70 + i);
                Take(p, 3f);
            }
            // Decorative nests full of eggs around the grounds, and the north nest (an Egg Steal nest).
            for (int i = 0; i < 4; i++)
                if (Spot(-14f, 12f, 6f, 24f, 2.5f, out var n)) Landmarks.Nest(c, Ground(n.x, n.y, -0.1f), 3 + (i % 3), 80 + i);
            if (Spot(-6f, 6f, 16f, 24f, 2.5f, out var north)) { Nests.Add(Ground(north.x, north.y)); Landmarks.Nest(c, Ground(north.x, north.y, -0.1f), 0, 52); }
            // The giant fossil shell at the edge of the grounds.
            if (Spot(-14f, -6f, -22f, -12f, 5.5f, out var shell)) Landmarks.GiantShell(c, Ground(shell.x, shell.y, -0.3f), R(0f, 360f), 91);
            // Logs to sit behind, rocks, torches in a ring.
            for (int i = 0; i < 6; i++)
                if (Spot(-15f, 13f, -18f, 18f, 2.5f, out var l)) Plants.Log(c, Ground(l.x, l.y, -0.1f), R(3f, 5f), R(0f, 180f), 100 + i);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                var p = new Vector2(Mathf.Cos(a) * 7f, Mathf.Sin(a) * 7f - 1f);
                if (Free(p, 0.6f)) { Props.Torch(c, Ground(p.x, p.y, -0.05f), 8f, 110 + i); Take(p, 0.6f); }
            }
            // Players start Egg Steal and Escape round the burrow.
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                CampSpawns.Add(Ground(Mathf.Cos(a) * 4f, Mathf.Sin(a) * 4f - 1f, 0.3f));
            }
        }

        // ------------------------------------------------------------------ the escape path and the beach (right)

        void BuildEscape(Transform t)
        {
            var e = new GameObject("Escape").transform;
            e.SetParent(t, false);
            // Keep the path itself clear of props.
            for (int i = 0; i + 1 < EscapePath.Length; i++)
                for (float f = 0f; f < 1f; f += 0.1f) Take(Vector2.Lerp(EscapePath[i], EscapePath[i + 1], f), 1.6f);
            // Torches along the path, every few metres, alternating sides.
            for (int i = 0; i + 1 < EscapePath.Length; i++)
            {
                Vector2 a = EscapePath[i], b = EscapePath[i + 1];
                Vector2 side = new Vector2(-(b - a).y, (b - a).x).normalized * (i % 2 == 0 ? 2.1f : -2.1f);
                var p = Vector2.Lerp(a, b, 0.5f) + side;
                Props.Torch(e, Ground(p.x, p.y, -0.05f), 9f, 130 + i);
            }
            // Rock ledges stepping up the gully walls (climb out for shortcuts), boulders in the gully.
            for (int i = 0; i < 14; i++)
            {
                int k = i % (EscapePath.Length - 1);
                Vector2 a = EscapePath[k], b = EscapePath[k + 1];
                var dir = (b - a).normalized;
                var p = Vector2.Lerp(a, b, R(0.2f, 0.8f)) + new Vector2(-dir.y, dir.x) * (R() < 0.5f ? 3.2f : -3.2f);
                Props.Rock(e, Ground(p.x, p.y, 0.6f), new Vector3(R(1.4f, 2.4f), R(0.6f, 1.2f), R(1.2f, 2f)), 140 + i);
            }
            // The third Egg Steal nest, in a hollow beside the path.
            Nests.Add(Ground(22f, -16f));
            Landmarks.Nest(e, Ground(22f, -16f, -0.1f), 0, 53);
            Take(new Vector2(22f, -16f), 2.5f);
            // The beach: driftwood, rocks, the lighthouse on the point.
            Landmarks.Lighthouse(e, Ground(47f, 22f, -0.6f), 151);
            Take(new Vector2(47f, 22f), 4f);
            for (int i = 0; i < 7; i++)
                if (Spot(38f, 48f, -28f, 28f, 1.5f, out var d)) Plants.Log(e, Ground(d.x, d.y, -0.2f), R(2f, 3.5f), R(0f, 180f), 160 + i);
            for (int i = 0; i < 6; i++)
            {
                float z = -24f + i * 9f;
                if (Free(new Vector2(41f, z), 0.6f)) Props.Torch(e, Ground(41f, z, -0.05f), 9f, 170 + i);
            }
            // Where the bird waits: high on the ridges and the beach.
            BirdSpawns.Add(Ground(30f, 0f, 0.5f));
            BirdSpawns.Add(Ground(-8f, 14f, 0.5f));
            BirdSpawns.Add(Ground(-30f, -5f, 0.5f));
        }

        /// <summary>Palms along the cliff tops (the skyline), and some rocks at the cliff feet.</summary>
        void BuildCliffTops(Transform t)
        {
            var c = new GameObject("Cliffs").transform;
            c.SetParent(t, false);
            for (float x = X0 + 4f; x < ShoreX; x += R(5f, 8f))
                foreach (float z in new[] { Z0 + 2.5f, Z1 - 2.5f })
                    Plants.Palm(c, Ground(x, z + R(-1.5f, 1.5f), -0.2f), R(6f, 9f), (int)(x * 13 + z));
            for (float z = Z0 + 6f; z < Z1 - 6f; z += R(6f, 9f)) Plants.Palm(c, Ground(X0 + 2.5f, z, -0.2f), R(6f, 9f), (int)(z * 17));
        }

        /// <summary>The last pass: any 10 m square with nothing in it gets cover (a rock, a bush or a log).</summary>
        void FillEmptySpots(Transform t)
        {
            var f = new GameObject("Cover").transform;
            f.SetParent(t, false);
            int n = 0;
            for (float x = X0 + 8f; x < ShoreX; x += 10f)
                for (float z = Z0 + 8f; z < Z1 - 6f; z += 10f)
                {
                    var c = new Vector2(x + 5f, z + 5f);
                    bool empty = true;
                    foreach (var (p, r) in _taken) if ((p - c).sqrMagnitude < 25f) { empty = false; break; }
                    if (!empty) continue;
                    var at = c + new Vector2(R(-2f, 2f), R(-2f, 2f));
                    if (!Free(at, 1.5f)) continue;
                    float pick = R();
                    if (pick < 0.45f) Props.Rock(f, Ground(at.x, at.y, 0.3f), new Vector3(R(1.2f, 2.4f), R(0.8f, 1.6f), R(1.2f, 2.2f)), 1000 + n);
                    else if (pick < 0.8f) Plants.Bush(f, Ground(at.x, at.y), R(1.1f, 1.7f), 1000 + n);
                    else Plants.Log(f, Ground(at.x, at.y, -0.1f), R(3f, 4.5f), R(0f, 180f), 1000 + n);
                    Take(at, 1.5f);
                    n++;
                }
        }

        void BuildLife(Transform t)
        {
            var l = new GameObject("Life").transform;
            l.SetParent(t, false);
            for (int i = 0; i < 9; i++) Life.Crab(l, Ground(R(38f, 46f), R(-26f, 26f), 0.02f), R(2f, 4f), i);
            for (int i = 0; i < 6; i++) Life.Gull(l, new Vector3(R(-10f, 40f), 0f, R(-15f, 15f)), R(10f, 22f), R(16f, 24f), i);
            foreach (var nest in Nests)
                for (int i = 0; i < 3; i++) Life.Hatchling(l, nest + new Vector3(R(-2.5f, 2.5f), 0.02f, R(-2.5f, 2.5f)), i * 7 + (int)nest.x);
        }

        /// <summary>Invisible walls round the edge (and far out in the sea) so nobody leaves the island.</summary>
        void BuildWalls(Transform t)
        {
            void Wall(Vector3 centre, Vector3 size)
            {
                var w = new GameObject("Bound").AddComponent<BoxCollider>();
                w.transform.SetParent(t, false);
                w.center = centre;
                w.size = size;
            }
            Wall(new Vector3(X0 - 1f, 15f, 0f), new Vector3(2f, 40f, 80f));
            Wall(new Vector3(X1 + 8f, 15f, 0f), new Vector3(2f, 40f, 80f));
            Wall(new Vector3((X0 + X1) / 2f, 15f, Z0 - 1f), new Vector3(130f, 40f, 2f));
            Wall(new Vector3((X0 + X1) / 2f, 15f, Z1 + 1f), new Vector3(130f, 40f, 2f));
        }

        // ------------------------------------------------------------------ placing things where there's room

        bool Free(Vector2 p, float r)
        {
            foreach (var (q, s) in _taken) if ((q - p).sqrMagnitude < (r + s) * (r + s)) return false;
            return true;
        }

        void Take(Vector2 p, float r) => _taken.Add((p, r));

        /// <summary>Finds a free spot of a size in a rectangle (and marks it taken). False if there's no room.</summary>
        bool Spot(float x0, float x1, float z0, float z1, float r, out Vector2 p)
        {
            for (int i = 0; i < 30; i++)
            {
                p = new Vector2(R(x0, x1), R(z0, z1));
                if (!Free(p, r)) continue;
                Take(p, r);
                return true;
            }
            p = default;
            return false;
        }
    }
}
