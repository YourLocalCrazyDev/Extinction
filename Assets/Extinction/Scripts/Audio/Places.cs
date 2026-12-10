using UnityEngine;

namespace Extinction.Audio
{
    /// <summary>
    /// How places sound. The lobby is a rock-walled nest: a stone reverb over the whole bowl and a short echo
    /// on your ears. On the island, the jungle under its canopy is a cave of leaves and rock (a cave reverb zone
    /// over the left third); the open camp, path and beach stay dry under the storm.
    /// One reverb zone and at most one echo filter: cheap on Quest.
    /// </summary>
    public static class Places
    {
        public static void Lobby(Transform lobby)
        {
            Zone(lobby, Vector3.up * 4f, AudioReverbPreset.StoneCorridor, 9f, 14f);
            Echo(true);
        }

        public static void Island(Transform island, float jungleCentreX, float jungleRadius)
        {
            Zone(island, new Vector3(jungleCentreX, 4f, 0f), AudioReverbPreset.Cave, jungleRadius, jungleRadius + 8f);
            Echo(false);
        }

        static void Zone(Transform parent, Vector3 at, AudioReverbPreset preset, float inner, float outer)
        {
            var z = new GameObject("Reverb").AddComponent<AudioReverbZone>();
            z.transform.SetParent(parent, false);
            z.transform.localPosition = at;
            z.reverbPreset = preset;
            z.minDistance = inner;
            z.maxDistance = outer;
        }

        /// <summary>A short slap-back echo on the listener (rock all round), or none.</summary>
        static void Echo(bool on)
        {
            var listener = Object.FindFirstObjectByType<AudioListener>();
            if (listener == null) return;
            var echo = listener.GetComponent<AudioEchoFilter>();
            if (!on) { if (echo != null) Object.Destroy(echo); return; }
            if (echo == null) echo = listener.gameObject.AddComponent<AudioEchoFilter>();
            echo.delay = 180f;
            echo.decayRatio = 0.28f;
            echo.wetMix = 0.22f;
            echo.dryMix = 1f;
        }
    }
}
