using Extinction.Movement;
using UnityEngine;

namespace Extinction.Lobby
{
    public enum GameMode
    {
        Purge,
        EscapeTheIsland,
        EggSteal
    }

    /// <summary>
    /// A hole in the lobby floor. Dropping into it starts its mode (offline for now; later it
    /// will quick-join a public room for that mode).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ModeHole : MonoBehaviour
    {
        public GameMode mode;
        public Transform spawnPoint;
        bool _started;

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            var player = other.attachedRigidbody != null
                ? other.attachedRigidbody.GetComponent<ArmLocomotion>()
                : null;
            if (player == null)
                return;

            if (_started) return;
            _started = true;
            Extinction.Game.GameSession.StartMode(mode);
        }
    }
}
