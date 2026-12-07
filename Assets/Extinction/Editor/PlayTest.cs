using System.Collections.Generic;
using System.Linq;
using Extinction.Game;
using Extinction.Lobby;
using Extinction.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Automatic smoke test of the game modes: plays every mode on every map that supports it as a turtle,
    /// and each mode once as the bird on its first map, in PC mode at 4x speed, and logs what happens (round state, clock, AI on the navmesh and moving, catches,
    /// eggs, waves). Lines start with "[PlayTest]". Menu: Extinction/Play Test All Modes.
    /// Batch: -executeMethod Extinction.EditorTools.PlayTest.RunBatch (no -quit; it exits by itself).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayTest
    {
        const string QueueKey = "Extinction.PlayTest.Queue";
        const string BatchKey = "Extinction.PlayTest.Batch";
        const float RunSeconds = 30f; // real seconds per run (x4 speed = 120 game seconds)

        static float _startedAt;
        static readonly Dictionary<Participant, Vector3> StartPos = new Dictionary<Participant, Vector3>();
        static bool _logged, _revealShot, _countShot, _playShot, _endShot;
        static float _nextLog;

        static PlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Update;
        }

        [MenuItem("Extinction/Play Test All Modes")]
        public static void RunMenu() => Start(false);

        public static void RunBatch() => Start(true);

        static void Start(bool batch)
        {
            var runs = new List<string>();
            foreach (var mode in new[] { GameMode.Purge, GameMode.EggSteal, GameMode.EscapeTheIsland })
            {
                var maps = GameSession.MapsFor(mode);
                foreach (var map in maps) runs.Add($"{mode}|{map}|Turtle");
                runs.Add($"{mode}|{maps[0]}|Bird");
            }
            SessionState.SetString(QueueKey, string.Join(";", runs));
            SessionState.SetBool(BatchKey, batch);
            SessionState.SetBool(DesktopRig.EditorPrefKey, true);
            Next();
        }

        static void Next()
        {
            var queue = SessionState.GetString(QueueKey, "");
            if (string.IsNullOrEmpty(queue))
            {
                Debug.Log("[PlayTest] All runs done.");
                SessionState.EraseString(MapInfo.EditorModeKey);
                PlayFromLobby.Apply(); // pressing Play starts in the Lobby again
                if (SessionState.GetBool(BatchKey, false)) EditorApplication.Exit(0);
                return;
            }
            var runs = queue.Split(';').ToList();
            var run = runs[0];
            runs.RemoveAt(0);
            SessionState.SetString(QueueKey, string.Join(";", runs));
            SessionState.SetString("Extinction.PlayTest.Current", run);
            var parts = run.Split('|');
            var mode = (GameMode)System.Enum.Parse(typeof(GameMode), parts[0]);
            var map = (GameMap)System.Enum.Parse(typeof(GameMap), parts[1]);
            SessionState.SetString(MapInfo.EditorModeKey, mode.ToString()); // MapInfo switches this mode on
            PlayFromLobby.Apply(); // play test runs start on the map, not the Lobby
            EditorSceneManager.OpenScene(MapBuilder.ScenePath(map), OpenSceneMode.Single);
            Debug.Log($"[PlayTest] ===== {GameSession.Title(mode)} on {GameSession.MapTitle(map)} as {parts[2].ToUpperInvariant()} =====");
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                var run = SessionState.GetString("Extinction.PlayTest.Current", "");
                if (string.IsNullOrEmpty(run)) return;
                GameSession.ForcedRole = run.EndsWith("Bird") ? Role.Bird : Role.Turtle;
                Time.timeScale = 4f;
                _startedAt = Time.realtimeSinceStartup;
                _logged = false;
                _revealShot = _countShot = _playShot = _endShot = false;
                _nextLog = 0f;
                StartPos.Clear();
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                if (string.IsNullOrEmpty(SessionState.GetString("Extinction.PlayTest.Current", ""))) return;
                SessionState.SetString("Extinction.PlayTest.Current", "");
                Time.timeScale = 1f;
                EditorApplication.delayCall += Next;
            }
        }

        static void Update()
        {
            if (!EditorApplication.isPlaying || string.IsNullOrEmpty(SessionState.GetString("Extinction.PlayTest.Current", ""))) return;
            var m = GameModeManager.Instance;
            float t = Time.realtimeSinceStartup - _startedAt;
            if (m != null && m.State == RoundState.Playing && StartPos.Count == 0)
                foreach (var p in Participant.All) StartPos[p] = p.Position;
            // Screenshots of the HUD moments (role reveal, result), when there is a graphics device.
            var run = SessionState.GetString("Extinction.PlayTest.Current", "");
            string key = run.Replace("|", "_").ToLowerInvariant();
            if (m != null && !_revealShot && m.State == RoundState.Intro && t > 0.6f)
            {
                _revealShot = true;
                Capture($"hud_role_reveal_{key}");
            }
            if (m != null && !_countShot && m.State == RoundState.Countdown)
            {
                _countShot = true;
                Capture($"hud_countdown_{key}");
            }
            if (m != null && !_playShot && m.State == RoundState.Playing && m.TimeLeft < 1e9f && t > 14f)
            {
                _playShot = true;
                Capture($"hud_playing_{key}");
            }
            if (m != null && !_endShot && m.State == RoundState.Ended)
            {
                _endShot = true;
                Capture($"hud_result_screen_{key}");
            }
            if (t > _nextLog)
            {
                _nextLog = t + 8f;
                Report(m, t);
            }
            if (t > RunSeconds || (m != null && m.State == RoundState.Ended && !_logged))
            {
                if (m != null && m.State == RoundState.Ended) _logged = true;
                Report(m, t);
                Debug.Log($"[PlayTest] Result: {(m != null ? m.State.ToString() : "no manager")}  {GameSession.LastResult}");
                EditorApplication.ExitPlaymode();
            }
        }

        static void Capture(string name)
        {
            var cam = Camera.main;
            if (cam == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB);
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = old;
            System.IO.Directory.CreateDirectory(MapBuilder.MapFolder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(MapBuilder.MapFolder, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("[PlayTest] Screenshot " + name);
        }

        static void Report(GameModeManager m, float t)
        {
            if (m == null) { Debug.Log("[PlayTest] No GameModeManager in the scene!"); return; }
            var all = Participant.All.Where(p => p != null).ToList();
            int turtles = all.Count(p => p.role == Role.Turtle), caught = all.Count(p => p.role == Role.Turtle && p.Caught);
            int agents = 0, onMesh = 0, moved = 0;
            foreach (var p in all)
            {
                var a = p.GetComponent<NavMeshAgent>();
                if (a == null) continue;
                agents++;
                if (a.enabled && a.isOnNavMesh) onMesh++;
                if (StartPos.TryGetValue(p, out var s) && (p.Position - s).magnitude > 1.5f) moved++;
            }
            var local = m.LocalPlayer;
            string extra = "";
            if (m is EggStealMode egg && egg.eggs != null)
                extra = "  eggs: " + string.Join(",", egg.eggs.Select(e => e != null ? e.State.ToString() : "null"));
            Debug.Log($"[PlayTest] t={t:F0}s state={m.State} clock={GameModeManager.Clock(m.TimeLeft)} local={local?.role} caught={local?.Caught} " +
                      $"turtles={turtles} caughtTurtles={caught} agents={agents} onNavMesh={onMesh} moved={moved} ghosts={Object.FindObjectsByType<GhostTurtle>(FindObjectsSortMode.None).Length}{extra}");
        }
    }
}
