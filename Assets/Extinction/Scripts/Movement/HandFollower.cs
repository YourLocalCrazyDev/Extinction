using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Movement
{
    /// <summary>
    /// A physical hand that follows its tracked controller but never passes through level geometry.
    /// When it meets a surface it anchors there, and ArmLocomotion uses the controller's motion
    /// relative to that anchor to push the player's body around.
    /// </summary>
    public class HandFollower : MonoBehaviour
    {
        [Tooltip("Transform driven by the tracked controller (child of the rig's Camera Offset).")]
        public Transform controller;

        [Tooltip("Which hand this is; used for haptics.")]
        public XRNode node = XRNode.LeftHand;

        [Tooltip("Haptic strength (0-1) when the hand first touches a surface.")]
        [Range(0f, 1f)] public float hapticAmplitude = 0.25f;

        [Tooltip("Haptic length in seconds.")]
        public float hapticDuration = 0.04f;

        public bool IsAnchored { get; private set; }
        public Vector3 Anchor { get; private set; }
        public Vector3 AnchorNormal { get; private set; }

        Vector3 _lastControllerLocal;
        bool _hasLastControllerLocal;

        /// <summary>World-space position the hand currently occupies.</summary>
        public Vector3 HandPosition => transform.position;

        /// <summary>
        /// How far the controller moved this step in its tracking space, expressed in world
        /// directions (rig movement excluded).
        /// </summary>
        public Vector3 ConsumeTrackedDelta(Transform rigRoot)
        {
            Vector3 local = rigRoot.InverseTransformPoint(controller.position);
            Vector3 delta = _hasLastControllerLocal ? local - _lastControllerLocal : Vector3.zero;
            _lastControllerLocal = local;
            _hasLastControllerLocal = true;
            return rigRoot.TransformVector(delta);
        }

        public void SnapTo(Vector3 position)
        {
            transform.position = position;
        }

        /// <summary>When the current grip started (Time.time). ArmLocomotion holds wall grips for a moment.</summary>
        public float AnchoredAt { get; private set; }

        float _nextThud;

        public void SetAnchor(Vector3 point, Vector3 normal)
        {
            bool wasAnchored = IsAnchored;
            IsAnchored = true;
            Anchor = point;
            AnchorNormal = normal;
            transform.position = point;
            if (!wasAnchored)
            {
                AnchoredAt = Time.time;
                Haptic();
                // A soft knock on touch, at most a few per second per hand so running doesn't spam it.
                if (Time.time >= _nextThud && isActiveAndEnabled && !Game.PlayerAbility.LocalIsSilent) // the owl makes no sound
                {
                    _nextThud = Time.time + 0.12f;
                    Game.Sfx.Play(Game.Sfx.Thud, point, 0.35f, Random.Range(0.85f, 1.15f));
                    Game.Dismember.Puff(point + normal * 0.03f, 2); // a little dust off the surface
                }
            }
        }

        public void Release()
        {
            IsAnchored = false;
        }

        public void ResetTracking()
        {
            IsAnchored = false;
            _hasLastControllerLocal = false;
            if (controller != null)
                transform.position = controller.position;
        }

        void Haptic()
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid)
                device.SendHapticImpulse(0u, hapticAmplitude, hapticDuration);
        }
    }
}
