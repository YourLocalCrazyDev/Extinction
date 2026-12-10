using Extinction.World;
using TMPro;
using UnityEngine;

namespace Extinction.UI
{
    /// <summary>
    /// What's in front of your eyes during a match: a big message (role reveal, GO!, CAUGHT!, results), a status
    /// line (mode, time left, eggs, who's left) and your seaweed. Dark, readable, not cute: near-black panels,
    /// bone-white text with a thick black outline (well over 7:1 contrast), and every letter at least about
    /// 1.1 degrees tall so it reads in VR at 1.5 m. It floats 1.6 m ahead and follows your view softly.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }
        const float Distance = 1.6f;
        TextMeshPro _big, _small, _status, _coins;
        Transform _panel;
        float _bigUntil;

        static Hud Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("HUD");
            Instance = go.AddComponent<Hud>();
            Instance.Make();
            return Instance;
        }

        void Make()
        {
            _panel = new GameObject("BigPanel").transform;
            _panel.SetParent(transform, false);
            _panel.localPosition = new Vector3(0f, 0.12f, Distance);
            Backing(_panel, new Vector2(1.5f, 0.42f));
            _big = Text(_panel, new Vector3(0f, 0.06f, -0.01f), 1.1f);
            _small = Text(_panel, new Vector3(0f, -0.12f, -0.01f), 0.42f);
            _status = Text(transform, new Vector3(0f, 0.58f, Distance), 0.4f);
            _coins = Text(transform, new Vector3(0.62f, 0.48f, Distance), 0.36f);
            _coins.color = Look.Ember;
            _panel.gameObject.SetActive(false);
        }

        static void Backing(Transform parent, Vector2 size)
        {
            var mb = new MeshBuilder { Grit = 0f }.Paint(new Color(0.06f, 0.05f, 0.045f));
            mb.Box(new Vector3(size.x, size.y, 0.004f));
            mb.Paint(Look.DriedBlood).At(new Vector3(0f, -size.y / 2f + 0.012f, -0.003f)).Box(new Vector3(size.x * 0.96f, 0.012f, 0.002f)); // a dried-blood rule under the text
            var go = mb.Spawn("Backing", parent, Look.Glow(new Color(0.03f, 0.025f, 0.02f)), false, false);
            go.layer = 5;
        }

        static TextMeshPro Text(Transform parent, Vector3 at, float size)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var t = go.AddComponent<TextMeshPro>();
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = Look.Bone;
            t.outlineWidth = 0.3f;
            t.outlineColor = Look.Pitch;
            t.rectTransform.sizeDelta = new Vector2(1.8f, 0.3f);
            return t;
        }

        /// <summary>A big message for a few seconds (and a smaller line under it).</summary>
        public static void Show(string big, string small, Color color, float seconds)
        {
            var h = Ensure();
            h._big.text = big;
            h._big.color = color;
            h._small.text = small ?? "";
            h._bigUntil = Time.time + seconds;
            h._panel.gameObject.SetActive(true);
            h._panel.localScale = Vector3.one * 1.15f; // a little pop
        }

        /// <summary>The status line at the top (mode, clock, objective). Empty hides it.</summary>
        public static void Status(string text) => Ensure()._status.text = text ?? "";

        public static void Coins(string text) => Ensure()._coins.text = text ?? "";

        public static void Clear()
        {
            if (Instance == null) return;
            Instance._panel.gameObject.SetActive(false);
            Instance._status.text = "";
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            // Follow the view softly: always in front, never glued to it (more comfortable in VR).
            transform.position = cam.transform.position;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fwd.normalized), 1f - Mathf.Exp(-5f * Time.deltaTime));
            _panel.localScale = Vector3.Lerp(_panel.localScale, Vector3.one, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (_panel.gameObject.activeSelf && Time.time > _bigUntil) _panel.gameObject.SetActive(false);
        }
    }
}
