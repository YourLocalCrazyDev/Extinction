using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Lobby
{
    /// <summary>Anything a flipper tip (VR) or a mouse click (PC mode) can press.</summary>
    public interface IPokeable
    {
        /// <param name="tip">The fingertip that poked it, or null for a mouse click.</param>
        void Poke(Fingertip tip);
    }

}
