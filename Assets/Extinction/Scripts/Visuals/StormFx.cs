using Extinction.Game;
using UnityEngine;

namespace Extinction.Visuals
{
    /// <summary>
    /// The storm over the open Beach map (Escape the Island happens at stormy dusk): slanted rain that
    /// follows the player's head (so only a small box of drops ever exists), and every so often lightning:
    /// the sky light flashes white for a moment and thunder rolls a second or two later.
    /// Built by MapBuilder; costs one small particle system and an occasional light change.
    /// </summary>
    public class StormFx : MonoBehaviour
    {
        [Tooltip("The scene's directional light (dim at dusk; lightning brightens it for a moment).")]
        public Light sky;
        public Vector2 secondsBetweenStrikes = new Vector2(9f, 22f);
        public int dropsPerSecond = 500;

        ParticleSystem _rain;
        float _nextStrike, _flashUntil, _baseIntensity;
        Color _baseColor;

        void Start()
        {
            if (sky != null) { _baseIntensity = sky.intensity; _baseColor = sky.color; }
            _nextStrike = Time.time + Random.Range(secondsBetweenStrikes.x, secondsBetweenStrikes.y);
            _rain = MakeRain();
        }

        /// <summary>Thin pale streaks falling at a slant in a 16 m box around the player.</summary>
        ParticleSystem MakeRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 14f;
            main.startSize3D = true;
            main.startSizeX = 0.015f;
            main.startSizeY = 0.45f;
            main.startSizeZ = 0.015f;
            main.startColor = new Color(0.72f, 0.76f, 0.82f, 0.35f);
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = dropsPerSecond;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 0.1f, 16f);
            go.transform.rotation = Quaternion.Euler(100f, 20f, 0f); // falling down, slanted by the wind
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2.5f;
            r.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
            r.sharedMaterial.color = main.startColor.color;
            ps.Play();
            return ps;
        }

        void LateUpdate()
        {
            // The rain box rides above the player's head.
            var cam = Camera.main;
            if (_rain != null && cam != null) _rain.transform.position = cam.transform.position + Vector3.up * 8f + Vector3.left * 2f;

            if (Time.time >= _nextStrike)
            {
                _nextStrike = Time.time + Random.Range(secondsBetweenStrikes.x, secondsBetweenStrikes.y);
                _flashUntil = Time.time + Random.Range(0.12f, 0.28f);
                Invoke(nameof(Thunder), Random.Range(0.8f, 2.2f)); // light first, sound after
            }
            if (sky == null) return;
            bool flash = Time.time < _flashUntil && Mathf.PerlinNoise(Time.time * 40f, 0f) > 0.35f; // a stuttering double flash
            sky.intensity = flash ? 2.6f : _baseIntensity;
            sky.color = flash ? new Color(0.85f, 0.9f, 1f) : _baseColor;
        }

        void Thunder() => Sfx.Play(Sfx.Thunder, null, 0.7f, Random.Range(0.8f, 1.05f));
    }
}
