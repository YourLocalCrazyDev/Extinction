using UnityEngine;
using UnityEngine.Rendering;

namespace Extinction.Characters
{
    /// <summary>
    /// The cute turtle body. Head follows the headset, flippers follow the hands and the body
    /// hangs below the head, turning to face where the head looks.
    /// The local player only sees their own flippers (head and body still cast shadows).
    /// Ready for multiplayer: remote players set the targets from network data and leave isLocal off.
    /// </summary>
    public class TurtleAvatar : MonoBehaviour
    {
        [Header("Targets (leave empty for a static display turtle)")]
        public Transform headTarget;
        public Transform leftHandTarget;
        public Transform rightHandTarget;
        [Tooltip("Optional: rotation source for the left flipper (e.g. the tracked controller).")]
        public Transform leftHandRotation;
        [Tooltip("Optional: rotation source for the right flipper (e.g. the tracked controller).")]
        public Transform rightHandRotation;

        [Header("Parts")]
        public Transform head;
        public Transform body;
        public Transform leftFlipper;
        public Transform rightFlipper;

        [Header("Local player")]
        public bool isLocal;
        [Tooltip("Renderers hidden from the local player's own view (they still cast shadows).")]
        public Renderer[] hiddenForLocal;

        [Header("Shell")]
        public Renderer[] shellRenderers;
        public Material[] shellVariants;
        [Min(0)] public int shellVariant;

        [Header("Feel")]
        public Vector3 bodyOffset = new Vector3(0f, -0.32f, -0.04f);
        public float bodyTurnSpeed = 6f;

        void OnEnable()
        {
            ApplyLocalVisibility();
            ApplyShellVariant();
        }

        void OnValidate()
        {
            ApplyShellVariant();
        }

        void LateUpdate()
        {
            if (headTarget != null && head != null)
            {
                head.SetPositionAndRotation(headTarget.position, headTarget.rotation);

                if (body != null)
                {
                    Vector3 forward = Vector3.ProjectOnPlane(headTarget.forward, Vector3.up);
                    if (forward.sqrMagnitude < 1e-4f)
                        forward = body.forward;
                    Quaternion yaw = Quaternion.LookRotation(forward.normalized, Vector3.up);
                    Quaternion bodyRot = Quaternion.Slerp(body.rotation, yaw, 1f - Mathf.Exp(-bodyTurnSpeed * Time.deltaTime));
                    body.SetPositionAndRotation(headTarget.position + bodyRot * bodyOffset, bodyRot);
                }
            }

            FollowHand(leftFlipper, leftHandTarget, leftHandRotation);
            FollowHand(rightFlipper, rightHandTarget, rightHandRotation);
        }

        static void FollowHand(Transform flipper, Transform target, Transform rotationSource)
        {
            if (flipper == null || target == null)
                return;
            Quaternion rot = rotationSource != null ? rotationSource.rotation : target.rotation;
            flipper.SetPositionAndRotation(target.position, rot);
        }

        public void ApplyLocalVisibility()
        {
            if (hiddenForLocal == null)
                return;
            foreach (var r in hiddenForLocal)
            {
                if (r == null) continue;
                r.shadowCastingMode = isLocal ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            }
        }

        public void ApplyShellVariant()
        {
            if (shellVariants == null || shellVariants.Length == 0 || shellRenderers == null)
                return;
            var mat = shellVariants[Mathf.Clamp(shellVariant, 0, shellVariants.Length - 1)];
            foreach (var r in shellRenderers)
                if (r != null)
                    r.sharedMaterial = mat;
        }
    }
}
