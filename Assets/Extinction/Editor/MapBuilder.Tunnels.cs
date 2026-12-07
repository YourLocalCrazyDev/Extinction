using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// TUNNELS: a network of burrows dug inside the turtle nest. Packed sand and earth tunnels with roots
    /// poking through, small chambers, two big caverns lit by shafts of daylight, egg chambers with giant
    /// eggs half buried in the walls, glowing mushrooms for light, dead ends, loops, a ledge chamber you
    /// have to climb up to, and one long tunnel up and out to a beach where the sea is.
    /// Modes: Purge, Egg Steal (three nests in three chambers, home chamber), Escape (nest chamber -> out to the sea).
    ///
    /// How it's made: the map is a list of chambers (circles) and tunnels (bendy lines), each with its own
    /// floor height. The ground is one height field: low (the floor) inside a chamber or tunnel and rising
    /// 9 m into solid earth outside them, so the walls are part of the ground. A second height field facing
    /// down is the ceiling (headroom per chamber/tunnel, domed in the caverns); it ends at the cliff where
    /// the exit tunnel comes out onto the beach.
    /// </summary>
    public static partial class MapBuilder
    {
        class CaveRoom
        {
            public string name;
            public Vector2 c;
            public float r, floor, head;
            public bool cavern;
        }

        class CaveTunnel
        {
            public Vector3[] pts; // x, floor, z
            public float halfWidth = 1.75f;
        }

        const float CaveEdgeZ = 38f; // the cliff: caves to the south, the outdoor beach and sea to the north
        const float CaveWall = 9f;   // how far solid earth rises above the nearest floor
        const float TunnelSeaZ = 62f;

        static readonly CaveRoom[] Rooms =
        {
            new CaveRoom { name = "NestChamber", c = new Vector2(0f, -26f), r = 6f, floor = 2f, head = 4.5f },
            new CaveRoom { name = "HomeChamber", c = new Vector2(-24f, -20f), r = 5.5f, floor = 3f, head = 4.2f },
            new CaveRoom { name = "GreatCavern", c = new Vector2(-6f, -2f), r = 10f, floor = 4f, head = 9f, cavern = true },
            new CaveRoom { name = "EggChamberWest", c = new Vector2(-28f, 8f), r = 5f, floor = 5.5f, head = 4.2f },
            new CaveRoom { name = "EggChamberEast", c = new Vector2(24f, -16f), r = 5f, floor = 3.5f, head = 4.2f },
            new CaveRoom { name = "EggChamberNorth", c = new Vector2(18f, 22f), r = 5f, floor = 7f, head = 4.5f },
            new CaveRoom { name = "MushroomCavern", c = new Vector2(18f, 4f), r = 8.5f, floor = 5f, head = 8f, cavern = true },
            new CaveRoom { name = "RootChamber", c = new Vector2(-16f, 24f), r = 4f, floor = 6.5f, head = 4f },
            new CaveRoom { name = "DeadEndGrotto", c = new Vector2(30f, -30f), r = 3f, floor = 2.5f, head = 3.5f },
            new CaveRoom { name = "Ledge", c = new Vector2(-2f, 10.5f), r = 3.5f, floor = 8f, head = 4f },
        };

        static CaveTunnel T(params (float x, float z, float f)[] p) =>
            new CaveTunnel { pts = p.Select(q => new Vector3(q.x, q.f, q.z)).ToArray() };

        static readonly CaveTunnel[] Tunnels =
        {
            T((0f, -21f, 2f), (-3f, -15f, 2.8f), (-6f, -9f, 4f)),                                    // nest -> great cavern
            T((-5f, -26f, 2f), (-13f, -27.5f, 2.4f), (-20f, -22.5f, 3f)),                            // nest -> home
            T((5f, -27f, 2f), (12f, -30f, 2.2f), (20f, -30f, 2.4f), (29f, -30f, 2.5f)),              // nest -> dead-end grotto
            T((14f, -29.5f, 2.2f), (19f, -24f, 3f), (23f, -19f, 3.5f)),                              // ... branch to the east egg chamber
            T((-25f, -15f, 3f), (-31f, -7f, 4f), (-29f, 4f, 5.5f)),                                  // home -> west egg chamber
            T((-15f, 0f, 4f), (-21f, 3f, 4.8f), (-25f, 7f, 5.5f)),                                   // great cavern -> west egg chamber (loop)
            T((3f, -2f, 4f), (8f, 1f, 4.5f), (12f, 3f, 5f)),                                         // great cavern -> mushroom cavern
            T((2f, 4f, 4f), (7f, 8f, 4.5f), (13f, 8f, 5f)),                                          // ... and a second way (loop)
            T((23f, -11f, 3.5f), (22f, -6f, 4.2f), (20f, -2f, 5f)),                                  // east egg chamber -> mushroom cavern
            T((19f, 11f, 5f), (17f, 15f, 6f), (18f, 18f, 7f)),                                       // mushroom cavern -> north egg chamber
            T((-26f, 12f, 5.5f), (-23f, 17f, 6f), (-19f, 21.5f, 6.5f)),                              // west egg chamber -> root chamber
            T((-12f, 25f, 6.5f), (-5f, 22f, 6.8f), (2f, 26f, 7f), (8f, 24f, 7f), (14f, 23f, 7f)),   // root chamber -> north egg chamber (long, winding)
            T((-3f, 13f, 8f), (-8f, 17f, 7.4f), (-14f, 22f, 6.5f)),                                  // ledge -> root chamber
            T((16f, 26f, 7f), (12f, 31f, 7f), (9f, 36f, 7f), (8f, 42f, 6.6f)),                       // north egg chamber -> out to the beach
        };

        // The outdoor beach past the cliff (open sky): from the cave mouth down to the sea.
        static float BeachFloor(float z) => Mathf.Lerp(6.6f, -1.5f, Mathf.InverseLerp(42f, TunnelSeaZ + 2f, z));

        /// <summary>Signed distance to the nearest open space (negative inside), that space's floor and headroom here.</summary>
        static float CaveSample(float x, float z, out float floor, out float head, bool forCeiling = false)
        {
            float best = float.MaxValue;
            floor = 2f;
            head = 0f;
            var p = new Vector2(x, z);
            foreach (var room in Rooms)
            {
                float wob = 1f + 0.09f * (Mathf.PerlinNoise(x * 0.35f + room.c.x, z * 0.35f + room.c.y) - 0.5f) * 2f;
                float dist = (p - room.c).magnitude;
                float d = dist - room.r * wob;
                if (d < best)
                {
                    best = d;
                    floor = room.floor;
                    float k = Mathf.Clamp01(dist / room.r);
                    head = room.cavern ? Mathf.Max(3.2f, room.head * (1f - 0.55f * k * k)) : room.head * (1f - 0.25f * k * k);
                }
            }
            foreach (var t in Tunnels)
                for (int i = 0; i < t.pts.Length - 1; i++)
                {
                    var a = new Vector2(t.pts[i].x, t.pts[i].z);
                    var b = new Vector2(t.pts[i + 1].x, t.pts[i + 1].z);
                    Vector2 ab = b - a;
                    float u = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    float lat = (a + ab * u - p).magnitude;
                    float hw = t.halfWidth * (1f + 0.15f * (Mathf.PerlinNoise(x * 0.4f + 11f, z * 0.4f + 5f) - 0.5f) * 2f);
                    float d = lat - hw;
                    if (d < best)
                    {
                        best = d;
                        floor = Mathf.Lerp(t.pts[i].y, t.pts[i + 1].y, u);
                        head = 3.4f - 0.7f * Mathf.Clamp01(lat / hw) * Mathf.Clamp01(lat / hw);
                    }
                }
            if (!forCeiling)
            {
                // The outdoor beach (from the cliff to the sea), as one more open space.
                float dOut = Mathf.Max(Mathf.Abs(x) - 24f, (CaveEdgeZ + 2f) - z);
                if (dOut < best)
                {
                    best = dOut;
                    floor = BeachFloor(z);
                    head = 0f;
                }
            }
            return best;
        }

        static float TunnelsHeight(float x, float z)
        {
            float d = CaveSample(x, z, out float floor, out _);
            float open = 1f - Smooth(-0.4f, 0.9f, d);
            float bumps = (Mathf.PerlinNoise(x * 0.5f + 3f, z * 0.5f + 7f) - 0.5f) * 0.18f;
            float wall = CaveWall + (Mathf.PerlinNoise(x * 0.3f, z * 0.3f) - 0.5f) * 1.5f;
            return floor + bumps + (1f - open) * wall;
        }

        /// <summary>The ceiling over the caves: the highest headroom of any open space close by, so junctions merge.</summary>
        static float TunnelsCeiling(float x, float z)
        {
            float best = float.MinValue;
            var p = new Vector2(x, z);
            float d0 = CaveSample(x, z, out float floor0, out float head0, true);
            // Look a little round for neighbours, so a tunnel meeting a cavern opens into the cavern's height.
            for (int k = 0; k < 5; k++)
            {
                Vector2 o = k == 0 ? Vector2.zero : new Vector2(Mathf.Cos(k * 1.57f), Mathf.Sin(k * 1.57f)) * 1.1f;
                float d = CaveSample(x + o.x, z + o.y, out float f, out float h, true);
                if (d < 1.2f) best = Mathf.Max(best, f + h);
            }
            if (best == float.MinValue) best = floor0 + 1f; // inside solid earth: tucked inside the rock
            float drip = (Mathf.PerlinNoise(x * 0.6f + 1f, z * 0.6f + 2f) - 0.5f) * 0.45f; // lumpy, dripping ceiling
            return best + drip;
        }

        static void BuildTunnels()
        {
            var (scene, level) = BeginMap("Tunnels", 404, TunnelsHeight, new Color(0.42f, 0.36f, 0.34f), new Color(0.55f, 0.42f, 0.32f),
                new Color(0.3f, 0.22f, 0.18f), new Color(0.2f, 0.15f, 0.12f), 12f, 55f, Quaternion.Euler(40f, 200f, 0f));
            RenderSettings.sun.intensity = 1.2f;

            // ---- the ground (floors and walls) and the ceiling
            Ground(level, -40f, 40f, -40f, 80f, 200, 300, StyleKit.TunnelEarth, (x, y, z) =>
            {
                float d = CaveSample(x, z, out float floor, out _);
                float up = Mathf.Clamp01((y - floor) / 3f);
                Color c = Color.Lerp(new Color(0.92f, 0.82f, 0.68f), new Color(0.7f, 0.58f, 0.5f), up); // pale floors, darker walls
                if (z > CaveEdgeZ + 2f && d < 0f) c = new Color(1f, 0.93f, 0.8f); // sunny beach sand outside
                c *= 0.9f + 0.18f * Mathf.PerlinNoise(x * 0.3f, z * 0.3f);
                c.a = 1f;
                return c;
            });
            BuildCeiling(level);
            Ocean(level, -150f, 150f, TunnelSeaZ - 3f, 140f, Vector3.forward, CaveEdgeZ + 6f);

            // ---- dressing: lights, mushrooms, roots, buried eggs, light shafts
            var dress = Group("Dressing", level, Vector3.zero);
            LobbyBuilder.MeshPrefix = _prefix;
            foreach (var room in Rooms)
            {
                var g = Group(room.name, dress, OnGround(room.c.x, room.c.y));
                bool glow = room.cavern || room.name.Contains("Root") || room.name.Contains("Ledge");
                var lightCol = glow ? new Color(0.45f, 0.85f, 1f) : new Color(1f, 0.78f, 0.5f);
                CaveLight(g, new Vector3(room.c.x, room.floor + Mathf.Min(room.head, 5f) - 0.8f, room.c.y), lightCol, room.r * 1.9f, room.cavern ? 2.2f : 1.5f);
                int clusters = room.cavern ? 5 : 2;
                for (int k = 0; k < clusters; k++)
                {
                    float a = Range(0f, Mathf.PI * 2f);
                    var at = room.c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (room.r - 0.9f);
                    MushroomCluster(g, at, Range(0.7f, 1.3f));
                }
                Roots(g, room.c, room.r * 0.75f, room.cavern ? 9 : 4);
            }
            for (int i = 0; i < Tunnels.Length; i++)
            {
                var t = Tunnels[i];
                var mid = t.pts[t.pts.Length / 2];
                Roots(dress, new Vector2(mid.x, mid.z), 1f, 2);
                if (i % 2 == 0) MushroomCluster(dress, new Vector2(mid.x, mid.z) + new Vector2(1.1f, 0.6f), 0.6f);
            }
            // Giant eggs half buried in the walls of the egg chambers and the great cavern.
            foreach (var name in new[] { "EggChamberWest", "EggChamberEast", "EggChamberNorth", "GreatCavern", "NestChamber" })
            {
                var room = Rooms.First(r => r.name == name);
                int n = name == "GreatCavern" ? 4 : 2;
                for (int k = 0; k < n; k++)
                {
                    float a = Range(0f, Mathf.PI * 2f);
                    var at = room.c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (room.r + 0.4f);
                    var size = new Vector3(1.4f, 1.8f, 1.4f) * Range(0.9f, 1.3f);
                    MeshObject("BuriedEgg", dress, Save(LobbyBuilder.EggMesh(size, 3), "BuriedEgg"), StyleKit.EggShell,
                        new Vector3(at.x, room.floor + size.y * 0.35f, at.y), Quaternion.Euler(Range(-25f, 25f), Range(0f, 360f), Range(-25f, 25f)), true);
                }
            }
            // Shafts of daylight down into the two caverns, through little holes in the roof.
            foreach (var name in new[] { "GreatCavern", "MushroomCavern" })
            {
                var room = Rooms.First(r => r.name == name);
                var at = room.c + new Vector2(1.5f, -1f);
                float top = TunnelsCeiling(at.x, at.y);
                LightShaft(dress, new Vector3(at.x, top, at.y), room.floor, 1.1f);
            }
            // Pebbles and shells on the cave floors, driftwood and seaweed on the beach outside.
            Scatter(level, 120, 0f, StyleKit.Pebble, -8f, 8f, -30f, -20f);
            var outside = Group("Outside", level, Vector3.zero);
            for (int i = 0; i < 8; i++) SeaweedPile(outside, Range(-16f, 16f), Range(48f, TunnelSeaZ - 2f), 1300 + i);
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                LobbyBuilder.BuildPalm(outside, $"Palm_{i}", OnGround(side * Range(12f, 20f), Range(44f, 52f), -0.2f), Range(6f, 8.5f), 1400 + i);
            }
            SignBoard(outside, OnGround(4f, 45f), Quaternion.Euler(0f, 160f, 0f), "NEST\nTUNNELS");

            RectBounds(-26f, 26f, -38f, TunnelSeaZ + 12f, 20f);

            Vector3 R(string n) { var r = Rooms.First(q => q.name == n); return new Vector3(r.c.x, 0f, r.c.y); }
            var purge = AddPurge(R("NestChamber"), Vector3.forward, R("MushroomCavern"), R("GreatCavern"));
            var eggSteal = AddEggSteal(new[] { R("EggChamberWest"), R("EggChamberEast"), R("EggChamberNorth") }, R("HomeChamber"),
                home => SignBoard(home, OnGround(R("HomeChamber").x + 2.6f, R("HomeChamber").z + 2.2f), Quaternion.Euler(0f, 200f, 0f), "HOME\n<size=60%>CHAMBER</size>"),
                R("HomeChamber") + new Vector3(2f, 0f, 1.5f), R("GreatCavern"), R("GreatCavern"));
            var escape = AddEscape(R("NestChamber"), new Vector3(0f, 0f, TunnelSeaZ - 6f), Vector3.forward, R("GreatCavern") + new Vector3(4f, 0f, 2f),
                R("MushroomCavern"), 55f,
                props => SignBoard(props, OnGround(3.5f, -21.5f), Quaternion.Euler(0f, 200f, 0f), "UP & OUT\nTO THE SEA"));
            FinishMap(scene, level, Game.GameMap.Tunnels, purge, eggSteal, escape);
        }

        /// <summary>The cave roof: a downward-facing height field over the cave area, with a collider.</summary>
        static void BuildCeiling(Transform level)
        {
            const float x0 = -40f, x1 = 40f, z0 = -40f, z1 = CaveEdgeZ;
            const int resX = 160, resZ = 156;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int iz = 0; iz <= resZ; iz++)
            for (int ix = 0; ix <= resX; ix++)
            {
                float x = Mathf.Lerp(x0, x1, ix / (float)resX), z = Mathf.Lerp(z0, z1, iz / (float)resZ);
                v.Add(new Vector3(x, TunnelsCeiling(x, z), z));
                float shade = 0.62f + 0.16f * Mathf.PerlinNoise(x * 0.4f, z * 0.4f);
                c.Add(new Color(shade, shade * 0.88f, shade * 0.8f));
                uv.Add(new Vector2(x, z));
            }
            int row = resX + 1;
            for (int iz = 0; iz < resZ; iz++)
            for (int ix = 0; ix < resX; ix++)
            {
                int a = iz * row + ix, b = a + 1, d = a + row, e = d + 1;
                t.AddRange(new[] { a, b, d, b, e, d }); // wound the other way from the ground: faces down
            }
            var go = MeshObject("Ceiling", level, Save(MeshKit.Finish(v, t, c, uv), "Ceiling"), StyleKit.TunnelEarth, Vector3.zero, Quaternion.identity, true);
            go.layer = 2; // Ignore Raycast: still solid, but left out of the AI's navmesh (its back is inside the rock)
        }

        static void CaveLight(Transform parent, Vector3 at, Color color, float range, float intensity)
        {
            var light = new GameObject("CaveLight").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = at;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        static void MushroomCluster(Transform parent, Vector2 at, float scale)
        {
            var g = Group("Mushrooms", parent, OnGround(at.x, at.y));
            int n = 3 + _rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                var p = OnGround(at.x + Range(-0.5f, 0.5f), at.y + Range(-0.5f, 0.5f), -0.02f);
                float h = Range(0.18f, 0.45f) * scale, r = Range(0.08f, 0.16f) * scale;
                var stem = new List<Vector3> { Vector3.zero, new Vector3(0.01f, h * 0.5f, 0.01f), new Vector3(-0.01f, h, 0f) };
                MeshObject("MushroomStem", g, Save(MeshKit.Tube(stem, new List<float> { r * 0.38f, r * 0.3f, r * 0.28f }, 8, (k, s) => Color.white), "Stem"),
                    StyleKit.MushroomStem, p, Quaternion.Euler(0f, Range(0f, 360f), Range(-8f, 8f)), false);
                MeshObject("MushroomCap", g, Save(MeshKit.Dome(r, r * 0.6f, 6, 14, Color.white, 0.05f), "Cap"),
                    StyleKit.MushroomCap, p + Vector3.up * h * 0.95f, Quaternion.Euler(Range(-8f, 8f), 0f, Range(-8f, 8f)), false);
            }
            CaveLight(g, OnGround(at.x, at.y, 0.5f), new Color(0.4f, 0.85f, 1f), 3.2f * scale, 0.7f);
        }

        /// <summary>Roots poking down through the roof, dangling and curling.</summary>
        static void Roots(Transform parent, Vector2 around, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0f, 1f)) * radius;
                float x = around.x + Mathf.Cos(a) * r, z = around.y + Mathf.Sin(a) * r;
                float top = TunnelsCeiling(x, z) + 0.3f;
                float floor = TunnelsHeight(x, z);
                float len = Mathf.Min(Range(0.8f, 2.2f), Mathf.Max(0.3f, top - floor - 2.2f));
                var path = new List<Vector3>();
                for (int k = 0; k <= 6; k++)
                {
                    float f = k / 6f;
                    path.Add(new Vector3(x + Mathf.Sin(f * 4f + i) * 0.15f * f, top - len * f, z + Mathf.Cos(f * 3f + i) * 0.12f * f));
                }
                MeshObject("Root", parent, Save(MeshKit.Tube(path, Enumerable.Range(0, 7).Select(k => Mathf.Lerp(0.07f, 0.015f, k / 6f)).ToList(), 6,
                    (k, s) => Color.white, true, true, false, 0.15f, i), "Root"), StyleKit.Root, Vector3.zero, Quaternion.identity, false, castShadows: false);
            }
        }

        /// <summary>A soft glowing beam of daylight from a hole in the roof down to the floor.</summary>
        static void LightShaft(Transform parent, Vector3 top, float floorY, float radius)
        {
            var g = Group("LightShaft", parent, top);
            var path = new List<Vector3> { top + Vector3.up * 0.4f, new Vector3(top.x + 0.4f, floorY, top.z + 0.2f) };
            MeshObject("Beam", g, Save(MeshKit.Tube(path, new List<float> { radius, radius * 1.9f }, 16, (k, s) => Color.white, false, false), "Beam"),
                StyleKit.LightShaft, Vector3.zero, Quaternion.identity, false, castShadows: false);
            MeshObject("SkyHole", g, Save(MeshKit.Disc(radius * 1.05f, 16, Color.white, Color.white, 0.2f, 3), "SkyHole"),
                StyleKit.SkyHole, top - Vector3.up * 0.05f, Quaternion.Euler(180f, 0f, 0f), false, castShadows: false);
            var spot = new GameObject("ShaftLight").AddComponent<Light>();
            spot.transform.SetParent(g, false);
            spot.transform.SetPositionAndRotation(top, Quaternion.Euler(90f, 0f, 0f));
            spot.type = LightType.Spot;
            spot.spotAngle = 50f;
            spot.range = top.y - floorY + 3f;
            spot.intensity = 4f;
            spot.color = new Color(1f, 0.92f, 0.72f);
            spot.shadows = LightShadows.None;
        }
    }
}
