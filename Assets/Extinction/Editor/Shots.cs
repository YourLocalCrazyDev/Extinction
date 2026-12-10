using System.Collections.Generic;
using System.IO;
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
                Lobby();
            }
            finally
            {
                if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            Debug.Log("[Extinction] Screenshots saved to " + Folder);
        }

        /// <summary>The lobby from the launch hole, the floor, above, and close to each corner of the drawing.</summary>
        static void Lobby()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Atmosphere.Dark();
            var lobby = LobbyWorld.Build();
            var spawn = lobby.Spawn.position;
            Shot("lobby_from_launch_hole", spawn + Vector3.up * 0.8f, new Vector3(2f, 0.5f, 0f));
            Shot("lobby_side_view_like_the_drawing", new Vector3(0.5f, 3.2f, 7.2f), new Vector3(0.5f, 2.5f, 0f), 75f);
            Shot("lobby_from_above", new Vector3(0f, 15f, 0.1f), Vector3.zero, 70f);
            Shot("lobby_desk_and_antenna", new Vector3(-1.5f, 1.4f, -0.2f), lobby.ComputerSpot.position + Vector3.up * 1.2f, 70f);
            Shot("lobby_drop_shafts", new Vector3(3f, 1.6f, -2.8f), new Vector3(3f, 0f, 0.6f));
            Shot("lobby_egg_pile", new Vector3(2.5f, 1.4f, -0.5f), new Vector3(6.1f, 0.8f, -2.6f));
            Shot("lobby_looking_up_at_antenna", new Vector3(-2.5f, 0.6f, -1.5f), new Vector3(-3.6f, 6.5f, -1.5f), 75f);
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
