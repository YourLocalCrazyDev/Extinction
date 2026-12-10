using UnityEngine;

namespace Extinction.Core
{
    /// <summary>
    /// The player's own choices, saved on this device: name, shell colour, blood on/off, muted.
    /// Changed on the lobby computer; read everywhere.
    /// </summary>
    public static class Settings
    {
        // Grim, made-up names: the NAME key steps through them (no keyboard needed in VR).
        static readonly string[] Names =
        {
            "ROTJAW", "GRAVELSHELL", "MUDCLAW", "ASHBACK", "GRIMSNAP", "SILTFANG", "BONEPADDLE", "SCABHIDE",
            "DUSKCRAWL", "MIREMAW", "CRACKSHELL", "SOOTFLIP", "GRUBTOOTH", "RUSTPLATE", "HOLLOWEYE", "WORMSHANK",
        };

        public static string PlayerName
        {
            get
            {
                if (!PlayerPrefs.HasKey("ext.name")) PlayerName = Names[Random.Range(0, Names.Length)]; // pick once, then keep it
                return PlayerPrefs.GetString("ext.name");
            }
            set { PlayerPrefs.SetString("ext.name", value); PlayerPrefs.Save(); }
        }

        /// <summary>Steps to the next name in the list.</summary>
        public static void NextName()
        {
            int i = System.Array.IndexOf(Names, PlayerName);
            PlayerName = Names[(i + 1 + Names.Length) % Names.Length];
        }

        public static int ShellColor
        {
            get => PlayerPrefs.GetInt("ext.shell", 0);
            set { PlayerPrefs.SetInt("ext.shell", value); PlayerPrefs.Save(); }
        }

        /// <summary>Blood on (the default) or off (dust puffs instead), for younger players.</summary>
        public static bool Blood
        {
            get => PlayerPrefs.GetInt("ext.blood", 1) == 1;
            set { PlayerPrefs.SetInt("ext.blood", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>PC BOT MODE perk: the next round's role (B bird, T turtle, R random = null). Not saved.</summary>
        public static bool? NextRoundBird;

        public static bool Muted
        {
            get => PlayerPrefs.GetInt("ext.muted", 0) == 1;
            set { PlayerPrefs.SetInt("ext.muted", value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
