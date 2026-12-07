using System;
using System.Collections.Generic;
using Extinction.Economy;
using UnityEngine;

namespace Extinction.Cosmetics
{
    /// <summary>
    /// The local player's cosmetics: which ones they own and which they're wearing (one per slot).
    /// Saved in PlayerPrefs. In PC mode (Seaweed.Infinite) everything counts as owned, so you can
    /// try everything on for free. Anything that shows cosmetics listens to <see cref="Changed"/>
    /// instead of checking every frame.
    /// </summary>
    public static class CosmeticState
    {
        const string OwnedKey = "Extinction.Cosmetics.Owned";
        const string EquippedKey = "Extinction.Cosmetics.Equipped.";

        /// <summary>Fired whenever something is bought, put on or taken off.</summary>
        public static event Action Changed;

        static HashSet<string> _owned;

        static HashSet<string> OwnedSet
        {
            get
            {
                if (_owned != null) return _owned;
                _owned = new HashSet<string>();
                foreach (var id in PlayerPrefs.GetString(OwnedKey, "").Split(','))
                    if (!string.IsNullOrEmpty(id)) _owned.Add(id);
                return _owned;
            }
        }

        /// <summary>True if you own it (or everything is unlocked in PC mode).</summary>
        public static bool Owns(string id) => Seaweed.Infinite || OwnedSet.Contains(id);

        /// <summary>The id worn in a slot, or "" for nothing.</summary>
        public static string Equipped(CosmeticSlot slot) => PlayerPrefs.GetString(EquippedKey + slot, "");

        public static bool IsWearing(string id) =>
            CosmeticCatalog.Instance?.Find(id) is CosmeticItem item && Equipped(item.slot) == id;

        /// <summary>Buys the item with seaweed (free in PC mode). False if you can't afford it.</summary>
        public static bool TryBuy(CosmeticItem item)
        {
            if (item == null) return false;
            if (Owns(item.id)) return true;
            if (!Seaweed.TrySpend(item.price)) return false;
            OwnedSet.Add(item.id);
            PlayerPrefs.SetString(OwnedKey, string.Join(",", OwnedSet));
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        public static void Equip(CosmeticItem item)
        {
            if (item == null || !Owns(item.id)) return;
            PlayerPrefs.SetString(EquippedKey + item.slot, item.id);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void Unequip(CosmeticSlot slot)
        {
            PlayerPrefs.SetString(EquippedKey + slot, "");
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Lets other code (e.g. seaweed going infinite in PC mode) ask everything to refresh.</summary>
        public static void NotifyChanged() => Changed?.Invoke();
    }
}
