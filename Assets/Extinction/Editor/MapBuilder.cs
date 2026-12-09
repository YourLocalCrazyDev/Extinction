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
    /// Builds the four maps, all generated from code in the same toon/pixel style as the lobby. Maps and
    /// modes are independent: each map scene holds one switched-off mode object per mode it supports
    /// (with that mode's spawns, goals and props), and its MapInfo switches the chosen one on.
    ///   JUNGLE   (MapBuilder.Maps.cs)    jungle clearing: ruins, a dry ravine with log bridges, bush walls, rock ridges.
    ///   DUNES    (MapBuilder.Maps.cs)    dune ridges by the sea, three twig nests, the home burrow.
    ///   BEACH    (MapBuilder.Maps.cs)    the nest hole and a long beach to the ocean, rock ridges to snake round.
    ///   TUNNELS  (MapBuilder.Tunnels.cs) burrows dug inside the turtle nest: tunnels, chambers, caverns, an exit to the sea.
    /// Mode objects: MapBuilder.Modes.cs. Winding-path barriers: MapBuilder.Paths.cs.
    /// Every map gets the player rig (turtle + bird bodies), a baked navmesh for the AI, and invisible
    /// walls round the edge. Textures are projected in world space, so nothing is stretched.
    /// Menu: Extinction/Build Game Maps.
    /// </summary>
    public static partial class MapBuilder
    {
        public const string SceneFolder = "Assets/Extinction/Scenes";
        public const string GameArtPath = "Assets/Extinction/Resources/GameArt.asset";

        public static string ScenePath(GameMap map) => $"{SceneFolder}/{GameSession.SceneFor(map)}.unity";

        /// <summary>The scenes the maps used to be (one per mode); removed on rebuild.</summary>
        static readonly string[] OldModeScenes = { "Purge", "EggSteal", "EscapeTheIsland" };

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
            BuildJungle();
            BuildDunes();
            BuildBeach();
            BuildTunnels();
            RemoveOldModeScenes();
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
            art.voteBoard = StyleKit.SignPaint;
            art.turtlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TurtleBuilder.PrefabPath) ?? TurtleBuilder.Build();
            art.birdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BirdBuilder.PrefabPath) ?? BirdBuilder.Build();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            return art;
        }

        static void AddScenesToBuildSettings()
        {
            var old = OldModeScenes.Select(n => $"{SceneFolder}/{n}.unity").ToList();
            var scenes = EditorBuildSettings.scenes.Where(s => !old.Contains(s.path)).ToList();
            foreach (GameMap map in Enum.GetValues(typeof(GameMap)))
            {
                string path = ScenePath(map);
                if (scenes.All(s => s.path != path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>Deletes the old one-scene-per-mode maps (and their navmeshes): replaced by the map scenes.</summary>
        static void RemoveOldModeScenes()
        {
            foreach (var n in OldModeScenes)
            {
                AssetDatabase.DeleteAsset($"{SceneFolder}/{n}.unity");
                AssetDatabase.DeleteAsset($"{SceneFolder}/{n}_NavMesh.asset");
                foreach (var guid in AssetDatabase.FindAssets(n + "_ t:Mesh", new[] { MeshKit.MeshFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileName(path).StartsWith(n + "_")) AssetDatabase.DeleteAsset(path);
                }
            }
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

        /// <summary>
        /// Bakes the navmesh, adds the player rig at the first mode's first spawn, wires every mode object to it
        /// (switched off; MapInfo turns the chosen one on), adds MapInfo and saves the scene.
        /// </summary>
        static void FinishMap(UnityEngine.SceneManagement.Scene scene, Transform level, GameMap map, params GameModeManager[] modes)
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
            var role = BuildPlayer(modes[0].turtleSpawns[0], art);

            foreach (var mode in modes)
            {
                mode.localRig = role;
                mode.gameObject.SetActive(false);
            }
            var info = new GameObject("Map Info").AddComponent<MapInfo>();
            info.map = map;
            info.modes = modes;

            string path = ScenePath(map);
            Directory.CreateDirectory(SceneFolder);
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[Extinction] {GameSession.MapTitle(map)} map built at {path} (modes: {string.Join(", ", modes.Select(m => GameSession.Title(m.Mode)))})");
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

        /// <summary>
        /// The walkable ground: a rectangular height grid with a collider, built in tiles (see <see cref="TiledGrid"/>).
        /// </summary>
        static void Ground(Transform level, float x0, float x1, float z0, float z1, int resX, int resZ, Material mat, Func<float, float, float, Color> color)
        {
            TiledGrid("Ground", level, x0, x1, z0, z1, resX, resZ, _height, color, mat, false, 0);
        }

        /// <summary>
        /// A height-field grid (ground, or a cave roof when <paramref name="faceDown"/>) split into tiles of about
        /// 12 m with their own colliders. Tiles matter for the dark maps: on Quest each object gets only its 4
        /// nearest lights, so one huge ground mesh would only ever be lit by 4 torches; tiles let every torch light
        /// the ground round it (and get culled when out of view).
        /// </summary>
        static void TiledGrid(string name, Transform level, float x0, float x1, float z0, float z1, int resX, int resZ,
            Func<float, float, float> height, Func<float, float, float, Color> color, Material mat, bool faceDown, int layer)
        {
            var group = Group(name, level, Vector3.zero);
            float cell = Mathf.Max((x1 - x0) / resX, (z1 - z0) / resZ);
            int tile = Mathf.Max(4, Mathf.RoundToInt(12f / Mathf.Max(cell, 0.01f))); // cells per tile side
            for (int tz = 0; tz < resZ; tz += tile)
            for (int tx = 0; tx < resX; tx += tile)
            {
                int nx = Mathf.Min(tile, resX - tx), nz = Mathf.Min(tile, resZ - tz);
                var v = new List<Vector3>();
                var c = new List<Color>();
                var uv = new List<Vector2>();
                var t = new List<int>();
                for (int iz = 0; iz <= nz; iz++)
                for (int ix = 0; ix <= nx; ix++)
                {
                    float x = Mathf.Lerp(x0, x1, (tx + ix) / (float)resX), z = Mathf.Lerp(z0, z1, (tz + iz) / (float)resZ);
                    float y = height(x, z);
                    v.Add(new Vector3(x, y, z));
                    c.Add(color(x, y, z));
                    uv.Add(new Vector2(x, z));
                }
                int row = nx + 1;
                for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = iz * row + ix, b = a + 1, d = a + row, e = d + 1;
                    if (faceDown) t.AddRange(new[] { a, b, d, b, e, d }); // wound the other way: faces down
                    else t.AddRange(new[] { a, d, b, b, d, e });
                }
                var go = MeshObject($"{name}_{tx / tile}_{tz / tile}", group, Save(MeshKit.Finish(v, t, c, uv), name), mat,
                    Vector3.zero, Quaternion.identity, true, castShadows: !faceDown);
                go.layer = layer;
            }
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
                Dismember.Pop(avatar, turtle.transform.position + new Vector3(-1f, 0.5f, -1f)); // offline: local severed parts
                for (int i = 0; i < 14; i++) Physics.Simulate(0.02f);
                foreach (var dust in Object.FindObjectsByType<DustBit>(FindObjectsSortMode.None))
                    dust.transform.position += dust.velocity * 0.25f;
                ScreenshotTaker.Shot(ScreenshotTaker.ModelFolder, "turtle_caught_pops_apart", ScreenshotTaker.Studio + new Vector3(1.8f, 1.2f, -2.6f),
                    ScreenshotTaker.Studio + new Vector3(0f, 0.5f, 0f), 45f, 1280, 720, ScreenshotTaker.Backdrop);
                for (int i = 0; i < 40; i++) Physics.Simulate(0.02f);
                ScreenshotTaker.Shot(ScreenshotTaker.ModelFolder, "turtle_caught_pieces_landed", ScreenshotTaker.Studio + new Vector3(1.8f, 1.6f, -2.6f),
                    ScreenshotTaker.Studio + new Vector3(0f, 0.2f, 0f), 50f, 1280, 720, ScreenshotTaker.Backdrop);
                Physics.simulationMode = mode;
                foreach (var part in Object.FindObjectsByType<SeveredPart>(FindObjectsSortMode.None)) Object.DestroyImmediate(part.gameObject);
                Object.DestroyImmediate(turtle);

                // Precise dismemberment: the right arm cut mid-way, with the stump on the shoulder and the
                // severed flipper lying beside it, both with flesh-and-bone cut faces.
                turtle = Object.Instantiate(art.turtlePrefab);
                ScreenshotTaker.Place(turtle);
                avatar = turtle.GetComponent<TurtleAvatar>();
                avatar.UpdateLimbs();
                SeveredPart.CutLimb(avatar, 1, 0.5f, out var severed, out _, out var cutAt);
                SeveredPart.MakeStump(avatar, 1, 0.5f);
                ArmRip.HideArm(avatar, 1);
                GameObject limb = null;
                if (severed != null)
                {
                    var p = SeveredPart.Spawn(PartKind.RightLimbCut, severed, Vector3.zero);
                    limb = p.gameObject;
                    limb.transform.position += avatar.transform.right * 0.25f + Vector3.down * 0.05f;
                    limb.transform.rotation = Quaternion.Euler(0f, 0f, 25f);
                }
                ScreenshotTaker.Shot(ScreenshotTaker.ModelFolder, "turtle_limb_cut_clean", cutAt + avatar.transform.right * 0.9f + avatar.transform.forward * 0.7f + Vector3.up * 0.35f,
                    cutAt + avatar.transform.right * 0.12f, 40f, 1280, 720, ScreenshotTaker.Backdrop);
                if (limb != null) Object.DestroyImmediate(limb);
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

            // ---- the maps: overview, gameplay view and route shots of each (positions are offsets above the ground)
            MapShots(GameMap.Jungle, art,
                overview: (new Vector3(-22f, 30f, -32f), new Vector3(0f, 0f, 0f)),
                gameplay: (new Vector3(-1.5f, 1.55f, -10.5f), new Vector3(3f, 1.2f, 4f)),
                turtles: new[] { new Vector3(-2.2f, 0f, -6f), new Vector3(1.8f, 0f, -4.5f), new Vector3(-6f, 0f, 6f) },
                birdAt: new Vector3(3.5f, 0f, 1.5f),
                extra: new (string, Vector3, Vector3)[]
                {
                    ("jungle_top_down_routes", new Vector3(0.1f, 46f, 0f), new Vector3(0f, 0f, 0.5f)),
                    ("jungle_ravine_and_bridge", new Vector3(-11f, 2.6f, -1.5f), new Vector3(-17f, 0f, -4.5f)),
                    ("jungle_ruins", new Vector3(-1f, 2.2f, -2f), new Vector3(6f, 1.5f, 10f)),
                    ("jungle_bush_wall_and_log", new Vector3(-7f, 1.6f, 6f), new Vector3(-11.6f, 0.8f, 12.2f)),
                });
            MapShots(GameMap.Dunes, art,
                overview: (new Vector3(0f, 32f, -46f), new Vector3(0f, 0f, 2f)),
                gameplay: (new Vector3(-1f, 2.9f, -14f), new Vector3(1f, 1.4f, 8f)),
                turtles: new[] { new Vector3(-1.5f, 0f, -12f), new Vector3(3.5f, 0f, -6f) },
                birdAt: DuneNests[1] + new Vector3(-2f, 0f, -2.5f),
                extra: new (string, Vector3, Vector3)[]
                {
                    ("dunes_top_down_routes", new Vector3(0.1f, 50f, 0f), new Vector3(0f, 0f, 0.5f)),
                    ("dunes_ridges_and_gaps", new Vector3(-6f, 3.5f, -17f), new Vector3(3f, 1f, -6f)),
                    ("dunes_nest_closeup", DuneNests[0] + new Vector3(2.5f, 2.6f, -3.5f), DuneNests[0] + new Vector3(0f, 1f, 0f)),
                    ("dunes_home_burrow", DuneBurrow + new Vector3(3f, 3.4f, 6f), DuneBurrow + new Vector3(0f, 1.2f, 0f)),
                });
            MapShots(GameMap.Beach, art,
                overview: (new Vector3(22f, 26f, -14f), new Vector3(0f, 0f, 30f)),
                gameplay: (new Vector3(0.5f, 3.2f, 3.5f), new Vector3(0f, 1.2f, 30f)),
                turtles: new[] { new Vector3(-2f, 0f, 8f), new Vector3(5f, 0f, 17f), new Vector3(-10f, 0f, 19f) },
                birdAt: new Vector3(1f, 0f, 28f),
                extra: new (string, Vector3, Vector3)[]
                {
                    ("beach_top_down_routes", new Vector3(0.1f, 58f, 26f), new Vector3(0f, 0f, 26.5f)),
                    ("beach_nest_hole", new Vector3(3f, 4.5f, -5f), new Vector3(0f, 1f, 1f)),
                    ("beach_snaking_run", new Vector3(-3f, 2.4f, 18f), new Vector3(-10f, 1f, 30f)),
                    ("beach_reaching_the_sea", new Vector3(-4f, 2.2f, BeachWaterZ - 14f), new Vector3(0f, 0.3f, BeachWaterZ + 4f)),
                });
            TunnelShots(art);
            Debug.Log("[Extinction] Bird and map screenshots saved to " + ScreenshotTaker.Folder);
        }

        static List<GameObject> OpenMapForShots(GameMap map)
        {
            EditorSceneManager.OpenScene(ScenePath(map), OpenSceneMode.Single);
            Object.FindFirstObjectByType<StyleEnvironment>()?.Apply();
            // Hide the local player rig's bodies (they sit at the spawn); show the first mode's props (nests, signs).
            foreach (var name in new[] { "Local Turtle", "Local Bird" })
            {
                var go = GameObject.Find(name);
                if (go != null) go.SetActive(false);
            }
            var info = Object.FindFirstObjectByType<MapInfo>();
            if (info != null && info.modes.Length > 0) info.modes[0].gameObject.SetActive(true);
            return new List<GameObject>();
        }

        static void Pose(List<GameObject> posed, GameArt art, Vector3[] turtles, Vector3 birdAt, Func<Vector3, Vector3> place)
        {
            for (int i = 0; i < turtles.Length; i++)
            {
                var t = Object.Instantiate(art.turtlePrefab, place(turtles[i]), Quaternion.LookRotation(birdAt - turtles[i] + Vector3.forward * 0.01f) * Quaternion.Euler(0f, 160f + i * 15f, 0f));
                var a = t.GetComponent<TurtleAvatar>();
                a.SetShellVariant(i + 1);
                a.UpdateLimbs();
                posed.Add(t);
            }
            posed.Add(Object.Instantiate(art.birdPrefab, place(birdAt), Quaternion.LookRotation(turtles[0] - birdAt)));
        }

        static void MapShots(GameMap map, GameArt art, (Vector3 pos, Vector3 look) overview, (Vector3 pos, Vector3 look) gameplay,
            Vector3[] turtles, Vector3 birdAt, (string name, Vector3 pos, Vector3 look)[] extra)
        {
            var posed = OpenMapForShots(map);
            string key = GameSession.SceneFor(map).ToLowerInvariant();
            Pose(posed, art, turtles, birdAt, Ground);
            ScreenshotTaker.Shot(MapFolder, $"{key}_overview", overview.pos, overview.look, 60f);
            ScreenshotTaker.Shot(MapFolder, $"{key}_gameplay_view", Ground(gameplay.pos), Ground(gameplay.look), 75f);
            foreach (var (name, pos, look) in extra)
            {
                bool topDown = name.Contains("top_down");
                ScreenshotTaker.Shot(MapFolder, name, topDown ? pos : Ground(pos), topDown ? look : Ground(look), topDown ? 62f : 70f);
            }
            foreach (var go in posed) Object.DestroyImmediate(go);
        }

        /// <summary>The tunnels: a cut-away plan from above (roof hidden, solid earth sliced off), the cliff and beach, and views inside.</summary>
        static void TunnelShots(GameArt art)
        {
            var posed = OpenMapForShots(GameMap.Tunnels);
            Vector3 Floor(Vector3 p) => new Vector3(p.x, TunnelsHeight(p.x, p.z) + p.y, p.z);
            CaveRoom Room(string n) => Rooms.First(r => r.name == n);
            Vector3 At(string n, float dx = 0f, float up = 0f, float dz = 0f) { var r = Room(n); return new Vector3(r.c.x + dx, up, r.c.y + dz); }

            Pose(posed, art, new[] { At("GreatCavern", -2f, 0f, -3f), At("GreatCavern", 2f, 0f, -5f), At("NestChamber", 1f) }, At("GreatCavern", 3f, 0f, 3f), Floor);

            // Cut-away plan: hide the roof and slice the solid earth off with the camera's near plane.
            var ceiling = GameObject.Find("Level/Ceiling");
            if (ceiling != null) ceiling.SetActive(false);
            CutawayShot("tunnels_overview", new Vector3(0f, 0f, 4f), 46f, 12.5f);
            if (ceiling != null) ceiling.SetActive(true);

            ScreenshotTaker.Shot(MapFolder, "tunnels_cliff_and_exit", new Vector3(14f, 9f, 56f), new Vector3(8f, 7.5f, 38f), 70f);
            ScreenshotTaker.Shot(MapFolder, "tunnels_gameplay_view", Floor(At("NestChamber", -1f, 1.5f, -3f)), Floor(At("NestChamber", 0f, 1.6f, 4f)), 80f);
            ScreenshotTaker.Shot(MapFolder, "tunnels_great_cavern", Floor(At("GreatCavern", 3f, 2.2f, -8f)), Floor(At("GreatCavern", -2f, 2f, 3f)), 80f);
            ScreenshotTaker.Shot(MapFolder, "tunnels_mushroom_cavern", Floor(At("MushroomCavern", -5f, 1.8f, -3f)), Floor(At("MushroomCavern", 3f, 1.5f, 2f)), 80f);
            ScreenshotTaker.Shot(MapFolder, "tunnels_winding_tunnel", Floor(new Vector3(-10f, 1.5f, 24.5f)), Floor(new Vector3(-3f, 1.5f, 22.4f)), 80f);
            ScreenshotTaker.Shot(MapFolder, "tunnels_egg_chamber", Floor(At("EggChamberWest", 3f, 1.6f, -2f)), Floor(At("EggChamberWest", -1f, 0.8f, 0f)), 80f);
            ScreenshotTaker.Shot(MapFolder, "tunnels_climb_to_the_ledge", Floor(At("GreatCavern", 0f, 1.6f, 2f)), Floor(At("Ledge", 0f, 1.2f, 0f)), 80f);
            foreach (var go in posed) Object.DestroyImmediate(go);
        }

        /// <summary>A straight-down orthographic shot that only draws what's below `cutY` (the near plane slices the rest off).</summary>
        static void CutawayShot(string name, Vector3 centre, float halfSize, float cutY)
        {
            var go = new GameObject("CutawayCamera");
            try
            {
                const float camY = 120f;
                go.transform.SetPositionAndRotation(new Vector3(centre.x, camY, centre.z), Quaternion.Euler(90f, 0f, 0f));
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = halfSize;
                cam.nearClipPlane = camY - cutY;
                cam.farClipPlane = camY + 20f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.11f, 0.09f);
                var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                const int w = 1400, h = 1400;
                var rt = new RenderTexture(w, h, 24, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB);
                cam.targetTexture = rt;
                bool fog = RenderSettings.fog;
                RenderSettings.fog = false;
                cam.Render();
                cam.Render();
                RenderSettings.fog = fog;
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                Directory.CreateDirectory(MapFolder);
                File.WriteAllBytes(Path.Combine(MapFolder, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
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
