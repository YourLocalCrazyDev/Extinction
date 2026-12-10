using TMPro;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// Words painted on a sign board: big bone-white capitals with a thick black outline, so they read from
    /// across the nest in VR. Uses TextMeshPro's default font (the game's own font comes with the UI milestone).
    /// </summary>
    public static class SignText
    {
        public static TextMeshPro Make(Transform at, string text, float size = 2.4f)
        {
            var tmp = at.gameObject.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = Look.Bone;
            tmp.fontStyle = FontStyles.Bold;
            tmp.outlineWidth = 0.3f;
            tmp.outlineColor = Look.Pitch;
            tmp.rectTransform.sizeDelta = new Vector2(1.2f, 0.4f);
            // Text faces -Z by default; signs are built facing -Z too.
            return tmp;
        }
    }
}
