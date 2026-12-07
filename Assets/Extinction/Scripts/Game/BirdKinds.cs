using System;
using System.Collections.Generic;
using Extinction.Economy;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>The birds you can play as. Each has its own model (all legless) and special move.</summary>
    public enum BirdKind { Vulture = 0, Frigatebird = 1, Shrike = 2, Owl = 3, Gull = 4 }

    /// <summary>Everything that differs between birds: price, the special move and its numbers.</summary>
    public class BirdInfo
    {
        public BirdKind kind;
        public string name;
        /// <summary>Seaweed to unlock (0 = everyone has it). A round pays about 10-20, so 150-240 is 10-20 rounds.</summary>
        public int price;
        /// <summary>The special move's name (shown on the HUD) and a one-line description.</summary>
        public string ability, blurb;
        public float cooldown;
        /// <summary>How far (m) you must yank a grabbed flipper to rip it off. Smaller = easier.</summary>
        public float ripPull = 0.35f;
        /// <summary>Squeezes a held turtle into a catch faster (PlayerGrab.ShrikeSqueezeSeconds instead of BirdSqueezeSeconds).</summary>
        public bool fastSqueeze;
        /// <summary>No touch thuds or screeches from this bird (the owl).</summary>
        public bool silent;
    }

    /// <summary>
    /// The bird catalogue, which ones you own (bought with seaweed, saved in PlayerPrefs) and which one
    /// you play. The Vulture is free; in PC test mode every bird is unlocked. Pick on the lobby computer
    /// (BIRD key) and buy with ENTER.
    /// </summary>
    public static class BirdKinds
    {
        public static readonly BirdInfo[] All =
        {
            new BirdInfo { kind = BirdKind.Vulture, name = "VULTURE", price = 0, ability = "DIVE", cooldown = 6f,
                blurb = "balanced: a fast diving lunge" },
            new BirdInfo { kind = BirdKind.Frigatebird, name = "FRIGATEBIRD", price = 150, ability = "GLIDE DASH", cooldown = 5f,
                blurb = "a long, fast glide" },
            new BirdInfo { kind = BirdKind.Owl, name = "OWL", price = 180, ability = "NIGHT EYES", cooldown = 9f, silent = true,
                blurb = "silent; briefly sees turtles through walls" },
            new BirdInfo { kind = BirdKind.Gull, name = "GULL", price = 200, ability = "STUN SCREECH", cooldown = 8f,
                blurb = "a screech that stuns turtles nearby" },
            new BirdInfo { kind = BirdKind.Shrike, name = "SHRIKE", price = 240, ability = "IMPALE", cooldown = 7f, ripPull = 0.2f, fastSqueeze = true,
                blurb = "squeezes fast, rips flippers fast" },
        };

        const string SelectedKey = "Extinction.Bird";
        const string OwnedKey = "Extinction.BirdsOwned";

        /// <summary>Raised when the selected bird changes (the lobby screen, the rig's model).</summary>
        public static event Action Changed;

        public static BirdInfo Get(BirdKind kind) => Array.Find(All, b => b.kind == kind) ?? All[0];

        /// <summary>The bird the local player plays (falls back to the Vulture if it isn't owned).</summary>
        public static BirdKind Selected
        {
            get
            {
                var k = (BirdKind)PlayerPrefs.GetInt(SelectedKey, 0);
                return Owns(k) ? k : BirdKind.Vulture;
            }
            set
            {
                PlayerPrefs.SetInt(SelectedKey, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>The numbers that apply to this participant: the local player's chosen bird (or the default).</summary>
        public static BirdInfo Current(Participant p) => p == null ? Get(BirdKind.Vulture) : p.isLocal ? Get(Selected) : Get((BirdKind)p.BirdKindIndex);

        static HashSet<int> _owned;
        static HashSet<int> Owned
        {
            get
            {
                if (_owned != null) return _owned;
                _owned = new HashSet<int>();
                foreach (var s in PlayerPrefs.GetString(OwnedKey, "").Split(','))
                    if (int.TryParse(s, out int i)) _owned.Add(i);
                return _owned;
            }
        }

        /// <summary>Free birds, bought birds, and every bird in PC test mode.</summary>
        public static bool Owns(BirdKind kind) => Get(kind).price == 0 || Seaweed.Infinite || Owned.Contains((int)kind);

        /// <summary>Buys a bird with seaweed. False if you can't afford it (or already own it).</summary>
        public static bool Buy(BirdKind kind)
        {
            if (Owns(kind)) return false;
            if (!Seaweed.TrySpend(Get(kind).price)) return false;
            Owned.Add((int)kind);
            PlayerPrefs.SetString(OwnedKey, string.Join(",", Owned));
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }
    }
}
