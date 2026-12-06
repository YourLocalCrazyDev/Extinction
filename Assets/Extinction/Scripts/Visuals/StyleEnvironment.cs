using UnityEngine;
using UnityEngine.Rendering;

namespace Extinction.Visuals
{
    /// <summary>
    /// Scene-wide look settings for the Extinction/Toon shader: trilight ambient colours
    /// (sky / horizon / ground bounce) pushed to shader globals, kept in step with RenderSettings.
    /// One per scene.
    /// </summary>
    [ExecuteAlways]
    public class StyleEnvironment : MonoBehaviour
    {
        public Color skyAmbient = new Color(0.50f, 0.66f, 0.92f);
        public Color horizonAmbient = new Color(0.95f, 0.74f, 0.58f);
        public Color groundAmbient = new Color(0.72f, 0.58f, 0.40f);

        static readonly int SkyId = Shader.PropertyToID("_ExtAmbientSky");
        static readonly int EquatorId = Shader.PropertyToID("_ExtAmbientEquator");
        static readonly int GroundId = Shader.PropertyToID("_ExtAmbientGround");

        void OnEnable() => Apply();
        void OnValidate() => Apply();

#if UNITY_EDITOR
        void Update()
        {
            if (!Application.isPlaying)
                Apply();
        }
#endif

        public void Apply()
        {
            Shader.SetGlobalColor(SkyId, skyAmbient.linear);
            Shader.SetGlobalColor(EquatorId, horizonAmbient.linear);
            Shader.SetGlobalColor(GroundId, groundAmbient.linear);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmbient;
            RenderSettings.ambientEquatorColor = horizonAmbient;
            RenderSettings.ambientGroundColor = groundAmbient;
        }
    }
}
