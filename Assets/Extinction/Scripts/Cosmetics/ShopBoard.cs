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

        UiJuice _juice;

        // The balance changed (a purchase, or rewards from the last round): refresh and give the sign a bump.
        void OnSeaweed(int _)
        {
            UpdateLabel();
            if (label == null) return;
            if (_juice == null) _juice = label.gameObject.AddComponent<UiJuice>();
            _juice.Pop(0.15f);
        }

        void UpdateLabel()
        {
            if (label == null) return;
            string green = UiTheme.Html(UiTheme.Seaweed), sun = UiTheme.Html(UiTheme.Sun);
            string money = Seaweed.Infinite ? $"<color={green}>PC MODE: ALL FREE</color>" : $"SEAWEED <color={green}>{Seaweed.Balance}</color>";
            // Brand-new players have nothing yet: say how to earn it instead of how to buy.
            string how = !Seaweed.Infinite && Seaweed.Balance == 0 ? "play rounds to earn seaweed" : "poke an item to buy / wear it";
            label.text = $"<color={sun}>{title}</color>\n<size=42%>{how}   {money}</size>";
        }
    }
}
