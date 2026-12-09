using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// The three outdoor maps. Each one is laid out so routes wind and branch: barriers (ravines, bush walls,
    /// rock ridges, dune ridges, ruins, fallen trees) block the straight line across, with gaps as chokepoints,
    /// loops round them, and climbable shortcuts over them. Every map connects from one side to the other.
    ///   JUNGLE  modes: Purge, Egg Steal
    ///   DUNES   modes: Egg Steal, Purge
    ///   BEACH   modes: Escape the Island, Purge
    /// </summary>
    public static partial class MapBuilder
    {
        // ================================================================== JUNGLE: island clearing in the jungle

        const float JungleRadius = 27f;

        // A dry ravine curving round the south side: 2.6 m deep with steep banks. Cross it on a log bridge,
        // at the shallow ford, or climb down and up.
        static readonly Vector2[] JungleRavine =
        {
            new Vector2(-27f, -1f), new Vector2(-20f, -3f), new Vector2(-14f, -6f), new Vector2(-9f, -11f), new Vector2(-5f, -15f),
            new Vector2(1f, -17f), new Vector2(7f, -19f), new Vector2(14f, -22f), new Vector2(20f, -26f),
        };
        static readonly Vector2 JungleFord = new Vector2(-7f, -13f);
        static readonly Vector3 RuinCentre = new Vector3(5f, 0f, 9f);
        static readonly Vector3[] JungleNests = { new Vector3(-18f, 0f, -13f), new Vector3(19.5f, 0f, -2f), new Vector3(-15f, 0f, 16f) };
        static readonly Vector3 JungleHome = new Vector3(-3f, 0f, -6f);

        static float JungleHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float bumps = (Mathf.PerlinNoise(x * 0.09f + 4.1f, z * 0.09f + 1.3f) - 0.5f) * 1.2f
                          + (Mathf.PerlinNoise(x * 0.3f + 7.7f, z * 0.3f + 2.2f) - 0.5f) * 0.25f;
            float hills = Smooth(17f, 30f, r) * (5f + 3f * Mathf.PerlinNoise(x * 0.07f + 9f, z * 0.07f + 3f));
            float y = bumps * (0.4f + 0.6f * Smooth(6f, 16f, r)) + hills;
            // The ravine, shallow at the ford.
            float d = PolyDist(x, z, JungleRavine);
            float depth = 2.6f * (1f - Smooth(1.1f, 2.4f, d)) * Smooth(0.8f, 4f, Dist(x, z, new Vector3(JungleFord.x, 0f, JungleFord.y)));
            depth += 0.5f * (1f - Smooth(1.1f, 2.4f, d)); // even the ford dips a little
            return y - depth;
        }

        static void BuildJungle()
        {
            var (scene, level) = BeginMap("Jungle", 101, JungleHeight, new Color(0.62f, 0.78f, 0.62f), new Color(0.86f, 0.9f, 0.7f),
                new Color(0.42f, 0.5f, 0.32f), new Color(0.78f, 0.88f, 0.74f), 20f, 110f, Quaternion.Euler(58f, -30f, 0f));

            Ground(level, -34f, 34f, -34f, 34f, 150, 150, StyleKit.JungleFloor, (x, y, z) =>
            {
                float r = Mathf.Sqrt(x * x + z * z);
                Color c = Color.Lerp(new Color(0.95f, 1.0f, 0.85f), new Color(0.82f, 0.86f, 0.74f), Smooth(10f, 22f, r));
                c *= 0.92f + 0.16f * Mathf.PerlinNoise(x * 0.2f, z * 0.2f);
                // Darker, damp earth down in the ravine.
                c = Color.Lerp(c, new Color(0.62f, 0.55f, 0.48f), 1f - Smooth(1.2f, 2.6f, PolyDist(x, z, JungleRavine)));
                c.a = 1f;
                return c;
            });
            var moss = Group("MossPatches", level, Vector3.zero);
            for (int i = 0; i < 10; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(3f, 15f);
                var p = OnGround(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0.02f);
                MeshObject("Moss", moss, Save(MeshKit.Disc(Range(1.4f, 3f), 18, new Color(0.9f, 1f, 0.85f), new Color(0.75f, 0.85f, 0.6f), 0.3f, i), "MossPatch"),
                    StyleKit.Moss, p, Quaternion.Euler(0f, Range(0f, 360f), 0f), false, castShadows: false);
            }

            // ---- the ruins: a broken ring of carved pillars and wall stubs on the north side, an arch to run through
            var ruins = Group("Ruins", level, Vector3.zero);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + 0.3f;
                var xz = RuinCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 5.2f;
                if (i == 2 || i == 6) continue; // gaps where pillars fell
                Pillar(ruins, OnGround(xz.x, xz.z, -0.2f), Range(1.4f, 3.6f), 100 + i);
            }
            Wall(ruins, OnGround(RuinCentre.x - 4.2f, RuinCentre.z - 3.4f, -0.2f), 35f, 4, 1.6f, 7);
            Wall(ruins, OnGround(RuinCentre.x + 4.6f, RuinCentre.z + 2.6f, -0.2f), -60f, 3, 2.3f, 8);
            Wall(ruins, OnGround(RuinCentre.x - 5.4f, RuinCentre.z + 2.2f, -0.2f), 95f, 4, 2.2f, 9);
            Arch(ruins, OnGround(RuinCentre.x, RuinCentre.z - 5.4f, -0.1f), 10f);
            for (int i = 0; i < 4; i++)
            {
                var p = OnGround(RuinCentre.x + Range(-3f, 3f), RuinCentre.z + Range(-2f, 2f), 0.25f);
                MeshObject("FallenDrum", ruins, Save(MeshKit.RoundedBox(new Vector3(0.75f, 0.6f, 0.75f), 0.12f, 3, Color.white), "Drum"),
                    StyleKit.Ruin, p, Quaternion.Euler(90f, Range(0f, 360f), Range(-10f, 10f)), true);
            }
            MeshObject("Altar", ruins, Save(MeshKit.RoundedBox(new Vector3(1.8f, 0.8f, 1.1f), 0.1f, 3, Color.white), "Altar"),
                StyleKit.Ruin, OnGround(RuinCentre.x, RuinCentre.z, 0.3f), Quaternion.Euler(0f, 20f, 0f), true);

            // ---- winding routes: the ravine (bridges + ford), bush walls, rock ridges and a fallen giant
            var paths = Group("Paths", level, Vector3.zero);
            LobbyBuilder.MeshPrefix = _prefix;
            LogBridge(paths, new Vector2(-18.2f, -6.8f), new Vector2(-15.8f, -2.2f), 1.8f, 11);
            LogBridge(paths, new Vector2(3.2f, -20.5f), new Vector2(4.8f, -15.5f), 1.8f, 12);
            BushWall(paths, new[] { new Vector2(-21f, 5f), new Vector2(-17f, 9f), new Vector2(-13.2f, 11.2f) }, 2.3f, 1);
            BushWall(paths, new[] { new Vector2(-10f, 13.2f), new Vector2(-6f, 14.6f), new Vector2(-3.5f, 17.5f) }, 2.3f, 2);
            BushWall(paths, new[] { new Vector2(0f, 19.5f), new Vector2(5f, 19.8f), new Vector2(10f, 17.5f) }, 2.4f, 3);
            BushWall(paths, new[] { new Vector2(-12.5f, -18f), new Vector2(-14.2f, -12.8f) }, 2.2f, 4);
            RockRidge(paths, new[] { new Vector2(10f, -13f), new Vector2(13f, -8f), new Vector2(15f, -2f), new Vector2(15.5f, 2f) }, 4f, 220, 0.6f);
            RockRidge(paths, new[] { new Vector2(13.5f, 7f), new Vector2(11.5f, 12f), new Vector2(11f, 15f) }, 3.8f, 240, 0.6f);
            FallenTree(paths, new Vector2(-9.5f, 2.5f), new Vector2(-1f, -1.5f), 0.85f, 31);

            // ---- a few loose rocks to climb and hide behind
            var rocks = Group("Rocks", level, Vector3.zero);
            var rockSpots = new (float x, float z, float s)[]
            {
                (-11f, 6f, 1.6f), (11f, -6f, 2f), (-14f, -1f, 2.2f), (-3f, 13f, 1.8f), (-16f, 10f, 2.6f), (7f, -11f, 1.3f), (2f, 3f, 1.2f),
            };
            for (int i = 0; i < rockSpots.Length; i++)
                Rock(rocks, rockSpots[i].x, rockSpots[i].z, rockSpots[i].s, 200 + i, 0.6f);

            // ---- hollow logs (crawl through them; one fills the gap in the west bush wall)
            var logs = Group("HollowLogs", level, Vector3.zero);
            HollowLog(logs, 8f, -2f, 110f, 4f, 0.85f, 2);
            HollowLog(logs, -18f, 1.5f, 70f, 3f, 0.7f, 3);
            HollowLog(logs, 6.5f, -8.5f, 150f, 3.6f, 0.8f, 4);
            HollowLog(logs, -11.6f, 12.2f, -27f, 3.6f, 0.8f, 5);

            // ---- tall grass patches to hide in
            var grass = Group("TallGrass", level, Vector3.zero);
            var patches = new (float x, float z, float r)[] { (-7f, 8f, 2.2f), (3f, -7f, 2f), (-12f, -2f, 1.8f), (10f, 2f, 2f), (-1f, -12f, 2f), (14f, -11f, 1.6f), (0f, 5f, 1.5f), (-16f, -9f, 1.6f) };
            for (int p = 0; p < patches.Length; p++)
                for (int k = 0; k < 14; k++)
                {
                    float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0f, 1f)) * patches[p].r;
                    float x = patches[p].x + Mathf.Cos(a) * r, z = patches[p].z + Mathf.Sin(a) * r;
                    LobbyBuilder.BuildGrassTuft(grass, $"TallGrass_{p}_{k}", OnGround(x, z, -0.05f), Range(2.4f, 3.4f));
                }

            // ---- the jungle wall: big trees, palms and ferns all round the edge
            var jungle = Group("Jungle", level, Vector3.zero);
            for (int i = 0; i < 22; i++)
            {
                float a = i / 22f * Mathf.PI * 2f + Range(-0.1f, 0.1f);
                float r = Range(19f, 25f);
                if (NearJungleNest(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 4.5f)) continue;
                JungleTree(jungle, OnGround(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.2f), Range(7f, 11f), 300 + i);
            }
            for (int i = 0; i < 7; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(15f, 19f);
                if (NearJungleNest(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 3.5f)) continue;
                LobbyBuilder.BuildPalm(jungle, $"Palm_{i}", OnGround(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.2f), Range(6f, 8.5f), 600 + i);
            }
            for (int i = 0; i < 30; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(11f, 21f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if (PolyDist(x, z, JungleRavine) < 2.5f) continue;
                LobbyBuilder.BuildFern(jungle, $"Fern_{i}", OnGround(x, z, -0.05f), Range(1.1f, 1.8f));
            }
            Scatter(level, 90, 17f, StyleKit.Pebble);
            Fireflies(level, RuinCentre + Vector3.up * 1.5f, 6f, 16);

            CircleBounds(JungleRadius, 12f);

            var purge = AddPurge(new Vector3(0f, 0f, -9f), Vector3.forward, new Vector3(0f, 0f, 15f), Vector3.zero);
            var eggSteal = AddEggSteal(JungleNests, JungleHome, home =>
                {
                    // A big hollow log den is home.
                    HollowLog(home, JungleHome.x, JungleHome.z, 80f, 4.2f, 1.15f, 9);
                    HomeRing(home, JungleHome, 2.6f, new Vector3(1.8f, 0f, 2.8f), 200f);
                },
                new Vector3(2f, 0f, -4.5f), new Vector3(-1f, 0f, 9.5f), Vector3.zero);
            DarkJungle(level); // the dark pass: roof (or storm), torches, lanterns, landmark, climbing and hiding (MapBuilder.Dark.cs)
            FinishMap(scene, level, Game.GameMap.Jungle, purge, eggSteal);
        }

        static bool NearJungleNest(float x, float z, float within)
        {
            foreach (var n in JungleNests) if (Dist(x, z, n) < within) return true;
            return false;
        }

        // ================================================================== DUNES: dune ridges down to the sea

        static readonly Vector3[] DuneNests = { new Vector3(-20f, 0f, 6f), new Vector3(1f, 0f, 14f), new Vector3(19f, 0f, 3f) };
        static readonly Vector3 DuneBurrow = new Vector3(0f, 0f, -19f);
        const float DuneSeaZ = 24f; // the shoreline (north)

        // Steep sand ridges between the burrow and the nests: you go round them through the gaps, or scramble over.
        static readonly Vector2[][] DuneRidges =
        {
            new[] { new Vector2(-28f, -5f), new Vector2(-20f, -10f), new Vector2(-12f, -11f), new Vector2(-5f, -8.5f) },
            new[] { new Vector2(5f, -8.5f), new Vector2(12f, -11f), new Vector2(20f, -10f), new Vector2(28f, -5f) },
            new[] { new Vector2(-27f, 2f), new Vector2(-19f, 0f), new Vector2(-11f, 2f) },
            new[] { new Vector2(6f, 3f), new Vector2(12f, 0f), new Vector2(17f, -3.5f) },
            new[] { new Vector2(-13f, 15f), new Vector2(-8f, 10f), new Vector2(-3f, 8.5f) },
            new[] { new Vector2(6f, 10f), new Vector2(11f, 13f), new Vector2(15f, 17f) },
        };

        static float DunesHeight(float x, float z)
        {
            float dunes = Mathf.PerlinNoise(x * 0.06f + 2f, z * 0.08f + 5f) * 2.6f + Mathf.Sin(x * 0.18f + z * 0.05f) * 0.5f;
            float slope = Mathf.Lerp(2.4f, 0.4f, Smooth(-20f, 16f, z)) - 2.2f * Smooth(18f, 32f, z);
            float y = slope + dunes * (1f - Smooth(8f, 18f, z));
            // The ridges, kept clear of the nests, the burrow and the beach.
            float ridges = 0f;
            foreach (var line in DuneRidges) ridges = Mathf.Max(ridges, Ridge(x, z, line, 3.4f, 3.2f));
            float clear = 1f - Smooth(14f, 19f, z);
            foreach (var n in DuneNests) clear *= Smooth(3.5f, 6.5f, Dist(x, z, n));
            clear *= Smooth(4f, 7f, Dist(x, z, DuneBurrow));
            y += ridges * clear;
            foreach (var n in DuneNests) y = Mathf.Lerp(y, DuneNestBase(n), 1f - Smooth(2.5f, 5.5f, Dist(x, z, n)));
            float b = Dist(x, z, DuneBurrow);
            y = Mathf.Lerp(y, 1.6f, 1f - Smooth(3f, 6f, b));
            y -= 1.5f * Mathf.Pow(Mathf.Clamp01(1f - b / 2.2f), 1.5f); // the burrow mouth dips into the sand
            float edge = Mathf.Max(Smooth(26f, 34f, Mathf.Abs(x)), Smooth(-24f, -32f, z));
            return y + edge * 5f;
        }

        static float DuneNestBase(Vector3 n) => n.z > 10f ? 0.9f : 1.3f;

        static void BuildDunes()
        {
            var (scene, level) = BeginMap("Dunes", 202, DunesHeight, new Color(0.56f, 0.66f, 0.88f), new Color(0.96f, 0.74f, 0.55f),
                new Color(0.82f, 0.64f, 0.46f), StyleKit.FogColor, 30f, 160f, Quaternion.Euler(50f, 40f, 0f));

            Ground(level, -38f, 38f, -36f, 44f, 140, 150, StyleKit.Sand, (x, y, z) =>
            {
                Color c = Color.white * (0.95f + 0.08f * Mathf.PerlinNoise(x * 0.15f, z * 0.15f));
                c = Color.Lerp(c, new Color(0.78f, 0.7f, 0.6f), Smooth(19f, 24f, z));
                float b = Dist(x, z, DuneBurrow);
                if (b < 2.4f) c = Color.Lerp(c, new Color(0.22f, 0.15f, 0.1f), Smooth(2.4f, 0.9f, b));
                c.a = 1f;
                return c;
            });
            Ocean(level, -150f, 150f, DuneSeaZ - 2f, 140f, Vector3.forward, -150f);

            // ---- chokepoints: a boulder pile splits the gap between the two southern ridges, driftwood fences
            var paths = Group("Paths", level, Vector3.zero);
            RockRidge(paths, new[] { new Vector2(-1.2f, -8.5f), new Vector2(1.2f, -9f) }, 3.6f, 450, 0.15f);
            RockRidge(paths, new[] { new Vector2(-4f, 2f), new Vector2(0f, 4.5f) }, 3.2f, 470, 0.15f);
            foreach (var (from, to) in new[] { (new Vector2(18f, 9f), new Vector2(24f, 12f)), (new Vector2(-26f, 9f), new Vector2(-22f, 13f)) })
                for (int k = 0; k < 3; k++)
                {
                    var a = Vector2.Lerp(from, to, k / 3f);
                    var b = Vector2.Lerp(from, to, (k + 1) / 3f);
                    Stick(paths, OnGround(a.x, a.y, 0.6f + 0.2f * (k % 2)), OnGround(b.x, b.y, 0.7f), 0.22f, 0.18f, StyleKit.Driftwood, 480 + k, true);
                }

            // ---- dune dressing: grass, driftwood, rocks, palms, shells
            var dress = Group("Dunes", level, Vector3.zero);
            LobbyBuilder.MeshPrefix = _prefix;
            for (int i = 0; i < 80; i++)
            {
                float x = Range(-30f, 30f), z = Range(-28f, 16f);
                if (NearDuneSpots(x, z, 4.5f)) continue;
                LobbyBuilder.BuildGrassTuft(dress, $"DuneGrass_{i}", OnGround(x, z, -0.05f), Range(1.2f, 2.2f));
            }
            for (int i = 0; i < 10; i++)
            {
                float x = Range(-26f, 26f), z = Range(-22f, 20f);
                if (NearDuneSpots(x, z, 4f)) continue;
                float yaw = Range(0f, 360f), len = Range(2.5f, 5f);
                Vector3 d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * len * 0.5f;
                Stick(dress, OnGround(x - d.x, z - d.z, 0.15f), OnGround(x + d.x, z + d.z, 0.2f), Range(0.18f, 0.3f), 0.12f, StyleKit.Driftwood, 70 + i, true);
            }
            var rockSpots = new (float x, float z, float s)[] { (-9f, 19f, 2.4f), (12f, 21f, 2f), (-27f, 15f, 3.2f), (27f, 14f, 2.8f), (-15f, -16f, 2f), (17f, -15f, 1.6f) };
            for (int i = 0; i < rockSpots.Length; i++) Rock(dress, rockSpots[i].x, rockSpots[i].z, rockSpots[i].s, 400 + i, 0.2f);
            var palmSpots = new (float x, float z)[] { (-24f, -14f), (-12f, 6f), (11f, 6f), (24f, -14f), (-6f, -24f), (8f, -25f), (-30f, -20f), (30f, -18f) };
            for (int i = 0; i < palmSpots.Length; i++)
                LobbyBuilder.BuildPalm(dress, $"Palm_{i}", OnGround(palmSpots[i].x, palmSpots[i].z, -0.2f), Range(6f, 9f), 700 + i);
            Scatter(level, 140, 26f, StyleKit.Pebble);

            RectBounds(-30f, 30f, -27f, DuneSeaZ + 6f, 12f);

            var eggSteal = AddEggSteal(DuneNests, DuneBurrow, home =>
                {
                    float mouthY = _height(DuneBurrow.x + 1.3f, DuneBurrow.z) - 0.18f;
                    MeshObject("BurrowDark", home, Save(MeshKit.Disc(1.35f, 20, Color.white, Color.white, 0.12f, 3), "BurrowDark"),
                        StyleKit.Burrow, new Vector3(DuneBurrow.x, mouthY, DuneBurrow.z), Quaternion.identity, false, castShadows: false);
                    HomeRing(home, DuneBurrow, 2.4f, new Vector3(2.6f, 0f, 2.4f), 200f);
                },
                DuneBurrow + new Vector3(0f, 0f, 3.6f), DuneNests[1] + new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 2f));
            var purge = AddPurge(DuneBurrow + new Vector3(0f, 0f, 3.6f), Vector3.forward, new Vector3(1f, 0f, 9f), new Vector3(0f, 0f, 0f));
            DarkDunes(level); // the dark pass: roof (or storm), torches, lanterns, landmark, climbing and hiding (MapBuilder.Dark.cs)
            FinishMap(scene, level, Game.GameMap.Dunes, eggSteal, purge);
        }

        static bool NearDuneSpots(float x, float z, float within)
        {
            foreach (var n in DuneNests) if (Dist(x, z, n) < within) return true;
            return Dist(x, z, DuneBurrow) < within + 1f;
        }

        // ================================================================== BEACH: nest hole -> long beach -> ocean

        const float BeachHalfWidth = 13f;
        const float BeachWaterZ = 58f;
        const float NestHoleRadius = 4.2f;

        // Rock ridges across the run, with gaps on alternating sides: the run to the sea snakes, with 2-3 choices each time.
        static readonly Vector2[][] BeachRidges =
        {
            new[] { new Vector2(-14f, 12f), new Vector2(-8f, 13f), new Vector2(-4f, 12.5f) },
            new[] { new Vector2(2f, 11.5f), new Vector2(6f, 12.5f), new Vector2(9f, 12f) },
            new[] { new Vector2(-8.5f, 22f), new Vector2(-4f, 23.5f), new Vector2(1f, 24f), new Vector2(6.5f, 22.5f) },
            new[] { new Vector2(-14f, 34f), new Vector2(-10f, 35f), new Vector2(-6f, 34.5f) },
            new[] { new Vector2(-1f, 35f), new Vector2(3f, 33.5f), new Vector2(7f, 34f) },
            new[] { new Vector2(-8f, 45f), new Vector2(-4f, 46f), new Vector2(0f, 45.5f) },
            new[] { new Vector2(5f, 44f), new Vector2(9f, 45f), new Vector2(14f, 44.5f) },
        };

        static float BeachHeight(float x, float z)
        {
            float y = 2.3f - Mathf.Max(0f, z) * 0.04f;
            if (z < 0f) y += Smooth(0f, -12f, z) * 2.5f;
            y += (Mathf.PerlinNoise(x * 0.12f + 1f, z * 0.12f + 6f) - 0.5f) * 0.5f * (1f - Smooth(BeachWaterZ - 6f, BeachWaterZ, z));
            y += Mathf.Sin(z * 2.4f + x * 0.3f) * 0.03f * Smooth(BeachWaterZ - 10f, BeachWaterZ - 4f, z);
            y += Smooth(BeachHalfWidth - 4f, BeachHalfWidth + 2f, Mathf.Abs(x)) * (2.8f + Mathf.PerlinNoise(z * 0.08f, x * 0.1f) * 1.5f);
            float d = Mathf.Sqrt(x * x + z * z);
            y -= 1.4f * Mathf.Pow(Mathf.Clamp01(1f - (d / NestHoleRadius) * (d / NestHoleRadius)), 1.2f);
            y += 0.35f * Mathf.Exp(-Mathf.Pow((d - NestHoleRadius - 0.4f) / 0.6f, 2f));
            return y;
        }

        static void BuildBeach()
        {
            var (scene, level) = BeginMap("Beach", 303, BeachHeight, new Color(0.56f, 0.66f, 0.88f), new Color(0.98f, 0.76f, 0.56f),
                new Color(0.82f, 0.64f, 0.46f), StyleKit.FogColor, 40f, 180f, Quaternion.Euler(38f, 160f, 0f));

            Ground(level, -26f, 26f, -22f, 92f, 64, 228, StyleKit.Sand, (x, y, z) =>
            {
                Color c = Color.white * (0.95f + 0.08f * Mathf.PerlinNoise(x * 0.15f, z * 0.15f));
                c = Color.Lerp(c, new Color(0.76f, 0.68f, 0.58f), Smooth(BeachWaterZ - 9f, BeachWaterZ - 2f, z));
                float d = Mathf.Sqrt(x * x + z * z);
                if (d < NestHoleRadius + 0.3f) c = Color.Lerp(c, new Color(0.58f, 0.44f, 0.32f), Smooth(NestHoleRadius + 0.3f, 1.5f, d));
                c.a = 1f;
                return c;
            });
            Ocean(level, -150f, 150f, BeachWaterZ - 1f, 140f, Vector3.forward, -100f);

            // ---- the nest: hatched egg shells round the hole
            var nest = Group("NestHole", level, OnGround(0f, 0f));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.4f;
                var p = OnGround(Mathf.Cos(a) * 2.2f, Mathf.Sin(a) * 2.2f, 0.05f);
                MeshObject("EggShellHalf", nest, Save(HalfShell(new Vector3(0.6f, 0.75f, 0.6f)), "ShellHalf"), StyleKit.EggShell, p,
                    Quaternion.Euler(Range(100f, 160f), Range(0f, 360f), 0f), false);
            }

            // ---- the winding run: rock ridges across the beach, then driftwood, seaweed and tide pools
            var paths = Group("Paths", level, Vector3.zero);
            for (int i = 0; i < BeachRidges.Length; i++)
                RockRidge(paths, BeachRidges[i], 3.7f, 520 + i * 20, 0.1f);
            var beach = Group("Beach", level, Vector3.zero);
            var logs = new (float x, float z, float yaw, float len)[] { (-10.5f, 17.5f, 20f, 3f), (10f, 28f, 160f, 3.5f), (-3f, 40f, 80f, 3f), (9.5f, 50f, 30f, 3f) };
            for (int i = 0; i < logs.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, logs[i].yaw, 0f) * Vector3.forward * logs[i].len * 0.5f;
                Stick(beach, OnGround(logs[i].x - d.x, logs[i].z - d.z, 0.2f), OnGround(logs[i].x + d.x, logs[i].z + d.z, 0.25f),
                    Range(0.24f, 0.34f), 0.16f, StyleKit.Driftwood, 80 + i, true);
            }
            for (int i = 0; i < 16; i++)
                SeaweedPile(beach, Range(-10f, 10f), Range(8f, BeachWaterZ - 3f), 1000 + i);
            for (int i = 0; i < 4; i++)
            {
                float x = Range(-9f, 9f), z = Range(26f, 32f) + i * 4f;
                MeshObject("TidePool", beach, Save(MeshKit.Disc(Range(0.9f, 1.6f), 16, Color.white, Color.white, 0.25f, i), "TidePool"),
                    StyleKit.Water, OnGround(x, z, 0.04f), Quaternion.Euler(0f, Range(0f, 360f), 0f), false, castShadows: false);
            }
            LobbyBuilder.MeshPrefix = _prefix;
            for (int i = 0; i < 60; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float x = side * Range(BeachHalfWidth - 4f, BeachHalfWidth + 3f), z = Range(-8f, BeachWaterZ - 8f);
                LobbyBuilder.BuildGrassTuft(beach, $"DuneGrass_{i}", OnGround(x, z, -0.05f), Range(1.3f, 2.2f));
            }
            for (int i = 0; i < 12; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = Range(-6f, BeachWaterZ - 14f);
                LobbyBuilder.BuildPalm(beach, $"Palm_{i}", OnGround(side * Range(BeachHalfWidth + 0.5f, BeachHalfWidth + 6f), z, -0.2f), Range(6f, 9.5f), 800 + i);
            }
            Scatter(level, 160, 0f, StyleKit.Pebble, -BeachHalfWidth + 2f, BeachHalfWidth - 2f, 6f, BeachWaterZ - 1f);

            RectBounds(-BeachHalfWidth - 2f, BeachHalfWidth + 2f, -9f, BeachWaterZ + 14f, 14f);

            var escape = AddEscape(Vector3.zero, new Vector3(0f, 0f, BeachWaterZ), Vector3.forward, new Vector3(0f, 0f, 29f), new Vector3(0f, 0f, 28f), 30f,
                props => SignBoard(props, OnGround(-3.2f, 5.2f), Quaternion.Euler(0f, -12f, 0f), "TO THE\nSEA  ^"));
            var purge = AddPurge(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 39f), new Vector3(0f, 0f, 22f));
            DarkBeach(level); // the dark pass: roof (or storm), torches, lanterns, landmark, climbing and hiding (MapBuilder.Dark.cs)
            FinishMap(scene, level, Game.GameMap.Beach, escape, purge);
        }
    }
}
