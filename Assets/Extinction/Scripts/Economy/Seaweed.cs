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
    /// The currency: seaweed. New players start with some. In PC mode it is infinite.
    /// Award at round end with <see cref="AwardRound"/>.
    /// </summary>
    public static class Seaweed
    {
        public const int StartingBalance = 100;
        public const int WinReward = 50;
        public const int PlayReward = 10;

        public static event Action<int> Changed;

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

        public static string Label => Infinite ? "∞" : Balance.ToString();

        public static bool CanAfford(int price) => Infinite || Balance >= price;

        public static void Add(int amount)
        {
            if (amount <= 0) return;
            int b = Balance + amount;
            _balance = b;
            Store.Save(b);
            Changed?.Invoke(b);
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

        /// <summary>Hook for the end of a round. Returns what was awarded.</summary>
        public static int AwardRound(bool won)
        {
            int amount = won ? WinReward : PlayReward;
            Add(amount);
            return amount;
        }
    }
}
