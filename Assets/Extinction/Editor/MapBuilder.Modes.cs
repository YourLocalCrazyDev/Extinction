using System;
using System.Collections.Generic;
using Extinction.Game;
using UnityEngine;

namespace Extinction.EditorTools
{
    /// <summary>
    /// The mode objects a map can hold. Each is a switched-off GameObject with the mode's rules component,
    /// its own markers (turtle spawns, bird spawn, arena centre, goals) and its own props (egg nests, the
    /// home burrow, the "to the sea" sign), so a map only shows what the chosen mode needs.
    /// MapInfo (in the scene) switches the chosen one on when the map loads.
    /// </summary>
    public static partial class MapBuilder
    {
        /// <summary>Spawns, bird spawn and centre for any mode, all as children of the mode object.</summary>
        static void Wire(GameModeManager mode, Vector3 spawnCentre, float spawnRadius, Vector3 spawnFacing,
            Vector3 birdAt, Vector3 birdFacing, Vector3 centre)
        {
            var spawns = Ring("TurtleSpawns", spawnCentre, spawnRadius, 6, spawnFacing);
            spawns[0].parent.SetParent(mode.transform, true);
            var bird = Marker("BirdSpawn", OnGround(birdAt.x, birdAt.z, 0.05f), birdFacing);
            bird.SetParent(mode.transform, true);
            var mid = Marker("ArenaCentre", OnGround(centre.x, centre.z), Vector3.forward);
            mid.SetParent(mode.transform, true);
            mode.turtleSpawns = spawns;
            mode.birdSpawn = bird;
            mode.arenaCentre = mid;
        }

        static PurgeMode AddPurge(Vector3 spawnCentre, Vector3 spawnFacing, Vector3 birdAt, Vector3 centre)
        {
            var mode = new GameObject("Mode_Purge").AddComponent<PurgeMode>();
            Wire(mode, spawnCentre, 1.6f, spawnFacing, birdAt, (spawnCentre - birdAt).normalized, centre);
            return mode;
        }

        /// <summary>Three nests with one egg each, the home marker (and its look, built by the map), spawns by home.</summary>
        static EggStealMode AddEggSteal(Vector3[] nests, Vector3 homeXZ, Action<Transform> buildHome,
            Vector3 spawnCentre, Vector3 birdAt, Vector3 centre)
        {
            var mode = new GameObject("Mode_EggSteal").AddComponent<EggStealMode>();
            var eggs = new List<StealEgg>();
            for (int i = 0; i < nests.Length; i++)
                eggs.Add(Nest(mode.transform, nests[i], i));
            var homeLook = Group("HomeBurrow", mode.transform, OnGround(homeXZ.x, homeXZ.z));
            buildHome?.Invoke(homeLook);
            var home = Marker("Home", OnGround(homeXZ.x, homeXZ.z, 0.1f), Vector3.forward);
            home.SetParent(homeLook, true);
            mode.eggs = eggs.ToArray();
            mode.home = home;
            Wire(mode, spawnCentre, 1.5f, (nests[0] - spawnCentre).normalized, birdAt, (homeXZ - birdAt).normalized, centre);
            return mode;
        }

        /// <summary>The nest the turtles wait in, the line where the sea starts (safe beyond it), and the waves.</summary>
        static EscapeMode AddEscape(Vector3 nestXZ, Vector3 waterLinePos, Vector3 seaDirection, Vector3 birdAt, Vector3 centre,
            float waveSeconds, Action<Transform> buildProps = null)
        {
            var mode = new GameObject("Mode_Escape").AddComponent<EscapeMode>();
            mode.waveSeconds = waveSeconds;
            var nest = Marker("Nest", OnGround(nestXZ.x, nestXZ.z), seaDirection);
            nest.SetParent(mode.transform, true);
            var water = Marker("WaterLine", waterLinePos, seaDirection);
            water.SetParent(mode.transform, true);
            mode.nest = nest;
            mode.waterLine = water;
            if (buildProps != null)
            {
                var props = Group("EscapeProps", mode.transform, Vector3.zero);
                buildProps(props);
            }
            Wire(mode, nestXZ, 1.6f, seaDirection, birdAt, -seaDirection, centre);
            return mode;
        }

        /// <summary>A shallow sand nest ringed with twigs, with one glowing egg to steal.</summary>
        static StealEgg Nest(Transform parent, Vector3 xz, int index)
        {
            var nest = Group($"Nest_{index}", parent, OnGround(xz.x, xz.z));
            MeshObject("NestMound", nest, Save(MeshKit.Annulus(0.55f, 1.4f, 20, new Color(0.95f, 0.88f, 0.78f), false, 0.12f, index), "NestMound"),
                StyleKit.Sand, OnGround(xz.x, xz.z, 0.06f), Quaternion.identity, false, castShadows: false);
            for (int k = 0; k < 12; k++)
            {
                float a = k / 12f * Mathf.PI * 2f + Range(-0.1f, 0.1f);
                float r = Range(0.85f, 1.15f);
                Vector3 c = xz + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                Vector3 t = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Range(0.4f, 0.6f);
                Stick(nest, OnGround(c.x - t.x, c.z - t.z, Range(0.08f, 0.22f)), OnGround(c.x + t.x, c.z + t.z, Range(0.08f, 0.25f)),
                    0.035f, 0.025f, StyleKit.Driftwood, 900 + index * 20 + k, false);
            }
            var eggGo = new GameObject("StealEgg");
            eggGo.transform.SetParent(nest, false);
            eggGo.transform.position = OnGround(xz.x, xz.z, 0.32f);
            eggGo.AddComponent<MeshFilter>().sharedMesh = Save(LobbyBuilder.EggMesh(new Vector3(0.42f, 0.55f, 0.42f), 3), "StealEgg");
            eggGo.AddComponent<MeshRenderer>().sharedMaterial = StyleKit.EggGlow;
            var col = eggGo.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.4f;
            var egg = eggGo.AddComponent<StealEgg>();
            egg.nest = nest;
            var light = new GameObject("EggLight").AddComponent<Light>();
            light.transform.SetParent(eggGo.transform, false);
            light.transform.localPosition = Vector3.up * 0.5f;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.9f, 0.55f);
            light.range = 3f;
            light.intensity = 1.2f;
            light.shadows = LightShadows.None;
            return egg;
        }

        /// <summary>A ring of driftwood round the home marker and a painted HOME sign (used by every map's home).</summary>
        static void HomeRing(Transform home, Vector3 xz, float radius, Vector3 signOffset, float signYaw)
        {
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * Mathf.PI * 2f;
                Vector3 from = xz + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                Vector3 to = xz + new Vector3(Mathf.Cos(a + 0.9f), 0f, Mathf.Sin(a + 0.9f)) * (radius + 0.1f);
                Stick(home, OnGround(from.x, from.z, 0.15f), OnGround(to.x, to.z, 0.15f), 0.11f, 0.08f, StyleKit.Driftwood, 40 + k, false);
            }
            SignBoard(home, OnGround(xz.x + signOffset.x, xz.z + signOffset.z), Quaternion.Euler(0f, signYaw, 0f), "HOME\n<size=60%>BURROW</size>");
        }
    }
}
