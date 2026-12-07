using System;
using UnityEngine;

namespace Extinction.Economy
{
    /// <summary>Where the seaweed balance lives. PlayerPrefs for now; swap in a cloud save later.</summary>
    public interface ISeaweedStore
    {
        bool TryLoad(out int balance);
        void Save(int balance);
    }

    public class PlayerPrefsSeaweedStore : ISeaweedStore
    {
        const string Key = "Extinction.Seaweed";

        public bool TryLoad(out int balance)
        {
            balance = PlayerPrefs.GetInt(Key, -1);
            return balance >= 0;
        }

        public void Save(int balance)
        {
            PlayerPrefs.SetInt(Key, balance);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// The currency: seaweed. You earn it by playing (see the reward table below) and spend it in the
    /// Shell Shop. VR players start with none; the balance is saved between sessions (PlayerPrefs).
    /// In PC test mode it is infinite: rewards still pop up so you can see them, but nothing is banked.
    /// Every reward goes through <see cref="Award"/>, which raises <see cref="Awarded"/> for the
    /// "+N seaweed" popups on the HUD.
    /// </summary>
    public static class Seaweed
    {
        /// <summary>New VR players start with nothing and earn everything.</summary>
        public const int StartingBalance = 0;

        // ---- Reward table. A typical round pays about 10 to 20; shop items cost 35 to 75 (3 to 6 rounds).
        /// <summary>Taking part in a round at all, win or lose.</summary>
        public const int PlayReward = 2;
        /// <summary>A turtle still uncaught when the round ends.</summary>
        public const int SurviveReward = 6;
        /// <summary>Your side won.</summary>
        public const int WinReward = 8;
        /// <summary>Each egg you carry into the burrow (Egg Steal).</summary>
        public const int EggReward = 4;
        /// <summary>Each wave you reach the ocean (Escape the Island).</summary>
        public const int OceanReward = 3;
        /// <summary>Each turtle you catch as the bird.</summary>
        public const int CatchReward = 3;
        /// <summary>Once per calendar day, on your first finished round.</summary>
        public const int DailyBonus = 10;

        const string DailyKey = "Extinction.Seaweed.LastDailyBonus";

        /// <summary>Raised with the new balance whenever it changes (shop signs, price tags, the HUD counter).</summary>
        public static event Action<int> Changed;
        /// <summary>Raised for every reward: (amount, reason). The HUD shows a "+N seaweed" popup for it.</summary>
        public static event Action<int, string> Awarded;

        /// <summary>Set by the PC test rig (or anything else) to make seaweed infinite.</summary>
        public static bool Infinite
        {
            get => _infinite;
            set
            {
                if (_infinite == value) return;
                _infinite = value;
                Changed?.Invoke(Balance); // shop signs and price tags refresh
            }
        }

        static bool _infinite;

        static ISeaweedStore _store;
        static int _balance = -1;

        public static ISeaweedStore Store
        {
            get => _store ??= new PlayerPrefsSeaweedStore();
            set { _store = value; _balance = -1; }
        }

        public static int Balance
        {
            get
            {
                if (_balance < 0)
                {
                    if (!Store.TryLoad(out _balance))
                    {
                        _balance = StartingBalance;
                        Store.Save(_balance);
                    }
                }
                return _balance;
            }
        }

        /// <summary>The balance as shown on signs and the HUD ("∞" in PC mode).</summary>
        public static string Label => Infinite ? "∞" : Balance.ToString();

        public static bool CanAfford(int price) => Infinite || Balance >= price;

        /// <summary>Adds seaweed to the saved balance (not in PC mode, where it is infinite anyway).</summary>
        public static void Add(int amount)
        {
            if (amount <= 0 || Infinite) return;
            int b = Balance + amount;
            _balance = b;
            Store.Save(b);
            Changed?.Invoke(b);
        }

        /// <summary>
        /// Gives a reward: banks it (unless infinite) and raises <see cref="Awarded"/> so the HUD pops
        /// "+N seaweed" with the reason under it. Returns the amount.
        /// </summary>
        public static int Award(int amount, string reason)
        {
            if (amount <= 0) return 0;
            Add(amount);
            Awarded?.Invoke(amount, reason);
            return amount;
        }

        public static bool TrySpend(int price)
        {
            if (Infinite) return true;
            if (Balance < price) return false;
            _balance = Balance - price;
            Store.Save(_balance);
            Changed?.Invoke(_balance);
            return true;
        }

        /// <summary>
        /// End of a round: pays for playing, surviving (turtles only), winning and the daily bonus,
        /// each as its own popup. Mid-round rewards (eggs, the ocean, catches) are paid as they happen.
        /// Returns the total paid here.
        /// </summary>
        public static int AwardRound(bool won, bool survived)
        {
            int total = Award(PlayReward, "round played");
            if (survived) total += Award(SurviveReward, "survived");
            if (won) total += Award(WinReward, "team win");
            // PC test mode never claims the daily bonus, so testing doesn't use up the real one.
            if (!Infinite && TryClaimDaily()) total += Award(DailyBonus, "first round today");
            return total;
        }

        /// <summary>True (once per local calendar day) when the daily first-round bonus is due; marks it claimed.</summary>
        static bool TryClaimDaily()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (PlayerPrefs.GetString(DailyKey, "") == today) return false;
            PlayerPrefs.SetString(DailyKey, today);
            PlayerPrefs.Save();
            return true;
        }
    }
}
