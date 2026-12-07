using Extinction.Economy;
using TMPro;
using UnityEngine;

namespace Extinction.Cosmetics
{
    /// <summary>
    /// The sign over the lobby shop: its name, how to use it and your seaweed balance.
    /// Updates when seaweed changes (no polling).
    /// </summary>
    public class ShopBoard : MonoBehaviour
    {
        public TextMeshPro label;
        public string title = "SHELL SHOP";

        void OnEnable()
        {
            Seaweed.Changed += OnSeaweed;
            CosmeticState.Changed += UpdateLabel;
            UpdateLabel();
        }

        void OnDisable()
        {
            Seaweed.Changed -= OnSeaweed;
            CosmeticState.Changed -= UpdateLabel;
        }

        void OnSeaweed(int _) => UpdateLabel();

        void UpdateLabel()
        {
            if (label == null) return;
            string money = Seaweed.Infinite ? "PC mode: everything free" : $"your seaweed: {Seaweed.Balance}";
            label.text = $"{title}\n<size=45%>poke an item to buy / wear it  ·  {money}</size>";
        }
    }
}
