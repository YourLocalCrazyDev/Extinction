using System.Collections.Generic;
using System.IO;
using System.Linq;
using Extinction.Characters;
using Extinction.Cosmetics;
using Extinction.Lobby;
using Extinction.Movement;
using Extinction.Player;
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
    /// Builds the lobby: the inside of a giant turtle nest. Players are tiny turtles at the bottom of a
    /// deep pit dug in sand, with huge layered walls (roots, ledges, embedded pebbles), sky through the
    /// opening at the top, an entry tunnel high in the left wall with a wooden slide down to the floor,
    /// the computer with its huge antenna on the left, three mode holes across the floor, and a cluster
    /// of giant eggs curving up the right wall.
    /// Menu: Extinction/Build Lobby. Overwrites Assets/Extinction/Scenes/Lobby.unity.
    /// </summary>
    public static class LobbyBuilder
    {
        public const string ScenePath = "Assets/Extinction/Scenes/Lobby.unity";

        // Layout (metres). The spawn looks towards +Z: computer on the left, holes ahead, eggs on the right.
        public static readonly Vector3 SpawnXZ = new Vector3(-1.4f, 0f, -6.6f);
        public static readonly Vector3 ComputerXZ = new Vector3(-7.9f, 0f, -1.2f);
        public static readonly Vector3 CosmeticsXZ = new Vector3(4.2f, 0f, -5.6f);
        public const float NestDepth = 21f;
        const float TunnelAngle = 200f; // the entry tunnel, high in the wall above the spawn

        public static readonly (GameMode mode, string label, Vector3 xz)[] Holes =
        {
            (GameMode.Purge, "PURGE", new Vector3(-4.6f, 0f, 2.6f)),
            (GameMode.EscapeTheIsland, "ESCAPE THE\nISLAND", new Vector3(0f, 0f, 4.2f)),
            (GameMode.EggSteal, "EGG STEAL", new Vector3(4.6f, 0f, 2.6f)),
        };
        const float HoleRadius = 1.2f;
        const float HoleDepth = 2.2f;
        const float ThroatRadius = 0.6f, ThroatDepth = 4f;

        /// <summary>Giant eggs: floor position (x, z), size, centre height (NaN = sitting on the floor), tilt, cracked.</summary>
        public static readonly (Vector3 xz, Vector3 size, float y, float tilt, bool cracked)[] Eggs =
        {
            (new Vector3(8.0f, 0f, 0.8f), new Vector3(3.2f, 4.2f, 3.2f), float.NaN, 8f, false),
            (new Vector3(7.6f, 0f, 5.8f), new Vector3(2.6f, 3.4f, 2.6f), float.NaN, 12f, true),
            (new Vector3(10.4f, 0f, 3.6f), new Vector3(3.4f, 4.4f, 3.4f), 2.6f, 18f, false),
            (new Vector3(9.2f, 0f, -2.6f), new Vector3(2.8f, 3.6f, 2.8f), float.NaN, -10f, false),
            (new Vector3(12.9f, 0f, 0.0f), new Vector3(3.0f, 3.9f, 3.0f), 6.6f, 24f, false),
            (new Vector3(2.6f, 0f, 9.2f), new Vector3(2.6f, 3.3f, 2.6f), float.NaN, 12f, true),
            (new Vector3(4.8f, 0f, 8.2f), new Vector3(2.4f, 3.0f, 2.4f), float.NaN, -14f, false),
            (new Vector3(7.4f, 0f, -6.4f), new Vector3(2.2f, 2.8f, 2.2f), float.NaN, 10f, true),
        };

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
            MeshPrefix = "Lobby";
            _void = StyleKit.Toon("HoleVoid", null, Color.black, rim: 0f);
            ClearOldLobbyMeshes();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            var level = new GameObject("Level").transform;
            BuildFloor(level);
            BuildWalls(level);
            BuildWallDetails(level);
            BuildRimPlants(level);
            Vector3 spawn = BuildEntryTunnel(level);
            BuildComputer(level, turtlePrefab);
            BuildModeHoles(level);
            BuildEggs(level);
            BuildCosmeticsStand(level, turtlePrefab);
            BuildFloorDetails(level);
            MapBuilder.DarkLobby(level, (x, z) => Height(x, z)); // night in the nest: moonlight, night sky, a ring of torches

            var localAvatar = BuildPlayerRig(spawn, turtlePrefab);
            var terminal = Object.FindFirstObjectByType<ComputerTerminal>();
            if (terminal != null)
            {
                terminal.localTurtle = localAvatar;
                terminal.ShowPreview();
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettingsFirst(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Extinction] Lobby built at " + ScenePath);
        }

        // ================================================================== nest shape

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float Dist(float x, float z, Vector3 p) => Mathf.Sqrt((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z));

        /// <summary>Radius of the nest wall at height y, before noise: a U-shaped pit with an overhanging lip.</summary>
        public static float ProfileR(float y)
        {
            if (y <= 17f) return 10.2f + 5.4f * Mathf.Sqrt(Mathf.Max(0f, y + 0.3f) / 17.3f);
            return 15.6f - 0.8f * Smooth(17f, 20f, y);
        }

        static Vector3 Outward(float angleDeg)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        static float AngleOf(Vector3 p) => Mathf.Repeat(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, 360f);

        static float WallNoise(float angleDeg, float y)
        {
            Vector3 d = Outward(angleDeg);
            float lumps = (MeshKit.Noise3(new Vector3(d.x * 3.2f + 5f, y * 0.19f, d.z * 3.2f + 9f)) - 0.5f) * 1.3f;
            float strata = Mathf.Sin(y * 2.2f + MeshKit.Noise3(new Vector3(d.x * 2f, y * 0.1f, d.z * 2f)) * 5f) * 0.12f;
            float a = angleDeg * Mathf.Deg2Rad;
            float bulges = Mathf.Sin(a * 5f + 0.7f + y * 0.06f) * 0.55f + Mathf.Sin(a * 3f + 2.1f - y * 0.04f) * 0.45f;
            return lumps * 1.25f + strata + bulges * Smooth(-0.5f, 3f, y);
        }

        /// <summary>Wall radius including its lumps, at an angle (degrees, 0 = +Z, 90 = +X) and height.</summary>
        public static float WallR(float angleDeg, float y) => ProfileR(y) + WallNoise(angleDeg, y) * Smooth(20.6f, 19.2f, y);

        public static Vector3 WallPoint(float angleDeg, float y, float inset = 0f) =>
            Outward(angleDeg) * (WallR(angleDeg, y) - inset) + Vector3.up * y;

        /// <summary>Floor height at (x, z). includeHoles = false gives the floor before the burrows were dug.</summary>
        public static float Height(float x, float z, bool includeHoles = true)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float rise = Smooth(8.5f, 12.5f, r);
            float y = rise * rise * 1.2f;

            float calm = 1f;
            calm = Mathf.Min(calm, Smooth(1.4f, 3.4f, Dist(x, z, SpawnXZ)));
            calm = Mathf.Min(calm, Smooth(1.6f, 3.4f, Dist(x, z, ComputerXZ)));
            calm = Mathf.Min(calm, Smooth(1.6f, 3.4f, Dist(x, z, CosmeticsXZ)));
            foreach (var h in Holes)
                calm = Mathf.Min(calm, Smooth(HoleRadius, HoleRadius + 2f, Dist(x, z, h.xz)));

            float bumps = (Mathf.PerlinNoise(x * 0.16f + 3.3f, z * 0.16f + 7.1f) - 0.5f) * 0.7f
                          + (Mathf.PerlinNoise(x * 0.45f + 1.7f, z * 0.45f + 9.4f) - 0.5f) * 0.12f;
            y += bumps * calm;

            if (includeHoles)
            {
                foreach (var h in Holes)
                {
                    float d = Dist(x, z, h.xz);
                    float t = Mathf.Clamp01(d / HoleRadius);
                    y -= HoleDepth * Mathf.Pow(1f - t * t, 1.3f);
                    y -= ThroatDepth * Smooth(ThroatRadius + 0.2f, ThroatRadius - 0.2f, d); // the burrow carries on down into the dark
                    // Dug-out sand heaped unevenly round the rim.
                    float a = Mathf.Atan2(z - h.xz.z, x - h.xz.x);
                    float heap = 0.2f + 0.14f * Mathf.Sin(a * 3f + h.xz.x) + 0.08f * Mathf.Sin(a * 7f + h.xz.z);
                    y += heap * Mathf.Exp(-Mathf.Pow((d - HoleRadius - 0.3f) / 0.38f, 2f));
                }
            }
            return y;
        }

        /// <summary>Top of the sand at (x, z): the floor, or the wall slope where the pit curves up into it.</summary>
        public static float SupportY(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float y = r < 12.4f ? Height(x, z) : float.MinValue;
            float ang = AngleOf(new Vector3(x, 0f, z));
            float wy = -0.6f;
            while (wy < 20f && WallR(ang, wy) < r) wy += 0.05f;
            return Mathf.Max(y, wy);
        }

        static Vector3 OnGround(float x, float z, float lift = 0f) => new Vector3(x, Height(x, z) + lift, z);

        static Color SandColor(float x, float y, float z)
        {
            float dug = Height(x, z, false) - y;
            Color c = Color.white;
            if (dug > 0.02f)
            {
                // Darkens with depth, to black well before the throat so the burrow reads as bottomless.
                float t = Smooth(0.05f, HoleDepth * 0.6f, dug);
                c = Color.Lerp(new Color(0.9f, 0.82f, 0.74f), new Color(0.32f, 0.22f, 0.17f), Smooth(0f, 0.5f, t));
                c = Color.Lerp(c, Color.black, Smooth(0.2f, 0.85f, t));
            }
            c *= Color.Lerp(new Color(0.98f, 0.96f, 0.94f), new Color(0.9f, 0.84f, 0.8f), Smooth(7f, 11f, Mathf.Sqrt(x * x + z * z)));
            c.a = 1f;
            return c;
        }

        // ================================================================== environment

        static void SetupEnvironment()
        {
            var sunGo = new GameObject("Sun (pouring into the nest)");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = StyleKit.SunColor;
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sunGo.transform.rotation = Quaternion.Euler(64f, 38f, 0f);
            RenderSettings.sun = sun;

            var env = new GameObject("Style Environment").AddComponent<StyleEnvironment>();
            env.skyAmbient = new Color(0.56f, 0.66f, 0.88f);
            env.horizonAmbient = new Color(0.96f, 0.74f, 0.55f);
            env.groundAmbient = new Color(0.82f, 0.64f, 0.46f); // warm bounce from the sand
            env.Apply();

            RenderSettings.skybox = StyleKit.Sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = StyleKit.FogColor;
            RenderSettings.fogStartDistance = 12f; // closer, heavier haze (gritty pass)
            RenderSettings.fogEndDistance = 110f;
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

        static Mesh SaveMesh(Mesh mesh, string name) => MeshKit.Save(mesh, $"{MeshPrefix}_{name}_{_meshCounter++:000}");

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

        /// <summary>Seeds the random scatter used by the public plant builders (palms, ferns, grass), for other builders.</summary>
        public static void Seed(int seed) => _rng = new Random(seed);

        /// <summary>Lets other builders name their meshes with their own prefix through the plant helpers.</summary>
        public static string MeshPrefix = "Lobby";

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
                true, true, false, 0.12f, seed);
        }

        static Mesh PathTube(List<Vector3> path, float r0, float r1, int sides, Color tint, float wobble = 0.1f, int seed = 0)
        {
            var radii = new List<float>();
            for (int i = 0; i < path.Count; i++)
                radii.Add(Mathf.Lerp(r0, r1, i / (float)(path.Count - 1)));
            return MeshKit.Tube(path, radii, sides, (i, s) => tint, true, true, false, wobble, seed);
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

        static Light PointLight(Transform parent, string name, Vector3 worldPos, Color color, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        public static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        // ================================================================== floor + walls

        static void BuildFloor(Transform level)
        {
            var mesh = SaveMesh(MeshKit.Heightfield(12.5f, 150,(x, z) => Height(x, z), SandColor, 1f), "Floor");
            MeshObject("Floor", level, mesh, StyleKit.Sand, Vector3.zero, Quaternion.identity, true);
        }

        static void BuildWalls(Transform level)
        {
            // Profile from below the floor, up the wall, curling over the lip, out across the ground above.
            var profile = new List<(float r, float y, float noise)>();
            for (float y = -0.6f; y <= 20f; y += 0.35f)
                profile.Add((ProfileR(y), y, 1f));
            profile.Add((15.1f, 20.45f, 0.5f));
            profile.Add((15.6f, 20.85f, 0.25f));
            profile.Add((16.3f, NestDepth, 0.1f));
            foreach (float r in new[] { 17.2f, 18.5f, 20f, 22.5f, 26f, 31f, 40f, 60f, 110f })
                profile.Add((r, NestDepth, 0f));

            const int cols = 180;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var hint = new List<Vector3>();
            var t = new List<int>();
            Color[] strata = { new Color(1f, 1f, 1f), new Color(0.92f, 0.86f, 0.8f), new Color(1.04f, 1.0f, 0.94f), new Color(0.84f, 0.74f, 0.66f), new Color(0.97f, 0.92f, 0.86f), new Color(0.9f, 0.8f, 0.7f) };

            for (int i = 0; i < profile.Count; i++)
            {
                var (r, y, w) = profile[i];
                var prev = profile[Mathf.Max(0, i - 1)];
                var next = profile[Mathf.Min(profile.Count - 1, i + 1)];
                Vector2 tangent = new Vector2(next.r - prev.r, next.y - prev.y).normalized;
                Vector2 n2 = new Vector2(-tangent.y, tangent.x); // (radial, up), points into the open pit / up
                for (int j = 0; j <= cols; j++)
                {
                    float ang = j / (float)cols * 360f;
                    Vector3 o = Outward(ang);
                    float rr = r + WallNoise(ang, y) * w;
                    float yy = y;
                    if (w < 0.3f)
                        yy += (Mathf.PerlinNoise(o.x * rr * 0.12f + 40f, o.z * rr * 0.12f + 40f) - 0.5f) * 0.8f * Smooth(16f, 19f, r);
                    v.Add(o * rr + Vector3.up * yy);
                    hint.Add(o * n2.x + Vector3.up * n2.y);
                    uv.Add(Vector2.zero);

                    Color col;
                    if (y < 20.3f)
                    {
                        float band = y * 0.55f + MeshKit.Noise3(new Vector3(o.x * 3f, y * 0.2f, o.z * 3f)) * 2.5f;
                        col = strata[Mathf.Abs(Mathf.FloorToInt(band)) % strata.Length];
                        col *= Mathf.Lerp(0.9f, 1f, Smooth(0f, 6f, y)); // a touch darker at the bottom
                    }
                    else
                    {
                        col = Color.Lerp(new Color(1f, 0.97f, 0.9f), new Color(0.78f, 0.92f, 0.62f), Smooth(16f, 19f, r)); // grassy above
                    }
                    col.a = 1f;
                    c.Add(col);
                }
            }
            int row = cols + 1;
            for (int i = 0; i < profile.Count - 1; i++)
            for (int j = 0; j < cols; j++)
            {
                int a = i * row + j, b = a + 1, d = a + row, e = d + 1;
                t.AddRange(new[] { a, b, d, b, e, d });
            }
            var mesh = SaveMesh(MeshKit.Finish(v, t, c, uv, hint), "NestWall");
            MeshObject("NestWalls", level, mesh, StyleKit.NestWall, Vector3.zero, Quaternion.identity, true);
        }

        static bool InChuteZone(float angle, float y) => Mathf.Abs(Mathf.DeltaAngle(angle, TunnelAngle)) < 12f && y > 10f && y < 15f;

        static void BuildWallDetails(Transform level)
        {
            var details = new GameObject("WallDetails").transform;
            details.SetParent(level, false);

            // Pebbles and shell fragments packed into the walls.
            Color[] pebbleCols = { new Color(0.62f, 0.58f, 0.55f), new Color(0.75f, 0.70f, 0.64f), new Color(0.52f, 0.47f, 0.45f), new Color(0.85f, 0.80f, 0.72f) };
            Color[] shellCols = { new Color(1f, 0.9f, 0.84f), new Color(0.98f, 0.8f, 0.7f), new Color(0.95f, 0.92f, 0.86f) };
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < 220; i++)
            {
                float ang = Range(0f, 360f), y = Range(0.6f, 19.5f);
                bool shell = i % 4 == 0;
                float s = Range(0.12f, 0.38f);
                Vector3 size = shell ? new Vector3(s * 1.3f, s * 0.35f, s) : new Vector3(s, s * Range(0.6f, 0.9f), s * Range(0.8f, 1.1f));
                Color col = shell ? shellCols[i % shellCols.Length] : pebbleCols[i % pebbleCols.Length];
                var p = WallPoint(ang, y, s * 0.15f);
                var rot = Quaternion.LookRotation(-Outward(ang)) * Quaternion.Euler(Range(-30f, 30f), Range(-30f, 30f), Range(0f, 360f));
                parts.Add((MeshKit.Blob(size, col, 1), Matrix4x4.TRS(p, rot, Vector3.one)));
            }
            MeshObject("WallPebbles", details, SaveMesh(MeshKit.Combine(parts), "WallPebbles"), StyleKit.Pebble,
                Vector3.zero, Quaternion.identity, false, true, false);
        }

        static void BuildRimPlants(Transform level)
        {
            var plants = new GameObject("RimPlants").transform;
            plants.SetParent(level, false);

            // Fronds and grass hanging over the lip.
            for (int i = 0; i < 34; i++)
            {
                float ang = i * 360f / 34f + Range(-4f, 4f);
                var lip = Outward(ang) * (ProfileR(20.4f) + 0.15f) + Vector3.up * 20.65f;
                var frond = SaveMesh(MeshKit.Frond(Range(1.4f, 2.6f), Range(0.18f, 0.3f), Range(1.0f, 2.2f), 9,
                    new Color(0.72f, 0.88f, 0.62f), new Color(1.05f, 1.05f, 0.82f), 0.3f), "LipFrond");
                MeshObject("LipFrond", plants, frond, StyleKit.Leaf, lip,
                    Quaternion.LookRotation(-Outward(ang + Range(-25f, 25f))) * Quaternion.Euler(Range(5f, 25f), 0f, Range(-15f, 15f)), false);
            }
            for (int i = 0; i < 26; i++)
            {
                float ang = Range(0f, 360f), r = Range(16.4f, 19f);
                BuildGrassTuft(plants, $"TopGrass_{i}", Outward(ang) * r + Vector3.up * (NestDepth - 0.05f), 1.6f);
            }
            // (No palms on the rim: the lobby is a bare, wind-scoured hollow under the sky.)
        }

        public static void BuildPalm(Transform parent, string name, Vector3 basePos, float height, int seed)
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
                radii.Add(Mathf.Lerp(0.3f, 0.16f, f) * (i % 2 == 0 ? 1f : 0.93f));
            }
            var trunk = SaveMesh(MeshKit.Tube(path, radii, 10, (i, s) => i % 2 == 0 ? Color.white : new Color(0.86f, 0.8f, 0.74f),
                true, true, false, 0.04f, seed), "PalmTrunk");
            MeshObject("Trunk", palm, trunk, StyleKit.Bark, Vector3.zero, Quaternion.identity, true);

            var top = path[n];
            const int fronds = 8;
            for (int k = 0; k < fronds; k++)
            {
                float yaw = k * 360f / fronds + Range(-12f, 12f);
                var frond = SaveMesh(MeshKit.Frond(Range(2.6f, 3.4f), Range(0.34f, 0.44f), Range(1.1f, 1.7f), 10,
                    new Color(0.75f, 0.9f, 0.7f), new Color(1.1f, 1.08f, 0.9f)), "Frond");
                MeshObject("Frond", palm, frond, StyleKit.Leaf, top, Quaternion.Euler(-Range(10f, 30f), yaw, 0f), false);
            }
            for (int k = 0; k < 3; k++)
            {
                var nut = SaveMesh(MeshKit.Blob(new Vector3(0.24f, 0.26f, 0.24f), new Color(0.48f, 0.33f, 0.2f), 1), "Coconut");
                float a = k * 2.1f;
                MeshObject("Coconut", palm, nut, StyleKit.Pebble, top + new Vector3(Mathf.Cos(a) * 0.22f, -0.24f, Mathf.Sin(a) * 0.22f),
                    Quaternion.identity, false);
            }
        }

        public static void BuildFern(Transform parent, string name, Vector3 pos, float scale)
        {
            var fern = Group(name, parent, pos, Quaternion.Euler(0f, Range(0f, 360f), 0f));
            const int blades = 7;
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int k = 0; k < blades; k++)
            {
                var blade = MeshKit.Frond(Range(0.6f, 0.95f) * scale, 0.13f * scale, Range(0.25f, 0.45f) * scale, 8,
                    new Color(0.7f, 0.88f, 0.65f), new Color(1.1f, 1.1f, 0.85f), 0.35f);
                parts.Add((blade, Matrix4x4.Rotate(Quaternion.Euler(-Range(35f, 55f), k * 360f / blades + Range(-10f, 10f), 0f))));
            }
            MeshObject("Fronds", fern, SaveMesh(MeshKit.Combine(parts), "Fern"), StyleKit.Leaf, pos, fern.rotation, false);
        }

        public static void BuildGrassTuft(Transform parent, string name, Vector3 pos, float scale = 1f)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int k = 0; k < 6; k++)
            {
                var blade = MeshKit.Frond(Range(0.3f, 0.5f) * scale, 0.035f * scale, Range(0.06f, 0.14f) * scale, 5,
                    new Color(0.8f, 0.9f, 0.7f), new Color(1.1f, 1.05f, 0.8f), 0.1f);
                parts.Add((blade, Matrix4x4.Rotate(Quaternion.Euler(-Range(55f, 75f), k * 60f + Range(-15f, 15f), 0f))));
            }
            MeshObject(name, parent, SaveMesh(MeshKit.Combine(parts), "Grass"), StyleKit.Grass, pos,
                Quaternion.Euler(0f, Range(0f, 360f), 0f), false);
        }

        // ================================================================== entry tunnel + slide

        static Vector3 BuildEntryTunnel(Transform level)
        {
            var entry = new GameObject("EntryTunnel").transform;
            entry.SetParent(level, false);

            // A hollow log tunnel mouth high in the wall behind the spawn, tipped slightly down into the pit.
            const float tunnelY = 12.6f;
            Vector3 outward = Outward(TunnelAngle);
            Vector3 axis = (-outward * Mathf.Cos(12f * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(12f * Mathf.Deg2Rad)).normalized;
            Vector3 logCentre = outward * (WallR(TunnelAngle, tunnelY) + 0.4f) + Vector3.up * tunnelY; // back half buried in the wall
            MeshObject("TunnelLog", entry, SaveMesh(MeshKit.HollowLog(3.6f, 1.2f, 0.22f, 7), "TunnelLog"), StyleKit.Bark,
                logCentre, Quaternion.FromToRotation(Vector3.up, axis), true);
            MeshObject("TunnelDark", entry, SaveMesh(MeshKit.Disc(1.02f, 20, Color.white, Color.white), "TunnelDark"), _void,
                logCentre + axis * 0.45f, Quaternion.FromToRotation(Vector3.up, axis), false, true, false); // dark tunnel just in front of the wall face

            // No slide: players tumble out of the tunnel and land on the pit floor below it.
            Vector3 spawn = OnGround(SpawnXZ.x, SpawnXZ.z, 0.05f);
            var spawnMarker = new GameObject("SpawnPoint").transform;
            spawnMarker.SetParent(level, false);
            spawnMarker.position = spawn;
            return spawn;
        }

        static Vector3 TroughSide(List<Vector3> path, int i)
        {
            Vector3 t = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 s = Vector3.Cross(Vector3.up, t);
            return s.sqrMagnitude < 1e-5f ? Vector3.right : s.normalized;
        }

        /// <summary>A U-shaped trough (slide) along a path; path points are at rim height.</summary>
        static Mesh Trough(List<Vector3> path, float halfWidth, float thickness)
        {
            const int seg = 10;
            var v = new List<Vector3>();
            var hint = new List<Vector3>();
            var t = new List<int>();
            for (int layer = 0; layer < 2; layer++)
            {
                int start = v.Count;
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 tan = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    Vector3 s = TroughSide(path, i);
                    Vector3 down = Vector3.Cross(s, tan).normalized;
                    for (int k = 0; k <= seg; k++)
                    {
                        float a = k / (float)seg * Mathf.PI;
                        Vector3 dir = s * Mathf.Cos(a) + down * Mathf.Sin(a) * 0.6f;
                        Vector3 p = path[i] + dir * halfWidth;
                        if (layer == 1) p += dir.normalized * thickness;
                        v.Add(p);
                        hint.Add(layer == 0 ? -dir.normalized : dir.normalized);
                    }
                }
                int row = seg + 1;
                for (int i = 0; i < path.Count - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a = start + i * row + k, b = a + 1, d = a + row, e = d + 1;
                    t.AddRange(new[] { a, b, d, b, e, d });
                }
            }
            var c = Enumerable.Repeat(Color.white, v.Count).ToList();
            var uv = Enumerable.Repeat(Vector2.zero, v.Count).ToList();
            return MeshKit.Finish(v, t, c, uv, hint);
        }

        // ================================================================== computer, antenna, keyboard

        static void BuildComputer(Transform level, GameObject turtlePrefab)
        {
            var basePos = OnGround(ComputerXZ.x, ComputerXZ.z);
            var nook = Group("ComputerNook", level, basePos, FaceAwayFromCentre(basePos));
            var computer = Group("Computer", nook, basePos, nook.rotation);
            var white = Color.white;

            // Chunky computer sitting right on the sand: a base unit with a big CRT on top, screen tilted up.
            MeshObject("BaseUnit", computer, SaveMesh(MeshKit.RoundedBox(new Vector3(1.3f, 0.6f, 1.05f), 0.07f, 4, white), "BaseUnit"),
                StyleKit.CrtCase, computer.TransformPoint(new Vector3(0f, 0.27f, 0f)), computer.rotation, true);
            MeshObject("DiskSlot", computer, SaveMesh(MeshKit.RoundedBox(new Vector3(0.42f, 0.05f, 0.04f), 0.015f, 2, white), "DiskSlot"),
                _void, computer.TransformPoint(new Vector3(0.28f, 0.32f, -0.52f)), computer.rotation, false);
            var ledMesh = SaveMesh(MeshKit.Blob(new Vector3(0.05f, 0.05f, 0.03f), white, 1), "Led");
            MeshObject("PowerLed", computer, ledMesh, StyleKit.LanternGlow, computer.TransformPoint(new Vector3(-0.48f, 0.32f, -0.53f)), computer.rotation, false, true, false);

            var crt = Group("Crt", computer, computer.TransformPoint(new Vector3(0f, 0.57f, 0.02f)), computer.rotation * Quaternion.Euler(8f, 0f, 0f));
            MeshObject("CrtBody", crt, SaveMesh(MeshKit.RoundedBox(new Vector3(1.06f, 0.86f, 0.84f), 0.1f, 5, white), "CrtBody"),
                StyleKit.CrtCase, crt.TransformPoint(new Vector3(0f, 0.43f, 0f)), crt.rotation, true);
            MeshObject("CrtBack", crt, SaveMesh(MeshKit.RoundedBox(new Vector3(0.78f, 0.62f, 0.5f), 0.1f, 4, white), "CrtBack"),
                StyleKit.CrtCase, crt.TransformPoint(new Vector3(0f, 0.43f, 0.55f)), crt.rotation, false);
            var screen = MeshObject("Screen", crt, SaveMesh(MeshKit.RoundedBox(new Vector3(0.84f, 0.64f, 0.04f), 0.015f, 3, white), "Screen"),
                StyleKit.CrtScreen, crt.TransformPoint(new Vector3(0f, 0.45f, -0.425f)), crt.rotation, false);
            var knob = SaveMesh(MeshKit.Blob(new Vector3(0.07f, 0.07f, 0.05f), white, 1), "Knob");
            MeshObject("Knob_A", crt, knob, StyleKit.Keycap, crt.TransformPoint(new Vector3(0.44f, 0.09f, -0.425f)), crt.rotation, false);
            MeshObject("Knob_B", crt, knob, StyleKit.Keycap, crt.TransformPoint(new Vector3(0.34f, 0.09f, -0.425f)), crt.rotation, false);

            var text = MakeText(screen.transform, "ScreenText", "EXTINCTION", new Vector3(0f, 0f, -0.026f), Quaternion.identity,
                0.78f, 0.58f, new Color(0.62f, 1f, 0.72f), 0.62f);
            text.alignment = TextAlignmentOptions.Left;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.3f;
            text.fontSizeMax = 0.62f;
            text.lineSpacing = -8f;
            PointLight(computer, "ScreenGlow", crt.TransformPoint(new Vector3(0f, 0.45f, -1.0f)), new Color(0.45f, 1f, 0.7f), 2.4f, 0.45f);

            var terminal = computer.gameObject.AddComponent<ComputerTerminal>();
            terminal.screen = text;

            // Bigger, so the screen is easy to read from turtle height (scales about its feet on the sand).
            computer.localScale = Vector3.one * 1.3f;

            BuildAntenna(nook, computer.TransformPoint(new Vector3(0.3f, 0f, 0.65f)));
            BuildKeyboard(nook, terminal);

            // Glowing mushrooms and a lantern make the nook cosy.
            var shrooms = new (Vector3 p, float h, float r)[]
            {
                (new Vector3(-1.05f, 0f, 0.4f), 0.4f, 0.15f), (new Vector3(-1.25f, 0f, 0.0f), 0.26f, 0.1f),
                (new Vector3(-0.9f, 0f, 0.75f), 0.2f, 0.08f), (new Vector3(1.1f, 0f, 0.55f), 0.32f, 0.12f),
                (new Vector3(1.32f, 0f, 0.2f), 0.18f, 0.08f),
            };
            BuildMushrooms(nook, "Mushrooms", shrooms);

            var drift = new Color(1f, 0.96f, 0.9f);
            var lantern = Group("Lantern", nook, nook.TransformPoint(new Vector3(-1.5f, 0f, -0.2f)), nook.rotation);
            var postBase = lantern.TransformPoint(new Vector3(0f, -0.2f, 0f));
            var postTop = lantern.TransformPoint(new Vector3(0.08f, 2.1f, -0.1f));
            MeshObject("LanternPost", lantern, SaveMesh(Branch(postBase, postTop, 0.08f, 0.05f, 0.12f, 91, drift), "LanternPost"),
                StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
            var armEnd = lantern.TransformPoint(new Vector3(0.5f, 2.05f, -0.35f));
            MeshObject("LanternArm", lantern, SaveMesh(Branch(postTop, armEnd, 0.045f, 0.035f, 0.05f, 92, drift), "LanternArm"),
                StyleKit.Driftwood, Vector3.zero, Quaternion.identity, false);
            var lanternPos = armEnd + Vector3.down * 0.32f;
            MeshObject("LanternCage", lantern, SaveMesh(MeshKit.RoundedBox(new Vector3(0.2f, 0.26f, 0.2f), 0.04f, 3, white), "LanternCage"),
                StyleKit.Wood, lanternPos + Vector3.up * 0.16f, lantern.rotation, false);
            MeshObject("LanternFlame", lantern, SaveMesh(MeshKit.Blob(new Vector3(0.14f, 0.18f, 0.14f), white, 2), "LanternFlame"),
                StyleKit.LanternGlow, lanternPos, Quaternion.identity, false, true, false);
            PointLight(lantern, "LanternLight", lanternPos, new Color(1f, 0.72f, 0.4f), 4.5f, 0.7f);

            var fly = SaveMesh(MeshKit.Blob(new Vector3(0.035f, 0.035f, 0.035f), white, 1), "Firefly");
            for (int i = 0; i < 10; i++)
            {
                var p = nook.TransformPoint(new Vector3(Range(-2.2f, 2.2f), Range(0.7f, 2.6f), Range(-1.8f, 1.2f)));
                var go = MeshObject($"Firefly_{i}", nook, fly, StyleKit.Firefly, p, Quaternion.identity, false, false, false);
                var b = go.AddComponent<Bobber>();
                b.height = Range(0.06f, 0.15f);
                b.drift = Range(0.1f, 0.3f);
                b.speed = Range(0.5f, 1.1f);
            }
        }

        static void BuildMushrooms(Transform parent, string name, (Vector3 p, float h, float r)[] shrooms)
        {
            var group = Group(name, parent, parent.position, parent.rotation);
            foreach (var (p, h, r) in shrooms)
            {
                var world = parent.TransformPoint(p);
                world = OnGround(world.x, world.z, -0.02f);
                var stemPath = new List<Vector3> { Vector3.zero, new Vector3(0.01f, h * 0.5f, 0.01f), new Vector3(-0.01f, h, 0f) };
                MeshObject("MushroomStem", group, SaveMesh(MeshKit.Tube(stemPath, new List<float> { r * 0.38f, r * 0.3f, r * 0.28f }, 8,
                    (i, s) => Color.white), "Stem"), StyleKit.MushroomStem, world, Quaternion.Euler(0f, Range(0f, 360f), Range(-8f, 8f)), false);
                MeshObject("MushroomCap", group, SaveMesh(MeshKit.Dome(r, r * 0.6f, 6, 14, Color.white, 0.05f), "Cap"),
                    StyleKit.MushroomCap, world + Vector3.up * h * 0.95f, Quaternion.Euler(Range(-8f, 8f), 0f, Range(-8f, 8f)), false);
            }
            var centre = Vector3.zero;
            foreach (var s in shrooms) centre += s.p;
            centre /= shrooms.Length;
            var c = parent.TransformPoint(centre);
            PointLight(group, "MushroomGlow", OnGround(c.x, c.z, 0.4f), new Color(0.4f, 0.85f, 1f), 2.6f, 0.5f);
        }

        static void BuildAntenna(Transform nook, Vector3 basePos)
        {
            var antenna = Group("Antenna", nook, basePos, nook.rotation);
            const float height = 15f;
            var metal = Color.white;

            // A tall, slightly wobbly pole leaning a little out over the pit.
            Vector3 lean = -nook.forward * 1.2f + nook.right * 0.4f;
            var path = new List<Vector3>();
            for (int i = 0; i <= 20; i++)
            {
                float f = i / 20f;
                Vector3 wobble = nook.right * Mathf.Sin(f * 7f) * 0.12f * f + nook.forward * Mathf.Sin(f * 4.3f + 1f) * 0.1f * f;
                path.Add(basePos + Vector3.up * (height * f) + lean * (f * f) + wobble);
            }
            MeshObject("Pole", antenna, SaveMesh(PathTube(path, 0.13f, 0.05f, 10, metal, 0.03f, 3), "AntennaPole"),
                StyleKit.Metal, Vector3.zero, Quaternion.identity, true);
            MeshObject("Foot", antenna, SaveMesh(MeshKit.RoundedBox(new Vector3(0.5f, 0.35f, 0.5f), 0.06f, 3, metal), "AntennaFoot"),
                StyleKit.Metal, basePos + Vector3.up * 0.17f, antenna.rotation, true);

            // Old-TV-aerial cross bars with little balls on the ends.
            var ball = SaveMesh(MeshKit.Blob(new Vector3(0.14f, 0.14f, 0.14f), metal, 1), "AntennaBead");
            int[] barAt = { 9, 12, 15, 17 };
            for (int b = 0; b < barAt.Length; b++)
            {
                var c = path[barAt[b]];
                float half = Mathf.Lerp(1.3f, 0.6f, b / 3f);
                Vector3 dir = Quaternion.AngleAxis(b * 35f, Vector3.up) * nook.right;
                var bar = new List<Vector3> { c - dir * half, c + Vector3.up * 0.06f, c + dir * half };
                MeshObject("CrossBar", antenna, SaveMesh(PathTube(bar, 0.035f, 0.035f, 6, metal, 0f), "CrossBar"),
                    StyleKit.Metal, Vector3.zero, Quaternion.identity, false);
                MeshObject("Bead", antenna, ball, StyleKit.Metal, c - dir * half, Quaternion.identity, false);
                MeshObject("Bead", antenna, ball, StyleKit.Metal, c + dir * half, Quaternion.identity, false);
            }

            // A little dish halfway up.
            Vector3 dishFacing = (Vector3.up - nook.forward).normalized;
            var dishPos = path[8] - nook.forward * 0.4f;
            var dishDisc = SaveMesh(MeshKit.Disc(0.62f, 20, Color.white, new Color(0.85f, 0.85f, 0.9f)), "Dish");
            MeshObject("DishFront", antenna, dishDisc, StyleKit.Metal, dishPos, Quaternion.FromToRotation(Vector3.up, dishFacing), false);
            MeshObject("DishBack", antenna, dishDisc, StyleKit.Metal, dishPos - dishFacing * 0.02f, Quaternion.FromToRotation(Vector3.up, -dishFacing), false);
            MeshObject("DishHub", antenna, SaveMesh(MeshKit.Dome(0.3f, 0.14f, 5, 14, metal), "DishHub"), StyleKit.Metal, dishPos - dishFacing * 0.02f,
                Quaternion.FromToRotation(Vector3.up, -dishFacing), false);
            MeshObject("DishFeed", antenna, SaveMesh(PathTube(new List<Vector3> { dishPos, dishPos + dishFacing * 0.5f }, 0.025f, 0.02f, 6, metal, 0f), "DishFeed"),
                StyleKit.Metal, Vector3.zero, Quaternion.identity, false);
            MeshObject("DishArm", antenna, SaveMesh(PathTube(new List<Vector3> { path[8], dishPos - dishFacing * 0.1f }, 0.05f, 0.05f, 6, metal, 0f), "DishArm"),
                StyleKit.Metal, Vector3.zero, Quaternion.identity, false);

            // Glowing ball on top and a blinking red warning light.
            var top = path[path.Count - 1];
            MeshObject("TopBall", antenna, SaveMesh(MeshKit.Blob(new Vector3(0.7f, 0.7f, 0.7f), metal, 2), "TopBall"),
                StyleKit.AntennaBall, top + Vector3.up * 0.3f, Quaternion.identity, false, true, false);
            PointLight(antenna, "TopGlow", top + Vector3.up * 0.3f, new Color(1f, 0.82f, 0.5f), 7f, 0.8f);
            var red = MeshObject("RedLight", antenna, SaveMesh(MeshKit.Blob(new Vector3(0.22f, 0.22f, 0.22f), metal, 1), "RedLight"),
                StyleKit.RedLight, path[18] + nook.right * 0.12f, Quaternion.identity, false, false, false);
            var redGlow = PointLight(antenna, "RedGlow", path[18] + nook.right * 0.3f, new Color(1f, 0.2f, 0.15f), 4f, 1.4f);
            var blinker = red.AddComponent<Blinker>();
            blinker.target = red.GetComponent<Renderer>();
            blinker.glow = redGlow;

            // Guy ropes from two thirds of the way up to pegs in the sand.
            var ropeTint = Color.white;
            var anchor = path[13];
            for (int k = 0; k < 3; k++)
            {
                Vector3 dir = Quaternion.AngleAxis(k * 120f + 40f, Vector3.up) * -nook.forward;
                var pegXZ = basePos + dir * 4.2f;
                var peg = OnGround(pegXZ.x, pegXZ.z);
                if (new Vector2(peg.x, peg.z).magnitude > 9.6f) // that one goes to the wall instead
                    peg = WallPoint(AngleOf(peg), 3.5f, 0.1f);
                var rope = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    float f = i / 8f;
                    rope.Add(Vector3.Lerp(anchor, peg, f) + Vector3.down * Mathf.Sin(f * Mathf.PI) * 0.35f);
                }
                MeshObject("GuyRope", antenna, SaveMesh(PathTube(rope, 0.03f, 0.03f, 5, ropeTint, 0f), "GuyRope"),
                    StyleKit.Rope, Vector3.zero, Quaternion.identity, false);
                MeshObject("Peg", antenna, SaveMesh(Branch(peg + Vector3.down * 0.3f, peg + Vector3.up * 0.35f, 0.07f, 0.05f, 0.02f, 70 + k,
                    new Color(1f, 0.95f, 0.9f)), "Peg"), StyleKit.Driftwood, Vector3.zero, Quaternion.identity, false);
            }
        }

        static readonly string[] KeyRows =
        {
            "1234567890",
            "QWERTYUIOP",
            "ASDFGHJKL",
            "ZXCVBNM",
        };

        static void BuildKeyboard(Transform nook, ComputerTerminal terminal)
        {
            // A flat rock in front of the computer with a big chunky keyboard on top, tilted towards the player.
            var rockXZ = nook.TransformPoint(new Vector3(0f, 0f, -1.4f));
            var rockPos = OnGround(rockXZ.x, rockXZ.z, 0.2f);
            MeshObject("KeyboardRock", nook, SaveMesh(MeshKit.Rock(77, new Vector3(1.4f, 0.75f, 0.95f), 0.25f,
                new Color(0.82f, 0.75f, 0.68f), new Color(1.02f, 0.98f, 0.94f), 0.3f), "KeyboardRock"),
                StyleKit.Rock, rockPos, nook.rotation, true);

            const float pitch = 0.09f, keySize = 0.075f;
            var kb = Group("Keyboard", nook, rockPos + Vector3.up * 0.5f, nook.rotation * Quaternion.Euler(-14f, 0f, 0f));
            // Six rows deep: the function row, four letter rows and the settings row at the front (BLOOD, BIRD).
            const float width = 10 * pitch + 0.08f, depth = 6 * pitch + 0.08f;
            MeshObject("Case", kb, SaveMesh(MeshKit.RoundedBox(new Vector3(width, 0.08f, depth), 0.03f, 3, Color.white), "KeyboardCase"),
                StyleKit.CrtCase, kb.TransformPoint(new Vector3(0f, 0f, -0.5f * pitch)), kb.rotation, true);

            var audio = kb.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 1f;
            audio.maxDistance = 12f;
            audio.volume = 0.7f;
            terminal.clickSource = audio;

            var capMeshes = new Dictionary<int, Mesh>();
            Mesh CapMesh(int units)
            {
                if (!capMeshes.TryGetValue(units, out var m))
                    capMeshes[units] = m = SaveMesh(MeshKit.RoundedBox(new Vector3(units * pitch - (pitch - keySize), 0.04f, keySize), 0.012f, 2, Color.white), "Keycap");
                return m;
            }

            void Key(string label, KeyKind kind, char ch, float col, int row, int units, Material mat)
            {
                // row 0 = back (function keys), row 4 = front.
                float x = -5 * pitch + (col + units * 0.5f) * pitch;
                float z = (2 - row) * pitch;
                var key = new GameObject("Key_" + label.Replace("\n", ""));
                key.layer = 2; // Ignore Raycast: hands slide through, pokes still land
                key.transform.SetParent(kb, false);
                key.transform.localPosition = new Vector3(x, 0.06f, z);
                var box = key.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(units * pitch - 0.012f, 0.05f, keySize);
                box.center = new Vector3(0f, 0.01f, 0f);

                var cap = new GameObject("Cap");
                cap.transform.SetParent(key.transform, false);
                cap.AddComponent<MeshFilter>().sharedMesh = CapMesh(units);
                cap.AddComponent<MeshRenderer>().sharedMaterial = mat;

                var tmp = MakeText(cap.transform, "Label", label, new Vector3(0f, 0.0225f, 0f), Quaternion.Euler(90f, 0f, 0f),
                    units * pitch - 0.02f, keySize - 0.01f, new Color(0.22f, 0.18f, 0.16f), label.Length == 1 ? 0.42f : 0.2f);
                tmp.enableAutoSizing = label.Length > 1;
                tmp.fontSizeMin = 0.08f;
                tmp.fontSizeMax = 0.2f;

                var pk = key.AddComponent<PokeKey>();
                pk.terminal = terminal;
                pk.kind = kind;
                pk.character = ch;
                pk.cap = cap.transform;
            }

            Key("JOIN", KeyKind.Join, ' ', 0, 0, 2, StyleKit.KeyAction);
            Key("CREATE", KeyKind.Create, ' ', 2, 0, 2, StyleKit.KeyAction);
            Key("LEAVE", KeyKind.Leave, ' ', 4, 0, 2, StyleKit.KeyDanger);
            Key("NAME", KeyKind.Name, ' ', 6, 0, 2, StyleKit.KeyMode);
            Key("COLOUR", KeyKind.Colour, ' ', 8, 0, 2, StyleKit.KeyMode);
            for (int r = 0; r < KeyRows.Length; r++)
                for (int c = 0; c < KeyRows[r].Length; c++)
                    Key(KeyRows[r][c].ToString(), KeyKind.Character, KeyRows[r][c], c, r + 1, 1, StyleKit.Keycap);
            Key("DEL", KeyKind.Delete, ' ', 9, 3, 1, StyleKit.KeyDanger);
            // Front row: Z..M take columns 0-6, then MUTE, then a 2-wide ENTER.
            Key("MUTE", KeyKind.Mute, ' ', 7, 4, 1, StyleKit.KeyMode);
            Key("ENTER", KeyKind.Enter, ' ', 8, 4, 2, StyleKit.KeyAction);
            // Settings row (front): blood on/off and which bird you play.
            Key("BLOOD", KeyKind.Blood, ' ', 0, 5, 3, StyleKit.KeyDanger);
            Key("BIRD", KeyKind.Bird, ' ', 7, 5, 3, StyleKit.KeyMode);
        }

        // ================================================================== mode holes

        static void BuildModeHoles(Transform level)
        {
            var holes = new GameObject("ModeHoles").transform;
            holes.SetParent(level, false);
            var spawnPoint = level.Find("SpawnPoint");
            var drift = new Color(1f, 0.96f, 0.9f);

            for (int i = 0; i < Holes.Length; i++)
            {
                var (mode, label, xz) = Holes[i];
                var bottom = OnGround(xz.x, xz.z);
                float top = Height(xz.x, xz.z, false);
                var hole = Group($"Hole_{mode}", holes, new Vector3(xz.x, top, xz.z), Quaternion.identity);

                // Black plug deep in the throat: nothing to see at the bottom but dark.
                MeshObject("Void", hole, SaveMesh(MeshKit.Disc(ThroatRadius + 0.25f, 18, Color.white, Color.white, 0.1f, i), "Void"),
                    _void, bottom + Vector3.up * 0.6f, Quaternion.identity, false, true, false);

                var trigger = new GameObject("Trigger");
                trigger.transform.SetParent(hole, false);
                trigger.transform.position = new Vector3(xz.x, top - HoleDepth + 0.6f, xz.z);
                var box = trigger.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(1.3f, 1.3f, 1.3f);
                var mh = trigger.AddComponent<ModeHole>();
                mh.mode = mode;
                mh.spawnPoint = spawnPoint;

                Vector3 toHole = new Vector3(xz.x - SpawnXZ.x, 0f, xz.z - SpawnXZ.z).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, toHole);


                // Hand-painted sign behind the hole, facing the spawn.
                var signXZ = xz + toHole * (HoleRadius + 1.1f);
                var signBase = OnGround(signXZ.x, signXZ.z);
                var sign = Group("Sign", hole, signBase,
                    Quaternion.LookRotation(toHole) * Quaternion.Euler(-5f, Range(-8f, 8f), (i - 1) * -5f + Range(-2f, 2f)));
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

                // A couple of glowing mushrooms by each hole.
                BuildMushrooms(hole, "Mushrooms", new[]
                {
                    (toHole * -0.3f + across * (HoleRadius + 0.6f), 0.24f, 0.09f),
                    (toHole * -0.1f + across * (HoleRadius + 0.85f), 0.15f, 0.06f),
                });
            }
        }

        // ================================================================== eggs

        public static Mesh EggMesh(Vector3 size, int subdivisions = 4)
        {
            MeshKit.Icosphere(subdivisions, out var dirs, out var tris);
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            foreach (var d in dirs)
            {
                v.Add(EggSurface(size, d));
                c.Add(Color.white);
                uv.Add(Vector2.zero);
            }
            return MeshKit.Finish(v, tris, c, uv, new List<Vector3>(dirs));
        }

        static Vector3 EggSurface(Vector3 size, Vector3 d)
        {
            float taper = 1f - 0.14f * d.y; // narrower at the top
            return new Vector3(d.x * size.x * 0.5f * taper, d.y * size.y * 0.5f, d.z * size.z * 0.5f * taper);
        }

        /// <summary>
        /// A real-looking crack in an egg's shell: one hairline that wanders unevenly around the egg (no
        /// regular zigzag), thickest in the middle where it split first and tapering to nothing at both ends,
        /// with two or three thinner branches splitting off it. Sits just proud of the shell.
        /// </summary>
        static Mesh CrackMesh(Vector3 size, int seed)
        {
            var rng = new Random(seed);
            float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Vector3 OnShell(float la, float lo) =>
                EggSurface(size, new Vector3(Mathf.Cos(la) * Mathf.Sin(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Cos(lo))) * 1.003f;

            // One crack line as a random walk over the shell: mostly sideways, jagged turns of uneven length.
            (List<Vector3> path, List<float> la, List<float> lo) Walk(float la0, float lo0, float heading, int steps, float step)
            {
                var path = new List<Vector3>();
                var las = new List<float>();
                var los = new List<float>();
                float la = la0, lo = lo0;
                for (int i = 0; i <= steps; i++)
                {
                    path.Add(OnShell(la, lo));
                    las.Add(la); los.Add(lo);
                    heading += Rand(-0.9f, 0.9f) * (rng.NextDouble() < 0.3 ? 1.6f : 0.6f); // sharp kinks now and then
                    heading = Mathf.Clamp(heading, -1.1f, 1.1f);                              // keep going round, not up
                    float s = step * Rand(0.5f, 1.4f);
                    lo += Mathf.Cos(heading) * s;
                    la = Mathf.Clamp(la + Mathf.Sin(heading) * s * 0.7f, -0.2f, 0.95f);
                }
                return (path, las, los);
            }

            List<float> Taper(int count, float max, bool bothEnds)
            {
                var r = new List<float>();
                for (int i = 0; i < count; i++)
                {
                    float f = i / (float)(count - 1);
                    float shape = bothEnds ? Mathf.Sin(f * Mathf.PI) : 1f - f; // middle-thick, or thinning from the root
                    r.Add(Mathf.Max(0.0015f, max * Mathf.Pow(Mathf.Max(0f, shape), 0.7f))); // Sin(PI) is a hair below 0, and Pow of a negative is NaN
                }
                return r;
            }

            var parts = new List<(Mesh, Matrix4x4)>();
            var main = Walk(Rand(0.2f, 0.55f), Rand(0f, Mathf.PI * 2f), Rand(-0.4f, 0.4f), 16, 0.11f);
            parts.Add((MeshKit.Tube(main.path, Taper(main.path.Count, 0.013f, true), 4, (i, s) => Color.white, true, true), Matrix4x4.identity));

            int branches = 2 + rng.Next(2);
            for (int b = 0; b < branches; b++)
            {
                int from = 3 + rng.Next(main.path.Count - 6);
                float heading = (rng.NextDouble() < 0.5 ? 1f : -1f) * Rand(0.6f, 1.1f);
                var branch = Walk(main.la[from], main.lo[from], heading, 4 + rng.Next(4), 0.07f);
                parts.Add((MeshKit.Tube(branch.path, Taper(branch.path.Count, 0.008f, false), 4, (i, s) => Color.white, true, true), Matrix4x4.identity));
            }
            return MeshKit.Combine(parts);
        }

        static void BuildEggs(Transform level)
        {
            var eggs = new GameObject("EggCluster").transform;
            eggs.SetParent(level, false);
            for (int i = 0; i < Eggs.Length; i++)
            {
                var (xz, size, oldY, tilt, cracked) = Eggs[i];
                // Seat the egg in the sand (floor or wall slope): its lowest footprint point decides, then
                // it sinks about a fifth of its height so nothing floats, with a little mound round it.
                float centre = SupportY(xz.x, xz.z), lowest = centre;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    lowest = Mathf.Min(lowest, SupportY(xz.x + Mathf.Cos(a) * size.x * 0.32f, xz.z + Mathf.Sin(a) * size.x * 0.32f));
                }
                float ground = Mathf.Lerp(lowest, centre, 0.25f);
                float cy = ground + size.y * 0.5f - size.y * 0.2f;
                var pos = new Vector3(xz.x, cy, xz.z);
                Debug.Log($"[Extinction] Egg {i}: centre support {centre:F2}, lowest {lowest:F2}, centre y {cy:F2} (was {oldY:F2})");
                MeshObject($"EggMound_{i}", eggs, SaveMesh(MeshKit.Dome(size.x * 0.66f, 0.42f, 6, 22, new Color(0.97f, 0.92f, 0.86f), 0.12f), "EggMound"),
                    StyleKit.Sand, new Vector3(xz.x, lowest - 0.1f, xz.z), Quaternion.Euler(0f, Range(0f, 360f), 0f), false, true, false);
                // Lean towards the pit centre (or away) a little, and spin for variety.
                Vector3 inward = new Vector3(-xz.x, 0f, -xz.z).normalized;
                var rot = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, inward)) * Quaternion.Euler(0f, Range(0f, 360f), 0f);
                var egg = MeshObject($"Egg_{i}", eggs, SaveMesh(EggMesh(size), "Egg"), StyleKit.EggShell, pos, rot, true);
                if (cracked)
                    MeshObject("Crack", egg.transform, SaveMesh(CrackMesh(size, 50 + i), "EggCrack"), _void, pos, rot, false, true, false);
            }

            // A few glowing mushrooms tucked between the eggs.
            var cluster = Group("EggMushrooms", eggs, Vector3.zero, Quaternion.identity);
            BuildMushrooms(cluster, "Mushrooms", new[]
            {
                (new Vector3(6.3f, 0f, 2.6f), 0.36f, 0.13f), (new Vector3(6.6f, 0f, 3.0f), 0.2f, 0.08f),
                (new Vector3(7.0f, 0f, -1.4f), 0.28f, 0.1f),
            });
        }

        // ================================================================== cosmetics + display turtles

        /// <summary>
        /// The SHELL SHOP: a driftwood table and shelf with every cosmetic on its own little pedestal (poke one to
        /// buy it with seaweed and wear it, poke again to take it off), a sign showing your seaweed, a "mirror"
        /// turtle that wears whatever you're wearing, and a display turtle showing off an outfit.
        /// </summary>
        static void BuildCosmeticsStand(Transform level, GameObject turtlePrefab)
        {
            var basePos = OnGround(CosmeticsXZ.x, CosmeticsXZ.z);
            var stand = Group("CosmeticsStand", level, basePos, FaceAwayFromCentre(basePos));
            var drift = new Color(1f, 0.96f, 0.9f);

            MeshObject("TableTop", stand, SaveMesh(MeshKit.Rock(88, new Vector3(2.5f, 0.22f, 1.1f), 0.25f,
                    new Color(0.85f, 0.78f, 0.70f), new Color(1.05f, 1f, 0.95f), 0f, 3), "TableTop"),
                StyleKit.Driftwood, stand.TransformPoint(new Vector3(0f, 0.8f, 0f)), stand.rotation, true);
            foreach (int side in new[] { -1, 1 })
            {
                MeshObject("TableLeg", stand, SaveMesh(Branch(stand.TransformPoint(new Vector3(0.9f * side, -0.15f, 0f)),
                        stand.TransformPoint(new Vector3(0.85f * side, 0.75f, 0f)), 0.11f, 0.08f, 0.08f, 70 + side, drift), "TableLeg"),
                    StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
                MeshObject("SignPost", stand, SaveMesh(Branch(stand.TransformPoint(new Vector3(1.15f * side, -0.2f, 0.45f)),
                        stand.TransformPoint(new Vector3(1.1f * side, 2.25f, 0.45f)), 0.06f, 0.045f, 0.06f, 80 + side, drift), "StandPost"),
                    StyleKit.Driftwood, Vector3.zero, Quaternion.identity, true);
            }
            // A plank shelf across the back for the second row.
            MeshObject("Shelf", stand, SaveMesh(MeshKit.RoundedBox(new Vector3(2.3f, 0.07f, 0.34f), 0.03f, 2, Color.white), "Shelf"),
                StyleKit.Wood, stand.TransformPoint(new Vector3(0f, 1.17f, 0.3f)), stand.rotation, true);

            var boardPos = stand.TransformPoint(new Vector3(0f, 1.95f, 0.45f));
            var board = MeshObject("SignBoard", stand, SaveMesh(MeshKit.RoundedBox(new Vector3(2.2f, 0.5f, 0.08f), 0.035f, 3, Color.white), "CosmeticsBoard"),
                StyleKit.SignPaint, boardPos, stand.rotation * Quaternion.Euler(0f, 0f, 2f), false);
            var label = MakeText(board.transform, "Label", "SHELL SHOP", new Vector3(0f, 0f, -0.05f), Quaternion.identity,
                2.1f, 0.48f, new Color(0.32f, 0.17f, 0.09f), 2.2f);
            var shopBoard = board.AddComponent<ShopBoard>();
            shopBoard.label = label;

            // The cosmetics: front row on the table, back row on the shelf.
            var catalog = AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(CosmeticBuilder.CatalogPath);
            var items = catalog != null ? catalog.items : new CosmeticItem[0];
            for (int i = 0; i < items.Length; i++)
            {
                bool back = i >= 6;
                int col = i % 6;
                var local = new Vector3(-0.95f + col * 0.38f, back ? 1.21f : 0.93f, back ? 0.3f : -0.22f);
                BuildShopItem(stand, items[i], local, back);
            }

            // The mirror turtle (wears what you wear) and a display turtle showing an outfit, either side of the table.
            for (int i = 0; i < 2; i++)
            {
                var t = (GameObject)PrefabUtility.InstantiatePrefab(turtlePrefab, stand);
                t.name = i == 0 ? "MirrorTurtle" : "DisplayTurtle";
                var at = stand.TransformPoint(new Vector3(i == 0 ? -1.75f : 1.75f, 0f, -0.35f));
                t.transform.position = OnGround(at.x, at.z, 0f);
                t.transform.rotation = stand.rotation * Quaternion.Euler(0f, 180f + (i == 0 ? 25f : -25f), 0f);
                var avatar = t.GetComponent<TurtleAvatar>();
                avatar.SetShellVariant(i == 0 ? 0 : 2);
                avatar.UpdateLimbs();
                var wearer = t.AddComponent<CosmeticWearer>();
                if (i == 0)
                {
                    wearer.source = CosmeticWearer.Source.LocalPlayer;
                    MakeText(stand, "MirrorLabel", "YOU", stand.InverseTransformPoint(at) + new Vector3(0f, 1.55f, 0f), Quaternion.identity,
                        0.6f, 0.2f, new Color(1f, 0.95f, 0.8f), 1.1f);
                }
                else wearer.Wear("flower_crown", "shell_shades", "kelp_scarf");
            }
        }

        static void BuildShopItem(Transform stand, CosmeticItem item, Vector3 local, bool backRow)
        {
            if (item == null || item.prefab == null) return;
            var slotGo = new GameObject("ShopItem_" + item.id);
            slotGo.transform.SetParent(stand, false);
            slotGo.transform.localPosition = local;
            MeshObject("Pedestal", slotGo.transform, SaveMesh(MeshKit.RoundedBox(new Vector3(0.26f, 0.07f, 0.26f), 0.025f, 2, Color.white), "Pedestal"),
                StyleKit.Wood, slotGo.transform.TransformPoint(new Vector3(0f, 0.035f, 0f)), slotGo.transform.rotation, false);

            // The model, scaled to fit the pedestal and centred on it; it slowly turns.
            var holder = new GameObject("Display").transform;
            holder.SetParent(slotGo.transform, false);
            holder.localPosition = new Vector3(0f, 0.08f, 0f);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(item.prefab, holder);
            var b = RenderBounds(model);
            float fit = 0.24f / Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
            model.transform.localScale = Vector3.one * fit;
            b = RenderBounds(model);
            model.transform.position += holder.position - new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.gameObject.isStatic = false;

            var box = slotGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.18f, 0f);
            box.size = new Vector3(0.34f, 0.38f, 0.34f);
            var shop = slotGo.AddComponent<ShopItem>();
            shop.itemId = item.id;
            shop.display = holder;
            var tagPos = backRow ? new Vector3(0f, 0.42f, 0f) : new Vector3(0f, -0.02f, -0.19f);
            var tagRot = backRow ? Quaternion.identity : Quaternion.Euler(35f, 0f, 0f);
            shop.priceTag = MakeText(slotGo.transform, "PriceTag", item.displayName, tagPos, tagRot, 0.37f, 0.12f, new Color(1f, 0.95f, 0.82f), 0.42f);
            shop.priceTag.outlineWidth = 0.25f;
            shop.priceTag.outlineColor = new Color32(50, 30, 18, 255);
        }

        static Bounds RenderBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ================================================================== floor scatter

        static bool KeepClear(float x, float z)
        {
            if (Dist(x, z, SpawnXZ) < 2.0f || Dist(x, z, ComputerXZ) < 2.4f || Dist(x, z, CosmeticsXZ) < 2.0f) return true;
            foreach (var h in Holes) if (Dist(x, z, h.xz) < HoleRadius + 0.6f) return true;
            foreach (var e in Eggs) if (Dist(x, z, e.xz) < e.size.x * 0.5f + 0.2f) return true;
            return false;
        }

        static void BuildFloorDetails(Transform level)
        {
            var scatter = new GameObject("FloorScatter").transform;
            scatter.SetParent(level, false);

            Color[] pebbleCols = { new Color(0.62f, 0.58f, 0.55f), new Color(0.75f, 0.70f, 0.64f), new Color(0.52f, 0.47f, 0.45f), new Color(0.85f, 0.80f, 0.72f) };
            Color[] shellCols = { new Color(1f, 0.78f, 0.74f), new Color(1f, 0.92f, 0.82f), new Color(0.98f, 0.66f, 0.56f), new Color(0.92f, 0.82f, 1f) };
            var parts = new List<(Mesh, Matrix4x4)>();
            int placed = 0;
            for (int tries = 0; placed < 120 && tries < 800; tries++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0.02f, 1f)) * 9.8f;
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                if (KeepClear(x, z)) continue;
                bool shell = placed % 3 == 0;
                float s = Range(0.06f, 0.2f);
                Vector3 size = shell
                    ? new Vector3(Range(0.1f, 0.16f), Range(0.035f, 0.05f), Range(0.08f, 0.12f))
                    : new Vector3(s, s * Range(0.5f, 0.8f), s * Range(0.8f, 1.1f));
                Color col = shell ? shellCols[placed % shellCols.Length] : pebbleCols[placed % pebbleCols.Length];
                var p = OnGround(x, z, size.y * 0.2f);
                parts.Add((MeshKit.Blob(size, col, 1), Matrix4x4.TRS(p, Quaternion.Euler(Range(-10f, 10f), Range(0f, 360f), Range(-10f, 10f)), Vector3.one)));
                placed++;
            }
            MeshObject("ShellsAndPebbles", scatter, SaveMesh(MeshKit.Combine(parts), "Scatter"), StyleKit.Pebble,
                Vector3.zero, Quaternion.identity, false, true, false);

            // Ferns and grass along the foot of the walls.
            for (int i = 0; i < 14; i++)
            {
                float ang = Range(0f, 360f);
                if (InChuteZone(ang, 0f) && i % 2 == 0) continue;
                float r = Range(8.6f, 9.6f);
                float x = Mathf.Sin(ang * Mathf.Deg2Rad) * r, z = Mathf.Cos(ang * Mathf.Deg2Rad) * r;
                if (KeepClear(x, z)) continue;
                BuildFern(scatter, $"Fern_{i}", OnGround(x, z, -0.05f), Range(0.8f, 1.3f));
            }
            for (int i = 0; i < 16; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(4f, 9.6f);
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                if (KeepClear(x, z)) continue;
                BuildGrassTuft(scatter, $"Grass_{i}", OnGround(x, z, -0.03f));
            }

            // Turtle tracks wandering from the spawn towards the EGG STEAL burrow.
            var prints = new List<(Mesh, Matrix4x4)>();
            var print = MeshKit.Disc(0.07f, 10, new Color(0.72f, 0.62f, 0.5f), new Color(0.86f, 0.77f, 0.64f), 0.1f);
            var toe = MeshKit.Disc(0.022f, 8, new Color(0.7f, 0.6f, 0.48f), new Color(0.8f, 0.7f, 0.58f));
            Vector3 p0 = SpawnXZ + new Vector3(1.0f, 0f, 1.4f), p1 = new Vector3(3.6f, 0f, -2.5f), p2 = Holes[2].xz + new Vector3(-0.4f, 0f, -1.8f);
            int step = 0;
            for (float t = 0f; t <= 1f; t += 0.035f, step++)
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

        // ================================================================== player

        public static TurtleAvatar BuildPlayerRig(Vector3 spawnPos, GameObject turtlePrefab)
        {
            int playerLayer = LayerMask.NameToLayer(ProjectSetup.PlayerLayerName);
            if (playerLayer < 0) playerLayer = ProjectSetup.PlayerLayerIndex;

            var root = new GameObject("Player (XR Origin)");
            root.layer = playerLayer;
            Vector3 face = new Vector3(-spawnPos.x, 0f, -spawnPos.z).normalized;
            face = Vector3.Lerp(face, Vector3.forward, 0.6f).normalized; // look across the nest towards the holes
            root.transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(face));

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

            var walk = root.AddComponent<CapsuleCollider>();
            walk.radius = 0.3f;
            walk.height = 1.5f;
            walk.center = new Vector3(0f, 0.75f, 0f);
            walk.sharedMaterial = body.sharedMaterial;
            walk.enabled = false;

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
            var headPose = AddPoseDriver(camGo, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");

            var origin = root.AddComponent<XROrigin>();
            origin.Origin = root;
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = cam;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            var leftCtrl = MakeController(offset.transform, "Left Controller", "{LeftHand}", playerLayer, new Vector3(-0.25f, 1.1f, 0.2f), out var leftPose);
            var rightCtrl = MakeController(offset.transform, "Right Controller", "{RightHand}", playerLayer, new Vector3(0.25f, 1.1f, 0.2f), out var rightPose);

            var left = MakeHand("Left Hand", leftCtrl, XRNode.LeftHand, playerLayer);
            var right = MakeHand("Right Hand", rightCtrl, XRNode.RightHand, playerLayer);

            var loco = root.AddComponent<ArmLocomotion>();
            loco.head = camGo.transform;
            loco.leftHand = left;
            loco.rightHand = right;
            loco.bodyCollider = body;
            loco.groundLayers = ~((1 << playerLayer) | (1 << 2)); // everything except Player and Ignore Raycast

            // The local turtle: you see your arms and flippers, and your shadow is a whole turtle.
            var turtle = (GameObject)PrefabUtility.InstantiatePrefab(turtlePrefab);
            turtle.name = "Local Turtle";
            turtle.transform.SetPositionAndRotation(spawnPos, root.transform.rotation);
            var avatar = turtle.GetComponent<TurtleAvatar>();
            avatar.isLocal = true;
            avatar.headTarget = camGo.transform;
            avatar.leftHandTarget = left.transform;
            avatar.rightHandTarget = right.transform;
            avatar.leftHandRotation = leftCtrl;
            avatar.rightHandRotation = rightCtrl;
            avatar.SetShellVariant(0);
            avatar.ApplyLocalVisibility();
            // Wears what you bought at the shell shop (hats and glasses only cast shadows for you).
            turtle.AddComponent<CosmeticWearer>().source = CosmeticWearer.Source.LocalPlayer;
            SetLayerRecursively(turtle, playerLayer);

            // Fingertips on the flipper tips, for poking keyboard keys in VR.
            AddFingertip(avatar.leftFlipper, XRNode.LeftHand, playerLayer);
            AddFingertip(avatar.rightFlipper, XRNode.RightHand, playerLayer);

            // PC test mode (switches itself on when no headset is running).
            var desktop = root.AddComponent<DesktopRig>();
            desktop.cameraOffset = offset.transform;
            desktop.cameraTransform = camGo.transform;
            desktop.arms = loco;
            desktop.leftHand = left;
            desktop.rightHand = right;
            desktop.avatar = avatar;
            desktop.vrBody = body;
            desktop.walkBody = walk;
            desktop.xrOnly = new Behaviour[] { headPose, leftPose, rightPose };
            return avatar;
        }

        public static void AddFingertip(Transform flipper, XRNode node, int layer, float reach = 0.22f)
        {
            var go = new GameObject("Fingertip");
            go.layer = layer;
            go.transform.SetParent(flipper, false);
            go.transform.localPosition = new Vector3(0f, 0f, reach);
            var sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.018f;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            go.AddComponent<Fingertip>().node = node;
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

        static Transform MakeController(Transform parent, string name, string usage, int layer, Vector3 defaultPos, out TrackedPoseDriver pose)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = defaultPos;
            pose = AddPoseDriver(go, $"<XRController>{usage}/devicePosition", $"<XRController>{usage}/deviceRotation",
                $"<XRController>{usage}/trackingState");
            return go.transform;
        }

        static TrackedPoseDriver AddPoseDriver(GameObject go, string position, string rotation, string trackingState)
        {
            var tpd = go.AddComponent<TrackedPoseDriver>();
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, position, expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, rotation, expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, trackingState, expectedControlType: "Integer"));
            return tpd;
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
