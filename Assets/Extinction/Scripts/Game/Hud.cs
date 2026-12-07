using Extinction.UI;
using TMPro;
using UnityEngine;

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
            _banner = UiTheme.Panel(_bannerRoot, "Frame", new Vector3(0f, 0f, 0.01f), new Vector2(1.6f, 0.5f), PanelStyle.Sea, 0.035f, 98);
            _big = Text(_bannerRoot, "Big", new Vector3(0f, 0.07f, 0f), 1.0f, TextKind.Title);
            _sub = Text(_bannerRoot, "Sub", new Vector3(0f, -0.12f, 0f), 0.38f, TextKind.Body);
            _icon = UiTheme.IconObject(_bannerRoot, UiTheme.Icon.Star, new Vector3(-0.7f, 0.02f, 0f), 0.2f, 101);
            _bigJuice = _big.gameObject.AddComponent<UiJuice>();
            _bannerRoot.gameObject.SetActive(false);

            // Status bar at the top.
            _statusBar = UiTheme.Panel(transform, "StatusBar", new Vector3(0f, 0.52f, Distance + 0.01f), new Vector2(1.2f, 0.13f), PanelStyle.Sea, 0.022f, 98);
            _status = Text(transform, "Status", new Vector3(0f, 0.52f, Distance), 0.28f, TextKind.Body);
            _statusJuice = _status.gameObject.AddComponent<UiJuice>();
            _statusBar.enabled = false;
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
            h._big.color = color ?? UiTheme.Cream;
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
            UiTheme.SetPanel(h._banner, new Vector2(width, height), PanelStyle.Sea, 0.035f);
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
                    h._urgent ? PanelStyle.Coral : PanelStyle.Sea, 0.022f);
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
                UiTheme.SetPanel(h._statusBar, h._statusBar.size, on ? PanelStyle.Coral : PanelStyle.Sea, 0.022f);
            if (on) Sfx.Play(Sfx.Beep, null, 0.4f, 1.6f);
        }

        void Update()
        {
            if (_bannerRoot.gameObject.activeSelf && Time.time > _bigUntil)
                _bannerRoot.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
