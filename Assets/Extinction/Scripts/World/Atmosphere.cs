using UnityEngine;
using UnityEngine.Rendering;

namespace Extinction.World
{
    /// <summary>
    /// The mood of a place: how dark it is, the fog, and the faint moonlight. The game is dark everywhere
    /// and lit by fire (torches, lanterns) and glowing fungus; this only sets the base those lights sit on.
    /// </summary>
    public static class Atmosphere
    {
        static Light _moon;

        /// <summary>Night, underground or in a nest: a faint cold moon, dark ambient, close murky fog.</summary>
        public static void Dark(float fogEnd = 32f)
        {
            Moon(0.18f, new Color(0.55f, 0.6f, 0.78f), new Vector3(55f, -30f, 0f));
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.10f, 0.13f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.06f, 0.06f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.035f, 0.03f);
            Fog(new Color(0.035f, 0.032f, 0.03f), 3f, fogEnd);
            RenderSettings.skybox = null;
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = RenderSettings.fogColor; }
        }

        /// <summary>The open coast at stormy dusk: a low red sun under cloud, bruised sky colour, wet fog.</summary>
        public static void StormyDusk()
        {
            Moon(0.5f, new Color(1f, 0.5f, 0.32f), new Vector3(9f, 250f, 0f));
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.16f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.13f, 0.1f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.05f, 0.05f);
            Fog(new Color(0.13f, 0.12f, 0.16f), 6f, 70f);
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = new Color(0.16f, 0.13f, 0.17f); }
        }

        static void Fog(Color c, float start, float end)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = c;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
        }

        /// <summary>The one directional light (moon or low sun), made once and reused.</summary>
        public static Light Moon(float intensity, Color color, Vector3 euler)
        {
            if (_moon == null)
            {
                _moon = new GameObject("Moon").AddComponent<Light>();
                _moon.type = LightType.Directional;
                _moon.shadows = LightShadows.Soft;
                if (Application.isPlaying) Object.DontDestroyOnLoad(_moon.gameObject); // (edit-mode previews too)
                RenderSettings.sun = _moon;
            }
            _moon.intensity = intensity;
            _moon.color = color;
            _moon.transform.rotation = Quaternion.Euler(euler);
            return _moon;
        }
    }
}
