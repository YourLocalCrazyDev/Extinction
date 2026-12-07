using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using Extinction.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Renders preview shots into &lt;project&gt;/Screenshots (git-ignored):
    ///   lobby/  views of the nest from a player's eye height,
    ///   models/ every model on its own on a plain backdrop, same lighting.
    /// Needs a graphics device: run the editor normally or batchmode WITHOUT -nographics.
    /// </summary>
    public static class ScreenshotTaker
    {
        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
        public static string LobbyFolder => Path.Combine(Folder, "lobby");
        public static string ModelFolder => Path.Combine(Folder, "models");

        public static readonly Vector3 Studio = new Vector3(600f, 0f, 0f);
        public static readonly Color Backdrop = new Color(0.86f, 0.84f, 0.80f);

        [MenuItem("Extinction/Take Screenshots (lobby + models)")]
        public static void TakeAll()
        {
            ShaderUtil.allowAsyncCompilation = false;
            Object.FindFirstObjectByType<StyleEnvironment>()?.Apply();
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.png"))
                File.Delete(old);
            Clean(LobbyFolder);
            Clean(ModelFolder);
            TakeLobbyShots();
            TakeModelShots();
            TakeCosmeticShots();
            Debug.Log("[Extinction] Screenshots saved to " + Folder);
        }

        public static void Clean(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (var f in Directory.GetFiles(folder, "*.png"))
                File.Delete(f);
        }

        // ------------------------------------------------------------------ lobby views

        static void TakeLobbyShots()
        {
            var spawn = GameObject.Find("Level/SpawnPoint").transform.position;
            Vector3 eye = spawn + Vector3.up * 1.55f;
            Shot(LobbyFolder, "01_from_spawn", eye, new Vector3(0.5f, 1.6f, 3.5f), 75f);
            Shot(LobbyFolder, "02_looking_up_at_the_walls", new Vector3(-1f, 1.4f, -3f), new Vector3(3f, 19f, 9f), 80f);
            Shot(LobbyFolder, "03_egg_cluster", new Vector3(1.5f, 2.0f, -1.5f), new Vector3(9.5f, 3.2f, 2.8f), 70f);
            Shot(LobbyFolder, "04_computer_and_antenna", new Vector3(-2.2f, 1.6f, -5.2f), new Vector3(-8.2f, 6.5f, 0.4f), 78f);
            Shot(LobbyFolder, "05_mode_holes", new Vector3(0f, 2.8f, -3.2f), new Vector3(0f, 0.2f, 3.4f), 70f);
            Shot(LobbyFolder, "06_entry_tunnel", new Vector3(1.5f, 1.8f, 1f), new Vector3(-4.6f, 9.5f, -12.6f), 75f);

            var kb = GameObject.Find("Level/ComputerNook/Keyboard").transform;
            var nook = GameObject.Find("Level/ComputerNook").transform;
            Shot(LobbyFolder, "07_keyboard_and_screen_closeup", kb.position - nook.forward * 1.25f + Vector3.up * 0.75f,
                kb.position + nook.forward * 0.6f + Vector3.up * 0.25f, 60f);

            var wall = LobbyBuilder.WallPoint(120f, 2.2f);
            var wallIn = new Vector3(-wall.x, 0f, -wall.z).normalized;
            Shot(LobbyFolder, "08_texture_closeup_wall", wall + wallIn * 2.6f + Vector3.up * 0.3f, wall + Vector3.up * 0.6f, 60f);
            var egg = GameObject.Find("Level/EggCluster/Egg_0").transform.position;
            Shot(LobbyFolder, "09_texture_closeup_egg_and_sand", egg + new Vector3(-3.2f, -0.6f, -1.2f), egg + new Vector3(0f, -1.2f, 0f), 60f);
            Shot(LobbyFolder, "10_overview_from_the_rim", new Vector3(4f, 33f, -27f), new Vector3(0f, 2f, 2f), 62f);
            var holeXZ = LobbyBuilder.Holes[1].xz;
            float holeTop = LobbyBuilder.Height(holeXZ.x, holeXZ.z, false);
            Shot(LobbyFolder, "11_mode_hole_closeup", new Vector3(holeXZ.x + 0.6f, holeTop + 1.9f, holeXZ.z - 2.6f),
                new Vector3(holeXZ.x, holeTop - 1.2f, holeXZ.z), 60f);

            // The shell shop, from where you'd stand to use it.
            var stand = GameObject.Find("Level/CosmeticsStand");
            if (stand != null)
            {
                var st = stand.transform;
                Shot(LobbyFolder, "12_shell_shop", st.TransformPoint(new Vector3(0.3f, 1.55f, -2.2f)), st.TransformPoint(new Vector3(0f, 1.05f, 0f)), 70f);
                Shot(LobbyFolder, "13_shell_shop_items_closeup", st.TransformPoint(new Vector3(0f, 1.45f, -1.1f)), st.TransformPoint(new Vector3(0f, 1.0f, 0.05f)), 70f);
            }

            // The map vote you get after dropping into the PURGE hole (a preview, mid-vote).
            var purgeHole = LobbyBuilder.Holes[0].xz;
            var head = new Vector3(purgeHole.x, LobbyBuilder.Height(purgeHole.x, purgeHole.z, false) + 1.5f, purgeHole.z - 1.6f);
            var vote = Extinction.Game.MapVote.Preview(Extinction.Lobby.GameMode.Purge, Extinction.Game.GameSession.MapsFor(Extinction.Lobby.GameMode.Purge),
                head, Vector3.forward, Extinction.Game.GameMap.Tunnels);
            Shot(LobbyFolder, "14_map_vote", head + new Vector3(0f, 0.05f, -0.35f), head + new Vector3(0f, 0.05f, 1.2f), 80f);
            Object.DestroyImmediate(vote.gameObject);
        }

        // ------------------------------------------------------------------ models on a plain backdrop

        static void TakeModelShots()
        {
            var studio = new GameObject("ScreenshotStudio");
            try
            {
                var floor = new GameObject("StudioFloor");
                floor.transform.SetParent(studio.transform, false);
                floor.transform.position = Studio;
                floor.AddComponent<MeshFilter>().sharedMesh = MeshKit.Disc(60f, 48, Color.white, Color.white);
                floor.AddComponent<MeshRenderer>().sharedMaterial = StyleKit.Backdrop != null
                    ? StyleKit.Backdrop
                    : AssetDatabase.LoadAssetAtPath<Material>(StyleKit.MaterialFolder + "/Backdrop.mat");

                // The turtle from every side, then each shell colour.
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TurtleBuilder.PrefabPath);
                var turtle = Object.Instantiate(prefab);
                var avatar = turtle.GetComponent<TurtleAvatar>();
                Place(turtle);
                ModelShot("turtle_front", turtle, 0f, 10f, 0.95f);
                ModelShot("turtle_three_quarter", turtle, 35f, 14f, 0.95f);
                ModelShot("turtle_side", turtle, 90f, 8f, 0.95f);
                ModelShot("turtle_back", turtle, 180f, 14f, 0.95f);
                ModelShot("turtle_top", turtle, 30f, 65f, 0.95f);
                ModelShot("turtle_head_closeup", turtle, 25f, 8f, 1f, turtle.transform.Find("Head").position);
                for (int i = 0; i < avatar.ShellCount; i++)
                {
                    avatar.SetShellVariant(i);
                    ModelShot($"turtle_shell_{i + 1}_{avatar.ShellName.ToLowerInvariant()}", turtle, 145f, 22f, 0.95f);
                }
                Object.DestroyImmediate(turtle);

                // Lobby props, copied out of the lobby scene.
                Prop("computer_and_antenna", "Level/ComputerNook", 180f, 10f, local: true, framing: 0.62f);
                Prop("computer", "Level/ComputerNook/Computer", 200f, 12f, local: true);
                Prop("keyboard", "Level/ComputerNook/Keyboard", 180f, 50f, local: true, framing: 0.8f);
                Prop("antenna", "Level/ComputerNook/Antenna", 210f, 6f, local: true);
                Prop("lantern", "Level/ComputerNook/Lantern", 200f, 10f, local: true);
                Prop("glowing_mushrooms", "Level/ComputerNook/Mushrooms", 200f, 20f, local: true, framing: 0.8f);
                Prop("sign_purge", "Level/ModeHoles/Hole_Purge/Sign", 180f, 8f, local: true);
                Prop("sign_escape_the_island", "Level/ModeHoles/Hole_EscapeTheIsland/Sign", 180f, 8f, local: true);
                Prop("sign_egg_steal", "Level/ModeHoles/Hole_EggSteal/Sign", 180f, 8f, local: true);
                
                Prop("entry_tunnel_log", "Level/EntryTunnel/TunnelLog", 0f, 15f);
                Prop("giant_egg", "Level/EggCluster/Egg_0", 20f, 10f);
                Prop("giant_egg_cracked", "Level/EggCluster/Egg_1", 60f, 15f);
                Prop("cosmetics_stand", "Level/CosmeticsStand", 180f, 12f, local: true);
                Prop("palm_tree", "Level/RimPlants/Palm_0", 0f, 8f);
                Prop("fern", FirstChild("Level/FloorScatter", "Fern_"), 0f, 30f);
                Prop("grass_tuft", FirstChild("Level/FloorScatter", "Grass_"), 0f, 30f);
                Prop("hanging_lip_frond", FirstChild("Level/RimPlants", "LipFrond"), 90f, 15f);

                // Shells and pebbles (the floor scatter is one combined mesh, so show a sample).
                var sample = new GameObject("PebbleSample");
                var parts = new List<(Mesh, Matrix4x4)>();
                Color[] cols = { new Color(1f, 0.78f, 0.74f), new Color(0.62f, 0.58f, 0.55f), new Color(1f, 0.92f, 0.82f), new Color(0.75f, 0.7f, 0.64f), new Color(0.92f, 0.82f, 1f), new Color(0.52f, 0.47f, 0.45f) };
                for (int i = 0; i < 6; i++)
                {
                    bool shell = i % 2 == 0;
                    var size = shell ? new Vector3(0.14f, 0.045f, 0.1f) : new Vector3(0.15f, 0.1f, 0.13f);
                    parts.Add((MeshKit.Blob(size, cols[i], 1), Matrix4x4.TRS(new Vector3((i - 2.5f) * 0.2f, size.y * 0.3f, (i % 2) * 0.08f), Quaternion.Euler(0f, i * 40f, 0f), Vector3.one)));
                }
                sample.AddComponent<MeshFilter>().sharedMesh = MeshKit.Combine(parts);
                sample.AddComponent<MeshRenderer>().sharedMaterial = StyleKit.Pebble != null
                    ? StyleKit.Pebble
                    : AssetDatabase.LoadAssetAtPath<Material>(StyleKit.MaterialFolder + "/Pebble.mat");
                Place(sample);
                ModelShot("shells_and_pebbles", sample, 0f, 35f, 0.8f);
                Object.DestroyImmediate(sample);
            }
            finally
            {
                Object.DestroyImmediate(studio);
            }
        }

        /// <summary>Every cosmetic on a turtle (from the angle that shows it best), plus a few full outfits.</summary>
        static void TakeCosmeticShots()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<Extinction.Cosmetics.CosmeticCatalog>(CosmeticBuilder.CatalogPath);
            if (catalog == null) return;
            string folder = Path.Combine(Folder, "cosmetics");
            Clean(folder);
            var studio = new GameObject("ScreenshotStudio");
            try
            {
                var floor = new GameObject("StudioFloor");
                floor.transform.SetParent(studio.transform, false);
                floor.transform.position = Studio;
                floor.AddComponent<MeshFilter>().sharedMesh = MeshKit.Disc(60f, 48, Color.white, Color.white);
                floor.AddComponent<MeshRenderer>().sharedMaterial = StyleKit.Backdrop != null
                    ? StyleKit.Backdrop
                    : AssetDatabase.LoadAssetAtPath<Material>(StyleKit.MaterialFolder + "/Backdrop.mat");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TurtleBuilder.PrefabPath);
                var turtle = Object.Instantiate(prefab);
                var avatar = turtle.GetComponent<TurtleAvatar>();
                avatar.SetShellVariant(1);
                var wearer = turtle.AddComponent<Extinction.Cosmetics.CosmeticWearer>();
                foreach (var item in catalog.items)
                {
                    wearer.Wear(item.id);
                    Place(turtle);
                    bool back = item.slot == Extinction.Cosmetics.CosmeticSlot.Back;
                    CosmeticShot(folder, "cosmetic_" + item.id, turtle, back ? 150f : 30f, 14f);
                }
                var outfits = new[]
                {
                    ("outfit_beach_day", new[] { "shell_shades", "pebble_necklace", "little_sail" }),
                    ("outfit_jungle_explorer", new[] { "leaf_cap", "kelp_scarf", "barnacles" }),
                    ("outfit_royal", new[] { "sandcastle_crown", "pebble_necklace" }),
                    ("outfit_silly", new[] { "propeller_cap", "snorkel", "little_sail" }),
                };
                foreach (var (name, ids) in outfits)
                {
                    wearer.Wear(ids);
                    Place(turtle);
                    CosmeticShot(folder, name, turtle, 40f, 12f);
                }
                Object.DestroyImmediate(turtle);
            }
            finally
            {
                Object.DestroyImmediate(studio);
            }
        }

        static void CosmeticShot(string folder, string name, GameObject turtle, float yaw, float pitch)
        {
            var b = RenderBounds(turtle);
            Vector3 centre = b.center + Vector3.up * b.extents.y * 0.25f;
            float dist = b.extents.magnitude * 2.3f;
            var dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward; // same angles as ModelShot: yaw 0 = from the front
            Shot(folder, name, centre + dir * dist, centre, 40f, 1200, 1200, Backdrop);
        }

        static string FirstChild(string parentPath, string prefix)
        {
            var parent = GameObject.Find(parentPath);
            if (parent == null) return null;
            foreach (Transform c in parent.transform)
                if (c.name.StartsWith(prefix))
                    return parentPath + "/" + c.name;
            return null;
        }

        /// <summary>Copies a lobby object to the studio and photographs it. With local, yaw is measured from the object's own facing.</summary>
        static void Prop(string name, string path, float yaw, float pitch, bool local = false, float framing = 1f)
        {
            var source = path != null ? GameObject.Find(path) : null;
            if (source == null)
            {
                Debug.LogWarning("[Extinction] Screenshot: model not found: " + path);
                return;
            }
            var copy = Object.Instantiate(source);
            copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            float baseYaw = local ? source.transform.eulerAngles.y : 0f;
            Place(copy);
            ModelShot(name, copy, baseYaw + yaw, pitch, framing);
            Object.DestroyImmediate(copy);
        }

        public static Bounds RenderBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>Moves an object so it stands on the studio floor, centred.</summary>
        public static void Place(GameObject go)
        {
            var b = RenderBounds(go);
            go.transform.position += new Vector3(Studio.x - b.center.x, Studio.y - b.min.y, Studio.z - b.center.z);
        }

        public static void ModelShot(string name, GameObject go, float yaw, float pitch, float framing, Vector3? focus = null, float focusRadius = 0.28f)
        {
            var b = RenderBounds(go);
            Vector3 centre = focus ?? b.center;
            float radius = focus.HasValue ? focusRadius : Mathf.Max(0.2f, b.extents.magnitude);
            const float fov = 35f;
            float distance = radius * framing / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad) * 1.08f;
            Vector3 dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            Shot(ModelFolder, name, centre + dir * distance, centre, fov, 1280, 720, Backdrop);
        }

        public static void Shot(string folder, string name, Vector3 position, Vector3 lookAt, float fov = 70f,
            int width = 1600, int height = 900, Color? background = null)
        {
            var go = new GameObject("ScreenshotCamera");
            try
            {
                go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.02f;
                cam.farClipPlane = 600f;
                if (background.HasValue)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = background.Value;
                }
                else
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                }
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

                var rt = new RenderTexture(width, height, 24, GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = 1 };
                cam.targetTexture = rt;
                cam.Render(); // warm-up (shaders, shadows)
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }

    public static class BuildAllTools
    {
        /// <summary>Look + turtle + bird + lobby + game maps + screenshots in one go (used by batch builds).</summary>
        [MenuItem("Extinction/Build Everything")]
        public static void BuildEverything()
        {
            StyleKit.BuildAll();
            TurtleBuilder.Build();
            BirdBuilder.Build();
            CosmeticBuilder.Build();
#if NORMCORE
            NetPrefabBuilder.Build();
#endif
            LobbyBuilder.Build();
            MapBuilder.BuildAll();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(LobbyBuilder.ScenePath);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                ScreenshotTaker.TakeAll();
                MapBuilder.TakeGameShots();
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(LobbyBuilder.ScenePath);
            }
            else
                Debug.LogWarning("[Extinction] No graphics device (-nographics): skipping screenshots.");
        }

        /// <summary>
        /// Screenshots only, of the scenes and prefabs as they are now (nothing rebuilt): handy for
        /// "before" shots ahead of a look change. Needs a graphics device (don't pass -nographics).
        /// Batch: -executeMethod Extinction.EditorTools.BuildAllTools.BatchShotsOnly -quit
        /// </summary>
        [MenuItem("Extinction/Take All Screenshots (no rebuild)")]
        public static void BatchShotsOnly()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(LobbyBuilder.ScenePath);
            ScreenshotTaker.TakeAll();
            MapBuilder.TakeGameShots();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(LobbyBuilder.ScenePath);
        }
    }
}
