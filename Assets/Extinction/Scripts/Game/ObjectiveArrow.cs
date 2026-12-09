using Extinction.UI;
using TMPro;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// What the mode wants you to go to right now (an egg, the burrow, the ocean, the nearest turtle...).
    /// Modes return one from <see cref="GameModeManager.Objective"/>; null means nothing to point at.
    /// </summary>
    public struct ObjectiveInfo
    {
        public Vector3 position;
        public string label;
        public Color color;

        public ObjectiveInfo(Vector3 position, string label, Color color)
        {
            this.position = position;
            this.label = label;
            this.color = color;
        }
    }

    /// <summary>
    /// A chunky pixel arrow low in your view, part of the HUD, that turns to point at the current objective
    /// like a compass needle: straight up = ahead, sideways = turn that way, down = it's behind you.
    /// Under it: what it is and how far ("EGG 12M"). Hidden when there's no objective or you're on top of it.
    /// </summary>
    public class ObjectiveArrow : MonoBehaviour
    {
        SpriteRenderer _arrow;
        TextMeshPro _label;
        UiJuice _juice;
        string _lastLabel;
        static Sprite _sprite;

        /// <summary>Hides the arrow when you're this close (metres).</summary>
        const float HideWithin = 2f;

        public static ObjectiveArrow Create(Transform hud, float distance)
        {
            var go = new GameObject("ObjectiveArrow");
            go.transform.SetParent(hud, false);
            go.transform.localPosition = new Vector3(0f, -0.36f, distance);
            var arrow = go.AddComponent<ObjectiveArrow>();
            arrow.Build();
            return arrow;
        }

        void Build()
        {
            var needle = new GameObject("Needle").transform;
            needle.SetParent(transform, false);
            needle.localScale = Vector3.one * 0.12f;
            _arrow = needle.gameObject.AddComponent<SpriteRenderer>();
            _arrow.sprite = ArrowSprite();
            _arrow.sortingOrder = 101;
            if (UiTheme.SpriteMaterial != null) _arrow.sharedMaterial = UiTheme.SpriteMaterial;
            _label = UiTheme.Text(transform, "Label", new Vector3(0f, -0.1f, 0f), 0.27f, TextKind.Body); // >= UiTheme.ReadableSize(1.6 m)
            _label.gameObject.layer = 0;
            _label.rectTransform.sizeDelta = new Vector2(0.8f, 0.08f);
            _label.sortingOrder = 101;
            _juice = needle.gameObject.AddComponent<UiJuice>();
            SetVisible(false);
        }

        void SetVisible(bool on)
        {
            if (_arrow.enabled == on) return;
            _arrow.enabled = on;
            _label.enabled = on;
            if (on) _juice.Pop(0.3f);
        }

        void LateUpdate()
        {
            var manager = GameModeManager.Instance;
            var me = manager != null ? manager.LocalPlayer : null;
            var cam = Camera.main;
            ObjectiveInfo? goal = manager != null && manager.State == RoundState.Playing && me != null && !me.Caught && cam != null
                ? manager.Objective(me)
                : null;
            if (!goal.HasValue) { SetVisible(false); return; }

            Vector3 to = goal.Value.position - cam.transform.position;
            Vector3 flatTo = new Vector3(to.x, 0f, to.z);
            float dist = flatTo.magnitude;
            if (dist < HideWithin) { SetVisible(false); return; }
            SetVisible(true);

            // Compass needle: the angle between where you look and where the goal is, around the view axis.
            Vector3 look = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (look.sqrMagnitude < 1e-4f) look = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            float angle = Vector3.SignedAngle(look, flatTo, Vector3.up);
            _arrow.transform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            _arrow.color = goal.Value.color;

            string text = $"{goal.Value.label} {Mathf.RoundToInt(dist)}M";
            if (text != _lastLabel)
            {
                // A new kind of goal (not just a new distance) gets a little pop so you notice it changed.
                if (_lastLabel == null || !_lastLabel.StartsWith(goal.Value.label)) _juice.Pop(0.25f);
                _lastLabel = text;
                _label.text = text;
                _label.color = goal.Value.color;
            }
        }

        /// <summary>A 12x12 pixel arrow pointing up: cream fill, ink outline (tinted per objective).</summary>
        static Sprite ArrowSprite()
        {
            if (_sprite != null) return _sprite;
            string[] rows =
            {
                ".....##.....",
                "....#ww#....",
                "...#wwww#...",
                "..#wwwwww#..",
                ".#wwwwwwww#.",
                "####wwww####",
                "...#wwww#...",
                "...#wwww#...",
                "...#wwww#...",
                "...#wwww#...",
                "...######...",
                "............",
            };
            const int n = 12;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "ObjectiveArrow" };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                char c = rows[n - 1 - y][x];
                tex.SetPixel(x, y, c == '#' ? new Color(0.17f, 0.11f, 0.09f) : c == 'w' ? Color.white : new Color(0f, 0f, 0f, 0f));
            }
            tex.Apply(false, true);
            _sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return _sprite;
        }
    }
}
