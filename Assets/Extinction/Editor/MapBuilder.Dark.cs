using System;
using System.Collections.Generic;
using System.Linq;
using Extinction.Visuals;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// The dark pass over every map: darker light, thick fog, and light only from fire and fungus.
    /// <list type="bullet">
    /// <item><b>Roofs:</b> every map is under a cavern roof (the Jungle and the Dunes are now giant caves),
    /// except the Beach, where Escape the Island happens at stormy dusk under the open sky (<see cref="StormFx"/>).
    /// A roof comes down to meet the ground at the map's edge, so no daylight leaks in.</item>
    /// <item><b>Light:</b> torches on stakes (flickering), lanterns hanging from the roof on ropes,
    /// glowing mushroom clusters. The sun becomes a faint cold fill. On Quest every object gets its 4
    /// nearest lights, so the ground and roof are built in tiles (<see cref="TiledGrid"/>).</item>
    /// <item><b>Shape:</b> one big original landmark per map to steer by, climbable rock walls with a ledge
    /// on top, hanging roots under the roof to swing across (the roof itself is solid and climbable),
    /// stalactites, and hiding nooks (rock hoods to crouch under).</item>
    /// </list>
    /// Props are only placed where there's room (<see cref="Free"/> checks against what's already built),
    /// so they never block the winding paths.
    /// </summary>
    public static partial class MapBuilder
    {
        // ================================================================== light presets

        /// <summary>Underground: a faint cold fill instead of the sun, dim ambient, close dark fog.</summary>
        static void DarkCavern(Color fog, float fogEnd)
        {
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.intensity = 0.14f;
                sun.color = new Color(0.55f, 0.62f, 0.8f);
                sun.shadows = LightShadows.None; // the roof would shadow everything anyway
            }
            DimAmbient(0.3f, new Color(0.9f, 0.85f, 1f));
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = 3f;
            RenderSettings.fogEndDistance = fogEnd;
        }

        /// <summary>The Beach: a low red-orange dusk sun under storm cloud, rain and lightning (StormFx).</summary>
        static void StormyDusk(Transform level)
        {
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.intensity = 0.55f;
                sun.color = new Color(1f, 0.5f, 0.32f);
                sun.transform.rotation = Quaternion.Euler(9f, 250f, 0f);
            }
            DimAmbient(0.42f, new Color(0.75f, 0.8f, 1f));
            RenderSettings.fogColor = new Color(0.13f, 0.13f, 0.17f);
            RenderSettings.fogStartDistance = 6f;
            RenderSettings.fogEndDistance = 60f;

            // A storm sky: bruised purple-grey over a dull orange horizon (a copy of the pixel sky).
            const string path = "Assets/Extinction/Materials/StormSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null) { sky = new Material(StyleKit.Sky); AssetDatabase.CreateAsset(sky, path); }
            sky.shader = StyleKit.Sky.shader;
            sky.SetColor("_TopColor", new Color(0.07f, 0.07f, 0.1f));
            sky.SetColor("_MidColor", new Color(0.17f, 0.15f, 0.2f));
            sky.SetColor("_HorizonColor", new Color(0.5f, 0.26f, 0.16f));
            sky.SetColor("_SunColor", new Color(0.9f, 0.4f, 0.2f));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;

            var storm = new GameObject("Storm").AddComponent<StormFx>();
            storm.transform.SetParent(level, false);
            storm.sky = sun;
        }

        static void DimAmbient(float scale, Color tint)
        {
            var env = UnityEngine.Object.FindFirstObjectByType<StyleEnvironment>();
            if (env == null) return;
            env.skyAmbient = env.skyAmbient * tint * scale;
            env.horizonAmbient = env.horizonAmbient * tint * scale;
            env.groundAmbient = env.groundAmbient * tint * scale;
            env.Apply();
        }

        // ================================================================== the roof

        /// <summary>
        /// A cavern roof over a rectangle: at least <paramref name="clear"/> above the ground (trees fit
        /// underneath), domed up to <paramref name="apex"/> in the middle, lumpy, and coming down to meet the
        /// ground over the last 6 m before the edge so there's no gap to the sky.
        /// </summary>
        static Func<float, float, float> CavernRoof(Func<float, float, float> ground, float x0, float x1, float z0, float z1, float apex, float clear)
        {
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            return (x, z) =>
            {
                float g = ground(x, z);
                float dome = apex - 0.004f * ((x - cx) * (x - cx) + (z - cz) * (z - cz));
                float lumps = (Mathf.PerlinNoise(x * 0.11f + 50f, z * 0.11f + 20f) - 0.5f) * 3f
                              + (Mathf.PerlinNoise(x * 0.4f + 3f, z * 0.4f + 9f) - 0.5f) * 0.8f;
                float y = Mathf.Max(g + clear, dome) + lumps;
                float edge = Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(z - z0, z1 - z));
                return Mathf.Lerp(g - 0.5f, y, Smooth(0f, 6f, edge));
            };
        }

        static void Roof(Transform level, float x0, float x1, float z0, float z1, Func<float, float, float> roof)
        {
            int resX = Mathf.CeilToInt((x1 - x0) / 0.7f), resZ = Mathf.CeilToInt((z1 - z0) / 0.7f);
            TiledGrid("Roof", level, x0, x1, z0, z1, resX, resZ, roof, (x, y, z) =>
            {
                float shade = 0.5f + 0.18f * Mathf.PerlinNoise(x * 0.35f, z * 0.35f);
                return new Color(shade, shade * 0.9f, shade * 0.82f);
            }, StyleKit.TunnelEarth, true, 2); // layer 2: solid and climbable, but not part of the AI's navmesh
        }

        /// <summary>Rock icicles hanging from the roof (no colliders: purely to look at).</summary>
        static void Stalactites(Transform parent, Func<float, float, float> roof, float x0, float x1, float z0, float z1, int count)
        {
            var g = Group("Stalactites", parent, Vector3.zero);
            var parts = new List<(Mesh, Matrix4x4)>();
            for (int i = 0; i < count; i++)
            {
                float x = Range(x0 + 6f, x1 - 6f), z = Range(z0 + 6f, z1 - 6f);
                float top = roof(x, z) + 0.4f, floor = _height(x, z);
                float len = Mathf.Min(Range(0.8f, 3.2f), Mathf.Max(0.4f, top - floor - 3.2f)); // always well above heads
                float r = Range(0.18f, 0.45f);
                var path = new List<Vector3> { Vector3.zero, new Vector3(Range(-0.1f, 0.1f), -len * 0.6f, Range(-0.1f, 0.1f)), new Vector3(0f, -len, 0f) };
                var mesh = MeshKit.Tube(path, new List<float> { r, r * 0.45f, 0.02f }, 7, (k, s) => Color.white);
                parts.Add((mesh, Matrix4x4.Translate(new Vector3(x, top, z))));
            }
            if (parts.Count > 0)
                MeshObject("Stalactites", g, Save(MeshKit.Combine(parts), "Stalactites"), StyleKit.Rock, Vector3.zero, Quaternion.identity, false, castShadows: false);
        }

        // ================================================================== light sources

        /// <summary>
        /// A torch on a wooden stake: wrapped head, a flickering flame and a warm point light that
        /// lights about 7 m round it (no shadows: cheap on Quest).
        /// </summary>
        static void Torch(Transform parent, Vector3 basePos, float lightRange = 7f)
        {
            var g = Group("Torch", parent, basePos);
            float h = 1.5f;
            var stake = new List<Vector3> { basePos, basePos + new Vector3(0.03f, h * 0.5f, 0.02f), basePos + Vector3.up * h };
            MeshObject("Stake", g, Save(MeshKit.Tube(stake, new List<float> { 0.05f, 0.045f, 0.05f }, 6, (k, s) => Color.white), "TorchStake"),
                StyleKit.Wood, Vector3.zero, Quaternion.identity, true);
            MeshObject("Wrap", g, Save(MeshKit.Blob(new Vector3(0.16f, 0.2f, 0.16f), new Color(0.35f, 0.28f, 0.22f), 1), "TorchWrap"),
                StyleKit.Rope, basePos + Vector3.up * (h + 0.05f), Quaternion.identity, false);
            var flame = MeshObject("Flame", g, Save(MeshKit.Blob(new Vector3(0.13f, 0.3f, 0.13f), Color.white, 1), "TorchFlame"),
                StyleKit.Flame, basePos + Vector3.up * (h + 0.25f), Quaternion.identity, false, false, false);
            var light = new GameObject("TorchLight").AddComponent<Light>();
            light.transform.SetParent(g, false);
            light.transform.position = basePos + Vector3.up * (h + 0.35f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.58f, 0.28f);
            light.range = lightRange;
            light.intensity = 1.7f;
            light.shadows = LightShadows.None;
            var flicker = g.gameObject.AddComponent<Flicker>();
            flicker.target = light;
            flicker.flame = flame.transform;
            flicker.amount = 0.3f;
        }

        /// <summary>An iron lantern hanging from the roof on a rope, with a steadier warm glow.</summary>
        static void Lantern(Transform parent, Vector3 roofPoint, float drop)
        {
            var g = Group("Lantern", parent, roofPoint);
            Vector3 at = roofPoint + Vector3.down * drop;
            var rope = new List<Vector3> { roofPoint + Vector3.up * 0.3f, Vector3.Lerp(roofPoint, at, 0.5f) + new Vector3(0.05f, 0f, 0f), at + Vector3.up * 0.2f };
            MeshObject("Rope", g, Save(MeshKit.Tube(rope, new List<float> { 0.02f, 0.02f, 0.02f }, 5, (k, s) => Color.white), "LanternRope"),
                StyleKit.Rope, Vector3.zero, Quaternion.identity, false, castShadows: false);
            MeshObject("Cage", g, Save(MeshKit.RoundedBox(new Vector3(0.26f, 0.34f, 0.26f), 0.04f, 2, Color.white), "LanternCage"),
                StyleKit.Iron, at, Quaternion.Euler(0f, Range(0f, 90f), 0f), false, castShadows: false);
            MeshObject("Glow", g, Save(MeshKit.Blob(new Vector3(0.2f, 0.27f, 0.2f), Color.white, 1), "LanternGlow"),
                StyleKit.LanternGlow, at, Quaternion.identity, false, false, false);
            var light = new GameObject("LanternLight").AddComponent<Light>();
            light.transform.SetParent(g, false);
            light.transform.position = at + Vector3.down * 0.1f;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.74f, 0.45f);
            light.range = 8f;
            light.intensity = 1.3f;
            light.shadows = LightShadows.None;
            var flicker = g.gameObject.AddComponent<Flicker>();
            flicker.target = light;
            flicker.amount = 0.12f;
            flicker.speed = 3f;
        }

        // ================================================================== shape: climbing, hiding, landmarks

        /// <summary>
        /// Is there room here? True when nothing already built (trees, rocks, ruins, walls) is within
        /// <paramref name="radius"/> of a point <paramref name="lift"/> above the ground.
        /// </summary>
        static bool Free(float x, float z, float radius, float lift = 1.2f)
        {
            Physics.SyncTransforms();
            var p = OnGround(x, z, lift + radius * 0.5f);
            return !Physics.CheckSphere(p, radius, ~(1 << 2), QueryTriggerInteraction.Ignore);
        }

        /// <summary>Tries random spots in a ring until one is free (or gives up). Returns false if none was.</summary>
        static bool FindSpot(float rMin, float rMax, float radius, Func<float, float, bool> ok, out Vector2 spot, int tries = 40)
        {
            for (int i = 0; i < tries; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(rMin, rMax);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if ((ok == null || ok(x, z)) && Free(x, z, radius)) { spot = new Vector2(x, z); return true; }
            }
            spot = default;
            return false;
        }

        /// <summary>
        /// A climbable rock wall: a tall slab of rock with knobby holds, and a flat ledge on top to stand on
        /// (high ground to watch from). Thick roots hang from the roof above the ledge to swing out on.
        /// </summary>
        static void ClimbWall(Transform parent, Vector2 at, float yaw, float height, Func<float, float, float> roof)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var basePos = OnGround(at.x, at.y, -0.3f);
            var g = Group("ClimbWall", parent, basePos);
            int seed = _rng.Next(100000);
            MeshObject("Slab", g, Save(MeshKit.Rock(seed, new Vector3(3.2f, height, 1.4f), 0.25f, new Color(0.55f, 0.5f, 0.45f), new Color(0.62f, 0.58f, 0.5f), 0.2f), "ClimbSlab"),
                StyleKit.Rock, basePos + Vector3.up * height * 0.5f, rot, true);
            // Holds: knobs sticking out of the front face every half metre or so.
            for (float y = 0.6f; y < height - 0.3f; y += Range(0.45f, 0.65f))
            {
                var local = new Vector3(Range(-1.1f, 1.1f), y, -0.75f);
                MeshObject("Hold", g, Save(MeshKit.Rock(_rng.Next(100000), new Vector3(0.32f, 0.22f, 0.3f), 0.3f, new Color(0.5f, 0.46f, 0.4f), new Color(0.6f, 0.55f, 0.48f), 0f), "Hold"),
                    StyleKit.Rock, basePos + rot * local, rot, true);
            }
            // The ledge on top.
            var top = basePos + Vector3.up * height + rot * new Vector3(0f, 0f, 0.4f);
            MeshObject("Ledge", g, Save(MeshKit.Rock(_rng.Next(100000), new Vector3(3.4f, 0.45f, 2.6f), 0.15f, new Color(0.55f, 0.5f, 0.45f), new Color(0.6f, 0.6f, 0.45f), 0.4f), "Ledge"),
                StyleKit.Rock, top, rot, true);
            Torch(g, top + rot * new Vector3(1.2f, 0.2f, 0.6f), 6f);
            if (roof != null) HangingRoots(g, new Vector2(top.x, top.z) + (Vector2)(rot * Vector3.back * 1.5f).XZ(), top.y + 2.1f, roof, 5);
        }

        /// <summary>
        /// Thick roots hanging from the roof down to <paramref name="bottomY"/>, with colliders: grab them to
        /// climb up to the roof or swing across. Spread in a line away from <paramref name="start"/>.
        /// </summary>
        static void HangingRoots(Transform parent, Vector2 start, float bottomY, Func<float, float, float> roof, int count)
        {
            float dir = Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < count; i++)
            {
                var p = start + new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * (i * 1.1f) + new Vector2(Range(-0.3f, 0.3f), Range(-0.3f, 0.3f));
                float top = roof(p.x, p.y) + 0.4f;
                float bottom = Mathf.Max(bottomY + Range(-0.3f, 0.4f), _height(p.x, p.y) + 2.3f); // never low enough to trip over
                if (top - bottom < 0.6f) continue;
                var path = new List<Vector3>();
                for (int k = 0; k <= 6; k++)
                {
                    float f = k / 6f;
                    path.Add(new Vector3(p.x + Mathf.Sin(f * 3f + i) * 0.12f, Mathf.Lerp(top, bottom, f), p.y + Mathf.Cos(f * 2f + i) * 0.1f));
                }
                MeshObject("ClimbRoot", parent, Save(MeshKit.Tube(path, Enumerable.Range(0, 7).Select(k => Mathf.Lerp(0.13f, 0.07f, k / 6f)).ToList(), 6,
                    (k, s) => Color.white), "ClimbRoot"), StyleKit.Root, Vector3.zero, Quaternion.identity, true, castShadows: false);
            }
        }

        /// <summary>A hiding nook: a hood of rock you can crouch under, open on one side, dark inside.</summary>
        static void HidingNook(Transform parent, Vector2 at, float yaw)
        {
            var basePos = OnGround(at.x, at.y, -0.15f);
            var g = Group("HidingNook", parent, basePos);
            var hood = Save(MeshKit.Dome(1.4f, 1.3f, 6, 14, new Color(0.55f, 0.5f, 0.45f), 0.05f), "NookHood");
            // A dome tipped onto its back edge: an overhang with the opening facing yaw.
            MeshObject("Hood", g, hood, StyleKit.Rock, basePos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.2f, 0.6f),
                Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-62f, 0f, 0f), true);
            for (int i = 0; i < 3; i++)
            {
                var side = Quaternion.Euler(0f, yaw + 90f + i * 70f, 0f) * new Vector3(0f, 0f, 1.3f);
                MeshObject("NookRock", g, Save(MeshKit.Rock(_rng.Next(100000), new Vector3(0.9f, 0.8f, 0.8f), 0.3f, new Color(0.5f, 0.46f, 0.4f), new Color(0.56f, 0.6f, 0.44f), 0.5f), "NookRock"),
                    StyleKit.Rock, basePos + side + Vector3.up * 0.3f, Quaternion.Euler(0f, Range(0f, 360f), 0f), true);
            }
        }

        /// <summary>
        /// Landmark: the ribcage of something enormous, half sunk in the ground. A spine and curved ribs arching
        /// 6 m high, solid and climbable; the gaps between the ribs are good cover.
        /// </summary>
        static void FossilRibs(Transform parent, Vector2 at, float yaw, float length)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var g = Group("Landmark_FossilRibs", parent, OnGround(at.x, at.y));
            var spine = new List<Vector3>();
            for (int k = 0; k <= 8; k++)
            {
                float f = k / 8f;
                var p = new Vector2(at.x, at.y) + (Vector2)(rot * new Vector3(0f, 0f, (f - 0.5f) * length)).XZ();
                spine.Add(OnGround(p.x, p.y, 0.25f + Mathf.Sin(f * Mathf.PI) * 0.5f));
            }
            MeshObject("Spine", g, Save(MeshKit.Tube(spine, Enumerable.Range(0, 9).Select(k => 0.45f - 0.2f * Mathf.Abs(k / 8f - 0.5f)).ToList(), 8, (k, s) => Color.white), "Spine"),
                StyleKit.FossilBone, Vector3.zero, Quaternion.identity, true);
            for (int i = 1; i < 8; i++)
            {
                float f = i / 8f;
                float size = Mathf.Sin(f * Mathf.PI) * 0.8f + 0.25f; // biggest in the middle
                foreach (float side in new[] { -1f, 1f })
                {
                    var rib = new List<Vector3>();
                    var root = spine[i];
                    for (int k = 0; k <= 8; k++)
                    {
                        float u = k / 8f;
                        // Up and out, then curling back in over the top: an arch.
                        var local = new Vector3(side * (Mathf.Sin(u * Mathf.PI * 0.85f) * 3.2f * size), u * 6f * size, 0f);
                        rib.Add(root + rot * local);
                    }
                    MeshObject("Rib", g, Save(MeshKit.Tube(rib, Enumerable.Range(0, 9).Select(k => Mathf.Lerp(0.26f, 0.09f, k / 8f)).ToList(), 7, (k, s) => Color.white), "Rib"),
                        StyleKit.FossilBone, Vector3.zero, Quaternion.identity, true);
                }
            }
            Torch(g, OnGround(at.x, at.y) + rot * new Vector3(2.8f, 0f, length * 0.55f), 8f);
        }

        /// <summary>
        /// Landmark: a colossal fossil turtle shell, tipped up on one side. Climb onto its back to look out;
        /// crawl underneath to hide.
        /// </summary>
        static void GiantShell(Transform parent, Vector2 at, float yaw)
        {
            var basePos = OnGround(at.x, at.y, -0.2f);
            var g = Group("Landmark_GiantShell", parent, basePos);
            var shell = Save(MeshKit.Dome(5f, 2.6f, 8, 24, new Color(0.62f, 0.56f, 0.46f), 0.25f), "GiantShell");
            MeshObject("Shell", g, shell, StyleKit.FossilBone, basePos + Vector3.up * 0.9f, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(12f, 0f, 0f), true);
            // The rocks it's propped on (the gap underneath is the hiding place).
            foreach (var off in new[] { new Vector3(-3.6f, 0f, 2.5f), new Vector3(3.6f, 0f, 2.5f), new Vector3(0f, 0f, 3.8f) })
                MeshObject("Prop", g, Save(MeshKit.Rock(_rng.Next(100000), new Vector3(1.4f, 1.2f, 1.4f), 0.3f, new Color(0.5f, 0.46f, 0.4f), new Color(0.56f, 0.5f, 0.42f), 0.2f), "ShellProp"),
                    StyleKit.Rock, basePos + Quaternion.Euler(0f, yaw, 0f) * off + Vector3.up * 0.4f, Quaternion.identity, true);
            // Steps of broken plates up the low side, to climb on.
            for (int i = 0; i < 4; i++)
                MeshObject("Step", g, Save(MeshKit.Rock(_rng.Next(100000), new Vector3(1.1f, 0.4f, 0.9f), 0.2f, new Color(0.6f, 0.55f, 0.45f), new Color(0.62f, 0.56f, 0.46f), 0f), "ShellStep"),
                    StyleKit.FossilBone, basePos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-1.5f + i * 0.4f, 0.25f + i * 0.5f, -5.6f + i * 0.9f), Quaternion.Euler(0f, yaw + Range(-20f, 20f), 0f), true);
            Lantern(g, basePos + Vector3.up * 9f, 3.2f);
        }

        /// <summary>
        /// Landmark (Beach): a leaning, half-drowned stone lighthouse with a dead lamp that still smoulders. A
        /// spiral of stone steps round the outside climbs to a platform at the top.
        /// </summary>
        static void Lighthouse(Transform parent, Vector2 at)
        {
            var basePos = OnGround(at.x, at.y, -0.5f);
            var g = Group("Landmark_Lighthouse", parent, basePos);
            var lean = Quaternion.Euler(4f, 0f, -5f);
            const float h = 10f;
            var tower = new List<Vector3> { Vector3.zero, Vector3.up * h * 0.5f, Vector3.up * h };
            MeshObject("Tower", g, Save(MeshKit.Tube(tower, new List<float> { 1.8f, 1.5f, 1.3f }, 14, (k, s) => Color.white, true, true), "Tower"),
                StyleKit.Ruin, basePos, lean, true);
            for (int i = 0; i < 16; i++)
            {
                float a = i * 0.62f, y = 0.6f + i * (h - 1f) / 16f;
                float r = Mathf.Lerp(1.8f, 1.3f, y / h) + 0.45f;
                MeshObject("Step", g, Save(MeshKit.RoundedBox(new Vector3(0.9f, 0.22f, 0.6f), 0.05f, 1, Color.white), "Step"),
                    StyleKit.Ruin, basePos + lean * new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), lean * Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), true);
            }
            var topPos = basePos + lean * (Vector3.up * h);
            MeshObject("Platform", g, Save(MeshKit.Disc(2.1f, 14, Color.white, Color.white, 0.1f, 5), "Platform"), StyleKit.Ruin, topPos, lean, true);
            Torch(g, topPos + lean * new Vector3(0.6f, 0f, 0.4f), 12f);
        }

        // ================================================================== per-map passes

        /// <summary>Scatters torches through a map where there's room (and where <paramref name="ok"/> allows).</summary>
        static void TorchRing(Transform parent, int count, float rMin, float rMax, Func<float, float, bool> ok)
        {
            var g = Group("Torches", parent, Vector3.zero);
            for (int i = 0; i < count; i++)
                if (FindSpot(rMin, rMax, 0.5f, ok, out var s)) Torch(g, OnGround(s.x, s.y, -0.1f));
        }

        static void LanternRow(Transform parent, Func<float, float, float> roof, int count, float rMax)
        {
            var g = Group("Lanterns", parent, Vector3.zero);
            for (int i = 0; i < count; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(3f, rMax);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float top = roof(x, z), floor = _height(x, z);
                float drop = Mathf.Clamp(top - floor - 3.4f, 1f, 8f); // the lantern hangs about 3.4 m above the floor
                Lantern(g, new Vector3(x, top, z), drop);
            }
        }

        static void NooksAndWalls(Transform parent, Func<float, float, float> roof, float rMin, float rMax, int walls, int nooks, Func<float, float, bool> ok)
        {
            var g = Group("ClimbAndHide", parent, Vector3.zero);
            for (int i = 0; i < walls; i++)
                if (FindSpot(rMin, rMax, 2f, ok, out var s)) ClimbWall(g, s, Mathf.Atan2(s.x, s.y) * Mathf.Rad2Deg + 180f, Range(3.6f, 5f), roof);
            for (int i = 0; i < nooks; i++)
                if (FindSpot(rMin, rMax, 1.6f, ok, out var s)) HidingNook(g, s, Range(0f, 360f));
        }

        /// <summary>The Jungle becomes a vast overgrown cavern, with the fossil ribcage as its landmark.</summary>
        static void DarkJungle(Transform level)
        {
            DarkCavern(new Color(0.045f, 0.05f, 0.04f), 34f);
            var roof = CavernRoof(JungleHeight, -34f, 34f, -34f, 34f, 18f, 14f);
            Roof(level, -34f, 34f, -34f, 34f, roof);
            var dark = Group("Dark", level, Vector3.zero);
            Stalactites(dark, roof, -34f, 34f, -34f, 34f, 50);
            bool ok(float x, float z) => PolyDist(x, z, JungleRavine) > 3f;
            FossilRibsAt(dark, 8f, 18f, ok, 14f);
            TorchRing(dark, 10, 5f, 22f, ok);
            LanternRow(dark, roof, 5, 18f);
            NooksAndWalls(dark, roof, 8f, 22f, 2, 3, ok);
            for (int i = 0; i < 4; i++)
                if (FindSpot(6f, 22f, 0.8f, ok, out var s)) MushroomCluster(dark, s, Range(1.4f, 2.4f)); // tall fungus thickets: cover
        }

        /// <summary>The Dunes become a sand cavern over an underground sea, with the giant shell as its landmark.</summary>
        static void DarkDunes(Transform level)
        {
            DarkCavern(new Color(0.06f, 0.05f, 0.04f), 36f);
            var roof = CavernRoof(DunesHeight, -38f, 38f, -36f, 44f, 15f, 11f);
            Roof(level, -38f, 38f, -36f, 44f, roof);
            var dark = Group("Dark", level, Vector3.zero);
            Stalactites(dark, roof, -38f, 38f, -36f, 44f, 45);
            bool ok(float x, float z) => z < DuneSeaZ - 3f;
            if (FindSpot(6f, 16f, 4.5f, ok, out var s)) GiantShell(dark, s, Range(0f, 360f));
            TorchRing(dark, 10, 4f, 24f, ok);
            LanternRow(dark, roof, 5, 20f);
            NooksAndWalls(dark, roof, 6f, 22f, 2, 3, ok);
            for (int i = 0; i < 4; i++)
                if (FindSpot(6f, 22f, 0.8f, ok, out var m)) MushroomCluster(dark, m, Range(1.2f, 2f));
        }

        /// <summary>The Beach stays open (Escape the Island) but at stormy dusk, lit by torches and the lighthouse.</summary>
        static void DarkBeach(Transform level)
        {
            StormyDusk(level);
            var dark = Group("Dark", level, Vector3.zero);
            // The lighthouse stands out on the rocks to one side of the run to the sea.
            Lighthouse(dark, new Vector2(-BeachHalfWidth - 5f, BeachWaterZ - 14f));
            // Torches lining both sides of the beach run, every 9 m or so.
            var torches = Group("Torches", dark, Vector3.zero);
            for (float z = 2f; z < BeachWaterZ - 4f; z += 9f)
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * (BeachHalfWidth - Range(0.5f, 1.5f));
                    if (Free(x, z, 0.5f)) Torch(torches, OnGround(x, z, -0.1f));
                }
            var hide = Group("ClimbAndHide", dark, Vector3.zero);
            for (int i = 0; i < 3; i++)
            {
                float x = Range(-BeachHalfWidth + 2f, BeachHalfWidth - 2f), z = Range(8f, BeachWaterZ - 10f);
                if (Free(x, z, 1.6f)) HidingNook(hide, new Vector2(x, z), Range(0f, 360f));
            }
        }

        /// <summary>The Tunnels were already underground: darker, with torches and lanterns added.</summary>
        static void DarkTunnels(Transform level)
        {
            DarkCavern(new Color(0.04f, 0.035f, 0.03f), 30f);
            var dark = Group("Dark", level, Vector3.zero);
            var torches = Group("Torches", dark, Vector3.zero);
            foreach (var room in Rooms)
            {
                // Two torches by the walls of each room, where there's room.
                for (int k = 0; k < 2; k++)
                {
                    float a = Range(0f, Mathf.PI * 2f);
                    var p = room.c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (room.r - 1.2f);
                    if (Free(p.x, p.y, 0.5f)) Torch(torches, OnGround(p.x, p.y, -0.1f), 6f);
                }
                if (room.cavern) Lantern(dark, new Vector3(room.c.x, TunnelsCeiling(room.c.x, room.c.y), room.c.y),
                    Mathf.Clamp(TunnelsCeiling(room.c.x, room.c.y) - room.floor - 3.4f, 0.8f, 6f));
            }
            var great = Rooms.First(r => r.name == "GreatCavern");
            FossilRibs(dark, great.c + new Vector2(-2f, 3f), 30f, 9f);
        }

        /// <summary>
        /// The lobby at night: the sun becomes faint moonlight over the nest's rim, a night sky, darker fog,
        /// and a ring of flickering torches round the nest floor (clear of the mode holes, the computer and the
        /// shop, which Free() checks for). Called by LobbyBuilder after the lobby is built.
        /// </summary>
        internal static void DarkLobby(Transform level, Func<float, float, float> height)
        {
            // Borrow the map helpers' state for a moment (they save meshes under the lobby's name).
            var (oldPrefix, oldCounter, oldHeight, oldRng) = (_prefix, _meshCounter, _height, _rng);
            _prefix = "Lobby";
            _meshCounter = 9000;
            _height = height;
            _rng = new Random(909);
            try
            {
                var sun = RenderSettings.sun;
                if (sun != null)
                {
                    sun.intensity = 0.35f;
                    sun.color = new Color(0.6f, 0.68f, 0.9f);
                    sun.shadowStrength = 0.6f;
                }
                DimAmbient(0.35f, new Color(0.85f, 0.9f, 1f));
                RenderSettings.fogColor = new Color(0.05f, 0.05f, 0.07f);
                RenderSettings.fogStartDistance = 6f;
                RenderSettings.fogEndDistance = 60f;

                const string path = "Assets/Extinction/Materials/NightSky.mat";
                var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (sky == null) { sky = new Material(StyleKit.Sky); AssetDatabase.CreateAsset(sky, path); }
                sky.shader = StyleKit.Sky.shader;
                sky.SetColor("_TopColor", new Color(0.02f, 0.02f, 0.04f));
                sky.SetColor("_MidColor", new Color(0.05f, 0.05f, 0.09f));
                sky.SetColor("_HorizonColor", new Color(0.1f, 0.09f, 0.12f));
                sky.SetColor("_SunColor", new Color(0.7f, 0.75f, 0.9f));
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;

                var g = Group("Torches", level, Vector3.zero);
                for (int i = 0; i < 10; i++)
                {
                    float a = i / 10f * Mathf.PI * 2f + 0.15f;
                    for (float r = 10.8f; r > 8.5f; r -= 0.6f) // as close to the wall as there's room
                    {
                        float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                        if (!Free(x, z, 0.5f)) continue;
                        Torch(g, OnGround(x, z, -0.1f), 7.5f);
                        break;
                    }
                }
            }
            finally
            {
                (_prefix, _meshCounter, _height, _rng) = (oldPrefix, oldCounter, oldHeight, oldRng);
            }
        }

        static void FossilRibsAt(Transform parent, float rMin, float rMax, Func<float, float, bool> ok, float length)
        {
            if (FindSpot(rMin, rMax, 4f, ok, out var s)) FossilRibs(parent, s, Range(0f, 360f), length);
        }
    }

    static class VecXZ
    {
        /// <summary>A Vector3's x and z as a Vector2.</summary>
        public static Vector2 XZ(this Vector3 v) => new Vector2(v.x, v.z);
    }
}
