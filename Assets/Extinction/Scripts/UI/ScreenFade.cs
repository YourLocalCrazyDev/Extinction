using System.Collections;
using UnityEngine;

namespace Extinction.UI
{
    /// <summary>
    /// Fades your view to black and back (drops, round changes). A black card a few centimetres in front of
    /// the eyes, so it works the same in VR and on a PC. Fades run on unscaled time.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        static ScreenFade _instance;
        Material _mat;
        Renderer _card;
        float _alpha;

        static ScreenFade Instance
        {
            get
            {
                var cam = Camera.main;
                if (_instance == null && cam != null)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(go.GetComponent<Collider>());
                    go.name = "Screen Fade";
                    _instance = go.AddComponent<ScreenFade>();
                    _instance._card = go.GetComponent<Renderer>();
                    var shader = Shader.Find("Sprites/Default");
                    _instance._mat = new Material(shader) { renderQueue = 5000 };
                    _instance._card.sharedMaterial = _instance._mat;
                    _instance._card.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (_instance != null && cam != null && _instance.transform.parent != cam.transform)
                {
                    _instance.transform.SetParent(cam.transform, false);
                    _instance.transform.localPosition = new Vector3(0f, 0f, cam.nearClipPlane + 0.02f);
                    _instance.transform.localRotation = Quaternion.identity;
                    _instance.transform.localScale = new Vector3(2f, 2f, 1f);
                }
                return _instance;
            }
        }

        /// <summary>Fades to <paramref name="alpha"/> (1 = black) over <paramref name="seconds"/>.</summary>
        public static IEnumerator To(float alpha, float seconds)
        {
            var f = Instance;
            if (f == null) yield break;
            float start = f._alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                f.Set(Mathf.Lerp(start, alpha, t / seconds));
                yield return null;
            }
            f.Set(alpha);
        }

        void Set(float a)
        {
            _alpha = a;
            _mat.color = new Color(0f, 0f, 0f, a);
            _card.enabled = a > 0.001f;
        }
    }
}
