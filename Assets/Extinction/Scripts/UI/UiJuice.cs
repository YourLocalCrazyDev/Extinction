using System.Collections.Generic;
using Extinction.Lobby;
using Extinction.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Extinction.UI
{
    /// <summary>
    /// Small life for buttons, boards and numbers: a squashy bounce when pressed, a springy pop
    /// (vote tallies, countdown numbers), a glow while you point at it or your flipper is near it,
    /// and a heartbeat pulse (timers running out). It only runs while something is animating.
    /// </summary>
    public class UiJuice : MonoBehaviour
    {
        [Tooltip("What bounces (defaults to this transform).")]
        public Transform target;
        [Tooltip("Meshes that brighten while hovered.")]
        public Renderer[] glowRenderers = new Renderer[0];
        [Tooltip("A sprite shown only while hovered (an outline glow).")]
        public SpriteRenderer glowSprite;

        Vector3 _baseScale;
        float _kickAt = -10f, _kickAmount;
        bool _hovered, _pulsing;
        float _pulseRate = 8f, _pulseAmount = 0.08f;
        MaterialPropertyBlock _block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        readonly List<Color> _baseColors = new List<Color>();

        public bool Hovered => _hovered;

        void Awake()
        {
            if (target == null) target = transform;
            _baseScale = target.localScale;
            if (glowSprite != null) glowSprite.enabled = false;
            enabled = false;
        }

        /// <summary>Squash, then spring back (a button press).</summary>
        public void Press() => Kick(-0.16f);

        /// <summary>Grow, then spring back (a number changing, a vote landing).</summary>
        public void Pop(float amount = 0.3f) => Kick(amount);

        void Kick(float amount)
        {
            if (target == null) target = transform;
            if (!enabled && !_pulsing) _baseScale = target.localScale;
            _kickAt = Time.unscaledTime;
            _kickAmount = amount;
            enabled = true;
        }

        public void SetPulse(bool on, float rate = 8f, float amount = 0.08f)
        {
            if (on == _pulsing && rate == _pulseRate) return;
            if (on && !_pulsing && !enabled) _baseScale = (target != null ? target : transform).localScale;
            _pulsing = on;
            _pulseRate = rate;
            _pulseAmount = amount;
            if (on) enabled = true;
        }

        public void SetHovered(bool on)
        {
            if (on == _hovered) return;
            _hovered = on;
            if (glowSprite != null) glowSprite.enabled = on;
            if (glowRenderers == null || glowRenderers.Length == 0) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            if (_baseColors.Count != glowRenderers.Length)
            {
                _baseColors.Clear();
                foreach (var r in glowRenderers)
                    _baseColors.Add(r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColor) ? r.sharedMaterial.GetColor(BaseColor) : Color.white);
            }
            for (int i = 0; i < glowRenderers.Length; i++)
            {
                var r = glowRenderers[i];
                if (r == null) continue;
                if (!on) { r.SetPropertyBlock(null); continue; }
                _block.Clear();
                _block.SetColor(BaseColor, Color.Lerp(_baseColors[i], new Color(1f, 1f, 0.92f), 0.4f));
                r.SetPropertyBlock(_block);
            }
        }

        void Update()
        {
            float s = 1f;
            float t = Time.unscaledTime - _kickAt;
            bool kicking = t < 0.6f;
            if (kicking) s += _kickAmount * Mathf.Exp(-t * 9f) * Mathf.Cos(t * 26f);
            if (_pulsing) s += _pulseAmount * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * _pulseRate));
            if (target != null) target.localScale = _baseScale * s;
            if (!kicking && !_pulsing)
            {
                if (target != null) target.localScale = _baseScale;
                enabled = false;
            }
        }
    }

    /// <summary>
    /// Finds what you're pointing at (PC: the crosshair) or reaching for (VR: a fingertip within 5 cm)
    /// and lights it up. One raycast and two tiny overlap checks per frame.
    /// </summary>
    public class UiHover : MonoBehaviour
    {
        static UiHover _instance;
        UiJuice _current;
        Fingertip[] _tips = new Fingertip[0];
        readonly Collider[] _overlap = new Collider[8];
        readonly RaycastHit[] _hits = new RaycastHit[8];

        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("UI Hover");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UiHover>();
        }

        void OnEnable() => SceneManager.sceneLoaded += OnScene;
        void OnDisable() => SceneManager.sceneLoaded -= OnScene;
        void OnScene(Scene s, LoadSceneMode m) { _tips = new Fingertip[0]; _current = null; _findTipsAt = 0f; }

        float _findTipsAt;

        void Update()
        {
            UiJuice found = null;
            var cam = Camera.main;
            if (DesktopRig.PcModeActive && cam != null)
            {
                int n = Physics.RaycastNonAlloc(cam.transform.position, cam.transform.forward, _hits, 3.5f, ~0, QueryTriggerInteraction.Collide);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var h = _hits[i];
                    if (h.distance >= best || h.collider.GetComponentInParent<DesktopRig>() != null) continue;
                    var j = h.collider.GetComponentInParent<UiJuice>();
                    if (j != null) { best = h.distance; found = j; }
                    else if (!h.collider.isTrigger) best = h.distance; // something solid in front
                }
            }
            else
            {
                if (Time.unscaledTime > _findTipsAt)
                {
                    _findTipsAt = Time.unscaledTime + 2f;
                    _tips = FindObjectsByType<Fingertip>(FindObjectsSortMode.None);
                }
                foreach (var tip in _tips)
                {
                    if (tip == null || found != null) continue;
                    int n = Physics.OverlapSphereNonAlloc(tip.transform.position, 0.05f, _overlap, ~0, QueryTriggerInteraction.Collide);
                    for (int i = 0; i < n && found == null; i++)
                        found = _overlap[i].GetComponentInParent<UiJuice>();
                }
            }
            if (found == _current) return;
            if (_current != null) _current.SetHovered(false);
            _current = found;
            if (_current != null) _current.SetHovered(true);
        }
    }
}
