using System.Collections.Generic;
using Extinction.Economy;
using Extinction.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Extinction.Game
{
    /// <summary>
    /// Text floating in front of the player's eyes, in the game's pixel style: a big centre message on a
    /// framed banner (role reveal, countdown, results, with an optional icon), and a status bar at the top
    /// (timer, eggs) that turns coral and pulses when time is running out. Works the same in VR and PC mode.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        static Hud _instance;

        TextMeshPro _big, _sub, _status;
        SpriteRenderer _banner, _statusBar, _icon;
        UiJuice _bigJuice, _statusJuice;
        Transform _bannerRoot;
        float _bigUntil;
        bool _urgent;
        string _lastStatus;

        const float Distance = 1.6f;

        public static Hud Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var cam = Camera.main;
                if (cam == null) return null;
                _instance = new GameObject("Hud").AddComponent<Hud>();
                _instance.transform.SetParent(cam.transform, false);
                _instance.Build();
                return _instance;
            }
        }

        void Build()
        {
            // Centre banner: a sand frame with the big message, a line under it and an icon on the left.
            _bannerRoot = new GameObject("Banner").transform;
            _bannerRoot.SetParent(transform, false);
            _bannerRoot.localPosition = new Vector3(0f, 0.04f, Distance);
            _banner = UiTheme.Panel(_bannerRoot, "Frame", new Vector3(0f, 0f, 0.01f), new Vector2(1.6f, 0.5f), PanelStyle.Dark, 0.035f, 98);
            _big = Text(_bannerRoot, "Big", new Vector3(0f, 0.07f, 0f), 1.0f, TextKind.Title);
            _sub = Text(_bannerRoot, "Sub", new Vector3(0f, -0.12f, 0f), 0.38f, TextKind.Body);
            _icon = UiTheme.IconObject(_bannerRoot, UiTheme.Icon.Star, new Vector3(-0.7f, 0.02f, 0f), 0.2f, 101);
            _bigJuice = _big.gameObject.AddComponent<UiJuice>();
            _bannerRoot.gameObject.SetActive(false);

            // Status bar at the top.
            _statusBar = UiTheme.Panel(transform, "StatusBar", new Vector3(0f, 0.52f, Distance + 0.01f), new Vector2(1.2f, 0.13f), PanelStyle.Dark, 0.022f, 98);
            _status = Text(transform, "Status", new Vector3(0f, 0.52f, Distance), 0.28f, TextKind.Body);
            _statusJuice = _status.gameObject.AddComponent<UiJuice>();
            _statusBar.enabled = false;

            // Seaweed counter, top right: a small sand card with the seaweed icon and your balance.
            _coinRoot = new GameObject("SeaweedCounter").transform;
            _coinRoot.SetParent(transform, false);
            _coinRoot.localPosition = new Vector3(CounterX, CounterY, Distance);
            _coinCard = UiTheme.Panel(_coinRoot, "Card", new Vector3(0f, 0f, 0.01f), new Vector2(0.3f, 0.11f), PanelStyle.Card, 0.02f, 98);
            UiTheme.IconObject(_coinRoot, UiTheme.Icon.Seaweed, new Vector3(-0.1f, 0f, 0f), 0.075f, 101);
            _coinText = Text(_coinRoot, "Balance", new Vector3(0.035f, 0f, 0f), 0.3f, TextKind.Label);
            _coinText.rectTransform.sizeDelta = new Vector2(0.24f, 0.1f);
            _coinJuice = _coinRoot.gameObject.AddComponent<UiJuice>();
            RefreshCounter();
            Seaweed.Changed += OnSeaweedChanged;
            Seaweed.Awarded += OnSeaweedAwarded;

            // The objective arrow low in view (only shows during a round, when the mode has a goal for you).
            ObjectiveArrow.Create(transform, Distance);
            // The special-move badge, bottom left: icon, name and cooldown bar.
            AbilityBadge.Create(transform, Distance);
            // "BOT MODE" over the seaweed counter whenever you play on PC (no headset).
            BotModeTag.Create(transform, new Vector3(CounterX, CounterY + 0.1f, Distance));
        }

        // ------------------------------------------------------------------ seaweed counter and popups

        const float CounterX = 0.66f, CounterY = 0.4f;
        /// <summary>Gap between popups when several rewards land at once, so each can be read.</summary>
        const float PopupGap = 0.45f;
        const float PopupLife = 1.8f;

        Transform _coinRoot;
        SpriteRenderer _coinCard;
        TextMeshPro _coinText;
        UiJuice _coinJuice;
        readonly Queue<(int amount, string reason)> _pending = new Queue<(int, string)>();
        float _nextPopupAt;

        void OnSeaweedChanged(int _) { RefreshCounter(); if (_coinJuice != null) _coinJuice.Pop(0.35f); }
        void OnSeaweedAwarded(int amount, string reason) => _pending.Enqueue((amount, reason));

        void RefreshCounter()
        {
            if (_coinText == null) return;
            _coinText.text = Seaweed.Label;
            _coinText.ForceMeshUpdate();
            // Grow the card for bigger numbers; the icon stays at the left edge.
            float w = Mathf.Max(0.3f, _coinText.preferredWidth + 0.17f);
            UiTheme.SetPanel(_coinCard, new Vector2(w, 0.11f), PanelStyle.Card, 0.02f);
        }

        /// <summary>One "+N seaweed" popup: a seaweed-green pixel card under the counter that rises and fades.</summary>
        void SpawnPopup(int amount, string reason)
        {
            var root = new GameObject("SeaweedPopup").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(CounterX, CounterY - 0.13f, Distance - 0.02f);
            var card = UiTheme.Panel(root, "Card", new Vector3(0f, 0f, 0.01f), new Vector2(0.46f, 0.15f), PanelStyle.Good, 0.02f, 102);
            var icon = UiTheme.IconObject(root, UiTheme.Icon.Seaweed, new Vector3(-0.17f, 0f, 0f), 0.08f, 104);
            var big = Text(root, "Amount", new Vector3(0.04f, 0.025f, 0f), 0.34f, TextKind.Title);
            big.text = $"+{amount} SEAWEED";
            big.rectTransform.sizeDelta = new Vector2(0.4f, 0.08f);
            big.sortingOrder = 105;
            var sub = Text(root, "Reason", new Vector3(0.04f, -0.045f, 0f), 0.27f, TextKind.Body); // >= UiTheme.ReadableSize(1.6 m)
            sub.text = reason ?? "";
            sub.rectTransform.sizeDelta = new Vector2(0.4f, 0.05f);
            sub.sortingOrder = 105;
            big.ForceMeshUpdate();
            sub.ForceMeshUpdate();
            float w = Mathf.Max(0.46f, Mathf.Max(big.preferredWidth, sub.preferredWidth) + 0.16f);
            UiTheme.SetPanel(card, new Vector2(w, 0.15f), PanelStyle.Good, 0.02f);
            icon.transform.localPosition = new Vector3(-w * 0.5f + 0.065f, 0f, 0f);
            root.gameObject.AddComponent<UiJuice>().Pop(0.4f);
            root.gameObject.AddComponent<HudPopup>().Init(PopupLife, card, icon, big, sub);
            Sfx.Play(Sfx.Pickup, null, 0.5f, 1.5f); // a bright little "ding"
        }

        TextMeshPro Text(Transform parent, string name, Vector3 pos, float size, TextKind kind)
        {
            var t = UiTheme.Text(parent, name, pos, size, kind);
            t.gameObject.layer = 0; // the player's own layer may be culled from some views; keep the HUD on Default
            t.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            t.sortingOrder = 100;
            return t;
        }

        /// <summary>Shows a big message (and an optional line under it) for some seconds, on a framed banner.</summary>
        public static void Show(string big, string sub = null, Color? color = null, float seconds = 3f, UiTheme.Icon? icon = null)
        {
            var h = Instance;
            if (h == null) return;
            h._bannerRoot.gameObject.SetActive(true);
            h._big.text = big;
            h._big.color = color ?? UiTheme.Bone;
            bool hasSub = !string.IsNullOrEmpty(sub);
            h._sub.gameObject.SetActive(hasSub);
            h._sub.text = sub ?? "";
            h._bigUntil = Time.time + seconds;

            // Fit the frame round the text; the icon sits at its left edge.
            h._big.ForceMeshUpdate();
            h._sub.ForceMeshUpdate();
            float w = Mathf.Max(h._big.preferredWidth, hasSub ? h._sub.preferredWidth : 0f);
            bool showIcon = icon.HasValue;
            float width = Mathf.Clamp(w + (showIcon ? 0.42f : 0.22f), 0.6f, 2.8f);
            float height = hasSub ? 0.5f : 0.34f;
            h._big.transform.localPosition = new Vector3(showIcon ? 0.1f : 0f, hasSub ? 0.07f : 0f, 0f);
            h._sub.transform.localPosition = new Vector3(showIcon ? 0.1f : 0f, -0.12f, 0f);
            UiTheme.SetPanel(h._banner, new Vector2(width, height), PanelStyle.Dark, 0.035f);
            h._icon.gameObject.SetActive(showIcon);
            if (showIcon)
            {
                UiTheme.SetIcon(h._icon, icon.Value);
                h._icon.transform.localPosition = new Vector3(-width * 0.5f + 0.17f, 0f, -0.005f);
            }
            h._bigJuice.Pop(big.Length <= 3 ? 0.45f : 0.25f); // countdown numbers pop harder
        }

        public static void Status(string text)
        {
            var h = Instance;
            if (h == null) return;
            text ??= "";
            if (text == h._lastStatus) return;
            h._lastStatus = text;
            h._status.text = text;
            h._statusBar.enabled = text.Length > 0;
            if (text.Length > 0)
            {
                h._status.ForceMeshUpdate();
                UiTheme.SetPanel(h._statusBar, new Vector2(Mathf.Clamp(h._status.preferredWidth + 0.16f, 0.3f, 2.6f), 0.13f),
                    h._urgent ? PanelStyle.Danger : PanelStyle.Dark, 0.022f);
            }
        }

        /// <summary>Time is running out: the status bar turns coral and pulses.</summary>
        public static void Urgent(bool on)
        {
            var h = Instance;
            if (h == null || h._urgent == on) return;
            h._urgent = on;
            h._statusJuice.SetPulse(on, 9f, 0.12f);
            if (h._statusBar.enabled)
                UiTheme.SetPanel(h._statusBar, h._statusBar.size, on ? PanelStyle.Danger : PanelStyle.Dark, 0.022f);
            if (on) Sfx.Play(Sfx.Beep, null, 0.4f, 1.6f);
        }

        void Update()
        {
            if (_bannerRoot.gameObject.activeSelf && Time.time > _bigUntil)
                _bannerRoot.gameObject.SetActive(false);
            // Show queued rewards one after another, so a burst at round end is still readable.
            if (_pending.Count > 0 && Time.time >= _nextPopupAt)
            {
                var (amount, reason) = _pending.Dequeue();
                SpawnPopup(amount, reason);
                _nextPopupAt = Time.time + PopupGap;
            }
        }

        void OnDestroy()
        {
            Seaweed.Changed -= OnSeaweedChanged;
            Seaweed.Awarded -= OnSeaweedAwarded;
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// Makes sure every scene (the lobby too) has the HUD, so the seaweed counter is always in view.
        /// The HUD hangs off the main camera, which the rig may only set up a frame or two after loading.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void HookSceneLoads()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Application.isPlaying) return;
            new GameObject("HudWaiter").AddComponent<HudWaiter>();
        }

        /// <summary>Waits (up to 5 s) for a main camera, then creates the HUD on it.</summary>
        class HudWaiter : MonoBehaviour
        {
            float _giveUpAt;
            void Start() => _giveUpAt = Time.time + 5f;
            void Update()
            {
                if (Camera.main != null) { _ = Instance; Destroy(gameObject); }
                else if (Time.time > _giveUpAt) Destroy(gameObject);
            }
        }
    }

    /// <summary>Moves a HUD popup up a little and fades it out, then removes it.</summary>
    public class HudPopup : MonoBehaviour
    {
        float _life, _age;
        SpriteRenderer[] _sprites;
        TextMeshPro[] _texts;
        Vector3 _start;

        public void Init(float life, SpriteRenderer card, SpriteRenderer icon, TextMeshPro big, TextMeshPro sub)
        {
            _life = life;
            _sprites = new[] { card, icon };
            _texts = new[] { big, sub };
            _start = transform.localPosition;
        }

        void Update()
        {
            _age += Time.deltaTime;
            float t = _age / _life;
            if (t >= 1f) { Destroy(gameObject); return; }
            // Rise quickly at first, then drift; stay solid for 60% of the life, then fade.
            transform.localPosition = _start + Vector3.up * (0.14f * (1f - (1f - t) * (1f - t)));
            float a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            foreach (var s in _sprites) if (s != null) { var c = s.color; c.a = a; s.color = c; }
            foreach (var x in _texts) if (x != null) x.alpha = a;
        }
    }
}
