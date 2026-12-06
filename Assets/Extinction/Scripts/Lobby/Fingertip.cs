using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Lobby
{
    /// <summary>
    /// A small trigger sphere on the tip of a flipper. Pokeable things react when it enters them.
    /// Needs a kinematic Rigidbody so trigger events fire.
    /// </summary>
    [RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
    public class Fingertip : MonoBehaviour
    {
        public XRNode node = XRNode.RightHand;
        [Range(0f, 1f)] public float hapticAmplitude = 0.35f;
        public float hapticDuration = 0.03f;

        void Reset()
        {
            GetComponent<SphereCollider>().isTrigger = true;
            GetComponent<SphereCollider>().radius = 0.015f;
            GetComponent<Rigidbody>().isKinematic = true;
        }

        public void Haptic()
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid)
                device.SendHapticImpulse(0u, hapticAmplitude, hapticDuration);
        }
    }
}
