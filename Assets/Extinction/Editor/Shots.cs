using System.Collections.Generic;
using System.IO;
using Extinction.Characters;
using Extinction.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Menu <b>Extinction &gt; Take Screenshots</b>: builds each place and model in a throwaway scene, exactly as
    /// the game builds it, and saves pictures from several angles to <c>Screenshots/</c> (git-ignored; copies
    /// for review go on the screenshots branch). Your open scene is put back afterwards.
    /// Each milestone adds its shots to <see cref="All"/>.
    /// </summary>
    public static class Shots
    {
        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));

        [MenuItem("Extinction/Take Screenshots")]
        public static void All()
        {
            var previous = EditorSceneManager.GetActiveScene().path;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            try
            {
                Models();
                Lobby();
                Island();
            }
            finally
            {
                if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            Debug.Log("[Extinction] Screenshots saved to " + Folder);
        }

        /// <summary>A dark studio: a floor, a warm key light, a cold rim light and a dim fill.</summary>
        static void Studio()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Atmosphere.Dark(40f);
            new MeshBuilder().Paint(Look.Mud).Ground(-6f, 6f, -6f, 6f, 12, 12, (x, z) => 0f).Spawn("Floor", null, Look.Get(Look.Surface.Earth));
            Light(new Vector3(1.5f, 2.6f, 2f), new Color(1f, 0.7f, 0.45f), 2.2f, 8f);
            Light(new Vector3(-2f, 2.2f, -2f), new Color(0.5f, 0.6f, 0.9f), 1.4f, 7f);
            Light(new Vector3(-1.5f, 1f, 2.5f), new Color(0.6f, 0.55f, 0.5f), 0.6f, 6f);
        }

        static void Light(Vector3 at, Color c, float intensity, float range)
        {
            var l = new GameObject("StudioLight").AddComponent<Light>();
            l.type = LightType.Point;
            l.transform.position = at;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
        }

        /// <summary>The turtle and the bird, all round, close up, every shell colour, and side by side for scale.</summary>
        static void Models()
        {
            Studio();
            var turtle = TurtleModel.Build(null, 0);
            Vector3 t = new Vector3(0f, 0.55f, 0f);
            Shot("turtle_front", t + new Vector3(0f, 0.15f, 2.2f), t, 40f);
            Shot("turtle_three_quarter", t + new Vector3(1.6f, 0.4f, 1.6f), t, 40f);
            Shot("turtle_side", t + new Vector3(2.2f, 0.1f, 0f), t, 40f);
            Shot("turtle_back_shell", t + new Vector3(-0.6f, 0.9f, -2f), t, 40f);
            Shot("turtle_face_closeup", new Vector3(0.25f, 0.9f, 0.75f), new Vector3(0f, 0.82f, 0f), 35f);
            Object.DestroyImmediate(turtle.gameObject);
            for (int c = 0; c < TurtleModel.ShellColors.Length; c++)
            {
                var one = TurtleModel.Build(null, c, c + 1);
                one.transform.position = new Vector3((c - 2) * 1.0f, 0f, 0f);
                TurtleModel.RestPose(one);
            }
            Shot("turtle_shell_colours", new Vector3(0f, 1.6f, 4.2f), new Vector3(0f, 0.5f, 0f), 50f);
            foreach (var a in Object.FindObjectsByType<CreatureAvatar>(FindObjectsSortMode.None)) Object.DestroyImmediate(a.gameObject);

            var bird = BirdModel.Build(null);
            Vector3 b = new Vector3(0f, 1.2f, 0f);
            Shot("bird_front", b + new Vector3(0f, 0.3f, 3.6f), b, 45f);
            Shot("bird_three_quarter", b + new Vector3(2.6f, 0.5f, 2.6f), b, 45f);
            Shot("bird_side_hunch", b + new Vector3(3.6f, 0.1f, 0f), b, 45f);
            Shot("bird_back_hem", b + new Vector3(-1f, 0.2f, -3.4f), b, 45f);
            Shot("bird_head_and_teeth", new Vector3(0.7f, 1.9f, 1.4f), new Vector3(0f, 1.78f, 0.35f), 35f);
            Shot("bird_talon_hand", bird.rightHand.position + new Vector3(0.4f, 0.25f, 0.45f), bird.rightHand.position, 35f);
            var buddy = TurtleModel.Build(null, 1);
            buddy.transform.position = new Vector3(1.1f, 0f, 0.6f);
            TurtleModel.RestPose(buddy);
            Shot("bird_and_turtle_scale", new Vector3(0.6f, 1.3f, 4.8f), new Vector3(0.5f, 1f, 0f), 45f);
        }

        /// <summary>The lobby from the launch hole, the floor, above, and close to each corner of the drawing.</summary>
        static void Lobby()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Atmosphere.Dark();
            var lobby = LobbyWorld.Build();
            Extinction.Lobby.Terminal.Build(lobby.ComputerSpot);
            Extinction.Lobby.Mannequin.Build(lobby.MannequinSpot).Rebuild();
            Extinction.Lobby.ShopBoard.Build(lobby.transform, new Vector3(1.8f, 0f, -4.6f), 180f);
            var spawn = lobby.Spawn.position;
            Shot("lobby_from_launch_hole", spawn + Vector3.up * 0.8f, new Vector3(2f, 0.5f, 0f));
            Shot("lobby_side_view_like_the_drawing", new Vector3(0.5f, 3.2f, 7.2f), new Vector3(0.5f, 2.5f, 0f), 75f);
            Shot("lobby_from_above", new Vector3(0f, 15f, 0.1f), Vector3.zero, 70f);
            Shot("lobby_desk_and_antenna", new Vector3(-1.5f, 1.4f, -0.2f), lobby.ComputerSpot.position + Vector3.up * 1.2f, 70f);
            Shot("lobby_drop_shafts", new Vector3(3f, 1.6f, -2.8f), new Vector3(3f, 0f, 0.6f));
            Shot("lobby_egg_pile", new Vector3(2.5f, 1.4f, -0.5f), new Vector3(6.1f, 0.8f, -2.6f));
            Shot("lobby_shell_shop", new Vector3(1.8f, 1.2f, -2.2f), new Vector3(1.8f, 1.1f, -4.6f), 70f);
            Shot("lobby_shop_cards_closeup", new Vector3(2.3f, 1.3f, -3.4f), new Vector3(2.3f, 1.25f, -4.6f), 55f);
            Shot("lobby_looking_up_at_antenna", new Vector3(-2.5f, 0.6f, -1.5f), new Vector3(-3.6f, 6.5f, -1.5f), 75f);
        }

        /// <summary>The island: an overview, each zone, the landmarks, and from a turtle's eye height.</summary>
        static void Island()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var island = IslandWorld.Build();
            Vector3 G(float x, float z, float up) => IslandWorld.Ground(x, z, up);
            Shot("island_overview_high", new Vector3(-5f, 75f, -70f), new Vector3(0f, 0f, 0f), 60f);
            Shot("island_overview_from_the_sea", new Vector3(75f, 18f, -10f), new Vector3(0f, 2f, 0f), 60f);
            Shot("island_jungle_floor", G(-30f, -12f, 0.8f), G(-38f, 0f, 2f), 75f);
            Shot("island_jungle_canopy_and_vines", G(-36f, 8f, 0.8f), G(-36f, 14f, 8f), 75f);
            Shot("island_camp_and_burrow", G(6f, 8f, 1.6f), island.HomeBurrow + Vector3.up, 70f);
            Shot("island_nesting_grounds", G(-4f, 8f, 1.2f), G(-2f, 18f, 0.5f), 70f);
            Shot("island_escape_path_start", G(12f, 3f, 0.9f), G(20f, -8f, 0.5f), 75f);
            Shot("island_escape_gully", G(27f, -12f, 0.9f), G(30f, -4f, 0.6f), 75f);
            Shot("island_beach_and_lighthouse", G(36f, 2f, 1.4f), G(47f, 22f, 6f), 70f);
            Shot("island_cliff_skyline", G(-5f, -12f, 1f), G(-5f, 34f, 12f), 75f);
        }

        /// <summary>Renders one picture from a camera at a point looking at another point (1600x900).</summary>
        public static void Shot(string name, Vector3 from, Vector3 lookAt, float fov = 65f)
        {
            var camGo = new GameObject("ShotCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from, Vector3.up));
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
        }
    }
}
