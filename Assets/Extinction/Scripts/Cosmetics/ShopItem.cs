using Extinction.Economy;
using Extinction.Game;
using Extinction.Lobby;
using TMPro;
using Extinction.UI;
using UnityEngine;

namespace Extinction.Cosmetics
{
    /// <summary>
    /// One cosmetic on a little pedestal at the lobby shop. Poke it with a flipper tip (VR) or click it
    /// (PC mode): if you don't own it, it buys it with seaweed and puts it on; if you own it, it puts it
    /// on or takes it off. The price tag says what a poke will do. The model on top slowly turns.
    /// Refreshes only when seaweed or cosmetics change (no per-frame checks).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ShopItem : MonoBehaviour, IPokeable
    {
        public string itemId;
        [Tooltip("The model on top of the pedestal, which turns slowly.")]
        public Transform display;
        public TextMeshPro priceTag;
        public float spinSpeed = 30f;
        public float cooldown = 0.35f;

        float _lastPress = -10f;
        float _flashUntil;
        string _flash;

        CosmeticItem Item => CosmeticCatalog.Instance?.Find(itemId);

        SpriteRenderer _tagCard, _seaweedIcon;
        UiJuice _juice;

        void Awake()
        {
            // The price tag as a little sand card with pixel text and a seaweed coin.
            if (priceTag == null) return;
            UiTheme.Style(priceTag, TextKind.Ink);
            priceTag.sortingOrder = 2;
            var size = priceTag.rectTransform.sizeDelta + new Vector2(0.04f, 0.03f);
            var glow = UiTheme.Panel(priceTag.transform, "TagGlow", new Vector3(0f, 0f, 0.008f), size + new Vector2(0.04f, 0.04f), PanelStyle.Glow, 0.02f, 0);
            _tagCard = UiTheme.Panel(priceTag.transform, "TagCard", new Vector3(0f, 0f, 0.004f), size, PanelStyle.Sand, 0.012f, 1);
            _seaweedIcon = UiTheme.IconObject(priceTag.transform, UiTheme.Icon.Seaweed, new Vector3(-size.x * 0.5f + 0.035f, -0.025f, -0.002f), 0.04f, 3);
            _juice = gameObject.AddComponent<UiJuice>();
            _juice.target = display != null ? display : transform;
            _juice.glowSprite = glow;
        }

        void OnEnable()
        {
            CosmeticState.Changed += UpdateTag;
            Seaweed.Changed += OnSeaweed;
            UpdateTag();
        }

        void OnDisable()
        {
            CosmeticState.Changed -= UpdateTag;
            Seaweed.Changed -= OnSeaweed;
        }

        void OnSeaweed(int _) => UpdateTag();

        void OnTriggerEnter(Collider other)
        {
            var tip = other.GetComponent<Fingertip>();
            if (tip != null) Poke(tip);
        }

        public void Poke(Fingertip tip)
        {
            if (Time.time - _lastPress < cooldown) return;
            _lastPress = Time.time;
            if (tip != null) tip.Haptic();
            if (_juice != null) _juice.Press();
            var item = Item;
            if (item == null) return;

            if (!CosmeticState.Owns(item.id))
            {
                if (CosmeticState.TryBuy(item))
                {
                    CosmeticState.Equip(item);
                    Sfx.Play(Sfx.Jingle, transform.position, 0.7f, 1.2f);
                }
                else
                {
                    Flash("need " + item.price);
                    Sfx.Play(Sfx.Beep, transform.position, 0.5f, 0.6f);
                }
            }
            else if (CosmeticState.IsWearing(item.id))
            {
                CosmeticState.Unequip(item.slot);
                Sfx.Play(Sfx.Pickup, transform.position, 0.6f, 0.8f);
            }
            else
            {
                CosmeticState.Equip(item);
                Sfx.Play(Sfx.Pickup, transform.position, 0.6f, 1.1f);
            }
        }

        void Flash(string text)
        {
            _flash = text;
            _flashUntil = Time.time + 1.2f;
            UpdateTag();
            CancelInvoke(nameof(UpdateTag));
            Invoke(nameof(UpdateTag), 1.25f);
        }

        void UpdateTag()
        {
            if (priceTag == null) return;
            var item = Item;
            if (item == null) { priceTag.text = "?"; return; }
            string state;
            bool price = false;
            PanelStyle card = PanelStyle.Sand;
            if (Time.time < _flashUntil && !string.IsNullOrEmpty(_flash)) { state = _flash.ToUpperInvariant(); card = PanelStyle.Coral; }
            else if (CosmeticState.IsWearing(item.id)) { state = "WEARING"; card = PanelStyle.Seaweed; }
            else if (CosmeticState.Owns(item.id)) { state = Seaweed.Infinite ? "FREE" : "OWNED"; card = PanelStyle.Shell; }
            else { state = $"  {item.price}"; price = true; }
            priceTag.text = $"{item.displayName}\n<size=80%>{state}</size>";
            if (_tagCard != null) UiTheme.SetPanel(_tagCard, _tagCard.size, card, 0.012f);
            if (_seaweedIcon != null) _seaweedIcon.enabled = price;
        }

        void Update()
        {
            if (display != null) display.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
