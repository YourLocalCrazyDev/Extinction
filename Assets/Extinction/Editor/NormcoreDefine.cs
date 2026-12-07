using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Switches the NORMCORE scripting define on when the Normcore package is in the project (and off when
    /// it isn't), so the multiplayer code only compiles when Normcore is there and the game always builds.
    /// </summary>
    [InitializeOnLoad]
    public static class NormcoreDefine
    {
        const string Define = "NORMCORE";
        static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.Standalone, NamedBuildTarget.Android };

        static NormcoreDefine()
        {
            bool present = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Normal.Realtime");
            foreach (var target in Targets)
            {
                var defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d => d.Length > 0).ToList();
                bool has = defines.Contains(Define);
                if (has == present) continue;
                if (present) defines.Add(Define); else defines.Remove(Define);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
                Debug.Log($"[Extinction] Normcore {(present ? "found: multiplayer code on" : "not found: multiplayer code off")} ({target.TargetName}).");
            }
        }
    }
}
