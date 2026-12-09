using System.Collections.Generic;
using Extinction.UI;
using TMPro;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// The special-move badge, bottom left of the HUD during a round: an icon (your turtle, or your bird),
    /// the move's name, and a bar that fills back up over the cooldown. Bright and popping when it's ready,
    /// dim while it recharges. Created by <see cref="Hud"/>.
    /// </summary>
    public class AbilityBadge : MonoBehaviour
    {
        SpriteRenderer _card, _icon, _bar, _barBack;
        TextMeshPro _label;
        UiJuice _juice;
        bool _wasReady = true;
        string _lastLabel;

        const float BarWidth = 0.26f;

        public static AbilityBadge Create(Transform hud, float distance)
        {
            var go = new GameObject("AbilityBadge");
            go.transform.SetParent(hud, false);
            go.transform.localPosition = new Vector3(-0.6f, -0.4f, distance);
            var badge = go.AddComponent<AbilityBadge>();
            badge.Build();
            return badge;
        }

        void Build()
        {
            _card = UiTheme.Panel(transform, "Card", new Vector3(0f, 0f, 0.01f), new Vector2(0.4f, 0.13f), PanelStyle.Dark, 0.02f, 98);
            _icon = UiTheme.IconObject(transform, UiTheme.Icon.Bird, new Vector3(-0.14f, 0f, 0f), 0.08f, 101);
            _label = UiTheme.Text(transform, "Name", new Vector3(0.045f, 0.02f, 0f), 0.27f, TextKind.Body); // >= UiTheme.ReadableSize(1.6 m)
            _label.gameObject.layer = 0;
            _label.rectTransform.sizeDelta = new Vector2(0.3f, 0.06f);
            _label.sortingOrder = 101;
            _barBack = Bar("BarBack", new Color(0f, 0f, 0f, 0.5f), 100);
            _bar = Bar("Bar", UiTheme.Phosphor, 101);
            _juice = gameObject.AddComponent<UiJuice>();
            SetVisible(false);
        }

        /// <summary>A flat pixel bar under the name (a stretched white sprite).</summary>
        SpriteRenderer Bar(string name, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0.045f, -0.035f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhitePixel();
            sr.color = color;
            sr.sortingOrder = order;
            if (UiTheme.SpriteMaterial != null) sr.sharedMaterial = UiTheme.SpriteMaterial;
            go.transform.localScale = new Vector3(BarWidth, 0.018f, 1f);
            return sr;
        }

        static Sprite _white;
        static Sprite WhitePixel()
        {
            if (_white != null) return _white;
            var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            return _white;
        }

        void SetVisible(bool on)
        {
            if (_card.enabled == on) return;
            _card.enabled = _icon.enabled = _label.enabled = _bar.enabled = _barBack.enabled = on;
        }

        void LateUpdate()
        {
            var manager = GameModeManager.Instance;
            var me = manager != null ? manager.LocalPlayer : null;
            var ability = PlayerAbility.Local;
            bool show = manager != null && manager.State == RoundState.Playing && me != null && !me.Caught && ability != null;
            SetVisible(show);
            if (!show) return;

            bool bird = me.role == Role.Bird;
            string name = bird ? BirdKinds.Current(me).ability : "TUCK";
            float total = bird ? BirdKinds.Current(me).cooldown : ability.tuckCooldown;
            float left = ability.CooldownLeft;
            bool ready = left <= 0f;

            string label = ready ? name : $"{name} {Mathf.CeilToInt(left)}";
            if (label != _lastLabel) { _lastLabel = label; _label.text = label; }
            UiTheme.SetIcon(_icon, bird ? UiTheme.Icon.Bird : UiTheme.Icon.Turtle);

            float fill = total > 0f ? 1f - Mathf.Clamp01(left / total) : 1f;
            _bar.transform.localScale = new Vector3(BarWidth * fill, 0.018f, 1f);
            _bar.transform.localPosition = new Vector3(0.045f - BarWidth * (1f - fill) * 0.5f, -0.035f, -0.001f);
            _bar.color = ready ? UiTheme.Phosphor : UiTheme.BoneDim;
            _label.color = ready ? UiTheme.Bone : new Color(0.6f, 0.6f, 0.6f);
            _icon.color = ready ? Color.white : new Color(0.5f, 0.5f, 0.5f);

            if (ready && !_wasReady) { _juice.Pop(0.35f); Sfx.Play(Sfx.Beep, null, 0.2f, 1.4f); } // recharged
            _wasReady = ready;
        }
    }

    /// <summary>
    /// The owl's night eyes: for a few seconds, a glowing marker on the HUD over every turtle that's still
    /// in the round, wherever they are (through walls and terrain). Markers sit at HUD distance in the
    /// direction of each turtle, so nothing in the world can hide them.
    /// </summary>
    public class NightEyes : MonoBehaviour
    {
        readonly List<SpriteRenderer> _markers = new List<SpriteRenderer>();
        float _until;

        const float MarkerDistance = 1.5f;

        /// <summary>Turns night eyes on for this many seconds (creates the markers on the HUD).</summary>
        public static void Show(float seconds)
        {
            var hud = Hud.Instance;
            if (hud == null) return;
            var eyes = hud.GetComponent<NightEyes>();
            if (eyes == null) eyes = hud.gameObject.AddComponent<NightEyes>();
            eyes._until = Time.time + seconds;
            eyes.enabled = true;
        }

        void LateUpdate()
        {
            bool on = Time.time < _until;
            var cam = Camera.main;
            int used = 0;
            if (on && cam != null)
            {
                foreach (var p in Participant.All)
                {
                    if (p == null || p.isLocal || p.role != Role.Turtle || p.Caught || p.Safe) continue;
                    Vector3 target = p.Position + Vector3.up * 0.5f;
                    Vector3 dir = target - cam.transform.position;
                    Vector3 local = transform.InverseTransformDirection(dir.normalized);
                    if (local.z < 0.2f) continue; // behind you: nothing to draw
                    var m = Marker(used++);
                    m.transform.localPosition = local * MarkerDistance;
                    m.transform.localRotation = Quaternion.identity;
                    // Closer turtles get bigger markers; all of them pulse.
                    float near = Mathf.Clamp01(1f - dir.magnitude / 40f);
                    m.transform.localScale = Vector3.one * Mathf.Lerp(0.05f, 0.1f, near) * (1f + 0.1f * Mathf.Sin(Time.time * 10f));
                    float fade = Mathf.Clamp01((_until - Time.time) / 0.5f);
                    m.color = new Color(1f, 0.85f, 0.3f, fade);
                    m.enabled = true;
                }
            }
            for (int i = used; i < _markers.Count; i++) _markers[i].enabled = false;
            if (!on) enabled = false;
        }

        SpriteRenderer Marker(int i)
        {
            while (_markers.Count <= i)
            {
                var sr = UiTheme.IconObject(transform, UiTheme.Icon.Turtle, Vector3.zero, 0.08f, 102);
                sr.name = "NightEye";
                _markers.Add(sr);
            }
            return _markers[i];
        }
    }
}

namespace Extinction.Game
{
    /// <summary>
    /// A small coral "BOT MODE" tag on the HUD, shown whenever you play on PC without a headset
    /// (<see cref="GameModeManager.BotMode"/>: offline, a full match of bots).
    /// </summary>
    public class BotModeTag : MonoBehaviour
    {
        TMPro.TextMeshPro _text;

        public static BotModeTag Create(Transform hud, Vector3 localPos)
        {
            var go = new GameObject("BotModeTag");
            go.transform.SetParent(hud, false);
            go.transform.localPosition = localPos;
            var tag = go.AddComponent<BotModeTag>();
            tag._text = UI.UiTheme.Text(go.transform, "Label", Vector3.zero, 0.24f, UI.TextKind.Body, UI.UiTheme.Blood);
            tag._text.gameObject.layer = 0;
            tag._text.rectTransform.sizeDelta = new Vector2(0.4f, 0.06f);
            tag._text.sortingOrder = 101;
            tag._text.text = "BOT MODE";
            return tag;
        }

        void LateUpdate()
        {
            bool on = Player.DesktopRig.PcModeActive && !Online.OnlinePlay.InMatch;
            if (_text.enabled != on) _text.enabled = on;
        }
    }
}
