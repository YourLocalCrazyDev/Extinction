using Extinction.Lobby;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Put on a turtle (AI or, later, remote player). When the local player is the bird and touches
    /// it with a wing-hand (VR) or clicks it in reach (PC), the turtle is caught.
    /// </summary>
    public class CatchTarget : MonoBehaviour, IPokeable
    {
        public Participant participant;

        void OnTriggerEnter(Collider other)
        {
            var tip = other.GetComponent<Fingertip>();
            if (tip != null) Poke(tip);
        }

        public void Poke(Fingertip tip)
        {
            var manager = GameModeManager.Instance;
            if (manager == null || participant == null) return;
            var local = manager.LocalPlayer;
            if (local == null || local.role != Role.Bird || local.Caught) return;
            if (!participant.Huntable) return;
            if (tip != null) tip.Haptic();
            manager.Catch(participant, local.Position, local);
        }
    }

}
