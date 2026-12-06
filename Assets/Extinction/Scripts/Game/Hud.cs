using TMPro;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Text floating in front of the player's eyes: a big centre message (role reveal, countdown,
    /// results) and a small status line (timer, eggs). Works the same in VR and PC mode.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        static Hud _instance;

        TextMeshPro _big, _sub, _status;
        float _bigUntil, _bigPop;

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
            _big = Text("Big", new Vector3(0f, 0.12f, 1.6f), 1.0f, Color.white);
            _sub = Text("Sub", new Vector3(0f, -0.08f, 1.6f), 0.42f, new Color(1f, 0.95f, 0.8f));
            _status = Text("Status", new Vector3(0f, 0.52f, 1.6f), 0.3f, Color.white);
            _big.gameObject.SetActive(false);
            _sub.gameObject.SetActive(false);
        }

        TextMeshPro Text(string name, Vector3 pos, float size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.layer = 0; // the player's own layer may be culled from some views; keep the HUD on Default
            var t = go.AddComponent<TextMeshPro>();
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(30, 20, 30, 255);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            t.sortingOrder = 100;
            return t;
        }

        /// <summary>Shows a big message (and an optional line under it) for some seconds.</summary>
        public static void Show(string big, string sub = null, Color? color = null, float seconds = 3f)
        {
            var h = Instance;
            if (h == null) return;
            h._big.gameObject.SetActive(true);
            h._big.text = big;
            h._big.color = color ?? Color.white;
            h._sub.gameObject.SetActive(!string.IsNullOrEmpty(sub));
            h._sub.text = sub ?? "";
            h._bigUntil = Time.time + seconds;
            h._bigPop = 1f;
        }

        public static void Status(string text)
        {
            var h = Instance;
            if (h != null) h._status.text = text ?? "";
        }

        void Update()
        {
            _bigPop = Mathf.MoveTowards(_bigPop, 0f, Time.deltaTime * 4f);
            _big.transform.localScale = Vector3.one * (1f + 0.25f * _bigPop * _bigPop);
            if (_big.gameObject.activeSelf && Time.time > _bigUntil)
            {
                _big.gameObject.SetActive(false);
                _sub.gameObject.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
