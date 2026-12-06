using System.IO;
using Extinction.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Renders preview shots of the lobby from eye height into &lt;project&gt;/Screenshots (git-ignored).
    /// Needs a graphics device: run the editor normally or batchmode WITHOUT -nographics.
    /// </summary>
    public static class ScreenshotTaker
    {
        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));

        [MenuItem("Extinction/Take Lobby Screenshots")]
        public static void TakeLobbyShots()
        {
            Directory.CreateDirectory(Folder);
            ShaderUtil.allowAsyncCompilation = false;
            Object.FindFirstObjectByType<StyleEnvironment>()?.Apply();

            float Eye(float x, float z) => LobbyBuilder.Height(x, z) + 1.55f;
            var spawn = LobbyBuilder.SpawnXZ;
            var pc = LobbyBuilder.ComputerXZ;
            var cos = LobbyBuilder.CosmeticsXZ;

            Shot("lobby_from_spawn", new Vector3(spawn.x, Eye(spawn.x, spawn.z - 1.2f), spawn.z - 1.2f), new Vector3(0f, 1.1f, 7.5f));
            Shot("lobby_computer_nook", new Vector3(pc.x + 3.2f, Eye(pc.x + 3.2f, pc.z - 1.4f), pc.z - 1.4f), new Vector3(pc.x, LobbyBuilder.Height(pc.x, pc.z) + 1.0f, pc.z));
            Shot("lobby_turtles", new Vector3(cos.x - 1.9f, Eye(cos.x - 1.9f, cos.z - 0.6f) - 0.2f, cos.z - 0.6f), new Vector3(cos.x, LobbyBuilder.Height(cos.x, cos.z) + 1.05f, cos.z));
            Shot("lobby_overview", new Vector3(8.5f, 7.5f, -12.5f), new Vector3(-1f, 0.5f, 3f), 60f);
            Debug.Log("[Extinction] Screenshots saved to " + Folder);
        }

        static void Shot(string name, Vector3 position, Vector3 lookAt, float fov = 70f)
        {
            const int width = 1600, height = 900;
            var go = new GameObject("ScreenshotCamera");
            try
            {
                go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.03f;
                cam.farClipPlane = 450f;
                cam.clearFlags = CameraClearFlags.Skybox;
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

                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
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
        /// <summary>Look + turtle + lobby + screenshots in one go (used by batch builds).</summary>
        [MenuItem("Extinction/Build Everything")]
        public static void BuildEverything()
        {
            StyleKit.BuildAll();
            TurtleBuilder.Build();
            LobbyBuilder.Build();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                ScreenshotTaker.TakeLobbyShots();
            else
                Debug.LogWarning("[Extinction] No graphics device (-nographics): skipping screenshots.");
        }
    }
}
