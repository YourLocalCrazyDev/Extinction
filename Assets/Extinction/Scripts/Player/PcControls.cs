using Extinction.Movement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Extinction.Player
{
    /// <summary>
    /// Playing on a PC with no headset (BOT MODE). WASD walks, Shift runs, Space jumps, the mouse looks,
    /// Esc frees the cursor (click to capture it again).
    /// <para><b>The arms are the mouse buttons:</b> hold the left button and the left arm reaches out along
    /// the crosshair; the right button does the same with the right arm. A reaching hand stops on whatever
    /// it meets (the same <see cref="ArmHand"/> as in VR), which is how you touch, grab and rip. The scroll
    /// wheel sets how far the arms reach; scroll all the way back to bring a held thing to your mouth.
    /// Let go and the arm swings back to rest at your side.</para>
    /// </summary>
    public class PcControls : MonoBehaviour
    {
        public PlayerRig rig;
        public float walkSpeed = 2.4f, runSpeed = 4.4f, jumpSpeed = 4.6f, acceleration = 20f, airControl = 5f;
        public float lookSpeed = 0.1f;
        [Tooltip("Arm reach from the eyes (m, before the creature's size): furthest, closest (at the mouth), and where it starts.")]
        public float reachMax = 2.1f, reachMin = 0.28f, reachStart = 1.5f;

        /// <summary>Scales walking (carrying an egg, stunned). 1 = normal.</summary>
        public float SpeedScale { get; set; } = 1f;
        /// <summary>Off while held by another player or spectating differently.</summary>
        public bool Walking { get; set; } = true;
        /// <summary>Is that arm (0 left, 1 right) reaching out (its mouse button held)?</summary>
        public bool ArmOut(int side) => _armOut[side];

        float _yaw, _pitch, _eye = 0.8f;
        bool _jump, _grounded;
        readonly bool[] _armOut = new bool[2];
        readonly float[] _reach = new float[2];

        void Start()
        {
            _yaw = transform.eulerAngles.y;
            _reach[0] = _reach[1] = reachStart;
            Capture(true);
        }

        public void SetEyeHeight(float h)
        {
            _eye = h;
            if (rig != null && rig.Eyes != null) rig.Eyes.transform.localPosition = new Vector3(0f, h / Mathf.Max(rig.Size, 0.01f), 0f);
        }

        public void SetYaw(float yaw) { _yaw = yaw; _pitch = 0f; }

        static void Capture(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Capture(false);
            bool captured = Cursor.lockState == CursorLockMode.Locked;
            if (!captured && mouse != null && mouse.leftButton.wasPressedThisFrame) { Capture(true); return; }

            if (captured && mouse != null)
            {
                Vector2 d = mouse.delta.ReadValue() * lookSpeed;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -85f, 85f);
            }
            // The body turns with the view (yaw); the head tilts (pitch).
            rig.TrackingSpace.localRotation = Quaternion.identity;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            rig.Eyes.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            if (kb != null && kb.spaceKey.wasPressedThisFrame) _jump = true;
            // BOT MODE perk: pick your next role. B the bird, T a turtle, R random.
            if (kb != null)
            {
                if (kb.bKey.wasPressedThisFrame) Core.Settings.NextRoundBird = true;
                if (kb.tKey.wasPressedThisFrame) Core.Settings.NextRoundBird = false;
                if (kb.rKey.wasPressedThisFrame) Core.Settings.NextRoundBird = null;
            }

            // Arms: each button deploys its arm; letting go brings it back and resets its reach.
            for (int side = 0; side < 2; side++)
            {
                bool held = captured && mouse != null && (side == 0 ? mouse.leftButton.isPressed : mouse.rightButton.isPressed);
                if (!held) _reach[side] = reachStart;
                _armOut[side] = held;
            }
            float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(scroll) > 0.01f)
                for (int side = 0; side < 2; side++)
                    if (_armOut[side]) _reach[side] = Mathf.Clamp(_reach[side] + Mathf.Sign(scroll) * 0.2f, reachMin, reachMax);
        }

        void FixedUpdate()
        {
            AimArms();
            rig.LeftHand.Step();
            rig.RightHand.Step();
            Walk();
        }

        /// <summary>Where each hand wants to be: out along the crosshair, or resting low at the side.</summary>
        void AimArms()
        {
            var eyes = rig.Eyes.transform;
            float size = rig.Size;
            for (int side = 0; side < 2; side++)
            {
                var hand = rig.Hand(side);
                float sideways = side == 0 ? -1f : 1f;
                if (_armOut[side])
                {
                    // Along the view, a little to that side and below the eyes; pulled in close it meets the mouth.
                    float reach = _reach[side] * size;
                    float spread = Mathf.InverseLerp(reachMin, 1f, _reach[side]);
                    hand.Target = eyes.position + eyes.forward * reach + eyes.right * sideways * 0.12f * size * spread - eyes.up * 0.12f * size;
                }
                else
                {
                    hand.Target = eyes.position + eyes.right * sideways * 0.3f * size - eyes.up * 0.45f * size + eyes.forward * 0.35f * size;
                }
            }
        }

        void Walk()
        {
            var kb = Keyboard.current;
            var body = rig.Body;
            Vector2 input = Vector2.zero;
            bool run = false;
            if (kb != null && Walking)
            {
                if (kb.wKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed) input.y -= 1f;
                if (kb.dKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed) input.x -= 1f;
                run = kb.leftShiftKey.isPressed;
            }
            _grounded = Physics.SphereCast(body.position + Vector3.up * 0.3f, 0.22f, Vector3.down, out _, 0.2f, Core.GameInfo.SolidMask, QueryTriggerInteraction.Ignore);
            Vector3 wish = Quaternion.Euler(0f, _yaw, 0f) * new Vector3(input.x, 0f, input.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            wish *= (run ? runSpeed : walkSpeed) * SpeedScale * Mathf.Lerp(0.8f, 1.2f, rig.Size);
            Vector3 v = body.linearVelocity;
            Vector3 flat = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), wish, (_grounded ? acceleration : airControl) * Time.fixedDeltaTime);
            v.x = flat.x; v.z = flat.z;
            if (_jump && _grounded && Walking) v.y = jumpSpeed;
            _jump = false;
            body.linearVelocity = v;
        }

        void OnDisable() => Capture(false);
    }
}
