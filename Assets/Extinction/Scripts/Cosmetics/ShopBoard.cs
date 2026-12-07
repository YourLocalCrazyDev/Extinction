using Extinction.Economy;
using TMPro;
using Extinction.UI;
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

        void Awake()
        {
            if (label != null) UiTheme.Style(label, TextKind.Title, UiTheme.Cream);
        }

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
            string green = UiTheme.Html(UiTheme.Seaweed), sun = UiTheme.Html(UiTheme.Sun);
            string money = Seaweed.Infinite ? $"<color={green}>PC MODE: ALL FREE</color>" : $"SEAWEED <color={green}>{Seaweed.Balance}</color>";
            label.text = $"<color={sun}>{title}</color>\n<size=42%>poke an item to buy / wear it   {money}</size>";
        }
    }
}
