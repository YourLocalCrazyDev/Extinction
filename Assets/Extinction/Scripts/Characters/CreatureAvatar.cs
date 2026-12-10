using UnityEngine;
using UnityEngine.Rendering;

namespace Extinction.Characters
{
    /// <summary>
    /// Poses a creature (turtle or bird) from three points: where its head is and where its two hands are.
    /// The head follows the head target; the body hangs below it and turns to face where the head looks;
    /// the neck and arms are stretchy tubes re-fitted every frame between their anchors, so the creature
    /// holds together however the player moves. No legs, ever: the body ends where it ends.
    /// <para>Used for the local player (targets: the camera and the hands), other players (synced
    /// transforms) and bots (their AI moves the targets). The local player sees only their own arms and
    /// hands; the rest of them only casts a shadow.</para>
    /// </summary>
    public class CreatureAvatar : MonoBehaviour
    {
        [Header("Built by TurtleModel / BirdModel")]
        public Transform head, body;
        public Transform neck, neckBase;           // neck: a unit tube from neckBase to the head
        public Transform leftShoulder, rightShoulder;
        public Transform leftArm, rightArm;        // unit tubes from shoulder to hand
        public Transform leftHand, rightHand;      // flippers / talon hands
        public Renderer[] bodyRenderers;           // hidden from the local player's own eyes
        [Tooltip("Where the body sits relative to the head (m, in the head's yaw frame).")]
        public Vector3 bodyOffset = new Vector3(0f, -0.45f, -0.1f);
        [Tooltip("How fast the body turns to follow the head.")]
        public float bodyTurn = 6f;
        public bool isBird;

        [Header("Driven by")]
        public Transform headTarget;
        public Transform leftHandTarget, rightHandTarget;

        bool _local;

        /// <summary>The local player's own creature: everything but the arms and hands only casts shadows.</summary>
        public void SetLocal(bool local)
        {
            _local = local;
            if (bodyRenderers == null) return;
            foreach (var r in bodyRenderers)
                if (r != null) r.shadowCastingMode = local ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        public bool IsLocal => _local;

        void LateUpdate()
        {
            if (headTarget != null)
            {
                head.SetPositionAndRotation(headTarget.position, headTarget.rotation);
                Vector3 fwd = Vector3.ProjectOnPlane(headTarget.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = body.forward;
                var yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                var turned = Quaternion.Slerp(body.rotation, yaw, 1f - Mathf.Exp(-bodyTurn * Time.deltaTime));
                body.SetPositionAndRotation(headTarget.position + turned * (bodyOffset * transform.lossyScale.y), turned);
            }
            Follow(leftHand, leftHandTarget, -1f);
            Follow(rightHand, rightHandTarget, 1f);
            Fit();
            Breathe();
        }

        Vector3 _bodyScale;
        float _breath = -1f;

        /// <summary>Idle life for everyone but you: the body slowly swells and settles, each creature out of step.</summary>
        void Breathe()
        {
            if (_local || body == null) return;
            if (_breath < 0f) { _bodyScale = body.localScale; _breath = Random.value * 10f; }
            float b = Mathf.Sin((Time.time + _breath) * 2f) * 0.02f;
            body.localScale = new Vector3(_bodyScale.x * (1f + b * 0.6f), _bodyScale.y * (1f + b), _bodyScale.z * (1f + b * 0.6f));
        }

        /// <summary>A hand goes where its target is, pointing away from its shoulder.</summary>
        void Follow(Transform hand, Transform target, float side)
        {
            if (hand == null || target == null) return;
            var shoulder = side < 0f ? leftShoulder : rightShoulder;
            Vector3 dir = shoulder != null ? target.position - shoulder.position : body.right * side;
            if (dir.sqrMagnitude < 1e-6f) dir = body.right * side;
            hand.SetPositionAndRotation(target.position, Quaternion.LookRotation(dir.normalized, body.up));
        }

        /// <summary>Re-fits the stretchy neck and arms between their ends.</summary>
        public void Fit()
        {
            Stretch(neck, neckBase, head);
            Stretch(leftArm, leftShoulder, leftHand);
            Stretch(rightArm, rightShoulder, rightHand);
        }

        void Stretch(Transform limb, Transform from, Transform to)
        {
            if (limb == null || from == null || to == null) return;
            Vector3 d = to.position - from.position;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            limb.SetPositionAndRotation(from.position, Quaternion.FromToRotation(Vector3.up, d / len));
            float s = Mathf.Max(transform.lossyScale.y, 1e-4f);
            limb.localScale = new Vector3(1f, len / s, 1f);
        }

        /// <summary>The shoulder and hand for a side (0 left, 1 right).</summary>
        public Transform Shoulder(int side) => side == 0 ? leftShoulder : rightShoulder;
        public Transform Hand(int side) => side == 0 ? leftHand : rightHand;
        public Transform Arm(int side) => side == 0 ? leftArm : rightArm;
    }
}
