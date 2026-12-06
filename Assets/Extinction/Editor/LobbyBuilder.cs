using System.Collections.Generic;
using System.IO;
using System.Linq;
using Extinction.Characters;
using Extinction.Lobby;
using Extinction.Movement;
using Extinction.Visuals;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Builds the lobby: a warm sandy bowl with gentle dunes, lumpy climbable rocks, three burrow
    /// holes with hand-painted signs, a hollow-log entry chute on a driftwood tripod, a cosy driftwood
    /// computer desk with a CRT, palms, ferns, shells, turtle tracks, a tide pool, glowing mushrooms,
    /// a lantern, fireflies and the ocean beyond the rim.
    /// Menu: Extinction/Build Lobby. Overwrites Assets/Extinction/Scenes/Lobby.unity.
    /// </summary>
    public static class LobbyBuilder
    {
        const string ScenePath = "Assets/Extinction/Scenes/Lobby.unity";

        public static readonly Vector3 SpawnXZ = new Vector3(0f, 0f, -3.5f);
        public static readonly Vector3 ComputerXZ = new Vector3(-8.2f, 0f, -1f);
        public static readonly Vector3 CosmeticsXZ = new Vector3(8.2f, 0f, -1f);
        static readonly Vector3 PoolXZ = new Vector3(5.6f, 0f, -7.2f);
        const float PoolRadius = 1.8f;

        static readonly (GameMode mode, string label, Vector3 xz)[] Holes =
        {
            (GameMode.Purge, "PURGE", new Vector3(-4.2f, 0f, 6.4f)),
            (GameMode.EscapeTheIsland, "ESCAPE THE\nISLAND", new Vector3(0f, 0f, 8f)),
            (GameMode.EggSteal, "EGG STEAL", new Vector3(4.2f, 0f, 6.4f)),
        };
        const float HoleRadius = 1.2f;
        const float HoleDepth = 1.6f;

        static Material _void;
        static Random _rng;
        static int _meshCounter;

        [MenuItem("Extinction/Build Lobby")]
        public static void BuildMenu()
        {
            StyleKit.BuildAll();
            TurtleBuilder.Build();
            Build();
        }

        public static void Build()
        {
            if (StyleKit.Sand == null)
                StyleKit.BuildAll();
            var turtlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TurtleBuilder.PrefabPath) ?? TurtleBuilder.Build();

            _rng = new Random(1234);
            _meshCounter = 0;
            _void = StyleKit.Toon("HoleVoid", null, new Color(0.06f, 0.04f, 0.035f), rim: 0f);
            ClearOldLobbyMeshes();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            var level = new GameObject("Level").transform;
            BuildGround(level);
            BuildOcean(level);
            BuildRimRocks(level);
            Vector3 spawn = BuildEntryChute(level);
            BuildComputer(level);
            BuildModeHoles(level, spawn);
            BuildCosmeticsStand(level, turtlePrefab);
            BuildPlants(level);
            BuildScatter(level);
            BuildTidePool(level, turtlePrefab);

            BuildPlayerRig(spawn, turtlePrefab);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettingsFirst(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Extinction] Lobby built at " + ScenePath);
        }

        // ================================================================== terrain shape

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float Dist(float x, float z, Vector3 p) => Mathf.Sqrt((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z));

        /// <summary>Sand height at (x, z). includeHoles = false gives the surface before the burrows were dug.</summary>
        public static float Height(float x, float z, bool includeHoles = true)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float banks = Mathf.Pow(Smooth(6.5f, 12.8f, r), 1.6f) * 2.5f;
            float beach = -Smooth(14.5f, 25f, r) * 4.8f;

            float calm = 1f;
            calm = Mathf.Min(calm, Smooth(1.6f, 3.8f, Dist(x, z, SpawnXZ)));
            calm = Mathf.Min(calm, Smooth(1.6f, 3.5f, Dist(x, z, ComputerXZ)));
            calm = Mathf.Min(calm, Smooth(1.6f, 3.5f, Dist(x, z, CosmeticsXZ)));
            foreach (var h in Holes)
                calm = Mathf.Min(calm, Smooth(HoleRadius, HoleRadius + 2f, Dist(x, z, h.xz)));

            float dunes = (Mathf.PerlinNoise(x * 0.11f + 3.3f, z * 0.11f + 7.1f) - 0.5f) * 1.0f
                          + (Mathf.PerlinNoise(x * 0.33f + 1.7f, z * 0.33f + 9.4f) - 0.5f) * 0.18f
                          + Mathf.Sin(x * 1.3f + z * 0.6f + Mathf.PerlinNoise(x * 0.2f, z * 0.2f) * 4f) * 0.025f;
            dunes *= calm;

            float y = banks + beach + dunes;

            // Tide pool: a shallow scoop.
            y -= 0.45f * (1f - Smooth(0f, PoolRadius, Dist(x, z, PoolXZ)));

            if (includeHoles)
            {
                foreach (var h in Holes)
                {
                    float d = Dist(x, z, h.xz);
                    float t = Mathf.Clamp01(d / HoleRadius);
                    y -= HoleDepth * Mathf.Pow(1f - t * t, 1.4f);
                    y += 0.14f * Mathf.Exp(-Mathf.Pow((d - HoleRadius - 0.25f) / 0.28f, 2f)); // little lip of dug-out sand
                }
            }
            return y;
        }

        static Vector3 OnGround(float x, float z, float lift = 0f) => new Vector3(x, Height(x, z) + lift, z);

        static Color SandColor(float x, float y, float z)
        {
            float dug = Height(x, z, false) - y;
            Color c = Color.white;
            if (dug > 0.02f)
            {
                float t = Mathf.Pow(Mathf.Clamp01(dug / HoleDepth), 0.7f);
                c = Color.Lerp(new Color(0.92f, 0.85f, 0.78f), new Color(0.10f, 0.07f, 0.06f), t);
            }
            float pool = Dist(x, z, PoolXZ);
            if (pool < PoolRadius * 1.35f)
                c *= Color.Lerp(new Color(0.78f, 0.72f, 0.68f), Color.white, Smooth(PoolRadius * 0.8f, PoolRadius * 1.35f, pool));
            if (y < -0.5f)
                c *= Color.Lerp(Color.white, new Color(0.72f, 0.66f, 0.62f), Smooth(-0.5f, -1.0f, y));
            float r = Mathf.Sqrt(x * x + z * z);
            c *= Color.Lerp(Color.white, new Color(1.02f, 0.98f, 0.94f), Smooth(9f, 13f, r));
            c.a = 1f;
            return c;
        }

        // ================================================================== environment

        static void SetupEnvironment()
        {
            var sunGo = new GameObject("Sun (late afternoon)");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = StyleKit.SunColor;
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sunGo.transform.rotation = Quaternion.Euler(27f, 28f, 0f);
            RenderSettings.sun = sun;

            var env = new GameObject("Style Environment").AddComponent<StyleEnvironment>();
            env.Apply();

            RenderSettings.skybox = StyleKit.Sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = StyleKit.FogColor;
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 170f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            var lighting = new LightingSettings { name = "LobbyLighting", bakedGI = false, realtimeGI = false };
            Lightmapping.lightingSettings = lighting;

            var volumeGo = new GameObject("Post Processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = StyleKit.BuildPostProfile();
        }

        // ================================================================== helpers

        static Mesh SaveMesh(Mesh mesh, string name) => MeshKit.Save(mesh, $"Lobby_{name}_{_meshCounter++:000}");

        static void ClearOldLobbyMeshes()
        {
            if (!AssetDatabase.IsValidFolder(MeshKit.MeshFolder)) return;
            foreach (var guid in AssetDatabase.FindAssets("Lobby_ t:Mesh", new[] { MeshKit.MeshFolder }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
        }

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

        static float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        static Transform Group(string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            return go.transform;
        }

        static Quaternion FaceAwayFromCentre(Vector3 p)
        {
            var flat = new Vector3(p.x, 0f, p.z);
            return flat.sqrMagnitude < 1e-4f ? Quaternion.identity : Quaternion.LookRotation(flat.normalized);
        }

        static Mesh Branch(Vector3 from, Vector3 to, float r0, float r1, float bend, int seed, Color tint)
        {
            var path = new List<Vector3>();
            var radii = new List<float>();
            Vector3 side = Vector3.Cross((to - from).normalized, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            const int n = 8;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                Vector3 p = Vector3.Lerp(from, to, f) + side * Mathf.Sin(f * Mathf.PI) * bend
                            + Vector3.up * Mathf.Sin(f * Mathf.PI * 2f + seed) * bend * 0.3f;
                path.Add(p);
                radii.Add(Mathf.Lerp(r0, r1, f));
            }
            return MeshKit.Tube(path, radii, 10, (i, s) => tint * (0.92f + 0.08f * ((i * 3 + Mathf.RoundToInt(s * 10)) % 2)),
                true, true, false, 0.12f, seed, 0.6f);
        }

        static TextMeshPro MakeText(Transform parent, string name, string text, Vector3 localPos, Quaternion localRot,
            float width, float height, Color color, float fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.color = color;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(width, height);
            return tmp;
        }

        static Light PointLight(Transform parent, string name, Vector3 localPos, Color color, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        // ================================================================== ground, ocean, rocks

        static void BuildGround(Transform level)
        {
            var mesh = SaveMesh(MeshKit.Heightfield(26f, 156, (x, z) => Height(x, z), SandColor, 0.5f), "Sand");
            MeshObject("Sand", level, mesh, StyleKit.Sand, Vector3.zero, Quaternion.identity, true);
        }

        static void BuildOcean(Transform level)
        {
            var mesh = SaveMesh(MeshKit.Disc(420f, 72, Color.white, new Color(0.85f, 0.95f, 1f), 0f, 0, 0.5f), "Ocean");
            MeshObject("Ocean", level, mesh, StyleKit.Water, new Vector3(0f, -0.95f, 0f), Quaternion.identity, false, true, false);
        }

        static Mesh RockMesh(int seed, Vector3 size, float lump = 0.6f, float moss = 0.8f) =>
            SaveMesh(MeshKit.Rock(seed, size, lump,
                new Color(0.80f, 0.74f, 0.70f), new Color(1.05f, 1.0f, 0.95f), moss), "Rock");

        static void BuildRimRocks(Transform level)
        {
            var rim = new GameObject("RimRocks").transform;
            rim.SetParent(level, false);

            const int count = 17;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Range(-0.2f, 0.2f)) / count * Mathf.PI * 2f;
                bool lowGap = i == 4 || i == 12; // dips in the rim where you can see the sea
                float radius = 13.6f + Range(-0.4f, 0.5f);
                var size = new Vector3(Range(3.6f, 4.6f), lowGap ? Range(1.2f, 1.6f) : Range(3.0f, 4.6f), Range(2.6f, 3.4f));
                float x = Mathf.Sin(angle) * radius, z = Mathf.Cos(angle) * radius;
                var pos = OnGround(x, z, size.y * 0.32f - 0.5f);
                var rot = FaceAwayFromCentre(pos) * Quaternion.Euler(Range(-6f, 6f), Range(-15f, 15f), Range(-6f, 6f));
                MeshObject($"RimRock_{i:00}", rim, RockMesh(100 + i, size), StyleKit.Rock, pos, rot, true);
            }

            // Characterful boulders inside the bowl (climbable).
            var inner = new (Vector3 xz, Vector3 size)[]
            {
                (new Vector3(-6.4f, 0f, 3.8f), new Vector3(2.2f, 1.6f, 1.9f)),
                (new Vector3(6.6f, 0f, 3.6f), new Vector3(1.8f, 2.4f, 1.8f)),
                (new Vector3(-3.4f, 0f, -9.2f), new Vector3(2.6f, 1.8f, 2.0f)),
                (new Vector3(-10.2f, 0f, 5.2f), new Vector3(2.4f, 3.6f, 2.4f)),
                (new Vector3(9.6f, 0f, -6.4f), new Vector3(2.0f, 2.8f, 2.2f)),
            };
            for (int i = 0; i < inner.Length; i++)
            {
                var (xz, size) = inner[i];
                var pos = OnGround(xz.x, xz.z, size.y * 0.3f - 0.3f);
                MeshObject($"Boulder_{i}", rim, RockMesh(300 + i, size, 0.7f), StyleKit.Rock, pos,
                    Quaternion.Euler(Range(-5f, 5f), Range(0f, 360f), Range(-5f, 5f)), true);
            }
        }

        // ================================================================== entry chute

        static Vector3 BuildEntryChute(Transform level)
        {
            var chute = new GameObject("EntryChute").transform;
            chute.SetParent(level, false);
            Vector3 spawn = OnGround(SpawnXZ.x, SpawnXZ.z, 0.05f);
            Vector3 apex = spawn + new Vector3(0f, 9.4f, 0f);
            var drift = new Color(1f, 0.97f, 0.92f);

            for (int i = 0; i < 3; i++)
            {
                float a = (30f + i * 120f) * Mathf.Deg2Rad; // legs at the sides and back, keeping the view to the holes open
                var foot =OnGround(SpawnXZ.x + Mathf.Cos(a) * 3.4f, SpawnXZ.z + Mathf.Sin(a) * 3.4f, -0.3f);
                MeshObject($"TripodPole_{i}", chute, SaveMesh(Branch(foot, apex + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.25f,
                    0.2f, 0.12f, 0.35f, 40 + i, drift), "Pole"), StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
            }

            // Hollow log the players drop out of.
            Vector3 logCentre = spawn + new Vector3(0f, 6.7f, 0f);
            MeshObject("HollowLog", chute, SaveMesh(MeshKit.HollowLog(2.8f, 1.05f, 0.2f, 7), "HollowLog"), StyleKit.Bark,
                logCentre, Quaternion.Euler(0f, 20f, 0f), true);

            // Ropes from the apex to the log.
            var ropeColor = Color.white;
            for (int i = 0; i < 3; i++)
            {
                float a = (30f + i * 120f) * Mathf.Deg2Rad;
                var top = logCentre + new Vector3(Mathf.Cos(a) * 0.95f, 1.35f, Mathf.Sin(a) * 0.95f);
                var path = new List<Vector3> { apex, Vector3.Lerp(apex, top, 0.5f) + Vector3.down * 0.1f, top };
                MeshObject($"Rope_{i}", chute, SaveMesh(MeshKit.Tube(path, new List<float> { 0.035f, 0.035f, 0.035f }, 6, (k, s) => ropeColor), "Rope"),
                    StyleKit.Rope, Vector3.zero, Quaternion.identity, false);
            }

            var spawnMarker = new GameObject("SpawnPoint").transform;
            spawnMarker.SetParent(level, false);
            spawnMarker.position = spawn;
            return spawn;
        }

        // ================================================================== computer nook

        static void BuildComputer(Transform level)
        {
            var basePos = OnGround(ComputerXZ.x, ComputerXZ.z);
            var pc = Group("ComputerNook", level, basePos, FaceAwayFromCentre(basePos));
            var drift = new Color(1f, 0.96f, 0.9f);

            // Driftwood desk: a flattened lumpy slab on two bent legs.
            MeshObject("DeskTop", pc, SaveMesh(MeshKit.Rock(77, new Vector3(2.1f, 0.24f, 0.95f), 0.25f,
                    new Color(0.85f, 0.78f, 0.70f), new Color(1.05f, 1f, 0.95f), 0f, 3, 1f), "DeskTop"),
                StyleKit.Driftwood, pc.TransformPoint(new Vector3(0f, 0.84f, 0.05f)), pc.rotation, true);
            foreach (int side in new[] { -1, 1 })
            {
                var a = pc.TransformPoint(new Vector3(0.75f * side, -0.15f, 0.1f));
                var b = pc.TransformPoint(new Vector3(0.7f * side, 0.78f, 0.0f));
                MeshObject("DeskLeg", pc, SaveMesh(Branch(a, b, 0.11f, 0.08f, 0.1f, 60 + side, drift), "DeskLeg"),
                    StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
            }

            // Chunky CRT monitor with a glowing screen.
            var cream = Color.white;
            MeshObject("CrtBody", pc, SaveMesh(MeshKit.RoundedBox(new Vector3(0.66f, 0.54f, 0.52f), 0.08f, 5, cream), "CrtBody"),
                StyleKit.CrtCase, pc.TransformPoint(new Vector3(0f, 1.24f, 0.2f)), pc.rotation * Quaternion.Euler(-4f, 0f, 0f), true);
            MeshObject("CrtBack", pc, SaveMesh(MeshKit.RoundedBox(new Vector3(0.48f, 0.4f, 0.3f), 0.08f, 4, cream), "CrtBack"),
                StyleKit.CrtCase, pc.TransformPoint(new Vector3(0f, 1.22f, 0.5f)), pc.rotation, false);
            var screen = MeshObject("CrtScreen", pc, SaveMesh(MeshKit.RoundedBox(new Vector3(0.5f, 0.38f, 0.04f), 0.015f, 3, cream), "CrtScreen"),
                StyleKit.CrtScreen, pc.TransformPoint(new Vector3(0f, 1.26f, -0.06f)), pc.rotation * Quaternion.Euler(-4f, 0f, 0f), false);
            MakeText(screen.transform, "ScreenText",
                "<size=115%>EXTINCTION</size>\n<size=55%>enter room code</size>\n<size=75%>_ _ _ _ _ _</size>",
                new Vector3(0f, 0f, -0.026f), Quaternion.identity, 0.46f, 0.34f, new Color(0.62f, 1f, 0.72f), 0.7f);
            PointLight(pc, "ScreenGlow", new Vector3(0f, 1.26f, -0.55f), new Color(0.45f, 1f, 0.7f), 2.2f, 0.4f);

            // Keyboard with chunky keys.
            MeshObject("Keyboard", pc, SaveMesh(MeshKit.RoundedBox(new Vector3(0.66f, 0.06f, 0.24f), 0.025f, 3, Color.white), "Keyboard"),
                StyleKit.CrtCase, pc.TransformPoint(new Vector3(0f, 0.99f, -0.27f)), pc.rotation * Quaternion.Euler(6f, 0f, 0f), true);
            var key = MeshKit.RoundedBox(new Vector3(0.048f, 0.03f, 0.048f), 0.01f, 2, Color.white);
            var keys = new List<(Mesh, Matrix4x4)>();
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 10; col++)
            {
                float shade = (row + col) % 7 == 0 ? 0.8f : 1f;
                keys.Add((MeshKit.Tinted(key, new Color(shade, shade, shade)),
                    Matrix4x4.Translate(new Vector3(-0.27f + col * 0.06f, 0.035f, 0.065f - row * 0.06f))));
            }
            MeshObject("Keys", pc, SaveMesh(MeshKit.Combine(keys), "Keys"), StyleKit.Keycap,
                pc.TransformPoint(new Vector3(0f, 0.99f, -0.27f)), pc.rotation * Quaternion.Euler(6f, 0f, 0f), false);

            // Glowing mushrooms around the desk.
            var shrooms = new (Vector3 p, float h, float r)[]
            {
                (new Vector3(-1.15f, 0f, 0.3f), 0.34f, 0.13f), (new Vector3(-1.32f, 0f, -0.05f), 0.22f, 0.09f),
                (new Vector3(-1.0f, 0f, 0.6f), 0.18f, 0.07f), (new Vector3(1.2f, 0f, 0.45f), 0.28f, 0.11f),
                (new Vector3(1.38f, 0f, 0.15f), 0.16f, 0.07f),
            };
            foreach (var (p, h, r) in shrooms)
            {
                var world = pc.TransformPoint(p);
                world = OnGround(world.x, world.z, -0.02f);
                var stemPath = new List<Vector3> { Vector3.zero, new Vector3(0.01f, h * 0.5f, 0.01f), new Vector3(-0.01f, h, 0f) };
                MeshObject("MushroomStem", pc, SaveMesh(MeshKit.Tube(stemPath, new List<float> { r * 0.38f, r * 0.3f, r * 0.28f }, 8,
                    (i, s) => Color.white), "Stem"), StyleKit.MushroomStem, world, Quaternion.Euler(0f, Range(0f, 360f), Range(-8f, 8f)), false);
                MeshObject("MushroomCap", pc, SaveMesh(MeshKit.Dome(r, r * 0.6f, 6, 14, Color.white, 0.05f), "Cap"),
                    StyleKit.MushroomCap, world + Vector3.up * h * 0.95f, Quaternion.Euler(Range(-8f, 8f), 0f, Range(-8f, 8f)), false);
            }
            PointLight(pc, "MushroomGlow_L", new Vector3(-1.2f, 0.35f, 0.25f), new Color(0.4f, 0.85f, 1f), 2.2f, 0.45f);
            PointLight(pc, "MushroomGlow_R", new Vector3(1.25f, 0.3f, 0.3f), new Color(0.4f, 0.85f, 1f), 2f, 0.35f);

            // Lantern on a crooked driftwood post.
            var postBase = pc.TransformPoint(new Vector3(-1.45f, -0.2f, 0.55f));
            var postTop = pc.TransformPoint(new Vector3(-1.35f, 2.1f, 0.4f));
            MeshObject("LanternPost", pc, SaveMesh(Branch(postBase, postTop, 0.08f, 0.05f, 0.12f, 91, drift), "LanternPost"),
                StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
            var armEnd = pc.TransformPoint(new Vector3(-0.95f, 2.05f, 0.2f));
            MeshObject("LanternArm", pc, SaveMesh(Branch(postTop, armEnd, 0.045f, 0.035f, 0.05f, 92, drift), "LanternArm"),
                StyleKit.Driftwood, Vector3.zero, Quaternion.identity, false);
            var lanternPos = armEnd + Vector3.down * 0.32f;
            MeshObject("LanternCage", pc, SaveMesh(MeshKit.RoundedBox(new Vector3(0.2f, 0.26f, 0.2f), 0.04f, 3, Color.white), "LanternCage"),
                StyleKit.Wood, lanternPos + Vector3.up * 0.16f, pc.rotation, false);
            MeshObject("LanternFlame", pc, SaveMesh(MeshKit.Blob(new Vector3(0.14f, 0.18f, 0.14f), Color.white, 2), "LanternFlame"),
                StyleKit.LanternGlow, lanternPos, Quaternion.identity, false, true, false);
            var lanternLight = PointLight(pc, "LanternLight", Vector3.zero, new Color(1f, 0.72f, 0.4f), 4f, 0.6f);
            lanternLight.transform.position = lanternPos;

            // Fireflies drifting around the nook.
            var fly = SaveMesh(MeshKit.Blob(new Vector3(0.035f, 0.035f, 0.035f), Color.white, 1), "Firefly");
            for (int i = 0; i < 8; i++)
            {
                var p = pc.TransformPoint(new Vector3(Range(-2f, 2f), Range(0.7f, 2.2f), Range(-1.6f, 1.2f)));
                var go = MeshObject($"Firefly_{i}", pc, fly, StyleKit.Firefly, p, Quaternion.identity, false, false, false);
                var b = go.AddComponent<Bobber>();
                b.height = Range(0.06f, 0.15f);
                b.drift = Range(0.1f, 0.3f);
                b.speed = Range(0.5f, 1.1f);
            }
        }

        // ================================================================== mode holes

        static void BuildModeHoles(Transform level, Vector3 spawn)
        {
            var holes = new GameObject("ModeHoles").transform;
            holes.SetParent(level, false);
            var spawnPoint = level.Find("SpawnPoint");
            var drift = new Color(1f, 0.96f, 0.9f);

            for (int i = 0; i < Holes.Length; i++)
            {
                var (mode, label, xz) = Holes[i];
                var bottom = OnGround(xz.x, xz.z);
                var hole = Group($"Hole_{mode}", holes, bottom, Quaternion.identity);

                // Dark void at the bottom of the burrow.
                MeshObject("Void", hole, SaveMesh(MeshKit.Disc(0.55f, 18, Color.white, Color.white, 0.15f, i), "Void"),
                    _void, bottom + Vector3.up * 0.04f, Quaternion.identity, false, true, false);

                var trigger = new GameObject("Trigger");
                trigger.transform.SetParent(hole, false);
                trigger.transform.position = bottom + Vector3.up * 0.45f;
                var box = trigger.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(1.2f, 0.8f, 1.2f);
                var mh = trigger.AddComponent<ModeHole>();
                mh.mode = mode;
                mh.spawnPoint = spawnPoint;

                // Hand-painted sign on two crooked posts, behind the hole, leaning a little.
                Vector3 outward = new Vector3(xz.x, 0f, xz.z).normalized;
                var signXZ = xz + outward * (HoleRadius + 0.9f);
                var signBase = OnGround(signXZ.x, signXZ.z);
                var sign = Group("Sign", hole, signBase,
                    Quaternion.LookRotation(outward) * Quaternion.Euler(-5f, Range(-8f, 8f), (i - 1) * -5f + Range(-2f, 2f)));
                foreach (int side in new[] { -1, 1 })
                {
                    var a = sign.TransformPoint(new Vector3(0.7f * side, -0.3f, 0.05f));
                    var b = sign.TransformPoint(new Vector3(0.68f * side, 1.95f, 0.05f));
                    MeshObject("Post", sign, SaveMesh(Branch(a, b, 0.065f, 0.05f, 0.05f, 200 + i * 2 + side, drift), "SignPost"),
                        StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
                }
                var board = MeshObject("Board", sign, SaveMesh(MeshKit.RoundedBox(new Vector3(1.9f, 0.62f, 0.08f), 0.035f, 3, Color.white), "SignBoard"),
                    StyleKit.SignPaint, sign.TransformPoint(new Vector3(0f, 1.6f, 0f)), sign.rotation, true);
                MakeText(board.transform, "Label", label, new Vector3(0f, 0f, -0.05f), Quaternion.identity, 1.8f, 0.58f,
                    new Color(0.32f, 0.17f, 0.09f), label.Contains("\n") ? 2.1f : 3.0f);
            }
        }

        // ================================================================== cosmetics + display turtles

        static void BuildCosmeticsStand(Transform level, GameObject turtlePrefab)
        {
            var basePos = OnGround(CosmeticsXZ.x, CosmeticsXZ.z);
            var stand = Group("CosmeticsStand", level, basePos, FaceAwayFromCentre(basePos));
            var drift = new Color(1f, 0.96f, 0.9f);

            MeshObject("TableTop", stand, SaveMesh(MeshKit.Rock(88, new Vector3(2.3f, 0.22f, 1.0f), 0.25f,
                    new Color(0.85f, 0.78f, 0.70f), new Color(1.05f, 1f, 0.95f), 0f, 3, 1f), "TableTop"),
                StyleKit.Driftwood, stand.TransformPoint(new Vector3(0f, 0.8f, 0f)), stand.rotation, true);
            foreach (int side in new[] { -1, 1 })
            {
                MeshObject("TableLeg", stand, SaveMesh(Branch(stand.TransformPoint(new Vector3(0.85f * side, -0.15f, 0f)),
                        stand.TransformPoint(new Vector3(0.8f * side, 0.75f, 0f)), 0.11f, 0.08f, 0.08f, 70 + side, drift), "TableLeg"),
                    StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
                MeshObject("SignPost", stand, SaveMesh(Branch(stand.TransformPoint(new Vector3(1.0f * side, -0.2f, 0.45f)),
                        stand.TransformPoint(new Vector3(0.95f * side, 2.1f, 0.45f)), 0.06f, 0.045f, 0.06f, 80 + side, drift), "StandPost"),
                    StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
            }
            var boardPos = stand.TransformPoint(new Vector3(0f, 1.8f, 0.45f));
            var board = MeshObject("SignBoard", stand, SaveMesh(MeshKit.RoundedBox(new Vector3(2.0f, 0.5f, 0.08f), 0.035f, 3, Color.white), "CosmeticsBoard"),
                StyleKit.SignPaint, boardPos, stand.rotation * Quaternion.Euler(0f, 0f, 3f), false);
            MakeText(board.transform, "Label", "COSMETICS\n<size=60%>coming soon</size>", new Vector3(0f, 0f, -0.05f), Quaternion.identity,
                1.9f, 0.48f, new Color(0.32f, 0.17f, 0.09f), 2.2f);

            // Two display turtles showing off shell colours.
            for (int i = 0; i < 2; i++)
            {
                var t = (GameObject)PrefabUtility.InstantiatePrefab(turtlePrefab, stand);
                t.name = $"DisplayTurtle_{i}";
                t.transform.position = stand.TransformPoint(new Vector3(i == 0 ? -0.5f : 0.5f, 0.84f, -0.05f));
                t.transform.rotation = stand.rotation * Quaternion.Euler(0f, 180f + (i == 0 ? 15f : -15f), 0f);
                t.transform.localScale = Vector3.one * 0.75f;
                var avatar = t.GetComponent<TurtleAvatar>();
                avatar.shellVariant = i + 1;
                avatar.ApplyShellVariant();
            }
        }

        // ================================================================== plants

        static void BuildPlants(Transform level)
        {
            var plants = new GameObject("Plants").transform;
            plants.SetParent(level, false);

            var palmSpots = new (float angleDeg, float radius, float height)[]
            {
                (35f, 11.2f, 6.2f), (152f, 11.0f, 5.4f), (248f, 11.4f, 6.8f), (318f, 10.8f, 5.0f),
                (80f, 17.5f, 7.2f), (200f, 18.0f, 6.4f), (290f, 17.2f, 7.6f), (15f, 18.5f, 6.0f),
            };
            for (int i = 0; i < palmSpots.Length; i++)
            {
                var (ang, rad, h) = palmSpots[i];
                float a = ang * Mathf.Deg2Rad;
                var basePos = OnGround(Mathf.Sin(a) * rad, Mathf.Cos(a) * rad, -0.2f);
                BuildPalm(plants, $"Palm_{i}", basePos, h, 500 + i);
            }

            var fernSpots = new[]
            {
                new Vector3(-6.0f, 0f, 2.6f), new Vector3(-7.4f, 0f, 4.4f), new Vector3(7.2f, 0f, 2.6f), new Vector3(5.8f, 0f, 4.6f),
                new Vector3(-9.6f, 0f, -2.6f), new Vector3(-9.4f, 0f, 0.8f), new Vector3(9.4f, 0f, -3.4f), new Vector3(-2.6f, 0f, -8.6f),
                new Vector3(-10.6f, 0f, 3.8f), new Vector3(10.2f, 0f, 2.0f), new Vector3(3.0f, 0f, -9.8f), new Vector3(-1.5f, 0f, 10.6f),
            };
            for (int i = 0; i < fernSpots.Length; i++)
                BuildFern(plants, $"Fern_{i}", OnGround(fernSpots[i].x, fernSpots[i].z, -0.05f), 700 + i, Range(0.7f, 1.2f));

            for (int i = 0; i < 14; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(9.5f, 12f);
                BuildGrassTuft(plants, $"Grass_{i}", OnGround(Mathf.Sin(a) * r, Mathf.Cos(a) * r, -0.03f), 900 + i);
            }
        }

        static void BuildPalm(Transform parent, string name, Vector3 basePos, float height, int seed)
        {
            var palm = Group(name, parent, basePos, Quaternion.Euler(0f, Range(0f, 360f), 0f));
            var lean = new Vector3(Range(-1f, 1f), 0f, Range(-1f, 1f)).normalized * Range(0.8f, 1.8f);
            var path = new List<Vector3>();
            var radii = new List<float>();
            const int n = 12;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                path.Add(basePos + Vector3.up * height * f + lean * Mathf.Sin(f * Mathf.PI * 0.5f) * f);
                radii.Add(Mathf.Lerp(0.26f, 0.14f, f) * (i % 2 == 0 ? 1f : 0.93f));
            }
            var trunk = SaveMesh(MeshKit.Tube(path, radii, 10, (i, s) => i % 2 == 0 ? Color.white : new Color(0.86f, 0.8f, 0.74f),
                true, true, false, 0.04f, seed, 0.5f), "PalmTrunk");
            MeshObject("Trunk", palm, trunk, StyleKit.Bark, Vector3.zero, Quaternion.identity, true);

            var top = path[n];
            int fronds = 8;
            for (int k = 0; k < fronds; k++)
            {
                float yaw = k * 360f / fronds + Range(-12f, 12f);
                var frond = SaveMesh(MeshKit.Frond(Range(2.4f, 3.2f), Range(0.32f, 0.42f), Range(1.1f, 1.7f), 10,
                    new Color(0.75f, 0.9f, 0.7f), new Color(1.1f, 1.08f, 0.9f)), "Frond");
                MeshObject("Frond", palm, frond, StyleKit.Leaf, top, Quaternion.Euler(-Range(10f, 30f), yaw, 0f), false);
            }
            for (int k = 0; k < 3; k++)
            {
                var nut = SaveMesh(MeshKit.Blob(new Vector3(0.22f, 0.24f, 0.22f), new Color(0.48f, 0.33f, 0.2f), 1), "Coconut");
                float a = k * 2.1f;
                MeshObject("Coconut", palm, nut, StyleKit.Pebble, top + new Vector3(Mathf.Cos(a) * 0.2f, -0.22f, Mathf.Sin(a) * 0.2f),
                    Quaternion.identity, false);
            }
        }

        static void BuildFern(Transform parent, string name, Vector3 pos, int seed, float scale)
        {
            var fern = Group(name, parent, pos, Quaternion.Euler(0f, Range(0f, 360f), 0f));
            int blades = 7;
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int k = 0; k < blades; k++)
            {
                var blade = MeshKit.Frond(Range(0.6f, 0.95f) * scale, 0.13f * scale, Range(0.25f, 0.45f) * scale, 8,
                    new Color(0.7f, 0.88f, 0.65f), new Color(1.1f, 1.1f, 0.85f), 0.35f);
                parts.Add((blade, Matrix4x4.Rotate(Quaternion.Euler(-Range(35f, 55f), k * 360f / blades + Range(-10f, 10f), 0f))));
            }
            MeshObject("Fronds", fern, SaveMesh(MeshKit.Combine(parts), "Fern"), StyleKit.Leaf, pos, fern.rotation, false);
        }

        static void BuildGrassTuft(Transform parent, string name, Vector3 pos, int seed)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int k = 0; k < 6; k++)
            {
                var blade = MeshKit.Frond(Range(0.3f, 0.5f), 0.035f, Range(0.06f, 0.14f), 5,
                    new Color(0.8f, 0.9f, 0.7f), new Color(1.1f, 1.05f, 0.8f), 0.1f);
                parts.Add((blade, Matrix4x4.Rotate(Quaternion.Euler(-Range(55f, 75f), k * 60f + Range(-15f, 15f), 0f))));
            }
            MeshObject(name, parent, SaveMesh(MeshKit.Combine(parts), "Grass"), StyleKit.Grass, pos,
                Quaternion.Euler(0f, Range(0f, 360f), 0f), false);
        }

        // ================================================================== shells, pebbles, tracks

        static bool KeepClear(float x, float z)
        {
            if (Dist(x, z, SpawnXZ) < 2.2f || Dist(x, z, ComputerXZ) < 2.2f || Dist(x, z, CosmeticsXZ) < 2.2f) return true;
            foreach (var h in Holes) if (Dist(x, z, h.xz) < HoleRadius + 0.6f) return true;
            return Dist(x, z, PoolXZ) < PoolRadius;
        }

        static void BuildScatter(Transform level)
        {
            var scatter = new GameObject("Scatter").transform;
            scatter.SetParent(level, false);

            Color[] pebbleCols = { new Color(0.62f, 0.58f, 0.55f), new Color(0.75f, 0.70f, 0.64f), new Color(0.52f, 0.47f, 0.45f), new Color(0.85f, 0.80f, 0.72f) };
            Color[] shellCols = { new Color(1f, 0.78f, 0.74f), new Color(1f, 0.92f, 0.82f), new Color(0.98f, 0.66f, 0.56f), new Color(0.92f, 0.82f, 1f) };
            var parts = new List<(Mesh, Matrix4x4)>();

            int placed = 0;
            for (int tries = 0; placed < 110 && tries < 600; tries++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0.02f, 1f)) * 12.5f;
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                if (KeepClear(x, z)) continue;
                bool shell = placed % 3 == 0;
                float s = Range(0.06f, 0.2f);
                Vector3 size = shell
                    ? new Vector3(Range(0.1f, 0.16f), Range(0.035f, 0.05f), Range(0.08f, 0.12f))
                    : new Vector3(s, s * Range(0.5f, 0.8f), s * Range(0.8f, 1.1f));
                Color col = shell ? shellCols[placed % shellCols.Length] : pebbleCols[placed % pebbleCols.Length];
                var blob = MeshKit.Blob(size, col, 1);
                var p = OnGround(x, z, size.y * 0.2f);
                parts.Add((blob, Matrix4x4.TRS(p, Quaternion.Euler(Range(-10f, 10f), Range(0f, 360f), Range(-10f, 10f)), Vector3.one)));
                placed++;
            }
            MeshObject("ShellsAndPebbles", scatter, SaveMesh(MeshKit.Combine(parts), "Scatter"), StyleKit.Pebble,
                Vector3.zero, Quaternion.identity, false, true, false);

            // Turtle tracks wandering from the spawn towards the EGG STEAL burrow.
            var prints = new List<(Mesh, Matrix4x4)>();
            var print = MeshKit.Disc(0.07f, 10, new Color(0.72f, 0.62f, 0.5f), new Color(0.86f, 0.77f, 0.64f), 0.1f);
            var toe = MeshKit.Disc(0.022f, 8, new Color(0.7f, 0.6f, 0.48f), new Color(0.8f, 0.7f, 0.58f));
            Vector3 p0 = SpawnXZ + new Vector3(1.2f, 0f, 1.2f), p1 = new Vector3(5.5f, 0f, 0.5f), p2 = Holes[2].xz + new Vector3(-0.2f, 0f, -1.8f);
            int step = 0;
            for (float t = 0f; t <= 1f; t += 0.03f, step++)
            {
                Vector3 pos = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
                Vector3 tangent = (2 * (1 - t) * (p1 - p0) + 2 * t * (p2 - p1)).normalized;
                Vector3 sideDir = Vector3.Cross(Vector3.up, tangent);
                pos += sideDir * (step % 2 == 0 ? 0.13f : -0.13f);
                var ground = OnGround(pos.x, pos.z, 0.025f);
                var rot = Quaternion.LookRotation(tangent);
                prints.Add((print, Matrix4x4.TRS(ground, rot, new Vector3(1f, 1f, 1.5f))));
                for (int k = -1; k <= 1; k++)
                    prints.Add((toe, Matrix4x4.TRS(ground + rot * new Vector3(k * 0.045f, 0.002f, 0.13f), rot, Vector3.one)));
            }
            MeshObject("TurtleTracks", scatter, SaveMesh(MeshKit.Combine(prints), "Tracks"), StyleKit.Sand,
                Vector3.zero, Quaternion.identity, false, true, false);
        }

        static void BuildTidePool(Transform level, GameObject turtlePrefab)
        {
            var pool = Group("TidePool", level, PoolXZ, Quaternion.identity);
            float waterY = Height(PoolXZ.x, PoolXZ.z) + 0.22f;
            MeshObject("Water", pool, SaveMesh(MeshKit.Disc(PoolRadius * 0.9f, 28, Color.white, new Color(0.9f, 1f, 1f), 0.12f, 3, 0.5f), "PoolWater"),
                StyleKit.Water, new Vector3(PoolXZ.x, waterY, PoolXZ.z), Quaternion.identity, false, true, false);

            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.3f + 0.4f;
                var p = PoolXZ + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (PoolRadius + 0.2f);
                var size = new Vector3(Range(0.35f, 0.7f), Range(0.25f, 0.45f), Range(0.3f, 0.6f));
                MeshObject("PoolRock", pool, RockMesh(600 + i, size, 0.5f, 0.6f), StyleKit.Rock, OnGround(p.x, p.z, size.y * 0.25f),
                    Quaternion.Euler(0f, Range(0f, 360f), 0f), true);
            }

            // A little turtle napping by the pool.
            var t = (GameObject)PrefabUtility.InstantiatePrefab(turtlePrefab, pool);
            t.name = "NappingTurtle";
            var side = PoolXZ + new Vector3(-PoolRadius - 0.6f, 0f, 0.6f);
            t.transform.position = OnGround(side.x, side.z, -0.02f);
            t.transform.rotation = Quaternion.Euler(0f, 150f, 0f);
            t.transform.localScale = Vector3.one * 0.85f;
            var avatar = t.GetComponent<TurtleAvatar>();
            avatar.shellVariant = 3;
            avatar.ApplyShellVariant();
        }

        // ================================================================== player

        static void BuildPlayerRig(Vector3 spawnPos, GameObject turtlePrefab)
        {
            int playerLayer = LayerMask.NameToLayer(ProjectSetup.PlayerLayerName);
            if (playerLayer < 0) playerLayer = ProjectSetup.PlayerLayerIndex;

            var root = new GameObject("Player (XR Origin)");
            root.layer = playerLayer;
            root.transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(Vector3.forward));

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var body = root.AddComponent<SphereCollider>();
            body.radius = 0.3f;
            body.center = new Vector3(0f, 1.45f, 0f);
            body.sharedMaterial = BodyMaterial();

            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);
            offset.layer = playerLayer;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.layer = playerLayer;
            camGo.transform.SetParent(offset.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 450f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();
            AddPoseDriver(camGo, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");

            var origin = root.AddComponent<XROrigin>();
            origin.Origin = root;
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = cam;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            var leftCtrl = MakeController(offset.transform, "Left Controller", "{LeftHand}", playerLayer, new Vector3(-0.25f, 1.1f, 0.2f));
            var rightCtrl = MakeController(offset.transform, "Right Controller", "{RightHand}", playerLayer, new Vector3(0.25f, 1.1f, 0.2f));

            var left = MakeHand("Left Hand", leftCtrl, XRNode.LeftHand, playerLayer);
            var right = MakeHand("Right Hand", rightCtrl, XRNode.RightHand, playerLayer);

            var loco = root.AddComponent<ArmLocomotion>();
            loco.head = camGo.transform;
            loco.leftHand = left;
            loco.rightHand = right;
            loco.bodyCollider = body;
            loco.groundLayers = ~((1 << playerLayer) | (1 << 2)); // everything except Player and Ignore Raycast

            // The local turtle: you see your flippers, and your shadow is a whole turtle.
            var turtle = (GameObject)PrefabUtility.InstantiatePrefab(turtlePrefab);
            turtle.name = "Local Turtle";
            turtle.transform.position = spawnPos;
            var avatar = turtle.GetComponent<TurtleAvatar>();
            avatar.isLocal = true;
            avatar.headTarget = camGo.transform;
            avatar.leftHandTarget = left.transform;
            avatar.rightHandTarget = right.transform;
            avatar.leftHandRotation = leftCtrl;
            avatar.rightHandRotation = rightCtrl;
            avatar.shellVariant = 0;
            avatar.ApplyShellVariant();
            avatar.ApplyLocalVisibility();
            SetLayerRecursively(turtle, playerLayer);
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        static PhysicsMaterial BodyMaterial()
        {
            const string path = StyleKit.MaterialFolder + "/PlayerBody.physicMaterial";
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial("PlayerBody");
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.dynamicFriction = 0f;
            mat.staticFriction = 0f;
            mat.frictionCombine = PhysicsMaterialCombine.Minimum;
            mat.bounciness = 0f;
            mat.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Transform MakeController(Transform parent, string name, string usage, int layer, Vector3 defaultPos)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = defaultPos;
            AddPoseDriver(go, $"<XRController>{usage}/devicePosition", $"<XRController>{usage}/deviceRotation",
                $"<XRController>{usage}/trackingState");
            return go.transform;
        }

        static void AddPoseDriver(GameObject go, string position, string rotation, string trackingState)
        {
            var tpd = go.AddComponent<TrackedPoseDriver>();
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, position, expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, rotation, expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, trackingState, expectedControlType: "Integer"));
        }

        static HandFollower MakeHand(string name, Transform controller, XRNode node, int layer)
        {
            // Hands live at the scene root so they keep their world position while the body moves.
            // They are invisible physics probes; the turtle's flippers are drawn on top of them.
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.position = controller.position;
            var hand = go.AddComponent<HandFollower>();
            hand.controller = controller;
            hand.node = node;
            return hand;
        }

        static void AddSceneToBuildSettingsFirst(string path)
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(path, true) };
            scenes.AddRange(EditorBuildSettings.scenes.Where(s => s.path != path));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
