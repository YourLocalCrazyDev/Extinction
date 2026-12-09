using System;
using System.Collections;
using System.Collections.Generic;
using Extinction.Characters;
using Extinction.Lobby;
using Extinction.Movement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace Extinction.Player
{
    /// <summary>
    /// PC test mode, for playing without a headset. Turns on by itself when no VR headset is running,
    /// or when the game is started with -desktop (or from the editor menu Extinction > Play In PC Mode).
    /// Start with -vr to never use it.
    /// Controls: mouse look, WASD walk, Shift run, Space jump, Esc frees the mouse (click to grab it again).
    /// <b>Arms:</b> hold the left mouse button to reach out with the left arm, the right button for the right
    /// arm. The arm reaches along the crosshair until the hand touches something (a wall, a turtle, a
    /// severed part); touching a turtle or a part grabs it (PlayerGrab), and pulling away (looking or
    /// walking away) rips a limb when you're the bird. The scroll wheel sets how far the arms reach: scroll
    /// back to pull a held part to your mouth and eat it. A left click also pokes keys and buttons.
    /// The XR rig is left in place and simply switched off, so VR still works when a headset is on.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DesktopRig : MonoBehaviour
    {
        public const string EditorPrefKey = "Extinction.PlayInPcMode";

        [Header("Rig parts")]
        public Transform cameraOffset;
        public Transform cameraTransform;
        public ArmLocomotion arms;
        public HandFollower leftHand;
        public HandFollower rightHand;
        public TurtleAvatar avatar;
        public SphereCollider vrBody;
        public CapsuleCollider walkBody;
        [Tooltip("Components that only make sense with a headset (tracked pose drivers).")]
        public Behaviour[] xrOnly;

        [Header("Feel")]
        public float eyeHeight = 1.35f;
        public float walkSpeed = 2.6f;
        public float runSpeed = 4.8f;
        public float jumpSpeed = 5f;
        public float acceleration = 22f;
        public float airAcceleration = 6f;
        public float mouseSensitivity = 0.1f;
        public float pokeReach = 3f;

        [Header("Game")]
        [Tooltip("Scales walk/run speed (e.g. slower while carrying an egg).")]
        public float speedMultiplier = 1f;
        [Tooltip("Bird: hold Space in the air to glide.")]
        public bool canGlide;
        public float glideFallSpeed = 1.4f;
        public float ghostSpeed = 5f;

        public bool IsActive { get; private set; }
        public bool IsGhost { get; private set; }

        /// <summary>Called on a left click with the look ray, before the normal poke. Return true to consume it.</summary>
        public event Func<Ray, bool> Clicked;

        /// <summary>True once PC test mode has switched itself on in this game client.</summary>
        public static bool PcModeActive { get; private set; }

        /// <summary>The active PC rig (PlayerGrab reads the arms from it), or null.</summary>
        public static DesktopRig Active { get; private set; }

        [Header("Arms (mouse buttons)")]
        [Tooltip("Furthest a deployed arm reaches from the eyes (m).")]
        public float armReachMax = 1.25f;
        [Tooltip("Closest (m): pulled all the way in, the hand is at your mouth.")]
        public float armReachMin = 0.16f;
        [Tooltip("Reach when an arm is first deployed (m).")]
        public float armReachDefault = 0.95f;

        readonly bool[] _armHeld = new bool[2];
        readonly float[] _armReach = new float[2];
        readonly Vector3[] _handWorld = new Vector3[2];

        /// <summary>Is that arm (0 left, 1 right) reaching out (its mouse button held)?</summary>
        public bool ArmDeployed(int side) => IsActive && _armHeld[side];

        /// <summary>Where that hand is right now (deployed or resting).</summary>
        public Vector3 HandPosition(int side)
        {
            var h = side == 0 ? leftHand : rightHand;
            return h != null ? h.transform.position : cameraTransform.position;
        }

        Rigidbody _rb;
        float _yaw, _pitch;
        bool _jumpQueued;
        bool _grounded;
        float _poke, _bob;
        LayerMask _groundMask;
        static readonly Vector3 LeftRest = new Vector3(-0.2f, -0.32f, 0.42f);
        static readonly Vector3 RightRest = new Vector3(0.2f, -0.32f, 0.42f);

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (walkBody != null)
                walkBody.enabled = false;
        }

        IEnumerator Start()
        {
            // XR starts up around the first frame; give it a moment before deciding.
            yield return null;
            if (ShouldUseDesktop())
                Activate();
            else
                enabled = false;
        }

        public static bool ShouldUseDesktop()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-vr") >= 0) return false;
            if (Array.IndexOf(args, "-desktop") >= 0) return true;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(EditorPrefKey, false)) return true;
#endif
            return !HeadsetRunning();
        }

        static bool HeadsetRunning()
        {
            if (XRSettings.isDeviceActive) return true;
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays)
                if (d.running) return true;
            return false;
        }

        void Activate()
        {
            IsActive = true;
            _groundMask = arms != null ? arms.groundLayers : (LayerMask)~(1 << gameObject.layer);

            // Stop the headset (if one happened to be running) so the camera renders to the window.
            if (HeadsetRunning() && XRGeneralSettings.Instance != null && XRGeneralSettings.Instance.Manager != null)
                XRGeneralSettings.Instance.Manager.StopSubsystems();

            if (arms != null) arms.enabled = false;
            if (leftHand != null) leftHand.enabled = false;
            if (rightHand != null) rightHand.enabled = false;
            if (xrOnly != null)
                foreach (var b in xrOnly)
                    if (b != null) b.enabled = false;
            if (vrBody != null) vrBody.enabled = false;
            if (walkBody != null) walkBody.enabled = true;

            cameraOffset.localPosition = Vector3.zero;
            cameraOffset.localRotation = Quaternion.identity;
            cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
            cameraTransform.localRotation = Quaternion.identity;
            _yaw = transform.eulerAngles.y;

            // The flippers ride along in front of the camera.
            AttachHand(leftHand, LeftRest);
            AttachHand(rightHand, RightRest);
            if (avatar != null)
            {
                avatar.leftHandRotation = null;
                avatar.rightHandRotation = null;
            }

            _rb.useGravity = true;
            _rb.linearVelocity = Vector3.zero;
            PcModeActive = true;
            Active = this;
            _armReach[0] = _armReach[1] = armReachDefault;
            Economy.Seaweed.Infinite = true; // PC mode: infinite seaweed, everything unlocked
            LockCursor(true);
            Debug.Log("[Extinction] PC test mode: WASD move, Shift run, Space jump, mouse look, click to poke, Esc frees the mouse.");
        }

        void AttachHand(HandFollower hand, Vector3 rest)
        {
            if (hand == null) return;
            hand.transform.SetParent(cameraTransform, false);
            hand.transform.localPosition = rest;
            hand.transform.localRotation = Quaternion.Euler(20f, rest.x < 0 ? 12f : -12f, 0f);
        }

        static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            if (!IsActive) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                LockCursor(false);
            bool locked = Cursor.lockState == CursorLockMode.Locked;

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                if (!locked) LockCursor(true);
                else Poke();
            }

            // Arms: each mouse button deploys its arm (only with the mouse captured, so the click that
            // captures it doesn't also reach). Releasing an arm resets its reach.
            for (int side = 0; side < 2; side++)
            {
                bool held = locked && mouse != null && (side == 0 ? mouse.leftButton.isPressed : mouse.rightButton.isPressed);
                if (!held) _armReach[side] = armReachDefault;
                _armHeld[side] = held;
            }
            // Scroll wheel: reach further (up) or pull the deployed arms in (down) towards your mouth.
            if (mouse != null && (_armHeld[0] || _armHeld[1]))
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    for (int side = 0; side < 2; side++)
                        if (_armHeld[side])
                            _armReach[side] = Mathf.Clamp(_armReach[side] + Mathf.Sign(scroll) * 0.12f, armReachMin, armReachMax);
            }

            if (locked && mouse != null)
            {
                Vector2 d = mouse.delta.ReadValue() * mouseSensitivity;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -85f, 85f);
            }
            cameraOffset.rotation = Quaternion.Euler(0f, _yaw, 0f);
            cameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            if (kb != null && kb.spaceKey.wasPressedThisFrame)
                _jumpQueued = true;

            // Role for the next round: B = bird, T = turtle, R = random.
            if (kb != null)
            {
                if (kb.bKey.wasPressedThisFrame) Game.GameSession.ForcedRole = Game.Role.Bird;
                if (kb.tKey.wasPressedThisFrame) Game.GameSession.ForcedRole = Game.Role.Turtle;
                if (kb.rKey.wasPressedThisFrame) Game.GameSession.ForcedRole = null;
                if (kb.backspaceKey.wasPressedThisFrame &&
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != Game.GameSession.LobbyScene)
                    Game.GameSession.ReturnToLobby();
            }

            AnimateHands();
            // Screen shake (Feedback.Shake; PC only, VR gets rumble instead).
            float shake = Game.Feedback.CurrentShake;
            cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f) + (shake > 0f ? UnityEngine.Random.insideUnitSphere * shake : Vector3.zero);
        }

        /// <summary>Re-applies the eye height (after switching between turtle and bird).</summary>
        public void ApplyEyeHeight()
        {
            if (IsActive && cameraTransform != null)
                cameraTransform.localPosition = new Vector3(0f, eyeHeight, 0f);
        }

        Vector3 _boost;
        float _boostUntil;

        /// <summary>True while another player carries us: WASD and jumping do nothing.</summary>
        public bool Held { get; set; }

        /// <summary>Moves at this velocity for a moment, ignoring WASD (the tuck roll and the bird's dive).</summary>
        public void Boost(Vector3 velocity, float seconds)
        {
            _boost = velocity;
            _boostUntil = Time.time + seconds;
        }

        public void SetYaw(float yaw)
        {
            _yaw = yaw;
            _pitch = 0f;
        }

        /// <summary>Spectator ghost: no gravity, no collisions, fly with WASD, Space up, Ctrl down.</summary>
        public void SetGhost(bool ghost)
        {
            IsGhost = ghost;
            if (walkBody != null) walkBody.enabled = !ghost && IsActive;
            _rb.useGravity = !ghost;
            _rb.linearVelocity = Vector3.zero;
        }

        void FixedUpdate()
        {
            if (!IsActive) return;
            var kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool run = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed) input.y -= 1f;
                if (kb.dKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed) input.x -= 1f;
                run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }

            if (IsGhost)
            {
                Vector3 fly = cameraTransform.rotation * new Vector3(input.x, 0f, input.y);
                if (kb != null && kb.spaceKey.isPressed) fly += Vector3.up;
                if (kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed)) fly += Vector3.down;
                if (fly.sqrMagnitude > 1f) fly.Normalize();
                _rb.linearVelocity = fly * ghostSpeed * (run ? 2f : 1f);
                _jumpQueued = false;
                return;
            }

            // Being carried by another player: no walking (PlayerGrab moves us until they let go).
            if (Held)
            {
                _jumpQueued = false;
                return;
            }

            // A boost (tuck roll / dive) is in charge until it runs out; gravity still pulls.
            if (Time.time < _boostUntil)
            {
                Vector3 bv = _boost;
                bv.y = Mathf.Max(_rb.linearVelocity.y, _boost.y);
                _boost.y = 0f; // the upward kick only on the first step
                _rb.linearVelocity = bv;
                _jumpQueued = false;
                return;
            }

            Quaternion yaw = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 wish = yaw * new Vector3(input.x, 0f, input.y) * Mathf.Max(0.1f, speedMultiplier);
            if (wish.sqrMagnitude > speedMultiplier * speedMultiplier) wish = wish.normalized * speedMultiplier;

            float r = walkBody != null ? walkBody.radius : 0.3f;
            Vector3 origin = transform.position + Vector3.up * (r + 0.05f);
            _grounded = Physics.SphereCast(origin, r * 0.95f, Vector3.down, out _, 0.15f, _groundMask, QueryTriggerInteraction.Ignore);

            Vector3 v = _rb.linearVelocity;
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            flat = Vector3.MoveTowards(flat, wish * (run ? runSpeed : walkSpeed),
                (_grounded ? acceleration : airAcceleration) * Time.fixedDeltaTime);
            v.x = flat.x;
            v.z = flat.z;
            if (_jumpQueued && _grounded)
                v.y = jumpSpeed;
            _jumpQueued = false;
            // Bird glide: hold Space while falling.
            if (canGlide && !_grounded && kb != null && kb.spaceKey.isPressed && v.y < -glideFallSpeed)
                v.y = -glideFallSpeed;
            _rb.linearVelocity = v;
        }

        void Poke()
        {
            _poke = 1f;
            var ray = new Ray(cameraTransform.position, cameraTransform.forward);
            if (Clicked != null)
                foreach (Func<Ray, bool> handler in Clicked.GetInvocationList())
                    if (handler(ray)) return;
            var hits = Physics.RaycastAll(ray, pokeReach, ~(1 << gameObject.layer), QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var pokeable = hit.collider.GetComponentInParent<IPokeable>();
                if (pokeable != null)
                {
                    pokeable.Poke(null);
                    return;
                }
                if (!hit.collider.isTrigger)
                    return; // something solid is in the way
            }
        }

        void AnimateHands()
        {
            Vector3 v = _rb.linearVelocity;
            float speed = new Vector2(v.x, v.z).magnitude;
            if (_grounded) _bob += Time.deltaTime * speed * 4f;
            float swing = Mathf.Sin(_bob) * Mathf.Min(speed, 3f) * 0.02f;
            _poke = Mathf.MoveTowards(_poke, 0f, Time.deltaTime / 0.25f);

            for (int side = 0; side < 2; side++)
            {
                var hand = side == 0 ? leftHand : rightHand;
                if (hand == null) continue;
                Vector3 rest = (side == 0 ? LeftRest : RightRest) + new Vector3(0f, side == 0 ? swing : -swing, side == 0 ? -swing : swing);
                Vector3 target = _armHeld[side] ? ArmTarget(side) : cameraTransform.TransformPoint(rest);
                // Snappy but not instant, so swings read as motion (and give PlayerGrab a throw speed).
                float k = 1f - Mathf.Exp(-(_armHeld[side] ? 22f : 14f) * Time.deltaTime);
                _handWorld[side] = _handWorld[side] == Vector3.zero ? target : Vector3.Lerp(_handWorld[side], target, k);
                hand.transform.position = _handWorld[side];
                Quaternion restRot = cameraTransform.rotation * Quaternion.Euler(20f, side == 0 ? 12f : -12f, 0f);
                Quaternion reachRot = cameraTransform.rotation * Quaternion.Euler(-10f, side == 0 ? 6f : -6f, side == 0 ? 20f : -20f);
                hand.transform.rotation = Quaternion.Slerp(hand.transform.rotation, _armHeld[side] ? reachRot : restRot, k);
            }
        }

        /// <summary>
        /// Where a deployed arm's hand goes: along the crosshair, up to its reach, stopping just short of the
        /// first solid thing or grabbable turtle/part it meets. The two hands sit a little apart.
        /// </summary>
        Vector3 ArmTarget(int side)
        {
            var ray = new Ray(cameraTransform.position, cameraTransform.forward);
            float reach = _armReach[side];
            float dist = reach;
            var hits = Physics.RaycastAll(ray, reach + 0.05f, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.GetComponent<Game.SeveredPart>() != null) continue; // parts: handled below
                if (hit.collider.transform.IsChildOf(transform)) continue;
                dist = Mathf.Min(dist, Mathf.Max(0.1f, hit.distance - 0.05f));
            }
            float? stop = Game.PlayerGrab.GrabStopAlong(ray, reach);
            if (stop.HasValue) dist = Mathf.Min(dist, stop.Value);
            // Side by side, a little below the eyes; pulled in close, both hands come to the mouth.
            float apart = Mathf.Lerp(0.015f, 0.07f, Mathf.InverseLerp(armReachMin, 0.6f, dist));
            return ray.GetPoint(dist) + cameraTransform.right * (side == 0 ? -apart : apart) - cameraTransform.up * Mathf.Lerp(0.07f, 0.03f, dist);
        }

        void OnGUI()
        {
            if (!IsActive) return;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(cx - 4f, cy - 4f, 8f, 8f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.Label(new Rect(12f, 10f, 1300f, 22f),
                "PC · BOT MODE   WASD move · Shift run · Space jump · Mouse look · Hold left / right mouse: reach with that arm (touch to grab, pull away to rip, let go to throw) · Scroll: reach in/out (to your mouth to eat) · E: ability · Esc free mouse");
            GUI.Label(new Rect(12f, 30f, 900f, 22f),
                $"Next role: {Game.GameSession.ForcedRoleLabel}  (B bird · T turtle · R random)   Seaweed: {Economy.Seaweed.Label}" +
                (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != Game.GameSession.LobbyScene ? "   Backspace: back to lobby" : ""));
            GUI.color = old;
        }

        void OnDisable()
        {
            if (IsActive) LockCursor(false);
            if (Active == this) Active = null;
        }
    }
}
