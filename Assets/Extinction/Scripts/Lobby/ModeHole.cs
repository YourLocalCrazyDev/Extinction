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
    /// A hole in the lobby floor. Dropping into it starts its mode: offline with AI, or online
    /// (a vote for your room, or quick play in a public room for that mode).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ModeHole : MonoBehaviour
    {
        public GameMode mode;
        public Transform spawnPoint;
        float _lastStart = -100f;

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

            // Once per drop (online you might drop in again later, e.g. when a vote was already going on).
            if (Time.time - _lastStart < 6f) return;
            _lastStart = Time.time;
            Extinction.Game.GameSession.StartMode(mode);
        }
    }
}
