using Extinction.Player;
using Extinction.UI;
using Extinction.World;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Seaweed, the currency: earned by playing (+2 a round, +6 surviving, +8 winning, +4 per egg brought home,
    /// +3 reaching the sea, +3 per catch as the bird) and spent in the shop. Saved on this device.
    /// On a PC (BOT MODE) it's infinite and everything is unlocked.
    /// </summary>
    public static class Seaweed
    {
        public const int Round = 2, Survive = 6, Win = 8, Egg = 4, Sea = 3, Catch = 3;

        public static bool Infinite => PlayerRig.Local != null && !PlayerRig.Local.IsVr;

        public static int Balance
        {
            get => PlayerPrefs.GetInt("ext.seaweed", 0);
            private set { PlayerPrefs.SetInt("ext.seaweed", value); PlayerPrefs.Save(); }
        }

        public static string Label => Infinite ? "SEAWEED  INFINITE" : $"SEAWEED  {Balance}";

        /// <summary>Earns some, with a little "+N reason" on the HUD.</summary>
        public static void Earn(int amount, string reason)
        {
            if (!Infinite) Balance += amount;
            Hud.Coins($"+{amount} {reason.ToUpperInvariant()}   {Label}");
        }

        public static bool Spend(int price)
        {
            if (Infinite) return true;
            if (Balance < price) return false;
            Balance -= price;
            return true;
        }
    }
}
