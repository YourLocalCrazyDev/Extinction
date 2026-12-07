using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Extinction.Characters;
using Extinction.Game;
using Extinction.Lobby;
using Extinction.Movement;
using Extinction.Player;
using Extinction.Visuals;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the three game-mode maps, all generated from code in the same toon/pixel style as the lobby:
    ///   PURGE              a jungle island clearing (rocks, hollow logs, tall grass, old ruins) - survive 3:00.
    ///   EGG STEAL          beach and dunes with three separate nests (one egg each) and the home burrow - 4:00.
    ///   ESCAPE THE ISLAND  a nest hole at the top of a long beach running down to the ocean - 3 waves.
    /// Every map gets the player rig (turtle + bird bodies), its mode manager, spawns and a baked navmesh
    /// for the AI. Textures are projected in world space, so nothing is stretched.
    /// Menu: Extinction/Build Game Maps.
    /// </summary>
    public static class MapBuilder
    {
        public const string SceneFolder = "Assets/Extinction/Scenes";
        public const string GameArtPath = "Assets/Extinction/Resources/GameArt.asset";

        public static string ScenePath(GameMode mode) => $"{SceneFolder}/{GameSession.SceneFor(mode)}.unity";

        static Random _rng;
        static string _prefix;
        static int _meshCounter;
        static Func<float, float, float> _height;
        static int _playerLayer;

        [MenuItem("Extinction/Build Game Maps")]
        public static void BuildMenu()
        {
            StyleKit.BuildAll();
            TurtleBuilder.Build();
            BirdBuilder.Build();
            BuildAll();
        }

        public static void BuildAll()
        {
            if (StyleKit.BirdFeather == null) StyleKit.BuildAll();
            BuildGameArt();
            BuildPurge();
            BuildEggSteal();
            BuildEscape();
            AddScenesToBuildSettings();
            AssetDatabase.SaveAssets();
        }

        // ================================================================== shared runtime art

        public static GameArt BuildGameArt()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(GameArtPath));
            var art = AssetDatabase.LoadAssetAtPath<GameArt>(GameArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<GameArt>();
                AssetDatabase.CreateAsset(art, GameArtPath);
            }
            art.dust = StyleKit.Dust;
            art.ghost = StyleKit.Ghost;
            art.eggGlow = StyleKit.EggGlow;
            art.turtlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TurtleBuilder.PrefabPath) ?? TurtleBuilder.Build();
            art.birdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BirdBuilder.PrefabPath) ?? BirdBuilder.Build();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            return art;
        }

        static void AddScenesToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            foreach (var mode in new[] { GameMode.Purge, GameMode.EggSteal, GameMode.EscapeTheIsland })
            {
                string path = ScenePath(mode);
                if (scenes.All(s => s.path != path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================== PURGE: jungle island clearing

        const float PurgeRadius = 27f;

        static float PurgeHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float bumps = (Mathf.PerlinNoise(x * 0.09f + 4.1f, z * 0.09f + 1.3f) - 0.5f) * 1.2f
                          + (Mathf.PerlinNoise(x * 0.3f + 7.7f, z * 0.3f + 2.2f) - 0.5f) * 0.25f;
            float hills = Smooth(17f, 30f, r) * (5f + 3f * Mathf.PerlinNoise(x * 0.07f + 9f, z * 0.07f + 3f));
            return bumps * (0.4f + 0.6f * Smooth(6f, 16f, r)) + hills;
        }

        static void BuildPurge()
        {
            var (scene, level) = BeginMap("Purge", 101, PurgeHeight, new Color(0.62f, 0.78f, 0.62f), new Color(0.86f, 0.9f, 0.7f),
                new Color(0.42f, 0.5f, 0.32f), new Color(0.78f, 0.88f, 0.74f), 20f, 110f, Quaternion.Euler(58f, -30f, 0f));

            Ground(level, -34f, 34f, -34f, 34f, 136, 136, StyleKit.JungleFloor, (x, y, z) =>
            {
                float r = Mathf.Sqrt(x * x + z * z);
                Color c = Color.Lerp(new Color(0.95f, 1.0f, 0.85f), new Color(0.82f, 0.86f, 0.74f), Smooth(10f, 22f, r));
                c *= 0.92f + 0.16f * Mathf.PerlinNoise(x * 0.2f, z * 0.2f);
                c.a = 1f;
                return c;
            });
            // Moss carpets in the clearing, so it isn't one flat brown.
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
            Vector3 ruinCentre = new Vector3(5f, 0f, 9f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + 0.3f;
                var xz = ruinCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 5.2f;
                if (i == 2 || i == 6) continue; // gaps where pillars fell
                Pillar(ruins, OnGround(xz.x, xz.z, -0.2f), Range(1.4f, 3.6f), 100 + i);
            }
            Wall(ruins, OnGround(ruinCentre.x - 4.2f, ruinCentre.z - 3.4f, -0.2f), 35f, 4, 1.6f, 7);
            Wall(ruins, OnGround(ruinCentre.x + 4.6f, ruinCentre.z + 2.6f, -0.2f), -60f, 3, 2.3f, 8);
            Arch(ruins, OnGround(ruinCentre.x, ruinCentre.z - 5.4f, -0.1f), 10f);
            // Fallen pillar drums lying in the grass.
            for (int i = 0; i < 4; i++)
            {
                var p = OnGround(ruinCentre.x + Range(-3f, 3f), ruinCentre.z + Range(-2f, 2f), 0.25f);
                MeshObject("FallenDrum", ruins, Save(MeshKit.RoundedBox(new Vector3(0.75f, 0.6f, 0.75f), 0.12f, 3, Color.white), "Drum"),
                    StyleKit.Ruin, p, Quaternion.Euler(90f, Range(0f, 360f), Range(-10f, 10f)), true);
            }
            // An altar stone in the middle of the ring.
            MeshObject("Altar", ruins, Save(MeshKit.RoundedBox(new Vector3(1.8f, 0.8f, 1.1f), 0.1f, 3, Color.white), "Altar"),
                StyleKit.Ruin, OnGround(ruinCentre.x, ruinCentre.z, 0.3f), Quaternion.Euler(0f, 20f, 0f), true);

            // ---- rocks to climb and hide behind
            var rocks = Group("Rocks", level, Vector3.zero);
            var rockSpots = new (float x, float z, float s)[]
            {
                (-9f, 4f, 3.2f), (-11f, 6f, 1.6f), (-6f, -9f, 2.2f), (11f, -6f, 2.8f), (13f, -4f, 1.4f),
                (-14f, -4f, 2.4f), (2f, -14f, 2f), (-3f, 13f, 1.8f), (15f, 6f, 2.2f), (-16f, 10f, 3f), (8f, -12f, 1.3f), (-1f, -4f, 1.1f),
            };
            for (int i = 0; i < rockSpots.Length; i++)
                Rock(rocks, rockSpots[i].x, rockSpots[i].z, rockSpots[i].s, 200 + i, 0.6f);

            // ---- hollow logs (crawl through them)
            var logs = Group("HollowLogs", level, Vector3.zero);
            HollowLog(logs, -5f, -2f, 30f, 3.4f, 0.75f, 1);
            HollowLog(logs, 8f, -2f, 110f, 4f, 0.85f, 2);
            HollowLog(logs, -10f, -11f, 70f, 3f, 0.7f, 3);
            HollowLog(logs, 12f, 12f, 150f, 3.6f, 0.8f, 4);
            HollowLog(logs, -12f, 14f, 10f, 3.2f, 0.75f, 5);

            // ---- tall grass patches to hide in
            var grass = Group("TallGrass", level, Vector3.zero);
            var patches = new (float x, float z, float r)[] { (-7f, 8f, 2.2f), (3f, -7f, 2.6f), (-13f, 0f, 2f), (10f, 2f, 2f), (-4f, -13f, 2.2f), (14f, -11f, 2f), (0f, 4f, 1.5f), (-16f, -9f, 2f) };
            LobbyBuilder.MeshPrefix = _prefix;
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
                JungleTree(jungle, OnGround(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.2f), Range(7f, 11f), 300 + i);
            }
            for (int i = 0; i < 7; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(15f, 19f);
                LobbyBuilder.BuildPalm(jungle, $"Palm_{i}", OnGround(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.2f), Range(6f, 8.5f), 600 + i);
            }
            for (int i = 0; i < 30; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(11f, 21f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                LobbyBuilder.BuildFern(jungle, $"Fern_{i}", OnGround(x, z, -0.05f), Range(1.1f, 1.8f));
            }
            Scatter(level, 90, 17f, StyleKit.Pebble);
            Fireflies(level, ruinCentre + Vector3.up * 1.5f, 6f, 16);

            CircleBounds(PurgeRadius, 12f);

            // ---- spawns, mode, player
            var spawns = Ring("TurtleSpawns", new Vector3(0f, 0f, -9f), 1.6f, 6, Vector3.forward);
            var birdSpawn = Marker("BirdSpawn", OnGround(0f, 15f, 0.05f), Vector3.back);
            var centre = Marker("ArenaCentre", OnGround(0f, 0f), Vector3.forward);
            var mode = new GameObject("Purge Mode").AddComponent<PurgeMode>();
            FinishMap(scene, level, mode, spawns, birdSpawn, centre);
        }

        // ================================================================== EGG STEAL: beach and dunes

        public static readonly Vector3[] EggNests = { new Vector3(-20f, 0f, 6f), new Vector3(1f, 0f, 14f), new Vector3(19f, 0f, 3f) };
        public static readonly Vector3 BurrowXZ = new Vector3(0f, 0f, -19f);
        const float EggSeaZ = 24f; // the shoreline (north)

        static float EggStealHeight(float x, float z)
        {
            // Rolling dunes, highest in the south, sloping down to a flat beach and under the sea in the north.
            float dunes = Mathf.PerlinNoise(x * 0.06f + 2f, z * 0.08f + 5f) * 2.6f + Mathf.Sin(x * 0.18f + z * 0.05f) * 0.5f;
            float slope = Mathf.Lerp(2.4f, 0.4f, Smooth(-20f, 16f, z)) - 2.2f * Smooth(18f, 32f, z);
            float y = slope + dunes * (1f - Smooth(8f, 18f, z));
            // Flatten round the nests and the burrow entrance so they read clearly.
            foreach (var n in EggNests) y = Mathf.Lerp(y, NestBase(n), 1f - Smooth(2.5f, 5.5f, Dist(x, z, n)));
            float b = Dist(x, z, BurrowXZ);
            y = Mathf.Lerp(y, 1.6f, 1f - Smooth(3f, 6f, b));
            y -= 1.5f * Mathf.Pow(Mathf.Clamp01(1f - b / 2.2f), 1.5f); // the burrow mouth dips into the sand
            // The edge of the map rises into high dunes.
            float edge = Mathf.Max(Smooth(26f, 34f, Mathf.Abs(x)), Smooth(-24f, -32f, z));
            return y + edge * 5f;
        }

        static float NestBase(Vector3 n) => n.z > 10f ? 0.9f : 1.3f;

        static void BuildEggSteal()
        {
            var (scene, level) = BeginMap("EggSteal", 202, EggStealHeight, new Color(0.56f, 0.66f, 0.88f), new Color(0.96f, 0.74f, 0.55f),
                new Color(0.82f, 0.64f, 0.46f), StyleKit.FogColor, 30f, 160f, Quaternion.Euler(50f, 40f, 0f));

            Ground(level, -38f, 38f, -36f, 44f, 130, 136, StyleKit.Sand, (x, y, z) =>
            {
                Color c = Color.white * (0.95f + 0.08f * Mathf.PerlinNoise(x * 0.15f, z * 0.15f));
                c = Color.Lerp(c, new Color(0.78f, 0.7f, 0.6f), Smooth(19f, 24f, z)); // wet sand by the water
                float b = Dist(x, z, BurrowXZ);
                if (b < 2.4f) c = Color.Lerp(c, new Color(0.22f, 0.15f, 0.1f), Smooth(2.4f, 0.9f, b));
                c.a = 1f;
                return c;
            });
            Ocean(level, -150f, 150f, EggSeaZ - 2f, 140f, Vector3.forward, -150f);

            // ---- three nests, one egg each
            var eggs = new List<StealEgg>();
            for (int i = 0; i < EggNests.Length; i++)
                eggs.Add(Nest(level, EggNests[i], i));

            // ---- the home burrow: a dark hole in the dunes framed with driftwood, and a painted sign
            var burrow = Group("HomeBurrow", level, OnGround(BurrowXZ.x, BurrowXZ.z));
            // A dark mouth over the dip, a little below the rim, so it reads as a hole going down into the dunes.
            float mouthY = _height(BurrowXZ.x + 1.3f, BurrowXZ.z) - 0.18f;
            MeshObject("BurrowDark", burrow, Save(MeshKit.Disc(1.35f, 20, Color.white, Color.white, 0.12f, 3), "BurrowDark"),
                StyleKit.Burrow, new Vector3(BurrowXZ.x, mouthY, BurrowXZ.z), Quaternion.identity, false, castShadows: false);
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * Mathf.PI * 2f;
                Vector3 from = BurrowXZ + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.4f;
                Vector3 to = BurrowXZ + new Vector3(Mathf.Cos(a + 0.9f), 0f, Mathf.Sin(a + 0.9f)) * 2.5f;
                Stick(burrow, OnGround(from.x, from.z, 0.15f), OnGround(to.x, to.z, 0.15f), 0.11f, 0.08f, StyleKit.Driftwood, 40 + k, true);
            }
            var home = Marker("Home", OnGround(BurrowXZ.x, BurrowXZ.z, 0.1f), Vector3.forward);
            home.SetParent(burrow, true);
            SignBoard(burrow, OnGround(BurrowXZ.x + 2.6f, BurrowXZ.z + 2.4f), Quaternion.Euler(0f, 200f, 0f), "HOME\n<size=60%>BURROW</size>");

            // ---- dune dressing: grass, driftwood, rocks, palms, shells
            var dress = Group("Dunes", level, Vector3.zero);
            LobbyBuilder.MeshPrefix = _prefix;
            for (int i = 0; i < 70; i++)
            {
                float x = Range(-30f, 30f), z = Range(-28f, 16f);
                if (NearAny(x, z, 4.5f)) continue;
                LobbyBuilder.BuildGrassTuft(dress, $"DuneGrass_{i}", OnGround(x, z, -0.05f), Range(1.2f, 2.2f));
            }
            for (int i = 0; i < 10; i++)
            {
                float x = Range(-26f, 26f), z = Range(-22f, 20f);
                if (NearAny(x, z, 4f)) continue;
                float yaw = Range(0f, 360f), len = Range(2.5f, 5f);
                Vector3 d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * len * 0.5f;
                Stick(dress, OnGround(x - d.x, z - d.z, 0.15f), OnGround(x + d.x, z + d.z, 0.2f), Range(0.18f, 0.3f), 0.12f, StyleKit.Driftwood, 70 + i, true);
            }
            var rockSpots = new (float x, float z, float s)[] { (-9f, 19f, 2.4f), (12f, 21f, 2f), (-27f, 15f, 3.2f), (27f, 14f, 2.8f), (-6f, -6f, 1.8f), (9f, -10f, 2.2f), (-15f, -12f, 2f), (17f, -14f, 1.6f) };
            for (int i = 0; i < rockSpots.Length; i++) Rock(dress, rockSpots[i].x, rockSpots[i].z, rockSpots[i].s, 400 + i, 0.2f);
            var palmSpots = new (float x, float z)[] { (-24f, -6f), (-12f, 4f), (11f, 8f), (24f, -6f), (-6f, -24f), (8f, -25f), (-30f, -20f), (30f, -18f) };
            for (int i = 0; i < palmSpots.Length; i++)
                LobbyBuilder.BuildPalm(dress, $"Palm_{i}", OnGround(palmSpots[i].x, palmSpots[i].z, -0.2f), Range(6f, 9f), 700 + i);
            Scatter(level, 140, 26f, StyleKit.Pebble);

            RectBounds(-30f, 30f, -27f, EggSeaZ + 6f, 12f);

            var spawns = Ring("TurtleSpawns", BurrowXZ + new Vector3(0f, 0f, 3.6f), 1.5f, 6, Vector3.forward);
            var birdSpawn = Marker("BirdSpawn", OnGround(EggNests[1].x, EggNests[1].z - 4f, 0.05f), Vector3.back);
            var centre = Marker("ArenaCentre", OnGround(0f, 2f), Vector3.forward);
            var mode = new GameObject("Egg Steal Mode").AddComponent<EggStealMode>();
            mode.eggs = eggs.ToArray();
            mode.home = home;
            FinishMap(scene, level, mode, spawns, birdSpawn, centre);
        }

        static bool NearAny(float x, float z, float within)
        {
            foreach (var n in EggNests) if (Dist(x, z, n) < within) return true;
            return Dist(x, z, BurrowXZ) < within + 1f;
        }

        /// <summary>A shallow sand nest ringed with twigs, with one glowing egg to steal.</summary>
        static StealEgg Nest(Transform level, Vector3 xz, int index)
        {
            var nest = Group($"Nest_{index}", level, OnGround(xz.x, xz.z));
            MeshObject("NestMound", nest, Save(MeshKit.Annulus(0.55f, 1.4f, 20, new Color(0.95f, 0.88f, 0.78f), false, 0.12f, index), "NestMound"),
                StyleKit.Sand, OnGround(xz.x, xz.z, 0.06f), Quaternion.identity, false, castShadows: false);
            for (int k = 0; k < 12; k++)
            {
                float a = k / 12f * Mathf.PI * 2f + Range(-0.1f, 0.1f);
                float r = Range(0.85f, 1.15f);
                Vector3 c = xz + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                Vector3 t = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Range(0.4f, 0.6f);
                Stick(nest, OnGround(c.x - t.x, c.z - t.z, Range(0.08f, 0.22f)), OnGround(c.x + t.x, c.z + t.z, Range(0.08f, 0.25f)),
                    0.035f, 0.025f, StyleKit.Driftwood, 900 + index * 20 + k, false);
            }
            var eggGo = new GameObject("StealEgg");
            eggGo.transform.SetParent(nest, false);
            eggGo.transform.position = OnGround(xz.x, xz.z, 0.32f);
            eggGo.AddComponent<MeshFilter>().sharedMesh = Save(LobbyBuilder.EggMesh(new Vector3(0.42f, 0.55f, 0.42f), 3), "StealEgg");
            eggGo.AddComponent<MeshRenderer>().sharedMaterial = StyleKit.EggGlow;
            var col = eggGo.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.4f;
            var egg = eggGo.AddComponent<StealEgg>();
            egg.nest = nest;
            var light = new GameObject("EggLight").AddComponent<Light>();
            light.transform.SetParent(eggGo.transform, false);
            light.transform.localPosition = Vector3.up * 0.5f;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.9f, 0.55f);
            light.range = 3f;
            light.intensity = 1.2f;
            light.shadows = LightShadows.None;
            return egg;
        }

        // ================================================================== ESCAPE THE ISLAND: nest hole -> long beach -> ocean

        const float EscapeHalfWidth = 13f;
        const float EscapeWaterZ = 58f;
        const float NestHoleRadius = 4.2f;

        static float EscapeHeight(float x, float z)
        {
            // The beach slopes gently from the nest (z = 0) down under the sea.
            float y = 2.3f - Mathf.Max(0f, z) * 0.04f;
            if (z < 0f) y += Smooth(0f, -12f, z) * 2.5f; // dunes behind the nest
            y += (Mathf.PerlinNoise(x * 0.12f + 1f, z * 0.12f + 6f) - 0.5f) * 0.5f * (1f - Smooth(EscapeWaterZ - 6f, EscapeWaterZ, z));
            // Ripples in the wet sand near the water.
            y += Mathf.Sin(z * 2.4f + x * 0.3f) * 0.03f * Smooth(EscapeWaterZ - 10f, EscapeWaterZ - 4f, z);
            // Dunes along both sides of the run.
            y += Smooth(EscapeHalfWidth - 4f, EscapeHalfWidth + 2f, Mathf.Abs(x)) * (2.8f + Mathf.PerlinNoise(z * 0.08f, x * 0.1f) * 1.5f);
            // The nest hole the turtles hatch in.
            float d = Mathf.Sqrt(x * x + z * z);
            y -= 1.4f * Mathf.Pow(Mathf.Clamp01(1f - (d / NestHoleRadius) * (d / NestHoleRadius)), 1.2f);
            y += 0.35f * Mathf.Exp(-Mathf.Pow((d - NestHoleRadius - 0.4f) / 0.6f, 2f)); // heaped rim
            return y;
        }

        static void BuildEscape()
        {
            var (scene, level) = BeginMap("EscapeTheIsland", 303, EscapeHeight, new Color(0.56f, 0.66f, 0.88f), new Color(0.98f, 0.76f, 0.56f),
                new Color(0.82f, 0.64f, 0.46f), StyleKit.FogColor, 40f, 180f, Quaternion.Euler(38f, 160f, 0f));

            Ground(level, -26f, 26f, -22f, 92f, 64, 228, StyleKit.Sand, (x, y, z) =>
            {
                Color c = Color.white * (0.95f + 0.08f * Mathf.PerlinNoise(x * 0.15f, z * 0.15f));
                c = Color.Lerp(c, new Color(0.76f, 0.68f, 0.58f), Smooth(EscapeWaterZ - 9f, EscapeWaterZ - 2f, z));
                float d = Mathf.Sqrt(x * x + z * z);
                if (d < NestHoleRadius + 0.3f) c = Color.Lerp(c, new Color(0.58f, 0.44f, 0.32f), Smooth(NestHoleRadius + 0.3f, 1.5f, d));
                c.a = 1f;
                return c;
            });
            Ocean(level, -150f, 150f, EscapeWaterZ - 1f, 140f, Vector3.forward, -100f);

            // ---- the nest: hatched egg shells round the hole
            var nest = Group("NestHole", level, OnGround(0f, 0f));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.4f;
                var p = OnGround(Mathf.Cos(a) * 2.2f, Mathf.Sin(a) * 2.2f, 0.05f);
                MeshObject("EggShellHalf", nest, Save(HalfShell(new Vector3(0.6f, 0.75f, 0.6f)), "ShellHalf"), StyleKit.EggShell, p,
                    Quaternion.Euler(Range(100f, 160f), Range(0f, 360f), 0f), false);
            }
            SignBoard(nest, OnGround(-3.2f, 5.2f), Quaternion.Euler(0f, -12f, 0f), "TO THE\nSEA  ^");

            // ---- the run: driftwood, rocks, seaweed piles and tide pools to dodge round
            var beach = Group("Beach", level, Vector3.zero);
            var rocks = new (float x, float z, float s)[] { (-6f, 14f, 1.8f), (5f, 19f, 2.4f), (-3f, 30f, 1.6f), (7f, 36f, 2f), (-8f, 42f, 2.6f), (2f, 47f, 1.4f), (10f, 52f, 2.2f), (-11f, 24f, 2f) };
            for (int i = 0; i < rocks.Length; i++) Rock(beach, rocks[i].x, rocks[i].z, rocks[i].s, 500 + i, 0.1f);
            var logs = new (float x, float z, float yaw, float len)[] { (3f, 10f, 70f, 4f), (-7f, 21f, 100f, 5f), (6f, 27f, 80f, 3.5f), (-2f, 38f, 110f, 4.5f), (-6f, 50f, 60f, 3.5f), (4f, 43f, 20f, 3f) };
            for (int i = 0; i < logs.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, logs[i].yaw, 0f) * Vector3.forward * logs[i].len * 0.5f;
                Stick(beach, OnGround(logs[i].x - d.x, logs[i].z - d.z, 0.2f), OnGround(logs[i].x + d.x, logs[i].z + d.z, 0.25f),
                    Range(0.24f, 0.34f), 0.16f, StyleKit.Driftwood, 80 + i, true);
            }
            for (int i = 0; i < 16; i++)
                SeaweedPile(beach, Range(-10f, 10f), Range(12f, EscapeWaterZ - 3f), 1000 + i);
            for (int i = 0; i < 4; i++)
            {
                float x = Range(-9f, 9f), z = Range(20f, 50f);
                MeshObject("TidePool", beach, Save(MeshKit.Disc(Range(0.9f, 1.6f), 16, Color.white, Color.white, 0.25f, i), "TidePool"),
                    StyleKit.Water, OnGround(x, z, 0.04f), Quaternion.Euler(0f, Range(0f, 360f), 0f), false, castShadows: false);
            }
            LobbyBuilder.MeshPrefix = _prefix;
            for (int i = 0; i < 60; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float x = side * Range(EscapeHalfWidth - 4f, EscapeHalfWidth + 3f), z = Range(-8f, EscapeWaterZ - 8f);
                LobbyBuilder.BuildGrassTuft(beach, $"DuneGrass_{i}", OnGround(x, z, -0.05f), Range(1.3f, 2.2f));
            }
            for (int i = 0; i < 12; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = Range(-6f, EscapeWaterZ - 14f);
                LobbyBuilder.BuildPalm(beach, $"Palm_{i}", OnGround(side * Range(EscapeHalfWidth + 0.5f, EscapeHalfWidth + 6f), z, -0.2f), Range(6f, 9.5f), 800 + i);
            }
            Scatter(level, 160, 0f, StyleKit.Pebble, -EscapeHalfWidth + 2f, EscapeHalfWidth - 2f, 6f, EscapeWaterZ - 1f);

            RectBounds(-EscapeHalfWidth - 2f, EscapeHalfWidth + 2f, -9f, EscapeWaterZ + 14f, 14f);

            var spawns = Ring("TurtleSpawns", Vector3.zero, 1.6f, 6, Vector3.forward);
            var birdSpawn = Marker("BirdSpawn", OnGround(0f, 30f, 0.05f), Vector3.back);
            var centre = Marker("ArenaCentre", OnGround(0f, 28f), Vector3.forward);
            var waterLine = Marker("WaterLine", new Vector3(0f, 0f, EscapeWaterZ), Vector3.forward);
            var nestMarker = Marker("Nest", OnGround(0f, 0f), Vector3.forward);
            var mode = new GameObject("Escape Mode").AddComponent<EscapeMode>();
            mode.waterLine = waterLine;
            mode.nest = nestMarker;
            FinishMap(scene, level, mode, spawns, birdSpawn, centre);
        }

        // ================================================================== map scaffolding

        static (UnityEngine.SceneManagement.Scene, Transform) BeginMap(string name, int seed, Func<float, float, float> height,
            Color sky, Color horizon, Color ground, Color fog, float fogStart, float fogEnd, Quaternion sunRotation)
        {
            _rng = new Random(seed);
            _prefix = name;
            _meshCounter = 0;
            _height = height;
            LobbyBuilder.Seed(seed + 1);
            LobbyBuilder.MeshPrefix = _prefix;
            _playerLayer = LayerMask.NameToLayer(ProjectSetup.PlayerLayerName);
            if (_playerLayer < 0) _playerLayer = ProjectSetup.PlayerLayerIndex;
            foreach (var guid in AssetDatabase.FindAssets(_prefix + "_ t:Mesh", new[] { MeshKit.MeshFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(p).StartsWith(_prefix + "_")) AssetDatabase.DeleteAsset(p);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = StyleKit.SunColor;
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sunGo.transform.rotation = sunRotation;
            RenderSettings.sun = sun;

            var env = new GameObject("Style Environment").AddComponent<StyleEnvironment>();
            env.skyAmbient = sky;
            env.horizonAmbient = horizon;
            env.groundAmbient = ground;
            env.Apply();

            RenderSettings.skybox = StyleKit.Sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            Lightmapping.lightingSettings = new LightingSettings { name = name + "Lighting", bakedGI = false, realtimeGI = false };

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = StyleKit.BuildPostProfile();

            var level = new GameObject("Level").transform;
            return (scene, level);
        }

        static void FinishMap(UnityEngine.SceneManagement.Scene scene, Transform level, GameModeManager mode, Transform[] spawns, Transform birdSpawn, Transform centre)
        {
            // Navmesh for the AI, from the level's colliders (the invisible bounds are outside Level on purpose).
            var surface = level.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~((1 << _playerLayer) | (1 << 2));
            surface.BuildNavMesh();
            string navPath = $"{SceneFolder}/{_prefix}_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            if (surface.navMeshData != null) AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            else Debug.LogWarning($"[Extinction] {_prefix}: navmesh bake produced nothing.");

            var art = AssetDatabase.LoadAssetAtPath<GameArt>(GameArtPath) ?? BuildGameArt();
            var role = BuildPlayer(spawns[0], art);

            mode.localRig = role;
            mode.turtleSpawns = spawns;
            mode.birdSpawn = birdSpawn;
            mode.arenaCentre = centre;

            string path = ScenePath(mode.Mode);
            Directory.CreateDirectory(SceneFolder);
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[Extinction] {GameSession.Title(mode.Mode)} map built at {path}");
        }

        /// <summary>The lobby's player rig, plus the bird body, the role switcher and the participant.</summary>
        static PlayerRole BuildPlayer(Transform spawn, GameArt art)
        {
            var turtle = LobbyBuilder.BuildPlayerRig(spawn.position, art.turtlePrefab);
            var root = GameObject.Find("Player (XR Origin)");
            root.transform.rotation = spawn.rotation;

            var birdGo = (GameObject)PrefabUtility.InstantiatePrefab(art.birdPrefab);
            birdGo.name = "Local Bird";
            birdGo.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var bird = birdGo.GetComponent<TurtleAvatar>();
            bird.isLocal = true;
            bird.headTarget = turtle.headTarget;
            bird.leftHandTarget = turtle.leftHandTarget;
            bird.rightHandTarget = turtle.rightHandTarget;
            bird.leftHandRotation = turtle.leftHandRotation;
            bird.rightHandRotation = turtle.rightHandRotation;
            bird.ApplyLocalVisibility();
            LobbyBuilder.SetLayerRecursively(birdGo, _playerLayer);
            LobbyBuilder.AddFingertip(bird.leftFlipper, XRNode.LeftHand, _playerLayer, 0.3f);
            LobbyBuilder.AddFingertip(bird.rightFlipper, XRNode.RightHand, _playerLayer, 0.3f);
            birdGo.SetActive(false);

            var feet = new GameObject("Feet").transform;
            feet.SetParent(root.transform, false);
            feet.gameObject.layer = _playerLayer;

            var participant = root.AddComponent<Participant>();
            participant.isLocal = true;
            participant.feet = feet;
            participant.avatar = turtle;
            participant.displayName = "You";

            var role = root.AddComponent<PlayerRole>();
            role.participant = participant;
            role.arms = root.GetComponent<ArmLocomotion>();
            role.desktop = root.GetComponent<DesktopRig>();
            role.head = turtle.headTarget;
            role.feet = feet;
            role.turtle = turtle;
            role.bird = bird;
            role.bodyColliders = root.GetComponents<Collider>();
            return role;
        }

        // ================================================================== ground, water, bounds

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float Dist(float x, float z, Vector3 p) => Mathf.Sqrt((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z));

        static float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        static Vector3 OnGround(float x, float z, float lift = 0f) => new Vector3(x, _height(x, z) + lift, z);

        static Mesh Save(Mesh mesh, string name) => MeshKit.Save(mesh, $"{_prefix}_{name}_{_meshCounter++:000}");

        /// <summary>The walkable ground: a rectangular height grid with a collider.</summary>
        static void Ground(Transform level, float x0, float x1, float z0, float z1, int resX, int resZ, Material mat, Func<float, float, float, Color> color)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int iz = 0; iz <= resZ; iz++)
            for (int ix = 0; ix <= resX; ix++)
            {
                float x = Mathf.Lerp(x0, x1, ix / (float)resX), z = Mathf.Lerp(z0, z1, iz / (float)resZ);
                float y = _height(x, z);
                v.Add(new Vector3(x, y, z));
                c.Add(color(x, y, z));
                uv.Add(new Vector2(x, z));
            }
            int row = resX + 1;
            for (int iz = 0; iz < resZ; iz++)
            for (int ix = 0; ix < resX; ix++)
            {
                int a = iz * row + ix, b = a + 1, d = a + row, e = d + 1;
                t.AddRange(new[] { a, d, b, b, d, e });
            }
            MeshObject("Ground", level, Save(MeshKit.Finish(v, t, c, uv), "Ground"), mat, Vector3.zero, Quaternion.identity, true);
        }

        /// <summary>The sea: a flat water sheet (no collider: you wade in) and a line of foam along the shore.</summary>
        static void Ocean(Transform level, float x0, float x1, float shoreZ, float length, Vector3 outward, float backZ)
        {
            var sea = Group("Ocean", level, Vector3.zero);
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int res = 24;
            for (int iz = 0; iz <= res; iz++)
            for (int ix = 0; ix <= res; ix++)
            {
                // Water all round the island (under the sand inland), so the map never ends at a bare edge.
                float x = Mathf.Lerp(x0, x1, ix / (float)res), z = Mathf.Lerp(backZ, shoreZ + length, iz / (float)res);
                v.Add(new Vector3(x, 0.05f, z));
                c.Add(Color.white);
                uv.Add(new Vector2(x, z));
            }
            for (int iz = 0; iz < res; iz++)
            for (int ix = 0; ix < res; ix++)
            {
                int a = iz * (res + 1) + ix, b = a + 1, d = a + res + 1, e = d + 1;
                t.AddRange(new[] { a, d, b, b, d, e });
            }
            var water = MeshObject("Water", sea, Save(MeshKit.Finish(v, t, c, uv), "Water"), StyleKit.Water, Vector3.zero, Quaternion.identity, false, castShadows: false);
            water.layer = 4; // Water: not walkable for the navmesh, no collider anyway

            // Foam: soft white blobs strung along where the water meets the sand.
            var parts = new List<(Mesh, Matrix4x4)>();
            for (float x = -30f; x < 30f; x += 1.1f)
            {
                float z = FindShore(x, shoreZ - 6f, shoreZ + 12f);
                var size = new Vector3(Range(1.4f, 2.4f), 0.05f, Range(0.4f, 0.8f));
                parts.Add((MeshKit.Blob(size, Color.white, 1), Matrix4x4.TRS(new Vector3(x, 0.07f, z + Range(-0.3f, 0.3f)), Quaternion.Euler(0f, Range(-15f, 15f), 0f), Vector3.one)));
            }
            MeshObject("Foam", sea, Save(MeshKit.Combine(parts), "Foam"), StyleKit.Foam, Vector3.zero, Quaternion.identity, false, castShadows: false);
        }

        static float FindShore(float x, float zFrom, float zTo)
        {
            for (float z = zFrom; z < zTo; z += 0.1f)
                if (_height(x, z) < 0.05f) return z;
            return zTo;
        }

        static void CircleBounds(float radius, float height)
        {
            var bounds = new GameObject("Bounds (invisible walls)").transform;
            const int n = 40;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                var wall = new GameObject("Wall");
                wall.transform.SetParent(bounds, false);
                wall.transform.SetPositionAndRotation(p + Vector3.up * (_height(p.x, p.z) + height * 0.3f), Quaternion.LookRotation(p.normalized));
                wall.AddComponent<BoxCollider>().size = new Vector3(2f * Mathf.PI * radius / n + 0.5f, height * 2f, 1f);
            }
        }

        static void RectBounds(float x0, float x1, float z0, float z1, float height)
        {
            var bounds = new GameObject("Bounds (invisible walls)").transform;
            void Wall(Vector3 centre, Vector3 size)
            {
                var w = new GameObject("Wall");
                w.transform.SetParent(bounds, false);
                w.transform.position = centre;
                w.AddComponent<BoxCollider>().size = size;
            }
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w2 = x1 - x0, d2 = z1 - z0;
            Wall(new Vector3(x0, height * 0.4f, cz), new Vector3(1f, height * 2f, d2));
            Wall(new Vector3(x1, height * 0.4f, cz), new Vector3(1f, height * 2f, d2));
            Wall(new Vector3(cx, height * 0.4f, z0), new Vector3(w2, height * 2f, 1f));
            Wall(new Vector3(cx, height * 0.4f, z1), new Vector3(w2, height * 2f, 1f));
        }

        static Transform Marker(string name, Vector3 pos, Vector3 facing)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(facing));
            return go.transform;
        }

        static Transform[] Ring(string name, Vector3 centreXZ, float radius, int count, Vector3 facing)
        {
            var parent = new GameObject(name).transform;
            var list = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                float x = centreXZ.x + Mathf.Cos(a) * radius, z = centreXZ.z + Mathf.Sin(a) * radius;
                list[i] = Marker($"Spawn_{i}", OnGround(x, z, 0.05f), facing);
                list[i].SetParent(parent, true);
            }
            return list;
        }

        // ================================================================== props

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot,
            bool collider, bool isStatic = true, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = isStatic;
            return go;
        }

        static Transform Group(string name, Transform parent, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        static void Rock(Transform parent, float x, float z, float size, int seed, float moss)
        {
            var s = new Vector3(size * Range(0.9f, 1.3f), size * Range(0.6f, 0.95f), size * Range(0.85f, 1.2f));
            var mesh = Save(MeshKit.Rock(seed, s, 0.55f, new Color(0.85f, 0.82f, 0.8f), new Color(1.05f, 1.02f, 0.98f), moss, 3), "Rock");
            MeshObject("Rock", parent, mesh, StyleKit.Rock, OnGround(x, z, s.y * 0.22f), Quaternion.Euler(0f, Range(0f, 360f), 0f), true);
        }

        static void HollowLog(Transform parent, float x, float z, float yaw, float length, float radius, int seed)
        {
            var mesh = Save(MeshKit.HollowLog(length, radius, 0.16f, seed), "HollowLog");
            var p = OnGround(x, z, radius * 0.78f);
            MeshObject("HollowLog", parent, mesh, StyleKit.Bark, p, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f), true);
            // Moss on its back.
            MeshObject("LogMoss", parent, Save(MeshKit.Blob(new Vector3(radius * 1.3f, 0.12f, length * 0.6f), Color.white, 2), "LogMoss"),
                StyleKit.Moss, p + Vector3.up * radius * 0.9f, Quaternion.Euler(0f, yaw, 0f), false);
        }

        /// <summary>A carved pillar: stacked, slightly offset drums with a broken top and moss.</summary>
        static void Pillar(Transform parent, Vector3 basePos, float height, int seed)
        {
            var pillar = Group("Pillar", parent, basePos);
            MeshObject("Plinth", pillar, Save(MeshKit.RoundedBox(new Vector3(1.1f, 0.4f, 1.1f), 0.06f, 2, Color.white), "Plinth"),
                StyleKit.Ruin, basePos + Vector3.up * 0.2f, Quaternion.Euler(0f, Range(0f, 90f), 0f), true);
            float y = 0.4f;
            int drums = Mathf.Max(1, Mathf.RoundToInt(height / 0.7f));
            for (int i = 0; i < drums; i++)
            {
                float h = Range(0.55f, 0.75f);
                var drum = Save(MeshKit.RoundedBox(new Vector3(0.78f, h, 0.78f), 0.14f, 3, new Color(Range(0.9f, 1f), Range(0.9f, 1f), Range(0.88f, 0.98f))), "Drum");
                MeshObject("Drum", pillar, drum, StyleKit.Ruin, basePos + new Vector3(Range(-0.04f, 0.04f), y + h * 0.5f, Range(-0.04f, 0.04f)),
                    Quaternion.Euler(Range(-3f, 3f), Range(0f, 90f), Range(-3f, 3f)), true);
                y += h;
            }
            if (_rng.NextDouble() < 0.6)
                MeshObject("MossCap", pillar, Save(MeshKit.Blob(new Vector3(0.85f, 0.18f, 0.85f), Color.white, 2), "MossCap"),
                    StyleKit.Moss, basePos + Vector3.up * (y + 0.02f), Quaternion.identity, false);
        }

        static void Wall(Transform parent, Vector3 basePos, float yaw, int blocks, float height, int seed)
        {
            var wall = Group("RuinWall", parent, basePos);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < blocks; i++)
            {
                float colH = height * Range(0.4f, 1f) * (i == blocks - 1 ? 0.5f : 1f); // crumbling down at one end
                int rows = Mathf.Max(1, Mathf.RoundToInt(colH / 0.5f));
                for (int r = 0; r < rows; r++)
                {
                    var p = basePos + rot * new Vector3((i - blocks * 0.5f) * 1.05f + (r % 2) * 0.2f, 0.25f + r * 0.5f, 0f);
                    MeshObject("Block", wall, Save(MeshKit.RoundedBox(new Vector3(1f, 0.48f, 0.6f), 0.07f, 2, Color.white), "Block"),
                        StyleKit.Ruin, p, rot * Quaternion.Euler(0f, Range(-3f, 3f), Range(-2f, 2f)), true);
                }
            }
        }

        static void Arch(Transform parent, Vector3 basePos, float yaw)
        {
            var arch = Group("RuinArch", parent, basePos);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            foreach (int side in new[] { -1, 1 })
                for (int r = 0; r < 4; r++)
                    MeshObject("ArchBlock", arch, Save(MeshKit.RoundedBox(new Vector3(0.7f, 0.6f, 0.7f), 0.08f, 2, Color.white), "ArchBlock"),
                        StyleKit.Ruin, basePos + rot * new Vector3(side * 1.25f, 0.3f + r * 0.6f, 0f), rot * Quaternion.Euler(0f, Range(-4f, 4f), 0f), true);
            MeshObject("Lintel", arch, Save(MeshKit.RoundedBox(new Vector3(3.4f, 0.55f, 0.8f), 0.1f, 3, Color.white), "Lintel"),
                StyleKit.Ruin, basePos + rot * new Vector3(0f, 2.7f, 0f), rot * Quaternion.Euler(0f, 0f, 4f), true);
            MeshObject("LintelMoss", arch, Save(MeshKit.Blob(new Vector3(2.4f, 0.16f, 0.7f), Color.white, 2), "LintelMoss"),
                StyleKit.Moss, basePos + rot * new Vector3(-0.3f, 3f, 0f), rot, false);
        }

        /// <summary>A big jungle tree: buttress roots, a leaning trunk, a lumpy leaf canopy and a few hanging vines.</summary>
        static void JungleTree(Transform parent, Vector3 basePos, float height, int seed)
        {
            var tree = Group("JungleTree", parent, basePos);
            var lean = new Vector3(Range(-1f, 1f), 0f, Range(-1f, 1f)).normalized * Range(0.3f, 1.2f);
            var path = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= 10; i++)
            {
                float f = i / 10f;
                path.Add(basePos + Vector3.up * height * f + lean * f * f);
                radii.Add(Mathf.Lerp(0.75f, 0.35f, Mathf.Sqrt(f)));
            }
            var trunk = Save(MeshKit.Tube(path, radii, 12, (i, s) => i % 2 == 0 ? Color.white : new Color(0.88f, 0.84f, 0.78f), true, true, false, 0.08f, seed), "Trunk");
            MeshObject("Trunk", tree, trunk, StyleKit.Bark, Vector3.zero, Quaternion.identity, true);
            for (int k = 0; k < 5; k++)
            {
                float a = k / 5f * Mathf.PI * 2f + Range(-0.3f, 0.3f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var root = new List<Vector3> { basePos + Vector3.up * 1.6f + dir * 0.3f, basePos + Vector3.up * 0.6f + dir * 1.1f, basePos + dir * 1.9f + Vector3.down * 0.2f };
                MeshObject("Root", tree, Save(MeshKit.Tube(root, new List<float> { 0.3f, 0.22f, 0.1f }, 8, (i, s) => Color.white, true, true, false, 0.06f, seed + k), "Root"),
                    StyleKit.Root, Vector3.zero, Quaternion.identity, false);
            }
            var top = path[10];
            var canopy = new List<(Mesh, Matrix4x4)>();
            for (int k = 0; k < 6; k++)
            {
                var off = new Vector3(Range(-2.4f, 2.4f), Range(-0.6f, 1.2f), Range(-2.4f, 2.4f));
                var size = new Vector3(Range(2.8f, 4.2f), Range(1.6f, 2.4f), Range(2.8f, 4.2f));
                canopy.Add((MeshKit.Rock(seed * 7 + k, size, 0.5f, new Color(0.75f, 0.85f, 0.7f), new Color(1.05f, 1.1f, 0.9f), 0f, 2), Matrix4x4.Translate(top + off)));
            }
            MeshObject("Canopy", tree, Save(MeshKit.Combine(canopy), "Canopy"), StyleKit.Canopy, Vector3.zero, Quaternion.identity, false);
            for (int k = 0; k < 3; k++)
            {
                var from = top + new Vector3(Range(-2f, 2f), -0.8f, Range(-2f, 2f));
                var vine = new List<Vector3>();
                float len = Range(2.5f, 5f);
                for (int i = 0; i <= 6; i++) vine.Add(from + Vector3.down * len * i / 6f + new Vector3(Mathf.Sin(i + k) * 0.15f, 0f, 0f));
                MeshObject("Vine", tree, Save(MeshKit.Tube(vine, Enumerable.Repeat(0.04f, vine.Count).ToList(), 5, (i, s) => new Color(0.7f, 0.85f, 0.6f)), "Vine"),
                    StyleKit.Leaf, Vector3.zero, Quaternion.identity, false, castShadows: false);
            }
        }

        static void Stick(Transform parent, Vector3 from, Vector3 to, float r0, float r1, Material mat, int seed, bool collider)
        {
            var path = new List<Vector3>();
            var radii = new List<float>();
            Vector3 side = Vector3.Cross((to - from).normalized, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            const int n = 8;
            float bend = (to - from).magnitude * 0.05f;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                path.Add(Vector3.Lerp(from, to, f) + side * Mathf.Sin(f * Mathf.PI) * bend * ((seed % 2) * 2 - 1));
                radii.Add(Mathf.Lerp(r0, r1, f) * (i % 3 == 0 ? 1.1f : 1f));
            }
            var mesh = Save(MeshKit.Tube(path, radii, 8, (i, s) => i % 2 == 0 ? Color.white : new Color(0.9f, 0.86f, 0.8f), true, true, false, 0.06f, seed), "Stick");
            MeshObject("Driftwood", parent, mesh, mat, Vector3.zero, Quaternion.identity, collider);
        }

        static void SeaweedPile(Transform parent, float x, float z, int seed)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var p = OnGround(x, z, 0.02f);
            for (int k = 0; k < 6; k++)
            {
                var blade = MeshKit.Frond(Range(0.6f, 1.1f), Range(0.08f, 0.13f), 0.05f, 6, new Color(0.55f, 0.7f, 0.35f), new Color(0.75f, 0.8f, 0.45f), 0.1f);
                parts.Add((blade, Matrix4x4.TRS(p, Quaternion.Euler(-Range(2f, 12f), Range(0f, 360f), 0f), Vector3.one)));
            }
            parts.Add((MeshKit.Blob(new Vector3(0.5f, 0.12f, 0.4f), new Color(0.5f, 0.62f, 0.3f), 1), Matrix4x4.Translate(p)));
            MeshObject("Seaweed", parent, Save(MeshKit.Combine(parts), "Seaweed"), StyleKit.Seaweed, Vector3.zero, Quaternion.identity, false, castShadows: false);
        }

        /// <summary>Pebbles and shells sprinkled over the ground, as one mesh. Square area when bounds are given, else a disc.</summary>
        static void Scatter(Transform level, int count, float radius, Material mat, float x0 = 0f, float x1 = 0f, float z0 = 0f, float z1 = 0f)
        {
            Color[] cols = { new Color(0.62f, 0.58f, 0.55f), new Color(0.75f, 0.70f, 0.64f), new Color(1f, 0.78f, 0.74f), new Color(1f, 0.92f, 0.82f), new Color(0.92f, 0.82f, 1f) };
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < count; i++)
            {
                float x, z;
                if (radius > 0f)
                {
                    float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0f, 1f)) * radius;
                    x = Mathf.Cos(a) * r;
                    z = Mathf.Sin(a) * r;
                }
                else
                {
                    x = Range(x0, x1);
                    z = Range(z0, z1);
                }
                bool shell = i % 3 == 0;
                var size = shell ? new Vector3(Range(0.1f, 0.16f), 0.045f, Range(0.08f, 0.12f)) : Vector3.one * Range(0.06f, 0.18f) * 0.8f;
                parts.Add((MeshKit.Blob(size, cols[i % cols.Length], 1), Matrix4x4.TRS(OnGround(x, z, size.y * 0.2f), Quaternion.Euler(0f, Range(0f, 360f), 0f), Vector3.one)));
            }
            MeshObject("ShellsAndPebbles", level, Save(MeshKit.Combine(parts), "Scatter"), mat, Vector3.zero, Quaternion.identity, false, castShadows: false);
        }

        static void Fireflies(Transform level, Vector3 centre, float radius, int count)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < count; i++)
                parts.Add((MeshKit.Blob(Vector3.one * 0.05f, Color.white, 0),
                    Matrix4x4.Translate(centre + new Vector3(Range(-radius, radius), Range(0f, 2.5f), Range(-radius, radius)))));
            var go = MeshObject("Fireflies", level, Save(MeshKit.Combine(parts), "Fireflies"), StyleKit.Firefly, Vector3.zero, Quaternion.identity, false, false, false);
            go.AddComponent<Bobber>();
        }

        static Mesh HalfShell(Vector3 size)
        {
            // The top of an egg, open underneath, with a jagged rim: what a hatched turtle leaves behind.
            var full = LobbyBuilder.EggMesh(size, 2);
            var verts = full.vertices;
            var tris = full.triangles;
            var keep = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                float y = (verts[tris[i]].y + verts[tris[i + 1]].y + verts[tris[i + 2]].y) / 3f;
                float jag = 0.04f * Mathf.Sin(Mathf.Atan2(verts[tris[i]].x, verts[tris[i]].z) * 7f);
                if (y > jag) keep.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
            }
            full.triangles = keep.ToArray();
            // Inside faces too, so it doesn't vanish from below.
            var inside = Object.Instantiate(full);
            var it = inside.triangles;
            for (int i = 0; i < it.Length; i += 3) (it[i + 1], it[i + 2]) = (it[i + 2], it[i + 1]);
            inside.triangles = it;
            var n = inside.normals;
            for (int i = 0; i < n.Length; i++) n[i] = -n[i];
            inside.normals = n;
            return MeshKit.Combine(new[] { (full, Matrix4x4.identity), (inside, Matrix4x4.Scale(Vector3.one * 0.98f)) });
        }

        static void SignBoard(Transform parent, Vector3 basePos, Quaternion rot, string text)
        {
            var sign = Group("Sign", parent, basePos);
            sign.rotation = rot;
            foreach (int side in new[] { -1, 1 })
                Stick(sign, sign.TransformPoint(new Vector3(0.7f * side, -0.3f, 0.05f)), sign.TransformPoint(new Vector3(0.68f * side, 1.95f, 0.05f)),
                    0.065f, 0.05f, StyleKit.Driftwood, 200 + side, true);
            var board = MeshObject("Board", sign, Save(MeshKit.RoundedBox(new Vector3(1.9f, 0.7f, 0.08f), 0.035f, 3, Color.white), "SignBoard"),
                StyleKit.SignPaint, sign.TransformPoint(new Vector3(0f, 1.6f, 0f)), rot, true);
            var go = new GameObject("Label");
            go.transform.SetParent(board.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.color = new Color(0.32f, 0.17f, 0.09f);
            tmp.fontSize = 2.4f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(1.8f, 0.66f);
        }

        // ================================================================== screenshots

        public static string MapFolder => Path.Combine(ScreenshotTaker.Folder, "maps");

        /// <summary>Overview and gameplay view of each map (with a few AI-style creatures posed in it), plus the bird and the pop.</summary>
        [MenuItem("Extinction/Take Screenshots (bird + maps)")]
        public static void TakeGameShots()
        {
            ShaderUtil.allowAsyncCompilation = false;
            ScreenshotTaker.Clean(MapFolder);
            Directory.CreateDirectory(ScreenshotTaker.ModelFolder);
            var art = AssetDatabase.LoadAssetAtPath<GameArt>(GameArtPath);

            // ---- the bird and the dismemberment, in the studio (inside the lobby scene for its lighting)
            EditorSceneManager.OpenScene(LobbyBuilder.ScenePath, OpenSceneMode.Single);
            Object.FindFirstObjectByType<StyleEnvironment>()?.Apply();
            var studio = new GameObject("ScreenshotStudio");
            try
            {
                var floor = new GameObject("StudioFloor");
                floor.transform.SetParent(studio.transform, false);
                floor.transform.position = ScreenshotTaker.Studio;
                floor.AddComponent<MeshFilter>().sharedMesh = MeshKit.Disc(60f, 48, Color.white, Color.white);
                floor.AddComponent<MeshRenderer>().sharedMaterial = StyleKit.Backdrop != null ? StyleKit.Backdrop : AssetDatabase.LoadAssetAtPath<Material>(StyleKit.MaterialFolder + "/Backdrop.mat");
                var floorCol = floor.AddComponent<BoxCollider>();
                floorCol.size = new Vector3(120f, 0.2f, 120f);
                floorCol.center = new Vector3(0f, -0.1f, 0f);

                var bird = Object.Instantiate(art.birdPrefab);
                ScreenshotTaker.Place(bird);
                ScreenshotTaker.ModelShot("bird_front", bird, 0f, 6f, 0.95f);
                ScreenshotTaker.ModelShot("bird_three_quarter", bird, 35f, 10f, 0.95f);
                ScreenshotTaker.ModelShot("bird_side", bird, 90f, 6f, 0.95f);
                ScreenshotTaker.ModelShot("bird_back", bird, 180f, 12f, 0.95f);
                ScreenshotTaker.ModelShot("bird_head_closeup", bird, 30f, 4f, 1f, bird.transform.Find("Head").position + new Vector3(0f, -0.02f, 0.12f), 0.42f);
                ScreenshotTaker.ModelShot("bird_hem_no_legs", bird, 25f, 8f, 1f, bird.transform.position + new Vector3(0f, 0.7f, 0f), 0.9f);
                // Bird next to a turtle, for scale.
                var turtle = Object.Instantiate(art.turtlePrefab, bird.transform.position + new Vector3(0.9f, 0f, 0.5f), Quaternion.Euler(0f, -30f, 0f));
                turtle.GetComponent<TurtleAvatar>().SetShellVariant(2);
                ScreenshotTaker.ModelShot("bird_and_turtle_scale", bird, 25f, 8f, 1.4f, bird.transform.position + new Vector3(0.4f, 1.15f, 0.2f), 1.5f);
                Object.DestroyImmediate(bird);

                // Dismemberment: pop the turtle and let physics run for a moment, then freeze it mid-tumble.
                ScreenshotTaker.Place(turtle);
                var avatar = turtle.GetComponent<TurtleAvatar>();
                var mode = Physics.simulationMode;
                Physics.simulationMode = SimulationMode.Script;
                var pieces = Dismember.Pop(avatar, turtle.transform.position + new Vector3(-1f, 0.5f, -1f));
                for (int i = 0; i < 14; i++) Physics.Simulate(0.02f);
                foreach (var dust in Object.FindObjectsByType<DustBit>(FindObjectsSortMode.None))
                    dust.transform.position += dust.velocity * 0.25f;
                ScreenshotTaker.Shot(ScreenshotTaker.ModelFolder, "turtle_caught_pops_apart", ScreenshotTaker.Studio + new Vector3(1.8f, 1.2f, -2.6f),
                    ScreenshotTaker.Studio + new Vector3(0f, 0.5f, 0f), 45f, 1280, 720, ScreenshotTaker.Backdrop);
                for (int i = 0; i < 40; i++) Physics.Simulate(0.02f);
                ScreenshotTaker.Shot(ScreenshotTaker.ModelFolder, "turtle_caught_pieces_landed", ScreenshotTaker.Studio + new Vector3(1.8f, 1.6f, -2.6f),
                    ScreenshotTaker.Studio + new Vector3(0f, 0.2f, 0f), 50f, 1280, 720, ScreenshotTaker.Backdrop);
                Physics.simulationMode = mode;
                if (pieces != null) Object.DestroyImmediate(pieces);
                foreach (var dust in Object.FindObjectsByType<DustBit>(FindObjectsSortMode.None)) Object.DestroyImmediate(dust.gameObject);
                // And the ghost it turns into.
                var ghost = GhostTurtle.Spawn(ScreenshotTaker.Studio + Vector3.up * 0.6f, Quaternion.Euler(0f, 200f, 0f), 2);
                if (ghost != null)
                {
                    ScreenshotTaker.ModelShot("turtle_ghost", ghost.gameObject, 20f, 10f, 1.1f);
                    Object.DestroyImmediate(ghost.gameObject);
                }
                Object.DestroyImmediate(turtle);
            }
            finally
            {
                Object.DestroyImmediate(studio);
            }

            // ---- the maps
            MapShots(GameMode.Purge, art,
                overview: (new Vector3(-22f, 26f, -30f), new Vector3(2f, 0f, 2f)),
                gameplay: (new Vector3(-1.5f, 1.55f, -10.5f), new Vector3(3f, 1.2f, 4f)),
                turtles: new[] { new Vector3(-2.2f, 0f, -6f), new Vector3(1.8f, 0f, -4.5f), new Vector3(-6f, 0f, 1f) },
                birdAt: new Vector3(3.5f, 0f, 1.5f),
                extra: new (string, Vector3, Vector3)[]
                {
                    ("purge_ruins", new Vector3(-1f, 2.2f, -2f), new Vector3(6f, 1.5f, 10f)),
                    ("purge_hollow_log_and_grass", new Vector3(-8f, 1.4f, -6f), new Vector3(-4.5f, 0.6f, -1.5f)),
                });
            MapShots(GameMode.EggSteal, art,
                overview: (new Vector3(0f, 30f, -44f), new Vector3(0f, 0f, 2f)),
                gameplay: (new Vector3(-1f, 2.9f, -14f), new Vector3(1f, 1.4f, 8f)),
                turtles: new[] { new Vector3(-1.5f, 0f, -10f), new Vector3(2.5f, 0f, -6f) },
                birdAt: EggNests[1] + new Vector3(-2f, 0f, -2.5f),
                extra: new (string, Vector3, Vector3)[]
                {
                    ("eggsteal_nest_closeup", EggNests[0] + new Vector3(2.5f, 2.6f, -3.5f), EggNests[0] + new Vector3(0f, 1f, 0f)),
                    ("eggsteal_home_burrow", BurrowXZ + new Vector3(3f, 3.4f, 6f), BurrowXZ + new Vector3(0f, 1.2f, 0f)),
                });
            MapShots(GameMode.EscapeTheIsland, art,
                overview: (new Vector3(20f, 24f, -14f), new Vector3(0f, 0f, 30f)),
                gameplay: (new Vector3(0.5f, 3.2f, 3.5f), new Vector3(0f, 1.2f, 30f)),
                turtles: new[] { new Vector3(-2f, 0f, 9f), new Vector3(2.4f, 0f, 13f), new Vector3(-0.5f, 0f, 17f) },
                birdAt: new Vector3(1f, 0f, 24f),
                extra: new (string, Vector3, Vector3)[]
                {
                    ("escape_nest_hole", new Vector3(3f, 4.5f, -5f), new Vector3(0f, 1f, 1f)),
                    ("escape_reaching_the_sea", new Vector3(-4f, 2.2f, EscapeWaterZ - 14f), new Vector3(0f, 0.3f, EscapeWaterZ + 4f)),
                });
            Debug.Log("[Extinction] Bird and map screenshots saved to " + ScreenshotTaker.Folder);
        }

        static void MapShots(GameMode mode, GameArt art, (Vector3 pos, Vector3 look) overview, (Vector3 pos, Vector3 look) gameplay,
            Vector3[] turtles, Vector3 birdAt, (string name, Vector3 pos, Vector3 look)[] extra)
        {
            EditorSceneManager.OpenScene(ScenePath(mode), OpenSceneMode.Single);
            Object.FindFirstObjectByType<StyleEnvironment>()?.Apply();
            string key = GameSession.SceneFor(mode).ToLowerInvariant();
            // Hide the local player rig's bodies (they sit at the spawn), pose some creatures instead.
            foreach (var name in new[] { "Local Turtle", "Local Bird" })
            {
                var go = GameObject.Find(name);
                if (go != null) go.SetActive(false);
            }
            var posed = new List<GameObject>();
            for (int i = 0; i < turtles.Length; i++)
            {
                var t = Object.Instantiate(art.turtlePrefab, Ground(turtles[i]), Quaternion.LookRotation(birdAt - turtles[i] + Vector3.forward * 0.01f) * Quaternion.Euler(0f, 160f + i * 15f, 0f));
                var a = t.GetComponent<TurtleAvatar>();
                a.SetShellVariant(i + 1);
                a.UpdateLimbs();
                posed.Add(t);
            }
            var bird = Object.Instantiate(art.birdPrefab, Ground(birdAt), Quaternion.LookRotation(turtles[0] - birdAt));
            posed.Add(bird);

            ScreenshotTaker.Shot(MapFolder, $"{key}_overview", overview.pos, overview.look, 60f);
            ScreenshotTaker.Shot(MapFolder, $"{key}_gameplay_view", Ground(gameplay.pos), Ground(gameplay.look), 75f);
            foreach (var (name, pos, look) in extra)
                ScreenshotTaker.Shot(MapFolder, name, Ground(pos), Ground(look), 70f);
            foreach (var go in posed) Object.DestroyImmediate(go);
        }

        /// <summary>Raises a point (whose y is a height above the ground) onto the ground of the open map.</summary>
        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 80f, p.z), Vector3.down, out var hit, 200f, ~((1 << 2) | (1 << 4)), QueryTriggerInteraction.Ignore))
                return new Vector3(p.x, hit.point.y + p.y, p.z);
            return p;
        }

        // ================================================================== batch entry point

        /// <summary>
        /// For the command line: rebuilds everything (look, turtle, bird, lobby, maps) and takes all screenshots.
        /// Unity.exe -batchmode -projectPath ... -executeMethod Extinction.EditorTools.MapBuilder.BatchBuildAll -quit
        /// </summary>
        public static void BatchBuildAll() => BuildAllTools.BuildEverything();

        /// <summary>
        /// Lighter rebuild for a bird-only change: the look, the bird prefab, then the model, lobby and map
        /// screenshots (the maps and lobby use the prefab, so they don't need rebuilding).
        /// Batch: -executeMethod Extinction.EditorTools.MapBuilder.BatchRebuildBirdAndShots -quit
        /// </summary>
        public static void BatchRebuildBirdAndShots()
        {
            StyleKit.BuildAll();
            BirdBuilder.Build();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(LobbyBuilder.ScenePath);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.LogWarning("[Extinction] No graphics device: skipping screenshots.");
                return;
            }
            ScreenshotTaker.TakeAll();
            TakeGameShots();
            EditorSceneManager.OpenScene(LobbyBuilder.ScenePath);
        }
    }
}
