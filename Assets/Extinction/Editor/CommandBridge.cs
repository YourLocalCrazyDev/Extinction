using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Lets tools outside Unity (Claude on this PC) run editor commands in the editor that's already open,
    /// so nobody has to close Unity for a rebuild. Every ~2 seconds it looks for
    /// <c>Library/ExtinctionCommands/cmd.txt</c> (Library is git-ignored). Each line is one command:
    /// <list type="bullet">
    /// <item><c>refresh</c>: import changed files and recompile scripts (the editor normally only does this
    /// when its window gets focus).</item>
    /// <item><c>menu Extinction/Build Everything</c>: runs a menu item.</item>
    /// <item><c>method Extinction.EditorTools.BuildAllTools.BatchShotsOnly</c>: runs a static method.</item>
    /// <item><c>build-player D:/path/Game.exe</c>: builds a Windows player of the scenes in Build Settings.</item>
    /// </list>
    /// It takes the file (so each command runs once), runs the lines in order, and appends what happened
    /// (OK / FAILED, the time taken, and the warnings and errors logged meanwhile) to
    /// <c>Library/ExtinctionCommands/result.txt</c>. Commands wait while you're in Play mode, while scripts
    /// compile, or while an open scene has unsaved changes (so nothing of yours is thrown away), and it
    /// puts back the scene you had open afterwards. The check itself is one file-exists test, so it costs
    /// nothing while idle.
    /// </summary>
    [InitializeOnLoad]
    public static class CommandBridge
    {
        static readonly string Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "ExtinctionCommands"));
        static string CmdFile => Path.Combine(Dir, "cmd.txt");
        static string ResultFile => Path.Combine(Dir, "result.txt");
        static double _nextCheck;
        static string _waitingWhy;

        static CommandBridge()
        {
            Directory.CreateDirectory(Dir);
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + 2.0;
            if (!File.Exists(CmdFile)) return;

            string why = EditorApplication.isPlayingOrWillChangePlaymode ? "in Play mode"
                : EditorApplication.isCompiling ? "compiling"
                : EditorApplication.isUpdating ? "importing"
                : AnySceneDirty() ? "an open scene has unsaved changes"
                : null;
            // A plain refresh is always safe (it doesn't touch scenes); everything else waits.
            string[] lines = File.ReadAllLines(CmdFile).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
            bool onlyRefresh = lines.All(l => l == "refresh");
            if (why != null && !(onlyRefresh && why == "an open scene has unsaved changes"))
            {
                if (why != _waitingWhy) Append($"{Stamp()} WAITING ({why})");
                _waitingWhy = why;
                return;
            }
            _waitingWhy = null;
            File.Delete(CmdFile);

            var openScenes = Enumerable.Range(0, EditorSceneManager.sceneCount)
                .Select(i => EditorSceneManager.GetSceneAt(i).path).Where(p => !string.IsNullOrEmpty(p)).ToList();
            bool touchedScenes = false;
            foreach (var line in lines)
            {
                if (line != "refresh") touchedScenes = true;
                Run(line);
            }
            if (touchedScenes && openScenes.Count > 0 && File.Exists(openScenes[0]) && !AnySceneDirty())
            {
                // Put the editor back on the scene(s) you had open.
                EditorSceneManager.OpenScene(openScenes[0], OpenSceneMode.Single);
                foreach (var extra in openScenes.Skip(1))
                    if (File.Exists(extra)) EditorSceneManager.OpenScene(extra, OpenSceneMode.Additive);
            }
        }

        static bool AnySceneDirty()
        {
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) return true;
            return false;
        }

        static void Run(string line)
        {
            var log = new List<string>();
            void Capture(string msg, string stack, LogType type)
            {
                if (type == LogType.Log && !msg.StartsWith("[Extinction]") && !msg.StartsWith("[PlayTest]")) return;
                log.Add($"  {type}: {msg.Split('\n')[0]}");
            }
            Application.logMessageReceived += Capture;
            var start = DateTime.Now;
            string outcome;
            try
            {
                int space = line.IndexOf(' ');
                string verb = space < 0 ? line : line.Substring(0, space);
                string arg = space < 0 ? "" : line.Substring(space + 1).Trim();
                switch (verb)
                {
                    case "refresh":
                        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                        outcome = "OK";
                        break;
                    case "menu":
                        outcome = EditorApplication.ExecuteMenuItem(arg) ? "OK" : "FAILED (no such menu item)";
                        break;
                    case "method":
                        outcome = InvokeStatic(arg);
                        break;
                    case "build-player":
                        outcome = BuildPlayer(arg);
                        break;
                    default:
                        outcome = "FAILED (unknown command)";
                        break;
                }
            }
            catch (Exception e)
            {
                outcome = "FAILED (" + (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message + ")";
            }
            finally
            {
                Application.logMessageReceived -= Capture;
            }
            if (outcome == "OK" && log.Any(l => l.StartsWith("  Error") || l.StartsWith("  Exception")))
                outcome = "OK (with errors logged)";
            Append($"{Stamp()} {outcome} [{(DateTime.Now - start).TotalSeconds:F0}s] {line}");
            foreach (var l in log.Take(200)) Append(l);
        }

        static string InvokeStatic(string fullName)
        {
            int dot = fullName.LastIndexOf('.');
            string typeName = fullName.Substring(0, dot), methodName = fullName.Substring(dot + 1);
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName)).FirstOrDefault(t => t != null);
            if (type == null) return "FAILED (no such type)";
            var method = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (method == null) return "FAILED (no such static method without parameters)";
            method.Invoke(null, null);
            return "OK";
        }

        /// <summary>A Windows player of every scene in Build Settings (for testing online with two copies).</summary>
        static string BuildPlayer(string exePath)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var s = report.summary;
            return s.result == BuildResult.Succeeded
                ? $"OK ({s.totalErrors} errors, {s.totalSize / (1024 * 1024)} MB)"
                : $"FAILED ({s.result}, {s.totalErrors} errors)";
        }

        static string Stamp() => DateTime.Now.ToString("HH:mm:ss");

        static void Append(string text) => File.AppendAllText(ResultFile, text + Environment.NewLine);
    }
}
