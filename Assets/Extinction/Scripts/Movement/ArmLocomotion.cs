using System.Collections.Generic;
using UnityEngine;

namespace Extinction.Movement
{
    /// <summary>
    /// Arm-driven movement: no joystick. Put a hand on a surface and move the controller,
    /// and the body moves the opposite way. Letting go keeps your recent speed, so you can
    /// launch yourself (jump) by pushing off.
    /// Lives on the rig root, which also carries the Rigidbody and the body collider.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArmLocomotion : MonoBehaviour
    {
        [Header("Rig")]
        public Transform head;
        public HandFollower leftHand;
        public HandFollower rightHand;
        public SphereCollider bodyCollider;

        [Header("Tunables (Turtle preset)")]
        [Tooltip("Furthest a hand can reach from the head, in metres.")]
        public float maxArmLength = 0.8f;
        [Tooltip("Release speed is multiplied by this. Above 1 makes pushes and jumps feel stronger.")]
        public float jumpMultiplier = 1.3f;
        [Tooltip("Release speed is capped to this (m/s). PlayerRole sets it per role (the bird's is higher).")]
        public float maxJumpSpeed = 6.5f;
        [Tooltip("Release speeds above this fraction of the cap are eased towards the cap instead of being cut " +
                 "off hard, so fast flings still feel faster but never shoot past the cap.")]
        [Range(0.3f, 1f)] public float softCapStart = 0.65f;
        [Tooltip("How many physics steps of body velocity are averaged for the release speed. Fewer = snappier.")]
        [Range(1, 20)] public int velocityHistoryFrames = 3;
        [Tooltip("Radius of each physics hand.")]
        public float handRadius = 0.07f;
        [Tooltip("Layers the hands can grab and push on.")]
        public LayerMask groundLayers = ~0;

        [Header("Feel")]
        [Tooltip("How far the controller can pull back off a surface before the hand lets go (m).")]
        public float releaseDistance = 0.03f;
        [Tooltip("If the controller ends up this far from its anchored hand, the hand lets go (m).")]
        public float maxStretch = 0.3f;
        [Tooltip("Surfaces steeper than this (degrees from flat) are walls: anchored hands slowly slide down them.")]
        public float wallAngle = 60f;
        [Tooltip("How fast a hand slides down a wall (m/s). 0 = walls are fully grippy.")]
        public float wallSlideSpeed = 0.12f;
        [Tooltip("A fresh grip on a wall holds this long (s) before it starts to slide, so you can climb.")]
        public float wallGripSeconds = 0.6f;
        [Tooltip("Body collider centre sits this far below the head.")]
        public float bodyBelowHead = 0.15f;
        [Tooltip("Physics steps per second. Matching the headset refresh rate feels smoothest.")]
        public float physicsRate = 90f;

        const float Skin = 0.005f;

        Rigidbody _rb;
        readonly Queue<Vector3> _velocityHistory = new Queue<Vector3>();
        bool _wasAnchored;

        public Rigidbody Body => _rb;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (physicsRate > 0f)
                Time.fixedDeltaTime = 1f / physicsRate;
        }

        void OnEnable()
        {
            if (leftHand != null) leftHand.ResetTracking();
            if (rightHand != null) rightHand.ResetTracking();
        }

        void FixedUpdate()
        {
            if (head == null || leftHand == null || rightHand == null)
                return;

            KeepBodyUnderHead();

            // Being carried by someone: our hands do nothing (PlayerGrab moves the body).
            if (Held)
            {
                leftHand.Release();
                rightHand.Release();
                leftHand.ConsumeTrackedDelta(transform);
                rightHand.ConsumeTrackedDelta(transform);
                leftHand.SnapTo(leftHand.controller.position);
                rightHand.SnapTo(rightHand.controller.position);
                _velocityHistory.Clear();
                _wasAnchored = false;
                return;
            }

            // A boost (shell-tuck roll, bird dive) takes over for a moment: hands let go, body flies.
            if (Time.time < _boostUntil)
            {
                leftHand.Release();
                rightHand.Release();
                leftHand.ConsumeTrackedDelta(transform); // keep the controller history current
                rightHand.ConsumeTrackedDelta(transform);
                Vector3 bv = _boost;
                bv.y = Mathf.Max(_rb.linearVelocity.y, _boost.y);
                _boost.y = 0f; // the upward kick only on the first step
                _rb.useGravity = true;
                _rb.linearVelocity = bv;
                _velocityHistory.Clear();
                _wasAnchored = false;
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 push = Vector3.zero;
            int anchoredCount = 0;

            StepHand(leftHand, ref push, ref anchoredCount, dt);
            StepHand(rightHand, ref push, ref anchoredCount, dt);

            if (anchoredCount > 0)
            {
                // Hands hold the body: move it by the opposite of the controllers' motion.
                Vector3 move = push / anchoredCount;
                Vector3 velocity = move / dt;
                _rb.useGravity = false;
                _rb.linearVelocity = velocity;
                RecordVelocity(velocity);
                _wasAnchored = true;
            }
            else
            {
                if (_wasAnchored)
                    Launch();
                _rb.useGravity = true;
                _wasAnchored = false;
            }
        }

        /// <summary>True while another player carries us: no arm movement at all.</summary>
        public bool Held { get; set; }

        bool _leftLost, _rightLost;

        /// <summary>A ripped-off flipper: that hand never grips or pushes (until a new round turns it back on).</summary>
        public void SetHandLost(int side, bool lost)
        {
            if (side == 0) _leftLost = lost; else _rightLost = lost;
        }

        void StepHand(HandFollower hand, ref Vector3 push, ref int anchoredCount, float dt)
        {
            Vector3 trackedDelta = hand.ConsumeTrackedDelta(transform);

            // No flipper on this side: the hand just follows the controller and touches nothing.
            if ((hand == leftHand && _leftLost) || (hand == rightHand && _rightLost))
            {
                hand.Release();
                hand.SnapTo(ClampToReach(hand.controller.position));
                return;
            }

            if (hand.IsAnchored)
            {
                Vector3 offset = hand.controller.position - hand.Anchor;
                bool pulledOff = Vector3.Dot(offset, hand.AnchorNormal) > releaseDistance;
                bool overStretched = offset.magnitude > maxStretch;
                bool tooFar = (hand.Anchor - head.position).magnitude > maxArmLength + releaseDistance;
                bool surfaceGone = !Physics.CheckSphere(hand.Anchor - hand.AnchorNormal * (Skin * 2f),
                    handRadius, groundLayers, QueryTriggerInteraction.Ignore);

                if (pulledOff || overStretched || tooFar || surfaceGone)
                {
                    hand.Release();
                }
                else
                {
                    // Body moves opposite to the controller.
                    push -= trackedDelta;
                    anchoredCount++;

                    // Walls are a little slippery: after a short grip, the anchor creeps down the surface.
                    if (wallSlideSpeed > 0f && Time.time - hand.AnchoredAt > wallGripSeconds &&
                        Vector3.Angle(hand.AnchorNormal, Vector3.up) > wallAngle)
                    {
                        Vector3 down = Vector3.ProjectOnPlane(Vector3.down, hand.AnchorNormal).normalized;
                        Vector3 slide = down * (wallSlideSpeed * dt);
                        if (!Physics.SphereCast(hand.Anchor, handRadius, down, out _, slide.magnitude,
                                groundLayers, QueryTriggerInteraction.Ignore))
                        {
                            hand.SetAnchor(hand.Anchor + slide, hand.AnchorNormal);
                            push -= slide;
                        }
                    }
                    return;
                }
            }

            FollowController(hand);
        }

        void FollowController(HandFollower hand)
        {
            Vector3 from = hand.HandPosition;
            Vector3 target = ClampToReach(hand.controller.position);

            // If the hand somehow ended up inside geometry (e.g. after a teleport), restart it from the head.
            if (Physics.CheckSphere(from, handRadius * 0.9f, groundLayers, QueryTriggerInteraction.Ignore))
                from = head.position;

            Vector3 path = target - from;
            float distance = path.magnitude;
            if (distance < 1e-5f)
            {
                hand.SnapTo(target);
                return;
            }

            Vector3 dir = path / distance;
            if (Physics.SphereCast(from, handRadius, dir, out RaycastHit hit, distance,
                    groundLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 contact = from + dir * Mathf.Max(0f, hit.distance - Skin);
                hand.SetAnchor(contact, hit.normal);
            }
            else
            {
                hand.SnapTo(target);
            }
        }

        Vector3 ClampToReach(Vector3 point)
        {
            Vector3 fromHead = point - head.position;
            return fromHead.magnitude > maxArmLength
                ? head.position + fromHead.normalized * maxArmLength
                : point;
        }

        void KeepBodyUnderHead()
        {
            if (bodyCollider == null)
                return;
            Vector3 headLocal = transform.InverseTransformPoint(head.position);
            bodyCollider.center = headLocal + Vector3.down * bodyBelowHead;
        }

        void RecordVelocity(Vector3 velocity)
        {
            _velocityHistory.Enqueue(velocity);
            while (_velocityHistory.Count > Mathf.Max(1, velocityHistoryFrames))
                _velocityHistory.Dequeue();
        }

        void Launch()
        {
            if (_velocityHistory.Count == 0)
                return;

            Vector3 sum = Vector3.zero;
            foreach (var v in _velocityHistory)
                sum += v;
            Vector3 release = sum / _velocityHistory.Count * jumpMultiplier;
            release = release.normalized * SoftCap(release.magnitude, maxJumpSpeed, softCapStart);

            _rb.linearVelocity = release;
            _velocityHistory.Clear();
        }

        /// <summary>
        /// Speeds up to <paramref name="start"/> x cap pass unchanged; above that they ease towards the cap
        /// (never past it) along a smooth curve with no kink, so a harder fling always goes a bit further.
        /// </summary>
        static float SoftCap(float speed, float cap, float start)
        {
            float knee = cap * start;
            if (speed <= knee) return speed;
            float room = cap - knee;
            return knee + room * (1f - Mathf.Exp(-(speed - knee) / Mathf.Max(0.001f, room)));
        }

        Vector3 _boost;
        float _boostUntil;

        /// <summary>Flies the body at this velocity for a moment (hands let go). Used by PlayerAbility.</summary>
        public void Boost(Vector3 velocity, float seconds)
        {
            _boost = velocity;
            _boostUntil = Time.time + seconds;
        }

        /// <summary>Moves the player so their head stands over the given point.</summary>
        public void TeleportTo(Vector3 feetPosition)
        {
            Vector3 headOffset = head != null ? head.position - transform.position : Vector3.zero;
            headOffset.y = 0f;
            Vector3 target = feetPosition - headOffset;

            _rb.linearVelocity = Vector3.zero;
            _rb.position = target;
            transform.position = target;
            _velocityHistory.Clear();
            _wasAnchored = false;
            if (enabled && leftHand != null) leftHand.ResetTracking();
            if (enabled && rightHand != null) rightHand.ResetTracking();
        }
    }
}
