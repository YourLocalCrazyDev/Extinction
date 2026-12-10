using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Core
{
    /// <summary>
    /// Things the whole game shares: physics layers, whether a VR headset is running, and the
    /// command-line switches. Nothing here has state worth saving.
    /// </summary>
    public static class GameInfo
    {
        /// <summary>The player's own body and hands (layer 8 in Project Settings > Tags and Layers).</summary>
        public const int PlayerLayer = 8;

        /// <summary>Everything a hand can push off or a body can stand on: all layers but the player's own and triggers' "Ignore Raycast".</summary>
        public static int SolidMask => ~((1 << PlayerLayer) | (1 << 2));

        /// <summary>
        /// Is a VR headset running? False on a PC with no headset (that's BOT MODE), or when the game was
        /// started with <c>-desktop</c>. <c>-vr</c> forces VR on.
        /// </summary>
        public static bool VrActive
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                if (System.Array.IndexOf(args, "-desktop") >= 0) return false;
                if (System.Array.IndexOf(args, "-vr") >= 0) return true;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("Extinction.ForcePc", false)) return false;
#endif
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                foreach (var d in displays) if (d.running) return true;
                return false;
            }
        }
    }
}
