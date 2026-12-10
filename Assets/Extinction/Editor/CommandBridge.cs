using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Runs editor commands inside the editor that's already open, so nobody ever has to close Unity.
    /// Tools outside Unity (Claude on this PC) write commands, one per line, to
    /// <c>Library/ExtinctionCommands/cmd.txt</c> (Library is git-ignored):
    /// <list type="bullet">
    /// <item><c>refresh</c>: import changed files and recompile (the editor only does this by itself when its window has focus).</item>
    /// <item><c>menu Extinction/Take Screenshots</c>: run a menu item.</item>
    /// <item><c>method Namespace.Type.StaticMethod</c>: run a static method with no arguments.</item>
    /// </list>
    /// The file is taken (so each command runs once) and what happened is appended to <c>result.txt</c>
    /// next to it: OK or FAILED, the seconds taken, and the warnings and errors logged meanwhile.
    /// Nothing runs while you're in Play mode, while scripts compile or import, so it never gets in your way.
    /// Idle cost: one file-exists check every 2 seconds.
    /// </summary>
    [InitializeOnLoad]
    public static class CommandBridge
    {
        static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "ExtinctionCommands"));
        static string CommandFile => Path.Combine(Folder, "cmd.txt");
        static string ResultFile => Path.Combine(Folder, "result.txt");
        static double _nextLook;

        static CommandBridge()
        {
            Directory.CreateDirectory(Folder);
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextLook) return;
            _nextLook = EditorApplication.timeSinceStartup + 2.0;
            if (!File.Exists(CommandFile)) return;
            // Busy: try again later (the file stays where it is).
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(CommandFile).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
                File.Delete(CommandFile); // taken: each command runs once
            }
            catch (IOException) { return; } // still being written; next time

            foreach (var line in lines) Run(line);
        }

        static void Run(string line)
        {
            var logged = new List<string>();
            void Capture(string message, string stack, LogType type)
            {
                if (type != LogType.Log) logged.Add($"  {type}: {message}");
            }
            Application.logMessageReceived += Capture;
            var started = DateTime.Now;
            string outcome;
            try
            {
                outcome = Execute(line) ? "OK" : "FAILED";
            }
            catch (Exception e)
            {
                outcome = "FAILED";
                logged.Add("  Exception: " + e);
            }
            finally
            {
                Application.logMessageReceived -= Capture;
            }
            double seconds = (DateTime.Now - started).TotalSeconds;
            File.AppendAllText(ResultFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {outcome} {seconds:0.0}s  {line}\n" +
                                           string.Join("\n", logged.Take(60)) + (logged.Count > 0 ? "\n" : ""));
        }

        static bool Execute(string line)
        {
            if (line == "refresh")
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                return true;
            }
            if (line.StartsWith("menu "))
                return EditorApplication.ExecuteMenuItem(line.Substring(5).Trim());
            if (line.StartsWith("method "))
            {
                string full = line.Substring(7).Trim();
                int dot = full.LastIndexOf('.');
                if (dot < 0) return false;
                var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full.Substring(0, dot))).FirstOrDefault(t => t != null);
                var method = type?.GetMethod(full.Substring(dot + 1), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (method == null) { Debug.LogError("[CommandBridge] No such static method: " + full); return false; }
                method.Invoke(null, null);
                return true;
            }
            Debug.LogError("[CommandBridge] Unknown command: " + line);
            return false;
        }
    }
}
