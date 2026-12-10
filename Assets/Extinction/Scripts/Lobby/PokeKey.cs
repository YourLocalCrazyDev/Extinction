using Extinction.Audio;
using Extinction.Player;
using Extinction.World;
using TMPro;
using UnityEngine;

namespace Extinction.Lobby
{
    /// <summary>
    /// A chunky key you press by touching it with either hand (a flipper in VR, a reaching arm on a PC).
    /// It sinks, clicks, and calls <see cref="Pressed"/> once per touch (touch again to press again).
    /// The label is big, bone-white with a black outline.
    /// </summary>
    public class PokeKey : MonoBehaviour
    {
        public System.Action Pressed;
        public TextMeshPro label;
        Transform _cap;
        bool _touching;
        float _sink;
        const float Reach = 0.1f; // a hand this close to the key face presses it

        /// <summary>Makes a key with a label, under a parent, at a local position (facing the parent's -Z).</summary>
        public static PokeKey Make(Transform parent, string text, Vector3 local, Vector2 size, Color tint, System.Action pressed)
        {
            var root = new GameObject("Key " + text).transform;
            root.SetParent(parent, false);
            root.localPosition = local;
            var key = root.gameObject.AddComponent<PokeKey>();
            key.Pressed = pressed;
            var cap = new MeshBuilder().Paint(tint).Box(new Vector3(size.x, size.y, 0.04f)).Spawn("Cap", root, Look.Get(Look.Surface.Metal), true);
            key._cap = cap.transform;
            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(cap.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0f, -0.022f);
            key.label = labelGo.AddComponent<TextMeshPro>();
            key.label.text = text;
            key.label.fontSize = Mathf.Min(size.y * 4.2f, 0.42f);
            key.label.alignment = TextAlignmentOptions.Center;
            key.label.textWrappingMode = TextWrappingModes.NoWrap;
            key.label.fontStyle = FontStyles.Bold;
            key.label.color = Look.Bone;
            key.label.outlineWidth = 0.25f;
            key.label.outlineColor = Look.Pitch;
            key.label.rectTransform.sizeDelta = size;
            return key;
        }

        void Update()
        {
            var rig = PlayerRig.Local;
            if (rig == null) return;
            bool touching = false;
            Vector3 face = _cap.position - _cap.forward * 0.02f;
            for (int side = 0; side < 2; side++)
                if ((rig.Hand(side).transform.position - face).sqrMagnitude < Reach * Reach) touching = true;
            if (touching && !_touching)
            {
                _sink = 1f;
                Sfx.Play(Sfx.Click, transform.position, 0.7f);
                Pressed?.Invoke();
            }
            _touching = touching;
            _sink = Mathf.MoveTowards(_sink, 0f, Time.deltaTime * 6f);
            _cap.localPosition = new Vector3(0f, 0f, 0.018f * _sink);
        }
    }
}
