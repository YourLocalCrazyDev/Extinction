using Extinction.Characters;
using Extinction.Movement;
using Extinction.Player;
using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Game
{
    /// <summary>
    /// The local player's rig in a game mode: switches between turtle and bird (body, reach, jump,
    /// speed, eye height), slows you while carrying, and turns you into a spectator ghost when caught.
    /// </summary>
    public class PlayerRole : MonoBehaviour
    {
        public Participant participant;
        public ArmLocomotion arms;
        public DesktopRig desktop;
        public Transform head;
        public Transform feet;
        public TurtleAvatar turtle;
        public TurtleAvatar bird;
        public Collider[] bodyColliders;

        [Header("Turtle")]
        public float turtleJump = 6.5f, turtleReach = 0.8f, turtleEye = 1.35f, turtleWalk = 2.6f, turtleRun = 4.8f, turtleHop = 5f;
        [Header("Bird")]
        public float birdJump = 8.5f, birdReach = 1.1f, birdEye = 2.1f, birdWalk = 3.4f, birdRun = 6.2f, birdHop = 6.5f;

        public Role Role { get; private set; } = Role.Turtle;
        public bool IsGhost { get; private set; }

        bool _carrying;
        Rigidbody _rb;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            // Every game-mode rig gets the special move (shell tuck / dive); no scene rebuild needed.
            var ability = GetComponent<PlayerAbility>();
            if (ability == null) ability = gameObject.AddComponent<PlayerAbility>();
            ability.rig = this;
        }

        /// <summary>
        /// A short burst of speed (the tuck roll or the bird's dive), in VR or PC mode.
        /// For <paramref name="seconds"/> it overrides normal movement, so it can't be cancelled by walking.
        /// </summary>
        public void Boost(Vector3 velocity, float seconds)
        {
            if (desktop != null && desktop.IsActive) desktop.Boost(velocity, seconds);
            else if (arms != null && arms.enabled) arms.Boost(velocity, seconds);
        }

        public void SetRole(Role role)
        {
            Role = role;
            bool isBird = role == Role.Bird;
            if (turtle != null) turtle.gameObject.SetActive(!isBird);
            if (bird != null) bird.gameObject.SetActive(isBird);
            var avatar = isBird ? bird : turtle;
            if (participant != null)
            {
                participant.role = role;
                participant.avatar = avatar;
                participant.displayName = isBird ? "Bird" : "You";
            }
            if (desktop != null)
            {
                desktop.avatar = avatar;
                desktop.eyeHeight = isBird ? birdEye : turtleEye;
                desktop.walkSpeed = isBird ? birdWalk : turtleWalk;
                desktop.runSpeed = isBird ? birdRun : turtleRun;
                desktop.jumpSpeed = isBird ? birdHop : turtleHop;
                desktop.canGlide = isBird;
                desktop.ApplyEyeHeight();
            }
            ApplyMovement();
            if (avatar != null)
            {
                avatar.ApplyLocalVisibility();
                avatar.UpdateLimbs();
            }
        }

        void ApplyMovement()
        {
            bool isBird = Role == Role.Bird;
            if (arms != null)
            {
                arms.maxJumpSpeed = (isBird ? birdJump : turtleJump) * (_carrying ? 0.75f : 1f);
                arms.maxArmLength = isBird ? birdReach : turtleReach;
            }
            if (desktop != null)
                desktop.speedMultiplier = _carrying ? 0.7f : 1f;
        }

        public void SetCarrying(bool carrying)
        {
            _carrying = carrying;
            ApplyMovement();
        }

        public void TeleportTo(Vector3 feetPosition, float yaw)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (desktop != null && desktop.IsActive)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.position = feetPosition;
                transform.position = feetPosition;
                desktop.SetYaw(yaw);
            }
            else if (arms != null)
            {
                arms.TeleportTo(feetPosition);
            }
            else
            {
                transform.position = feetPosition;
            }
        }

        /// <summary>Caught: float around as a spectator until the round ends.</summary>
        public void BecomeGhost()
        {
            if (IsGhost) return;
            IsGhost = true;
            if (bodyColliders != null)
                foreach (var c in bodyColliders)
                    if (c != null) c.enabled = false;
            if (desktop != null && desktop.IsActive)
            {
                desktop.SetGhost(true);
            }
            else
            {
                if (arms != null) arms.enabled = false;
                _rb.useGravity = false;
                _rb.linearVelocity = Vector3.zero;
                gameObject.AddComponent<GhostFlight>().head = head;
            }
        }

        void LateUpdate()
        {
            // Keep the feet marker under the head, on the rig's floor.
            if (feet != null && head != null)
                feet.position = new Vector3(head.position.x, transform.position.y, head.position.z);
        }
    }

    /// <summary>VR spectator flying: hold a trigger to fly where that hand points.</summary>
    public class GhostFlight : MonoBehaviour
    {
        public Transform head;
        public float speed = 4f;
        Rigidbody _rb;

        void Awake() => _rb = GetComponent<Rigidbody>();

        void FixedUpdate()
        {
            Vector3 v = Vector3.zero;
            foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                var dev = InputDevices.GetDeviceAtXRNode(node);
                if (dev.isValid && dev.TryGetFeatureValue(CommonUsages.trigger, out float t) && t > 0.3f &&
                    dev.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot))
                    v += (transform.rotation * rot) * Vector3.forward * t;
            }
            if (v.sqrMagnitude > 1f) v.Normalize();
            if (_rb != null) _rb.linearVelocity = v * speed;
        }
    }
}
