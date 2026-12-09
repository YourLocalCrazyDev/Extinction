using Extinction.UI;
using TMPro;
using UnityEngine;

namespace Extinction.Lobby
{
    public enum KeyKind { Character, Enter, Delete, Join, Create, Leave, Name, Colour, Mute, Blood, Bird }

    /// <summary>
    /// One physical key on the lobby keyboard. Poke it with a flipper tip (VR) or click it (PC mode).
    /// It dips down, clicks, buzzes the controller, and tells the terminal. One press per poke,
    /// with a short cooldown so a wobbly flipper doesn't type twice.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PokeKey : MonoBehaviour, IPokeable
    {
        public ComputerTerminal terminal;
        public KeyKind kind = KeyKind.Character;
        public char character = 'A';
        [Tooltip("The visible keycap that dips when pressed.")]
        public Transform cap;
        public float travel = 0.02f;
        public float cooldown = 0.15f;

        float _lastPress = -10f;
        float _press;
        Vector3 _capRest;

        UiJuice _juice;

        void Awake()
        {
            if (cap != null)
                _capRest = cap.localPosition;
            // Pixel-font label, a squashy bounce when pressed and a glow while pointed at.
            var label = GetComponentInChildren<TextMeshPro>(true);
            if (label != null) UiTheme.Style(label, TextKind.Label);
            _juice = gameObject.AddComponent<UiJuice>();
            _juice.target = cap;
            var capRenderer = cap != null ? cap.GetComponent<Renderer>() : null;
            if (capRenderer != null) _juice.glowRenderers = new[] { capRenderer };
        }

        void OnTriggerEnter(Collider other)
        {
            var tip = other.GetComponent<Fingertip>();
            if (tip != null)
                Poke(tip);
        }

        public void Poke(Fingertip tip)
        {
            if (Time.time - _lastPress < cooldown)
                return;
            _lastPress = Time.time;
            _press = 1f;
            if (_juice != null) _juice.Press();
            if (tip != null)
                tip.Haptic();
            if (terminal != null)
                terminal.Press(this);
        }

        void Update()
        {
            if (cap == null || _press <= 0f)
                return;
            _press = Mathf.MoveTowards(_press, 0f, Time.deltaTime / 0.2f);
            float depth = _press > 0.75f ? 1f : _press / 0.75f; // snap down, ease back up
            cap.localPosition = _capRest + Vector3.down * (travel * depth);
        }
    }
}
