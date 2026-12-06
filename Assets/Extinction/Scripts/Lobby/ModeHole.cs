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
    /// A hole in the lobby floor. Dropping into it will later start matchmaking for its mode;
    /// for now it logs the mode and sends the player back to the spawn point.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ModeHole : MonoBehaviour
    {
        public GameMode mode;
        public Transform spawnPoint;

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

            Debug.Log($"[Extinction] Player entered the {mode} hole.");
            if (spawnPoint != null)
                player.TeleportTo(spawnPoint.position);
        }
    }
}
