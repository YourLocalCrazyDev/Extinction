using Extinction.Audio;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// The storm over the open part of the island (the camp, the escape path and the beach; not under the
    /// jungle canopy): slanted rain in a small box that follows your head, and every so often lightning:
    /// the sky light flashes white for a moment and thunder rolls a second or two later.
    /// One small particle system and an occasional light change: cheap on Quest.
    /// </summary>
    public class Rain : MonoBehaviour
    {
        ParticleSystem _rain;
        Light _sky;
        float _base, _nextStrike, _flashUntil;
        Color _baseColor;

        void Start()
        {
            _sky = RenderSettings.sun;
            if (_sky != null) { _base = _sky.intensity; _baseColor = _sky.color; }
            _nextStrike = Time.time + Random.Range(6f, 14f);
            var go = new GameObject("Drops");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(100f, 20f, 0f); // falling, slanted by the wind
            _rain = go.AddComponent<ParticleSystem>();
            _rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _rain.main;
            main.startLifetime = 1.1f;
            main.startSpeed = 14f;
            main.startSize3D = true;
            main.startSizeX = 0.015f; main.startSizeY = 0.5f; main.startSizeZ = 0.015f;
            main.startColor = new Color(0.7f, 0.74f, 0.82f, 0.3f);
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = _rain.emission;
            em.rateOverTime = 550f;
            var shape = _rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 0.1f, 16f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2.5f;
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = main.startColor.color };
            _rain.Play();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            bool open = cam.transform.position.x > IslandWorld.JungleEdge; // the canopy keeps the jungle dry
            _rain.transform.position = cam.transform.position + new Vector3(-2f, 8f, 0f);
            var em = _rain.emission;
            em.enabled = open;

            if (Time.time >= _nextStrike)
            {
                _nextStrike = Time.time + Random.Range(9f, 22f);
                _flashUntil = Time.time + Random.Range(0.12f, 0.3f);
                Invoke(nameof(Thunder), Random.Range(0.8f, 2.2f));
            }
            if (_sky == null) return;
            bool flash = Time.time < _flashUntil && Mathf.PerlinNoise(Time.time * 40f, 0f) > 0.35f; // a stuttering double flash
            _sky.intensity = flash ? (open ? 2.4f : 1f) : _base;
            _sky.color = flash ? new Color(0.85f, 0.9f, 1f) : _baseColor;
        }

        void Thunder()
        {
            var cam = Camera.main;
            Sfx.Play(Sfx.Thunder, cam != null ? cam.transform.position + Random.onUnitSphere * 30f : (Vector3?)null, 0.9f, Random.Range(0.8f, 1.05f));
        }
    }
}
