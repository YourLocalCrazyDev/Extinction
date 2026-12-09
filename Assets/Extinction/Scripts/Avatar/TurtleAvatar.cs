using UnityEngine;
using UnityEngine.Rendering;

namespace Extinction.Characters
{
    /// <summary>
    /// The turtle body. The head follows the headset, the flippers follow the hands, and the body
    /// (shell, belly; no legs) hangs below the head, turning to face where the head looks.
    /// The neck and the arms are stretchy limbs re-fitted every frame between their anchors, so
    /// nothing floats apart however the player moves.
    /// The local player only sees their own arms and flippers (everything else still casts shadows).
    /// Remote players will set the targets from network data and leave isLocal off.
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

        [Header("Stretchy limbs (unit-length meshes along +Y, children of this root)")]
        public Transform neck;
        public Transform neckBase;
        public Transform neckTop;
        public Transform leftArm;
        public Transform leftShoulder;
        public Transform rightArm;
        public Transform rightShoulder;

        [Header("Local player")]
        public bool isLocal;
        [Tooltip("Renderers hidden from the local player's own view (they still cast shadows).")]
        public Renderer[] hiddenForLocal;

        [Header("Shell")]
        public Renderer[] shellRenderers;
        public Material[] shellVariants;
        public string[] shellNames;
        [Min(0)] public int shellVariant;

        [Header("Feel")]
        public Vector3 bodyOffset = new Vector3(0f, -0.42f, -0.12f);
        public float bodyTurnSpeed = 6f;

        void OnEnable()
        {
            ApplyLocalVisibility();
            ApplyShellVariant();
            UpdateLimbs();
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
                    body.SetPositionAndRotation(headTarget.position + bodyRot * (bodyOffset * transform.lossyScale.y), bodyRot);
                }
            }

            FollowHand(leftFlipper, leftHandTarget, leftHandRotation);
            FollowHand(rightFlipper, rightHandTarget, rightHandRotation);
            UpdateLimbs();
            Breathe();
        }

        Vector3 _bodyScale;
        float _breathPhase = -1f;

        /// <summary>
        /// Idle life for everyone but yourself (AI, other players, display turtles): the body slowly swells
        /// and settles, about one breath every 3 seconds, each creature out of step with the others.
        /// </summary>
        void Breathe()
        {
            if (isLocal || body == null) return;
            if (_breathPhase < 0f) { _bodyScale = body.localScale; _breathPhase = Random.value * 10f; }
            float b = Mathf.Sin((Time.time + _breathPhase) * 2.1f) * 0.022f;
            body.localScale = new Vector3(_bodyScale.x * (1f + b * 0.6f), _bodyScale.y * (1f + b), _bodyScale.z * (1f + b * 0.6f));
        }

        static void FollowHand(Transform flipper, Transform target, Transform rotationSource)
        {
            if (flipper == null || target == null)
                return;
            Quaternion rot = rotationSource != null ? rotationSource.rotation : target.rotation;
            flipper.SetPositionAndRotation(target.position, rot);
        }

        /// <summary>Re-fits the neck and arms between their anchors.</summary>
        public void UpdateLimbs()
        {
            Stretch(neck, neckBase, neckTop);
            Stretch(leftArm, leftShoulder, leftFlipper);
            Stretch(rightArm, rightShoulder, rightFlipper);
        }

        void Stretch(Transform limb, Transform from, Transform to)
        {
            if (limb == null || from == null || to == null)
                return;
            Vector3 a = from.position, b = to.position;
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f)
                return;
            limb.SetPositionAndRotation(a, Quaternion.FromToRotation(Vector3.up, d / length));
            float scale = Mathf.Max(transform.lossyScale.y, 1e-4f);
            limb.localScale = new Vector3(1f, length / scale, 1f);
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

        public int ShellCount => shellVariants != null ? shellVariants.Length : 0;

        public string ShellName => shellNames != null && shellVariant < shellNames.Length ? shellNames[shellVariant] : $"#{shellVariant + 1}";

        public void SetShellVariant(int index)
        {
            shellVariant = ShellCount > 0 ? ((index % ShellCount) + ShellCount) % ShellCount : 0;
            ApplyShellVariant();
        }
    }
}
